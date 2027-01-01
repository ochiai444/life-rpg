// 줄거리 진행 (LifeSession 의 한 부분): 언제 열리는지 → 단계 진행 → 보상 · 일기 → 다음 날 → 놓쳤을 때 · 시기가 끝날 때.
// 저장은 단계가 끝날 때마다. 중간에 그만두면 그 단계 처음부터 다시 한다.
// 이벤트는 경험치 · 피로 · 시간을 바꾸지 않는다 (이벤트 안의 미니게임도). 대학 메인과 에필로그만 끝나면 다음 날 아침이 된다.
using System;
using System.Collections.Generic;
using System.Linq;

namespace LifeRpg.Core
{
    public sealed partial class LifeSession
    {
        IEnumerable<StoryEvent> ReadyStories => Data.StoryEvents.Where(e => Array.IndexOf(StoryEvent.Ready, e.Id) >= 0);
        public StoryEvent StoryById(string id) => ReadyStories.FirstOrDefault(e => e.Id == id);

        /// <summary>진행 중인 이벤트 (없으면 null)</summary>
        public StoryEvent ActiveStory => Save.StoryActive == null ? null : StoryById(Save.StoryActive);
        /// <summary>지금 할 단계 (없으면 null)</summary>
        public StoryStep ActiveStep => ActiveStory is { } e && Save.StoryStep >= 0 && Save.StoryStep < e.Steps.Count ? e.Steps[Save.StoryStep] : null;

        /// <summary>코치가 준 무늬 없는 밴드: 고등 메인을 끝낸 다음 날부터 오른쪽 손목에 찬다</summary>
        public bool HasPlainBand => Save.StorySeen.TryGetValue("high-main", out var day) && Day > day;

        public bool StorySeen(string id) => Save.StorySeen.ContainsKey(id);
        public bool StoryDone(string id, string part) => Save.StoryDone.Contains(id + "/" + part);
        void MarkStory(StoryEvent e, string part) { if (!StoryDone(e.Id, part)) Save.StoryDone.Add(e.Id + "/" + part); }

        /// <summary>평소 행동(쉬기)을 해야 하는 단계에서 그 행동을 이미 했는지. 저장에는 StoryDone 의 "이야기/did-단계" 로 남는다 (다시 켜도 또 시키지 않게)</summary>
        public bool StoryActed(StoryStep step) => step != null && step == ActiveStep && StoryDone(ActiveStory.Id, "did-" + step.Id);

        /// <summary>행동을 끝냈을 때: 하던 이야기가 기다리던 행동이면 적어 둔다. 시간이 가면 다음 날 장면이 먼저 나올 수 있어 시간이 가기 전에 부른다</summary>
        void NoteStoryAction(ActionKey key)
        {
            if (ActiveStep is { Do: "action" } step && step.At.Spot == Rules.ActionIds[(int)key]) MarkStory(ActiveStory, "did-" + step.Id);
        }

        /// <summary>지금 열 수 있는 이벤트. npcKey 를 주면 그 사람에게 말을 걸어 시작하는 것만</summary>
        public StoryEvent StoryToStart(string npcKey = null) => OpenStories().FirstOrDefault(e => npcKey == null || e.StartNpc == npcKey);
        /// <summary>쉬려고 할 때 열리는 이벤트 (에필로그)</summary>
        public StoryEvent StoryAtRest() => OpenStories().FirstOrDefault(e => e.StartRest);

        /// <summary>그 사람에게 말을 걸어 시작할 수 있는 것 전부 (메인이 먼저)</summary>
        public List<StoryEvent> StoriesToStart(string npcKey) => OpenStories().Where(e => e.StartNpc == npcKey).ToList();

