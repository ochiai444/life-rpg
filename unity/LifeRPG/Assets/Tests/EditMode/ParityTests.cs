// 웹판과 같은 결과인지 비교: 같은 시드와 같은 행동을 넣으면 웹판(Fixtures/parity.json)과 결과가 같아야 한다.
// 기준값은 Tools/parity/gen_fixtures.ts 가 웹판 코어를 실제로 돌려 만든다. 웹판 규칙이 바뀌면 다시 만들 것.
using System;
using System.Collections.Generic;
using System.Linq;
using LifeRpg.Core;
using NUnit.Framework;

namespace LifeRpg.Tests
{
    public class ParityTests
    {
        GameData data;
        [SetUp] public void SetUp() => data = TestData.Load();

        static List<object> Arr(string key) => J.Arr(J.Get(TestData.Parity, key));
        static double N(object o, string key) => J.ToNumber(J.Get(o, key));
        static string S(object o, string key) => J.Get(o, key) as string;
        static double[] Doubles(object o) => (J.Arr(o) ?? new List<object>()).Select(J.ToNumber).ToArray();

        [Test] public void 난수_mulberry32_와_FNV_해시()
        {
            foreach (var c in Arr("hash"))
            {
                string s = S(c, "s");
                Assert.AreEqual((uint)N(c, "h"), JsRandom.HashString(s), s);
                var rng = JsRandom.FromString(s);
                CollectionAssert.AreEqual(Doubles(J.Get(c, "values")), Enumerable.Range(0, 6).Select(_ => rng()).ToArray(), s);
            }
            foreach (var c in Arr("seeded"))
            {
                var rng = JsRandom.Seeded((uint)N(c, "n"));
                CollectionAssert.AreEqual(Doubles(J.Get(c, "values")), Enumerable.Range(0, 6).Select(_ => rng()).ToArray());
            }
        }

        [Test] public void 상승량_반올림()
        {
            foreach (var c in Arr("statGain"))
            {
                var g = Doubles(J.Get(c, "gain"));
                var (main, side) = Rules.StatGain(N(c, "fatigue"), Rules.ParseGrade(S(c, "grade")));
                Assert.AreEqual(((int)g[0], (int)g[1]), (main, side), $"{N(c, "fatigue")} {S(c, "grade")}");
            }
        }

        static void AssertCharacter(object expected, Character c, string where)
        {
            // 웹은 숫자 이름(7)을 숫자 그대로 두지만, Unity 는 문자열 "7" 로 바꿔 둔다 (의도한 차이)
            var name = J.Get(expected, "name");
            Assert.AreEqual(name is double dn ? MiniJson.Number(dn) : name as string, c.Name, where);
            Assert.AreEqual(N(expected, "xp"), c.Xp, where + " xp");
            var st = J.Get(expected, "stats");
            foreach (var k in Rules.StatKeys) Assert.AreEqual(N(st, Rules.Id(k)), c[k], $"{where} {Rules.Id(k)}");
            Assert.AreEqual(N(expected, "fatigue"), c.Fatigue, where + " fatigue");
            Assert.AreEqual(N(expected, "turn"), c.Turn, where + " turn");
            Assert.AreEqual(S(expected, "university"), c.University, where);
            Assert.AreEqual(S(expected, "major"), c.Major, where);
            Assert.AreEqual(S(expected, "ending"), c.Ending, where);
        }

