// 큰 줄거리 대본 (story_events.json, docs/content 에서 옮김): 이벤트 → 단계(step) → 장면 조각(beat).
// 진행(어느 단계까지 봤는지 · 언제 열리는지 · 보상)은 LifeStory.cs 의 LifeSession, 보여 주는 것은 Unity 의 StoryView · StoryStage.
// 파일에는 이벤트 19개가 모두 있지만 게임에서 열리는 것은 Ready 에 적은 것뿐이다 (STORY.md 11장의 넣는 순서대로 하나씩 더한다).
// 아직 만들지 않은 기능을 쓰는 이벤트는 Missing 에 그 이름이 남는다. Ready 의 이벤트는 Missing 이 비어 있어야 한다 (테스트로 확인).
using System;
using System.Collections.Generic;
using System.Linq;

namespace LifeRpg.Core
{
    /// <summary>장면 조각 하나: 연출(Cue) · 대사(Who, Line) · 고르기(Talk) · 미니게임 등급별(ByGrade) · 엔딩별(ByEnding) · 조건(IfKind) 중 하나</summary>
    public sealed class StoryBeat
    {
        public string Cue, Who, Line;
        public Conversation Talk;
        public List<(Grade[] grades, List<StoryBeat> beats)> ByGrade;
        /// <summary>엔딩(진학할 때 받은 것)별로 다른 조각</summary>
        public Dictionary<string, List<StoryBeat>> ByEnding;
        /// <summary>조건: seen(그 이벤트를 끝냈는지) · story(들은 숨은 이야기 "주민:제목") · route(에필로그가 열린 길) · league(나이트 리그 기록) · cheer(응원하러 온 사람)</summary>
        public string IfKind, IfValue;
        public List<StoryBeat> Then, Else;

        public List<StoryBeat> ForGrade(Grade g)
        {
            foreach (var (grades, beats) in ByGrade) if (Array.IndexOf(grades, g) >= 0) return beats;
            return new List<StoryBeat>();
        }
    }

    public sealed class StoryAt
    {
        public string World = "town", District, Spot, Npc, Near;
        public bool Same(StoryAt o) => o != null && World == o.World && District == o.District && Spot == o.Spot && Npc == o.Npc && Near == o.Near;
    }

    public sealed class StoryStep
    {
        public string Id, Goal, Mode, Look, Do, Prop, Activity;
        public int Count = 1;
        public StoryAt At;
        public List<StoryBeat> Beats = new();
        /// <summary>기다렸다가 열리는 단계: 이 이벤트를 끝낸 뒤 (WaitSeen) · 하루가 지난 뒤 (WaitDay)</summary>
        public string WaitSeen;
        public bool WaitDay;
        public bool Waits => WaitSeen != null || WaitDay;
        public bool Rewind => Mode == "rewind";
        /// <summary>아기의 기억: 까만 화면에 소리와 뭉개진 불빛만</summary>
        public bool Memory => Mode == "memory";
        /// <summary>병원 복도: 걸어서 갈 수 없는 곳이라 들어갈 때도 나올 때도 장면이 이어진다</summary>
        public bool Corridor => At?.Near == "corridor";
        /// <summary>앞 단계가 끝나면 조작을 돌려주지 않고 이어지는 단계 (기억 속으로 들어가고 나올 때도 이어진다)</summary>
        public bool ChainsAfter(StoryStep prev) => Memory || prev.Memory || Corridor || prev.Corridor
            || (Do is "watch" or "touchBand" or "tomorrow" or "openDoor" && At.Same(prev.At))
            || (At?.Near == "alley" && At.Same(prev.At))   // 셔터를 열고 가게 안으로 들어간 뒤로는 끝까지
            || (Do == "listen" && prev.Do == "touchBand" && At.Same(prev.At));   // 밴드를 대자마자 들리는 소리
    }

    public sealed class StoryEvent
    {
        /// <summary>게임에서 열리는 이벤트</summary>
        public static readonly string[] Ready = { "baby-main", "kinder-main", "elementary-main", "middle-main", "high-main", "university-main", "epilogue",
            "baby-q1", "baby-q2", "kinder-q1", "kinder-q2", "elementary-q1", "elementary-q2", "middle-q1", "middle-q2", "high-q1", "high-q2", "university-q1", "university-q2" };
        static readonly string[] DoTypes = { "talk", "minigame", "pickup", "goto", "watch", "touchBand", "tomorrow", "beat", "followColor", "listen", "run", "openDoor", "fasten", "waitSound", "give", "action" };