        /// <summary>메인을 하는 중에는 아무것도 새로 열리지 않는다. 의뢰를 하는 중에는 열린다 (하던 의뢰는 미뤄 둔다)</summary>
        IEnumerable<StoryEvent> OpenStories()
        {
            if (ActiveStory is { Quest: false }) return Enumerable.Empty<StoryEvent>();
            return ReadyStories.OrderBy(e => e.Quest).Where(e =>
                e.Id != Save.StoryActive && !Save.StoryParked.ContainsKey(e.Id) && e.Stage == Stage.Key && !StorySeen(e.Id) && !StoryDone(e.Id, "missed")
                && Rules.Level(C) >= e.MinLevel && Array.IndexOf(e.Slots, Slot) >= 0
                && (e.HeartNpc == null || Hearts(e.HeartNpc) >= e.HeartMin)
                && e.After.All(StorySeen)
                && (e.Nights == 0 || Day - Save.UniversityDay >= e.Nights)
                && (e.NightsAfterEvent == null || (Save.StorySeen.TryGetValue(e.NightsAfterEvent, out var day) && Day - day >= e.NightsAfter))
                && (e.Routes.Count == 0 || RouteOf(e) != null));
        }

        /// <summary>이 이벤트를 연 길 (적힌 차례대로 먼저 채운 것, 없으면 null)</summary>
        string RouteOf(StoryEvent e) => e.Routes.Where(r => Rules.Level(C) >= r.MinLevel && Save.Stories.Count >= r.Stories && r.Seen.All(StorySeen))
            .Select(r => r.Route).FirstOrDefault();

        public void StartStory(StoryEvent e)
        {
            if (!OpenStories().Contains(e)) throw new InvalidOperationException("지금은 열 수 없는 이야기예요.");
            if (RouteOf(e) is { } route) MarkStory(e, "route-" + route);
            if (ActiveStory is { } doing) Save.StoryParked[doing.Id] = Save.StoryStep;
            Save.StoryActive = e.Id;
            Save.StoryStep = 0;
        }

        /// <summary>기다리는 단계인데 아직 때가 안 됐는지</summary>
        bool StoryWaiting(StoryEvent e, StoryStep step)
        {
            if (!step.Waits) return false;
            int since = Save.StoryWait.TryGetValue(e.Id, out var d) ? d : Day;
            if (step.WaitSeen != null && !Save.StorySeen.TryGetValue(step.WaitSeen, out since)) return true;
            return step.WaitDay && Day <= since;
        }

        /// <summary>하던 이야기가 없으면 미뤄 둔 의뢰를 이어서 한다. 새로 이어졌으면 true</summary>
        public bool ResumeStory()
        {
            if (ActiveStory != null) return false;
            foreach (var kv in Save.StoryParked)
            {
                if (StoryById(kv.Key) is not { } e || kv.Value >= e.Steps.Count || StoryWaiting(e, e.Steps[kv.Value])) continue;
                Save.StoryActive = e.Id;
                Save.StoryStep = kv.Value;
                Save.StoryParked.Remove(e.Id);
                return true;
            }
            return false;
        }

        /// <summary>방금 끝낸 이야기가 준 하트로 열린 숨은 이야기</summary>
        public List<ResidentStory> StoryHeartStories { get; private set; } = new();

        /// <summary>지금 단계를 마친다. 마지막 단계였으면 보상 · 일기를 남기고 그 이벤트를 돌려준다</summary>
        public StoryEvent AdvanceStory()
        {
            var e = ActiveStory ?? throw new InvalidOperationException("진행 중인 이야기가 없어요.");
            if (++Save.StoryStep < e.Steps.Count)
            {
                var next = e.Steps[Save.StoryStep];
                if (!next.Waits) return null;
                Save.StoryWait[e.Id] = Day;
                if (!StoryWaiting(e, next)) return null;
                // 의뢰가 때를 기다린다: 미뤄 두고 다른 것을 할 수 있게
                Save.StoryParked[e.Id] = Save.StoryStep;
                Save.StoryActive = null;
                Save.StoryStep = 0;
                ResumeStory();
                return null;
            }
            Save.StoryWait.Remove(e.Id);
            Save.StoryActive = null;
            Save.StoryStep = 0;
            Save.StorySeen[e.Id] = Day;
            Save.Coins += e.Coins;
            AddSets(e.Sets);
            StoryHeartStories = e.HeartsAdd > 0 ? AddNpcHearts(Npc(e.HeartsNpc), e.HeartsAdd).stories : new List<ResidentStory>();
            if (!string.IsNullOrEmpty(e.Diary)) AddDiary("« " + e.Diary);
            if (e.Overnight)
            {
                var c = C.Clone();
                c.Turn += Rules.Slots.Length - c.Turn % Rules.Slots.Length;
                Save.Character = c;
            }
            ResumeStory();
            AfterChange();
            return e;
        }

