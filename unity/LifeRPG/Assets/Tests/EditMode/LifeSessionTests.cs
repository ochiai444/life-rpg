// 본편 한 판: 아기 → 대학 합격 → 성적 입력까지 규칙대로 이어지는지 (화면 없이)
using System;
using System.IO;
using System.Linq;
using LifeRpg.Core;
using NUnit.Framework;

namespace LifeRpg.Tests
{
    public class LifeSessionTests
    {
        GameData data;
        [SetUp] public void SetUp() => data = TestData.Load();

        static LifeSession NewGame() => LifeSession.NewGame("하늘", "male-a", null, null, new Random(7));

        [Test] public void 아기부터_대학_합격과_성적_입력까지()
        {
            var s = NewGame();
            s.NewDaySetup(false);
            Assert.AreEqual(StageKey.Baby, s.Stage.Key);
            Assert.AreEqual(3, s.Save.Quests.List.Count);
            var stagesSeen = new System.Collections.Generic.List<StageKey> { StageKey.Baby };
            ActionOutcome last = null;
            int day = s.Day, guard = 0;
            while (!s.InUniversity && guard++ < 200)
            {
                ActionKey key = s.C.Fatigue >= 60 ? ActionKey.Rest
                    : Rules.CanWork(s.C) && guard % 5 == 0 ? ActionKey.Job
                    : Rules.StatKeys.Select(k => (ActionKey)(int)k).ElementAt(guard % 4);
                var act = s.StartAction(key, guard % 9 == 0 && s.Stage.Key != StageKey.Baby ? "memory" : null);
                Assert.IsNotNull(act, $"{s.Stage.Name} {key}");
                Assert.AreEqual(key == ActionKey.Rest, act.Game == null);
                last = s.FinishAction(key, Grade.Great, act.Id == "memory" ? "memory" : null, act.Game != null);
                foreach (var c in last.Cards) Assert.IsNotEmpty(c.Title);
                if (last.Result.StageChanged != null) stagesSeen.Add(last.Result.StageChanged.Key);
                if (s.Day != day)
                {
                    day = s.Day;
                    s.NewDaySetup(true);
                    s.MaybeMorningEvent();
                }
            }
            Assert.IsTrue(s.InUniversity);
            CollectionAssert.AreEqual(new[] { StageKey.Baby, StageKey.Kinder, StageKey.Elementary, StageKey.Middle, StageKey.High, StageKey.University }, stagesSeen);
            Assert.IsTrue(last.Result.Admitted);
            Assert.AreEqual(2, last.Cards.Count(c => c.Title == "대학 합격!" || c.Big));
            Assert.IsNotNull(s.C.University);
            Assert.IsTrue(s.Save.Endings.ContainsKey(s.C.Ending));
            Assert.IsTrue(s.Save.Achievements.ContainsKey("freshman"));
            Assert.Greater(s.Save.Coins, 0);
            Assert.Greater(s.Save.Jobs, 0);

            // 대학: 기숙사에서 자면 다음 날 아침
            int turn = s.C.Turn;
            s.DormSleep();
            Assert.AreEqual(0, s.C.Turn % 3);
            Assert.Greater(s.C.Turn, turn);
            s.NewDaySetup(false);
            Assert.IsFalse(s.Save.Quests.List.Any(q => q.Kind == "action" || q.Kind == "great"));

            // 성적 입력: 처음 점수를 넣을 때만 +20 XP
            int xp = s.C.Xp;
            var course = s.AddCourse("자료구조", "3");
            var (item, got) = s.SaveAssessment(course.Id, null, "중간고사", "", "100", "40");
            Assert.AreEqual(0, got);
            (item, got) = s.SaveAssessment(course.Id, item.Id, "중간고사", "88", "100", "40");
            Assert.AreEqual(20, got);
            (_, got) = s.SaveAssessment(course.Id, item.Id, "중간고사", "90", "100", "40");
            Assert.AreEqual(0, got);
            Assert.AreEqual(xp + 20, s.C.Xp);
            Assert.IsTrue(s.Save.Achievements.ContainsKey("first_grade"));
            Assert.AreEqual(90, Rules.CourseTotal(course.Assessments.Select(a => (a.Score, a.MaxScore, a.Weight))).Value, 1e-9);
            Assert.Throws<ArgumentException>(() => s.SaveAssessment(course.Id, null, "기말", "120", "100", "60"));
            Assert.Throws<ArgumentException>(() => s.AddCourse("", "3"));
            Assert.Throws<ArgumentException>(() => s.AddCourse("물리", "31"));

            // 저장했다 다시 읽어도 이어진다
            var folder = Path.Combine(Path.GetTempPath(), "liferpg-session-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new SaveStore(folder);
                store.Save(s.Save);
                var back = new LifeSession(store.Load().Data);
                Assert.AreEqual(s.C.Xp, back.C.Xp);
                Assert.AreEqual(s.C.University, back.C.University);
                Assert.AreEqual(1, back.Save.Courses.Count);
                Assert.IsTrue(back.Save.Courses[0].Assessments[0].XpGiven);
            }
            finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        }