        [Test] public void 아기부터_대학_합격까지_같은_행동이면_같은_결과()
        {
            int total = 0;
            foreach (var life in Arr("lives"))
            {
                var state = Rules.NewCharacter(S(life, "name"));
                int i = 0;
                foreach (var step in J.Arr(J.Get(life, "steps")))
                {
                    string where = $"seed {N(life, "seed")} step {i}";
                    var key = Rules.ParseAction(S(step, "key"));
                    var grade = Rules.ParseGrade(S(step, "grade"));
                    var ctx = J.Get(step, "ctx");
                    var res = Rules.ApplyAction(state, key, grade, (int)N(step, "bonus"), new LifeContext((int)N(ctx, "hearts"), (int)N(ctx, "jobs")));
                    Assert.AreEqual(S(step, "message"), res.Message, where);
                    Assert.AreEqual(N(step, "xpGained"), res.XpGained, where);
                    Assert.AreEqual(S(step, "stageChanged"), res.StageChanged == null ? null : Rules.Id(res.StageChanged.Key), where);
                    Assert.AreEqual(J.Bool(step, "admitted"), res.Admitted, where);
                    Assert.AreEqual(J.Bool(step, "newDay"), res.NewDay, where);
                    Assert.AreEqual(J.Bool(step, "exhausted"), res.Exhausted, where);
                    Assert.AreEqual(S(step, "usedGrade"), res.Grade == null ? null : Rules.Id(res.Grade.Value), where);
                    var gains = J.Arr(J.Get(step, "gains")).Select(g => $"{J.Arr(g)[0]}={MiniJson.Number(J.ToNumber(J.Arr(g)[1]))}");
                    CollectionAssert.AreEqual(gains.ToList(), res.Gains.Select(kv => $"{kv.Key}={MiniJson.Number(kv.Value)}").ToList(), where);
                    AssertCharacter(J.Get(step, "state"), res.State, where);
                    Assert.AreEqual(N(step, "overall"), Rules.Overall(res.State), where);
                    Assert.AreEqual(N(step, "level"), Rules.Level(res.State), where);
                    Assert.AreEqual(N(step, "day"), Rules.Day(res.State), where);
                    Assert.AreEqual(S(step, "slot"), Rules.Slot(res.State), where);
                    Assert.AreEqual(N(step, "age"), Rules.Age(res.State), where);
                    Assert.AreEqual(S(step, "goal"), Rules.GoalText(res.State), where);
                    Assert.AreEqual(S(step, "title"), Rules.StageTitle(res.State), where);
                    Assert.AreEqual(J.Bool(step, "canWork"), Rules.CanWork(res.State), where);
                    CollectionAssert.AreEqual(J.Strings(J.Get(step, "achievements")), Rules.AchievementsFor(res.State, res, i % 7 == 0), where);
                    state = res.State;
                    i++;
                    total++;
                }
                Assert.AreEqual(StageKey.University, Rules.StageOf(state).Key);
            }
            Assert.Greater(total, 300);
        }

        [Test] public void 엔딩과_입시()
        {
            foreach (var c in Arr("endings"))
            {
                var st = J.Get(c, "stats");
                var stats = Rules.StatKeys.Select(k => (int)N(st, Rules.Id(k))).ToArray();
                var ctxO = J.Get(c, "ctx");
                LifeContext? ctx = ctxO == null ? (LifeContext?)null : new LifeContext((int)N(ctxO, "hearts"), (int)N(ctxO, "jobs"));
                Assert.AreEqual(S(c, "ending"), Rules.EndingFor(stats, ctx).Key, MiniJson.Serialize(c));
                var adm = J.Strings(J.Get(c, "admission"));
                Assert.AreEqual((adm[0], adm[1]), Rules.Admission(stats));
                Assert.AreEqual(S(c, "top"), Rules.Id(Rules.TopStat(stats)));
            }
        }

        [Test] public void 날씨와_아침_이벤트()
        {
            foreach (var c in Arr("weather"))
            {
                var days = J.Strings(J.Get(c, "days"));
                for (int d = 0; d < days.Count; d++) Assert.AreEqual(days[d], Extras.WeatherIds[(int)Extras.WeatherFor(d + 1, S(c, "seed"))], $"{S(c, "seed")} day {d + 1}");
            }
            foreach (var c in Arr("events"))
            {
                var days = J.Arr(J.Get(c, "days"));
                for (int d = 0; d < days.Count; d++) Assert.AreEqual(days[d] as string, Extras.DayEventFor(d + 1, S(c, "seed"))?.Key, $"{S(c, "seed")} day {d + 1}");
            }
        }

        [Test] public void 일일_퀘스트_뽑기()
        {
            foreach (var c in Arr("quests"))
            {
                var stage = Rules.ParseStage(S(c, "stage"));
                var days = J.Arr(J.Get(c, "days"));
                for (int d = 0; d < days.Count; d++)
                {
                    var mine = Extras.QuestsForDay(d + 1, stage, S(c, "seed"), data);
                    Assert.AreEqual(Canon(days[d]), MiniJson.Serialize(mine.Select(SaveData.QuestToObject).ToList()), $"{S(c, "seed")} {S(c, "stage")} day {d + 1}");
                }
            }
        }

        /// <summary>웹 퀘스트 JSON 을 C# 쪽과 같은 키 순서로 맞춘다</summary>
        static string Canon(object quests) => MiniJson.Serialize(J.Arr(quests).Select(q =>
        {
            var d = new Dictionary<string, object> { ["id"] = J.Get(q, "id"), ["kind"] = J.Get(q, "kind") };
            if (J.Has(q, "stat")) d["stat"] = J.Get(q, "stat");
            if (J.Has(q, "district")) d["district"] = J.Get(q, "district");
            d["goal"] = J.Get(q, "goal");
            d["progress"] = J.Get(q, "progress");
            d["reward"] = J.Get(q, "reward");
            d["text"] = J.Get(q, "text");
            return (object)d;
        }).ToList());