        /// <summary>의뢰: 메인을 막지 않는다. 하던 중에 메인이나 다른 의뢰를 시작하면 잠깐 미뤄 두었다가 이어서 한다</summary>
        public bool Quest => Id.Contains("-q");
        public string Id, Title, StartNpc, HeartNpc;
        public StageKey Stage;
        public int MinLevel, HeartMin, Coins, HeartsAdd;
        public string HeartsNpc;
        public string[] Slots = Array.Empty<string>(), After = Array.Empty<string>();
        /// <summary>사람이 아니라 쉬는 자리(기숙사)에서 시작한다</summary>
        public bool StartRest;
        /// <summary>그 시기에 들어와 이만큼 밤을 보낸 뒤 · 앞 이벤트를 끝내고 이만큼 밤을 보낸 뒤에 열린다</summary>
        public int Nights, NightsAfter;
        public string NightsAfterEvent;
        /// <summary>여는 길 (하나만 채우면 된다): 레벨, 또는 들은 숨은 이야기 수와 끝낸 의뢰</summary>
        public List<(string Route, int MinLevel, int Stories, List<string> Seen)> Routes = new();
        /// <summary>끝나면 자고 다음 날 아침이 된다</summary>
        public bool Overnight;
        /// <summary>나중에 일기에 남는 한 줄: 이만큼 밤이 지난 뒤, 또는 이 레벨이 된 날</summary>
        public string LaterDiary;
        public int LaterNights, LaterLevel;
        public List<StoryStep> Steps = new();
        public List<string> Sets = new();
        public string Diary;
        // 다음 날
        public StoryStep NextDay;
        public Dictionary<string, string> NextDiary = new();
        // 놓쳤을 때 · 시기가 끝날 때
        public List<string> MissedSets = new();
        public string MissedDiary, EndDiary;
        public List<StoryBeat> EndBeats;
        // 놓친 소리를 대학생 때 채우는 짧은 장면
        public string CatchNpc;
        public List<StoryBeat> CatchBeats;
        public List<string> CatchSets = new();
        /// <summary>이 이벤트가 쓰는, 아직 만들지 않은 기능</summary>
        public readonly SortedSet<string> Missing = new();

        /// <summary>내일 칸에서 고른 값이 남는 기억 이름</summary>
        public string TomorrowMemory => Id + "-tomorrow";
        public int StepIndex(string id) => Steps.FindIndex(s => s.Id == id);

        internal static List<StoryEvent> Parse(object file) =>
            (J.Arr(J.Get(file, "events")) ?? new List<object>()).Select(ReadEvent).ToList();

        static StoryEvent ReadEvent(object o)
        {
            var e = new StoryEvent { Id = J.Str(o, "id"), Title = J.Str(o, "title", ""), Stage = Rules.ParseStage(J.Str(o, "stage")) };
            var open = J.Get(o, "open");
            e.MinLevel = J.Int(open, "minLevel", 1);
            e.Slots = J.Strings(J.Get(open, "slots")).ToArray();
            e.After = J.Strings(J.Get(open, "after")).ToArray();
            e.StartNpc = J.Str(J.Get(open, "start"), "talk");
            e.StartRest = J.Str(J.Get(open, "start"), "action") == "rest";
            if (e.StartNpc == null && !e.StartRest) e.Missing.Add("open.start");
            if (J.Get(open, "hearts") is Dictionary<string, object> h) { e.HeartNpc = J.Str(h, "npc"); e.HeartMin = J.Int(h, "min"); }
            e.Nights = J.Int(open, "nights", 0);   // once 는 따로 할 일이 없다: 이벤트는 모두 한 번만 나온다
            if (J.Get(open, "nightsAfter") is Dictionary<string, object> na) { e.NightsAfterEvent = J.Str(na, "event"); e.NightsAfter = J.Int(na, "nights", 0); }
            foreach (var r in J.Arr(J.Get(open, "anyOf")) ?? new List<object>())
                e.Routes.Add((J.Str(r, "route"), J.Int(r, "minLevel", 0), J.Int(r, "stories", 0), J.Strings(J.Get(r, "seen"))));
            foreach (var s in J.Arr(J.Get(o, "steps")) ?? new List<object>())
            {
                var step = e.ReadStep(s);
                if (Array.IndexOf(DoTypes, step.Do) < 0) e.Missing.Add("do." + step.Do);
                if (step.Mode != null && !step.Rewind && !step.Memory) e.Missing.Add("mode." + step.Mode);
                if (J.Get(s, "wait") is Dictionary<string, object> w)
                {
                    step.WaitSeen = J.Str(w, "seen");
                    step.WaitDay = w.TryGetValue("nextDay", out var nd0) && nd0 is true;
                    if (!step.Waits || w.Keys.Any(k => k is not ("seen" or "nextDay"))) e.Missing.Add("step.wait");
                }
                e.Steps.Add(step);
            }
            var after = J.Get(o, "after");
            e.Coins = J.Int(after, "coins");
            e.Sets = J.Strings(J.Get(after, "sets"));
            e.Diary = J.Str(after, "diary");
            e.Overnight = e.Stage == StageKey.University && J.Str(after, "world", "").Contains("다음 날 아침");
            if (J.Get(after, "hearts") is Dictionary<string, object> ah) { e.HeartsNpc = J.Str(ah, "npc"); e.HeartsAdd = J.Int(ah, "add"); }
            if (J.Str(after, "later") is { } later)
            {
                // "이틀 밤 뒤 일기: …" 또는 "… 레벨 26이 되는 날 일기: …"
                int at = later.IndexOf("일기: ", StringComparison.Ordinal);
                var level = System.Text.RegularExpressions.Regex.Match(later, "레벨 (\\d+)");
                if (level.Success) e.LaterLevel = int.Parse(level.Groups[1].Value);
                else if (later.StartsWith("이틀 밤 뒤")) e.LaterNights = 2;
                if (at < 0 || (e.LaterLevel == 0 && e.LaterNights == 0)) e.Missing.Add("after.later");
                else e.LaterDiary = later.Substring(at + 4);
            }
            var next = J.Get(o, "nextDay");
            if (next is Dictionary<string, object>)
            {
                e.NextDay = e.ReadStep(next);
                e.NextDay.Id = "next";
                e.NextDay.Do = "goto";
                if (J.Get(next, "diary") is Dictionary<string, object> nd)
                    foreach (var kv in nd) if (kv.Value is string t) e.NextDiary[kv.Key] = t;
            }
            var missed = J.Get(o, "ifMissed");
            e.MissedSets = J.Strings(J.Get(missed, "sets"));
            e.MissedDiary = J.Str(missed, "diary");
            var end = J.Get(o, "stageEnd");
            if (end is Dictionary<string, object>)
            {
                e.EndBeats = e.ReadBeats(J.Get(end, "beats"));
                e.EndDiary = J.Str(end, "diary");
            }
            var late = J.Get(o, "catchUp");
            if (late is Dictionary<string, object>)
            {
                e.CatchNpc = J.Str(late, "npc");
                e.CatchBeats = e.ReadBeats(J.Get(late, "beats"));
                e.CatchSets = J.Strings(J.Get(late, "sets"));
                if (J.Str(late, "stage") != "university") e.Missing.Add("catchUp.stage");
            }
            return e;
        }

