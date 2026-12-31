// 큰 줄거리 대본 (story_events.json, docs/content 에서 옮김): 이벤트 → 단계(step) → 장면 조각(beat).
// 진행(어느 단계까지 봤는지 · 언제 열리는지 · 보상)은 LifeStory.cs 의 LifeSession, 보여 주는 것은 Unity 의 StoryView · StoryStage.
// 파일에는 이벤트 19개가 모두 있지만 게임에서 열리는 것은 Ready 에 적은 것뿐이다 (STORY.md 11장의 넣는 순서대로 하나씩 더한다).
// 아직 만들지 않은 기능을 쓰는 이벤트는 Missing 에 그 이름이 남는다. Ready 의 이벤트는 Missing 이 비어 있어야 한다 (테스트로 확인).
using System;
using System.Collections.Generic;
using System.Linq;

namespace LifeRpg.Core
{
    /// <summary>장면 조각 하나: 연출(Cue) · 대사(Who, Line) · 고르기(Talk) · 미니게임 등급별(ByGrade) · 조건(IfKind) 중 하나</summary>
    public sealed class StoryBeat
    {
        public string Cue, Who, Line;
        public Conversation Talk;
        public List<(Grade[] grades, List<StoryBeat> beats)> ByGrade;
        /// <summary>조건: seen(그 이벤트를 끝냈는지) · story(들은 숨은 이야기 "주민:제목")</summary>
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
        public bool Rewind => Mode == "rewind";
        /// <summary>아기의 기억: 까만 화면에 소리와 뭉개진 불빛만</summary>
        public bool Memory => Mode == "memory";
        /// <summary>앞 단계가 끝나면 조작을 돌려주지 않고 이어지는 단계 (기억 속으로 들어가고 나올 때도 이어진다)</summary>
        public bool ChainsAfter(StoryStep prev) => Memory || prev.Memory || (Do is "watch" or "touchBand" or "tomorrow" && At.Same(prev.At));
    }

    public sealed class StoryEvent
    {
        /// <summary>게임에서 열리는 이벤트</summary>
        public static readonly string[] Ready = { "baby-main", "kinder-main", "elementary-main", "middle-main", "high-main" };
        static readonly string[] DoTypes = { "talk", "minigame", "pickup", "goto", "watch", "touchBand", "tomorrow", "beat", "followColor", "listen", "run" };

        public string Id, Title, StartNpc, HeartNpc;
        public StageKey Stage;
        public int MinLevel, HeartMin, Coins;
        public string[] Slots = Array.Empty<string>(), After = Array.Empty<string>();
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
            if (e.StartNpc == null) e.Missing.Add("open.start");
            if (J.Get(open, "hearts") is Dictionary<string, object> h) { e.HeartNpc = J.Str(h, "npc"); e.HeartMin = J.Int(h, "min"); }
            foreach (var k in new[] { "nights", "nightsAfter", "anyOf", "once" }) if (J.Get(open, k) != null) e.Missing.Add("open." + k);
            foreach (var s in J.Arr(J.Get(o, "steps")) ?? new List<object>())
            {
                var step = e.ReadStep(s);
                if (Array.IndexOf(DoTypes, step.Do) < 0) e.Missing.Add("do." + step.Do);
                if (step.Mode != null && !step.Rewind && !step.Memory) e.Missing.Add("mode." + step.Mode);
                if (J.Get(s, "wait") != null) e.Missing.Add("step.wait");
                e.Steps.Add(step);
            }
            var after = J.Get(o, "after");
            e.Coins = J.Int(after, "coins");
            e.Sets = J.Strings(J.Get(after, "sets"));
            e.Diary = J.Str(after, "diary");
            foreach (var k in new[] { "hearts", "later" }) if (J.Get(after, k) != null) e.Missing.Add("after." + k);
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
                    if (c.Key is "seen" or "story")
                    {
                        (beat.IfKind, beat.IfValue) = (c.Key, c.Value as string);
                        beat.Then = ReadBeats(J.Get(b, "then"));
                        beat.Else = ReadBeats(J.Get(b, "else"));
                    }
                    else { Missing.Add("if." + c.Key); continue; }
                }
                if (beat.Cue == null && beat.Line == null && beat.Talk == null && beat.ByGrade == null && beat.IfKind == null)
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