        [Test] public void 상점과_가방()
        {
            var s = NewGame();
            s.NewDaySetup(false);
            Assert.AreEqual("코인이 부족해요!", s.Buy("snack"));
            s.Save.Coins = 300;
            Assert.IsNull(s.Buy("snack"));
            Assert.IsNull(s.Buy("cap"));
            Assert.AreEqual("이미 가지고 있어요.", s.Buy("cap"));
            Assert.AreEqual(300 - 15 - 80, s.Save.Coins);
            var c = s.C.Clone();
            c.Fatigue = 40;
            s.Save.Character = c;
            var (ok, msg) = s.UseItem("snack");
            Assert.IsTrue(ok);
            Assert.AreEqual("꿀떡 간식! 피로 -15", msg);
            Assert.AreEqual(25, s.C.Fatigue);
            Assert.IsFalse(s.UseItem("snack").ok);
            s.Equip("cap");
            Assert.AreEqual("cap", s.Save.Equipped);
            s.Equip("crown"); // 없는 건 못 쓴다
            Assert.AreEqual("cap", s.Save.Equipped);
            Assert.IsNull(s.Buy("charm"));
            Assert.IsTrue(s.UseItem("charm").ok);
            var o = s.FinishAction(ActionKey.Intel, Grade.Bad);
            Assert.AreEqual(Grade.Good, o.Shown);
            StringAssert.Contains("행운", o.Lucky);
            Assert.IsFalse(s.Save.Luck);
        }

        [Test] public void 친구_하트는_하루에_한번_선물은_3개_이야기는_5개에서()
        {
            var s = NewGame();
            s.NewDaySetup(false);
            var t = s.Talk("stage");
            Assert.AreEqual(1, t.Gained);
            Assert.IsNotEmpty(t.Line);
            Assert.AreEqual(0, s.Talk("stage").Gained);
            Assert.AreEqual(1, s.Hearts("mom"));
            s.Save.Inventory["gift"] = 2;
            s.Save.Hearts["baker"] = 3;
            var g = s.GiveGift("baker");
            Assert.AreEqual(3, g.Gained);
            Assert.AreEqual(1, g.Stories.Count); // 하트 5 를 넘었다
            Assert.AreEqual(1, s.Save.Stories.Count);
            Assert.AreEqual(1, s.Count("gift"));
        }

        [Test] public void 줍기는_하루마다_같은_자리이고_한번만()
        {
            var s = NewGame();
            s.NewDaySetup(false);
            var a = s.Pickups("town", -10, -10, 10, 10, 6);
            var b = s.Pickups("town", -10, -10, 10, 10, 6);
            Assert.AreEqual(6, a.Count);
            CollectionAssert.AreEqual(a.Select(p => p.X), b.Select(p => p.X));
            double coins = s.Save.Coins;
            var first = a.First(p => !p.Star);
            s.Collect(first);
            Assert.AreEqual(coins + Extras.CoinPickup, s.Save.Coins);
            Assert.AreEqual(5, s.Pickups("town", -10, -10, 10, 10, 6).Count);
            Assert.IsNull(s.Collect(first));
        }

        [Test] public void 구역에_들어가면_방문_기록()
        {
            var s = NewGame();
            s.NewDaySetup(false);
            Assert.IsTrue(s.EnterArea(0, 0));
            Assert.IsFalse(s.EnterArea(1, 1)); // 같은 구역
            Assert.IsTrue(s.EnterArea(-36, 8)); // 공원 (Unity 좌표)
            CollectionAssert.AreEqual(new[] { "plaza", "park" }, s.Save.Visited);
        }

        [Test] public void 고양이는_하루_세번까지_피로를_덜어_준다()
        {
            var s = NewGame();
            s.NewDaySetup(false);
            var c = s.C.Clone();
            c.Fatigue = 50;
            s.Save.Character = c;
            for (int i = 0; i < 3; i++) Assert.AreEqual(5, s.PetCat().relief);
            Assert.AreEqual(0, s.PetCat().relief);
            Assert.AreEqual(35, s.C.Fatigue);
            Assert.AreEqual(4, s.Save.Pets);
        }
    }
}
