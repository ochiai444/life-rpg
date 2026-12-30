// 웹판 web/tests/extras.test.ts 를 옮긴 테스트 (구역 좌표는 Unity 좌표: 웹의 z 를 뒤집음)
using System;
using System.Collections.Generic;
using System.Linq;
using LifeRpg.Core;
using NUnit.Framework;

namespace LifeRpg.Tests
{
    public class ExtrasTests
    {
        GameData data;
        [SetUp] public void SetUp() => data = TestData.Load();

        static string Json(List<Quest> qs) => MiniJson.Serialize(qs.Select(SaveData.QuestToObject).ToList());

        [Test] public void 같은_날_같은_시드면_같은_퀘스트_아기에게는_상점_퀘스트가_없다()
        {
            Assert.AreEqual(Json(Extras.QuestsForDay(3, StageKey.Kinder, "a")), Json(Extras.QuestsForDay(3, StageKey.Kinder, "a")));
            for (int d = 1; d < 40; d++) Assert.IsFalse(Extras.QuestsForDay(d, StageKey.Baby, "s").Any(q => q.Kind == "buy"));
        }

        [Test] public void 대학생에게는_행동_퀘스트가_없다()
        {
            for (int d = 1; d < 40; d++) Assert.IsFalse(Extras.QuestsForDay(d, StageKey.University, "s").Any(q => q.Kind == "action" || q.Kind == "great"));
        }

        [Test] public void 퀘스트는_이벤트로_진행되고_끝난_퀘스트는_한번만_완료된다()
        {
            var qs = new List<Quest> { new Quest { Id = "1", Kind = "pickup", Goal = 2, Reward = 20, Text = "" } };
            var r = Extras.ProgressQuests(qs, QuestEvent.Of("pickup"));
            Assert.AreEqual(0, r.completed.Count);
            r = Extras.ProgressQuests(r.quests, QuestEvent.Of("pickup"));
            Assert.AreEqual(1, r.completed.Count);
            r = Extras.ProgressQuests(r.quests, QuestEvent.Of("pickup"));
            Assert.AreEqual(0, r.completed.Count);
            Assert.IsTrue(Extras.AllDone(r.quests));
            Assert.AreEqual(0, qs[0].Progress); // 원래 목록은 그대로
        }

        [Test] public void GREAT_퀘스트는_PERFECT도_인정한다()
        {
            var q = new Quest { Id = "1", Kind = "great", Goal = 1, Reward = 20 };
            Assert.IsTrue(Extras.QuestMatches(q, QuestEvent.Action(StatKey.Intel, Grade.Perfect)));
            Assert.IsFalse(Extras.QuestMatches(q, QuestEvent.Action(StatKey.Intel, Grade.Good)));
        }

        [Test] public void 보상_하트에_처음_닿을_때만_코인을_준다()
        {
            Assert.AreEqual((3, 20), Extras.AddHearts(2, 1));
            Assert.AreEqual((4, 0), Extras.AddHearts(3, 1));
            Assert.AreEqual((8, 40), Extras.AddHearts(5, 3));
            Assert.AreEqual((10, 80), Extras.AddHearts(9, 3));
        }

        [Test] public void 첫날은_맑음이고_날마다_정해진다()
        {
            Assert.AreEqual(Weather.Sunny, Extras.WeatherFor(1, "x"));
            Assert.AreEqual(Extras.WeatherFor(5, "x"), Extras.WeatherFor(5, "x"));
            Assert.IsNull(Extras.DayEventFor(1, "x"));
        }

        [Test] public void 미니게임_등급_경계()
        {
            Assert.AreEqual(Grade.Perfect, Minigames.GradeFromRatio(0.95));
            Assert.AreEqual(Grade.Great, Minigames.GradeFromRatio(0.7));
            Assert.AreEqual(Grade.Good, Minigames.GradeFromRatio(0.4));
            Assert.AreEqual(Grade.Bad, Minigames.GradeFromRatio(0.39));
        }

        [Test] public void 집중력_게이지_정확히_멈추면_PERFECT()
        {
            var g = new TimingGame(JsRandom.Seeded(1));
            for (int r = 0; r < 3; r++)
            {
                g.Needle = g.Target;
                g.Press("space");
                for (int i = 0; i < 20; i++) g.Update(0.05);
            }
            Assert.IsTrue(g.Done);
            Assert.AreEqual(Grade.Perfect, g.Grade);
        }

        [Test] public void 달리기_연타_같은_키_연타는_세지_않는다()
        {
            var g = new MashGame();
            g.Press("left");
            g.Press("left");
            g.Press("right");
            Assert.AreEqual(2, g.Count);
            g.Update(5);
            Assert.IsTrue(g.Done);
        }

        [Test] public void 리듬_지나간_음표는_MISS()
        {
            var g = new RhythmGame(JsRandom.Seeded(2));
            g.Time = g.Notes[0];
            g.Press("space");
            Assert.AreEqual(Judge.Perfect, g.Judged[0]);
            g.Update(10);
            Assert.IsTrue(g.Done);
            Assert.IsTrue(g.Judged.Skip(1).All(j => j == Judge.Miss));
        }