        /// <summary>끝낸 이야기가 며칠 뒤 일기에 남기는 한 줄 (아침마다, 성적으로 레벨이 오를 때마다 본다)</summary>
        void WriteLaterDiary()
        {
            foreach (var e in ReadyStories.Where(e => e.LaterDiary != null && !StoryDone(e.Id, "later") && Save.StorySeen.ContainsKey(e.Id)).ToList())
            {
                // 레벨을 기다리는 줄은 그 레벨이 되기 전에 다른 길로 먼저 본 사람에게만
                if (e.LaterLevel > 0 && StoryDone(e.Id, "route-grades")) continue;
                if (e.LaterLevel > 0 ? Rules.Level(C) < e.LaterLevel : Day - Save.StorySeen[e.Id] < e.LaterNights) continue;
                MarkStory(e, "later");
                AddDiary("« " + e.LaterDiary);
            }
        }

        void AddSets(IEnumerable<string> sets)
        {
            foreach (var s in sets) if (!Save.StorySets.Contains(s)) Save.StorySets.Add(s);
        }

        /// <summary>다음 날 이어지는 짧은 장면이 남은 이벤트 (아침이나 오후, 같은 시기에만)</summary>
        public StoryEvent StoryNextDay() => Slot == "저녁" || ActiveStory is { Quest: false } ? null : ReadyStories.FirstOrDefault(e =>
            e.NextDay != null && e.Stage == Stage.Key && Save.StorySeen.TryGetValue(e.Id, out var day) && Day > day && !StoryDone(e.Id, "next"));

        public void FinishNextDay(StoryEvent e)
        {
            if (StoryDone(e.Id, "next")) return;
            MarkStory(e, "next");
            // 내일 칸에서 고른 것에 맞는 일기. 고르지 않는 이야기(아기)는 all 하나
            if (e.NextDiary.TryGetValue("all", out var text) || (Save.TalkMemory.TryGetValue(e.TomorrowMemory, out var v) && e.NextDiary.TryGetValue(v, out text))) AddDiary("« " + text);
        }

        /// <summary>장면 안의 조건 (그 이벤트를 끝냈는지 · 숨은 이야기를 들었는지 · 어느 길로 열렸는지)</summary>
        public bool StoryIf(StoryBeat b) => b.IfKind switch
        {
            "seen" => StorySeen(b.IfValue),
            "route" => Save.StoryActive != null && StoryDone(Save.StoryActive, "route-" + b.IfValue),
            "league" => LeagueIf(b.IfValue),
            "cheer" => LeagueCheer().Contains(b.IfValue),
            _ => Save.Stories.Contains(b.IfValue),
        };

        /// <summary>진학할 때 받은 엔딩에 맞는 조각 (엔딩이 없는 저장이면 평범한 쪽)</summary>
        public List<StoryBeat> ForEnding(StoryBeat b) =>
            C.Ending != null && b.ByEnding.TryGetValue(C.Ending, out var beats) ? beats : b.ByEnding.TryGetValue("ordinary", out beats) ? beats : new List<StoryBeat>();