        StoryStep ReadStep(object s)
        {
            var act = J.Get(s, "do");
            var at = J.Get(s, "at");
            return new StoryStep
            {
                Id = J.Str(s, "id"), Goal = J.Str(s, "goal", ""), Mode = J.Str(s, "mode"), Look = J.Str(s, "look"),
                Do = J.Str(act, "type"), Prop = J.Str(act, "prop"), Activity = J.Str(act, "activity"), Count = Math.Max(1, J.Int(act, "count", 1)),
                At = new StoryAt { World = J.Str(at, "world", "town"), District = J.Str(at, "district"), Spot = J.Str(at, "spot"), Npc = J.Str(at, "npc"), Near = J.Str(at, "near") },
                Beats = ReadBeats(J.Get(s, "beats")),
            };
        }

        List<StoryBeat> ReadBeats(object o)
        {
            var list = new List<StoryBeat>();
            foreach (var b in J.Arr(o) ?? new List<object>())
            {
                var beat = new StoryBeat { Cue = J.Str(b, "cue"), Who = J.Str(b, "who"), Line = J.Str(b, "line") };
                var talk = J.Get(b, "talk");
                if (talk != null) { beat.Talk = GameData.ReadConversation(talk); beat.Who = J.Str(talk, "who"); }
                if (J.Get(b, "byGrade") is Dictionary<string, object> bg)
                    beat.ByGrade = bg.Select(kv => (kv.Key.Split(',').Select(ParseGrade).ToArray(), ReadBeats(kv.Value))).ToList();
                if (J.Get(b, "if") is Dictionary<string, object> cond && cond.Count == 1)
                {
                    var c = cond.First();
                    if (c.Key is "seen" or "story" or "route" or "league" or "cheer")
                    {
                        (beat.IfKind, beat.IfValue) = (c.Key, c.Value as string);
                        beat.Then = ReadBeats(J.Get(b, "then"));
                        beat.Else = ReadBeats(J.Get(b, "else"));
                    }
                    else { Missing.Add("if." + c.Key); continue; }
                }
                if (J.Get(b, "byEnding") is Dictionary<string, object> be) beat.ByEnding = be.ToDictionary(kv => kv.Key, kv => ReadBeats(kv.Value));
                if (beat.Cue == null && beat.Line == null && beat.Talk == null && beat.ByGrade == null && beat.ByEnding == null && beat.IfKind == null)
                {
                    Missing.Add("beat." + string.Join("+", (b as Dictionary<string, object>)?.Keys.OrderBy(k => k) ?? Enumerable.Empty<string>()));
                    continue;
                }
                list.Add(beat);
            }
            return list;
        }

        static Grade ParseGrade(string s) => (Grade)Enum.Parse(typeof(Grade), s.Trim(), true);
    }
}