        [Test] public void 대화_가장_좋은_대답은_PERFECT()
        {
            var g = new TalkGame(JsRandom.Seeded(3));
            int best = g.Answers.FindIndex(a => a.score == 2);
            g.Press((best + 1).ToString());
            Assert.AreEqual(Grade.Perfect, g.Grade);
        }

        [Test] public void 구역_찾기_광장은_가운데_나머지는_각자의_사각형()
        {
            // 웹 (x, z) → Unity (x, -z)
            Assert.AreEqual(DistrictKey.Plaza, Extras.DistrictAt(0, 0).Key);
            Assert.AreEqual(DistrictKey.Park, Extras.DistrictAt(-36, 8).Key);
            Assert.AreEqual(DistrictKey.Shops, Extras.DistrictAt(45, 18).Key);
            Assert.AreEqual(DistrictKey.Culture, Extras.DistrictAt(40, -20).Key);
            Assert.AreEqual(DistrictKey.Home, Extras.DistrictAt(-34, -30).Key);
            Assert.AreEqual(DistrictKey.School, Extras.DistrictAt(0, 20).Key);
        }

        [Test] public void 동네_사람들은_자기_구역_안에_산다()
        {
            Assert.AreEqual(5, data.Residents.Count);
            foreach (var r in data.Residents) Assert.AreEqual(r.District, Extras.DistrictAt(r.X, r.Z).Key, r.Id);
        }

        [Test] public void 이야기는_하트_5_10개를_넘을_때_한번씩_열린다()
        {
            var r = data.Residents[0];
            Assert.AreEqual(1, Extras.StoriesUnlocked(r, 4, 5).Count);
            Assert.AreEqual(0, Extras.StoriesUnlocked(r, 5, 6).Count);
            Assert.AreEqual(2, Extras.StoriesUnlocked(r, 3, 10).Count);
        }

        [Test] public void 방문_퀘스트는_그_구역에서만_진행된다()
        {
            var q = new Quest { Id = "1", Kind = "visit", District = DistrictKey.Park, Goal = 1, Reward = 20 };
            Assert.IsFalse(Extras.QuestMatches(q, QuestEvent.Visit(DistrictKey.Shops)));
            Assert.IsTrue(Extras.QuestMatches(q, QuestEvent.Visit(DistrictKey.Park)));
        }

        [Test] public void 퀘스트는_같은_종류가_겹치지_않고_알바_퀘스트는_중고등학생만()
        {
            for (int d = 1; d < 60; d++)
            {
                var qs = Extras.QuestsForDay(d, StageKey.Elementary, "z");
                Assert.AreEqual(qs.Count, qs.Select(q => q.Kind).Distinct().Count());
                Assert.IsFalse(qs.Any(q => q.Kind == "job"));
            }
            Assert.IsTrue(Enumerable.Range(1, 60).Any(d => Extras.QuestsForDay(d, StageKey.High, "z").Any(q => q.Kind == "job")));
        }

        [Test] public void 기억력_카드_실수_없이_다_맞히면_PERFECT()
        {
            var g = new MemoryGame(JsRandom.Seeded(5));
            for (int i = 0; i < 8; i++)
            {
                if (g.Matched[i]) continue;
                int j = Enumerable.Range(0, 8).First(k => k != i && g.Cards[k] == g.Cards[i]);
                g.Press((i + 1).ToString());
                g.Press((j + 1).ToString());
            }
            Assert.IsTrue(g.Done);
            Assert.AreEqual(Grade.Perfect, g.Grade);
        }

        [Test] public void 기억력_카드_틀리면_잠깐_보여_주고_다시_덮는다()
        {
            var g = new MemoryGame(JsRandom.Seeded(6));
            int j = g.Cards.FindIndex(c => c != g.Cards[0]);
            g.Press("1");
            g.Press((j + 1).ToString());
            Assert.AreEqual(1, g.Mistakes);
            g.Press("3");
            Assert.AreEqual(2, g.Open.Count);
            g.Update(1);
            Assert.AreEqual(0, g.Open.Count);
        }

        [Test] public void 주문_받기_다_맞히면_PERFECT_보여_주는_동안_입력은_무시()
        {
            var g = new OrderGame(JsRandom.Seeded(7));
            g.Press("1");
            Assert.AreEqual(0, g.Input.Count);
            for (int c = 0; c < OrderGame.CUSTOMERS; c++)
            {
                g.Update(OrderGame.SHOW + 0.01);
                foreach (var item in g.Order.ToList()) g.Press((item + 1).ToString());
                g.Update(1);
            }
            Assert.IsTrue(g.Done);
            Assert.AreEqual(Grade.Perfect, g.Grade);
        }

        [Test] public void 데이터_파일이_다_들어_있다()
        {
            Assert.AreEqual(6, data.Friends.Count);
            Assert.IsTrue(data.Friends.Values.All(f => f.Lines.Length == 4 && f.Lines.All(t => t.Length > 0)));
            Assert.AreEqual(11, data.QuestPool.Count);
            Assert.AreEqual(7, data.ShopItems.Count);
            Assert.AreEqual(15, data.Item("snack").Relief);
            Assert.Greater(data.Talks.Count, 3);
            Assert.Greater(data.Spelling.Count, 3);
            Assert.IsTrue(data.Residents.All(r => r.Stories.Count == 2));
        }
    }
}