        [Test] public void 퀘스트_진행()
        {
            foreach (var run in Arr("questRuns"))
            {
                var quests = Extras.QuestsForDay((int)N(run, "day"), Rules.ParseStage(S(run, "stage")), S(run, "seed"), data);
                int i = 0;
                foreach (var entry in J.Arr(J.Get(run, "log")))
                {
                    var e = J.Get(entry, "event");
                    var type = S(e, "type");
                    QuestEvent ev = type switch
                    {
                        "action" => QuestEvent.Action(S(e, "stat") == null ? (StatKey?)null : Rules.ParseStat(S(e, "stat")), S(e, "grade") == null ? (Grade?)null : Rules.ParseGrade(S(e, "grade"))),
                        "visit" => QuestEvent.Visit(Extras.ParseDistrict(S(e, "district"))),
                        _ => QuestEvent.Of(type),
                    };
                    var r = Extras.ProgressQuests(quests, ev);
                    quests = r.quests;
                    CollectionAssert.AreEqual(J.Strings(J.Get(entry, "completed")), r.completed.Select(q => q.Id).ToList(), $"run {S(run, "stage")} event {i}");
                    CollectionAssert.AreEqual(Doubles(J.Get(entry, "progress")), quests.Select(q => (double)q.Progress).ToArray());
                    Assert.AreEqual(J.Bool(entry, "allDone"), Extras.AllDone(quests));
                    i++;
                }
            }
        }

        [Test] public void 하트()
        {
            foreach (var c in Arr("hearts"))
                Assert.AreEqual(((int)N(c, "hearts"), (int)N(c, "reward")), Extras.AddHearts((int)N(c, "before"), (int)N(c, "amount")));
        }

        [Test] public void 구역_z를_뒤집으면_같은_구역()
        {
            foreach (var p in Arr("districts"))
            {
                var a = J.Arr(p);
                double x = J.ToNumber(a[0]), z = J.ToNumber(a[1]);
                var d = Extras.DistrictAt(x, z == 0 ? 0 : -z);
                Assert.AreEqual(a[2] as string, d == null ? null : Extras.Id(d.Key), $"web ({x}, {z})");
            }
        }

        [Test] public void 시험공부_수학_문제()
        {
            var rng = JsRandom.Seeded(4242);
            foreach (var q in Arr("math"))
            {
                var mine = Minigames.MathQuestion(rng);
                Assert.AreEqual(S(q, "q"), mine.Q);
                CollectionAssert.AreEqual(J.Strings(J.Get(q, "choices")), mine.Choices);
                Assert.AreEqual(N(q, "answer"), mine.Answer);
            }
        }

        [Test] public void 미니게임_같은_시드_같은_입력이면_같은_점수()
        {
            const double DT = 1.0 / 60;
            int count = 0, skipped = 0;
            foreach (var c in Arr("minigames"))
            {
                var stage = Rules.ParseStage(S(c, "stage"));
                var key = Rules.ParseAction(S(c, "key"));
                string where = $"{S(c, "id")} seed {N(c, "seed")}";
                // 농구 · 축구는 Unity 본편에서 자유투 · 프리킥으로 바꿨다 (웹판 기준값과 다르다). FreeThrowTests · FreeKickTests 가 따로 확인한다
                if (S(c, "id") is "basketball" or "soccer") { skipped++; continue; }
                var act = Activities.Make(stage, key, S(c, "variant"), JsRandom.Seeded((uint)N(c, "seed")), data);
                var g = act.Game;
                Assert.AreEqual(S(c, "id"), act.Id, where);
                Assert.AreEqual(S(c, "help"), act.Help, where);
                Assert.AreEqual(S(c, "kind"), g.Kind, where);
                AssertSetup(J.Get(c, "setup"), g, where);

                var events = J.Arr(J.Get(c, "events")).Select(e => J.Arr(e)).ToList();
                int ei = 0, frames = (int)N(c, "frames");
                var trace = new List<double>();
                for (int frame = 0; frame < frames; frame++)
                {
                    while (ei < events.Count && (int)J.ToNumber(events[ei][0]) == frame)
                    {
                        if ((string)events[ei][1] == "press") g.Press((string)events[ei][2]);
                        else g.Release((string)events[ei][2]);
                        ei++;
                    }
                    g.Update(DT);
                    if (frame % 30 == 0) trace.Add(g.Ratio);
                }
                CollectionAssert.AreEqual(Doubles(J.Get(c, "trace")), trace, where + " trace");
                Assert.AreEqual(N(c, "ratio"), g.Ratio, where);
                Assert.AreEqual(S(c, "grade"), Rules.Id(g.Grade), where);
                Assert.AreEqual(J.Bool(c, "done"), g.Done, where);
                Assert.AreEqual(N(c, "time"), g.Time, where);
                count++;
            }
            Assert.AreEqual(6, skipped);
            Assert.AreEqual(60, count);
        }