        /// <summary>소리를 못 찾은 채 대학생이 됐을 때, 이 주민이 들려줄 짧은 이야기 (없으면 null)</summary>
        public StoryEvent StoryCatchUp(string npcKey) => Stage.Key != StageKey.University || ActiveStory is { Quest: false } ? null : ReadyStories.FirstOrDefault(e =>
            e.CatchBeats != null && e.CatchNpc == npcKey && e.CatchSets.Any(x => !Save.StorySets.Contains(x)));

        public void FinishCatchUp(StoryEvent e) => AddSets(e.CatchSets);

        /// <summary>비 오는 밤의 다섯 소리: 일기장 빈칸과 찾은 소리. 빈칸이 아직 없으면 null</summary>
        public (string Text, bool Found)[] SoundSlots() => !Save.StorySets.Contains("sound-slots") ? null : SoundNames
            .Select(x => (x.text, Save.StorySets.Contains(x.set))).ToArray();
        static readonly (string set, string text)[] SoundNames =
            { ("sound-ting", "땡"), ("sound-voice", "여, 여기요"), ("sound-pang", "팡"), ("sound-step", "타닥, 탁"), ("sound-tok", "톡, 톡") };

        /// <summary>지나간 시기의 이야기 정리: 못 본 것은 놓친 것으로 (일기 한 줄), 다음 날 장면이 남았으면 일기만</summary>
        public void SettleStories()
        {
            CloseLeague();
            foreach (var e in ReadyStories.Where(e => e.Stage < Stage.Key))
            {
                if (Save.StoryActive == e.Id) { Save.StoryActive = null; Save.StoryStep = 0; }
                Save.StoryParked.Remove(e.Id);
                Save.StoryWait.Remove(e.Id);
                if (StorySeen(e.Id)) { if (e.NextDay != null) FinishNextDay(e); continue; }
                if (StoryDone(e.Id, "missed")) continue;
                MarkStory(e, "missed");
                AddSets(e.MissedSets);
                if (!string.IsNullOrEmpty(e.MissedDiary)) AddDiary("« " + e.MissedDiary);
            }
        }

        /// <summary>시기가 막 바뀌었을 때: 정리하고, 봤든 못 봤든 나오는 마지막 장면이 있는 이벤트를 돌려준다 (없으면 null)</summary>
        StoryEvent CloseStage(StageKey ended)
        {
            SettleStories();
            var e = ReadyStories.FirstOrDefault(x => x.Stage == ended && x.EndBeats != null && !StoryDone(x.Id, "end"));
            if (e == null) return null;
            MarkStory(e, "end");
            if (!string.IsNullOrEmpty(e.EndDiary)) AddDiary("« " + e.EndDiary);
            return e;
        }

        /// <summary>말하는 사람 이름 (자막 narrator 는 빈 글)</summary>
        public string StoryName(string who) => who switch
        {
            null or "narrator" => "",
            "hero" => C.Name,
            "voice" => "???",
            "junior" => "후배",
            "guardian" => "보호자",
            _ => Data.League?.Rounds.FirstOrDefault(r => r.RivalId == who)?.Rival ?? Data.Friends.Values.FirstOrDefault(f => f.Id == who)?.Name ?? Data.ResidentById(who)?.Name ?? who,
        };

        /// <summary>이벤트 안의 고르기: 하트 · 퀘스트와 상관없고, 고른 답과 기억한 값만 저장에 남는다</summary>
        public TalkRun StoryTalk(StoryBeat b)
        {
            string line = b.Talk.First.Npc;
            if (b.Talk.RecallMemory != null && Save.TalkMemory.TryGetValue(b.Talk.RecallMemory, out var v) && b.Talk.RecallLines.TryGetValue(v, out var recalled)) line = recalled;
            return new TalkRun(Save, new NpcInfo { Key = b.Who, Name = StoryName(b.Who), Face = "" }, Rules.Id(Stage.Key), new TalkOutcome(), b.Talk, line, b.Talk.First.Choices);
        }
    }
}