        static void AssertSetup(object s, Minigame g, string where)
        {
            switch (g)
            {
                case TimingGame t: Assert.AreEqual(N(s, "target"), t.Target, where); break;
                case RhythmGame r:
                    CollectionAssert.AreEqual(Doubles(J.Get(s, "notes")), r.Notes, where);
                    CollectionAssert.AreEqual(Doubles(J.Get(s, "lanes")), r.Lanes.Select(x => (double)x), where);
                    break;
                case TalkGame t:
                    Assert.AreEqual(S(s, "question"), t.QuestionText, where);
                    CollectionAssert.AreEqual(J.Arr(J.Get(s, "answers")).Select(a => $"{J.Arr(a)[0]}|{J.ToNumber(J.Arr(a)[1])}"), t.Answers.Select(a => $"{a.text}|{a.score}"), where);
                    break;
                case MemoryGame m: CollectionAssert.AreEqual(J.Strings(J.Get(s, "cards")), m.Cards, where); break;
                case OrderGame o:
                    CollectionAssert.AreEqual(J.Arr(J.Get(s, "orders")).Select(x => string.Join(",", Doubles(x))), o.Orders.Select(x => string.Join(",", x)), where);
                    CollectionAssert.AreEqual(J.Strings(J.Get(s, "menu")), o.MenuItems, where);
                    break;
                case PowerGame p:
                    Assert.AreEqual(N(s, "center"), p.Center, where);
                    Assert.AreEqual(N(s, "rounds"), p.Rounds, where);
                    Assert.AreEqual(N(s, "width"), p.Width, where);
                    break;
                case QuizGame q:
                    var qs = J.Arr(J.Get(s, "questions"));
                    Assert.AreEqual(qs.Count, q.Questions.Count, where);
                    for (int i = 0; i < qs.Count; i++)
                    {
                        Assert.AreEqual(S(qs[i], "q"), q.Questions[i].Q, where);
                        CollectionAssert.AreEqual(J.Strings(J.Get(qs[i], "choices")), q.Questions[i].Choices, where);
                        Assert.AreEqual(N(qs[i], "answer"), q.Questions[i].Answer, where);
                    }
                    break;
                case ReactGame r: Assert.AreEqual(N(s, "wait"), r.Wait, where); break;
                case CollectGame c:
                    var items = J.Arr(J.Get(s, "items"));
                    for (int i = 0; i < items.Count; i++)
                    {
                        // Math.Cos/Sin 은 V8 과 .NET 의 마지막 자리(1e-16)가 다를 수 있다. 점수·시간은 아래에서 정확히 비교한다
                        Assert.AreEqual(J.ToNumber(J.Arr(items[i])[0]), c.Items[i].X, 1e-12, where);
                        Assert.AreEqual(J.ToNumber(J.Arr(items[i])[1]), c.Items[i].Z, 1e-12, where);
                    }
                    break;
            }
        }

        [Test] public void 저장_정리_규칙()
        {
            foreach (var c in Arr("normalize"))
            {
                var raw = J.Get(c, "raw");
                var d = SaveData.FromObject(raw);
                string where = MiniJson.Serialize(raw);
                var ch = J.Get(c, "character");
                if (ch == null) Assert.IsNull(d.Character, where);
                else AssertCharacter(ch, d.Character, where);
                Assert.AreEqual(N(c, "coins"), d.Coins, where);
                Assert.AreEqual(N(c, "jobs"), d.Jobs, where);
                Assert.AreEqual(S(c, "look"), d.Look, where);
                Assert.AreEqual(N(c, "courses"), d.Courses.Count, where);
                CollectionAssert.AreEqual(J.Strings(J.Get(c, "visited")), d.Visited, where);
                if (J.Has(raw, "seed")) Assert.AreEqual(S(c, "seed"), d.Seed, where);
            }
        }
    }
}
