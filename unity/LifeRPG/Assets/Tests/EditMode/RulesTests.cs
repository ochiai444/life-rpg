// 웹판 web/tests/rules.test.ts 를 옮긴 테스트
using System;
using System.Linq;
using LifeRpg.Core;
using NUnit.Framework;

namespace LifeRpg.Tests
{
    public class RulesTests
    {
        [SetUp] public void SetUp() => TestData.Load();

        [Test] public void 레벨과_단계()
        {
            Assert.AreEqual(1, Rules.LevelForXp(0));
            Assert.AreEqual(2, Rules.LevelForXp(199));
            Assert.AreEqual(StageKey.Baby, Rules.StageForLevel(1).Key);
            Assert.AreEqual(StageKey.Elementary, Rules.StageForLevel(5).Key);
            Assert.AreEqual(StageKey.University, Rules.StageForLevel(14).Key);
        }

        [Test] public void 행동은_20XP와_한칸의_시간을_쓰고_원래_상태는_그대로()
        {
            var c = Rules.NewCharacter();
            var r = Rules.ApplyAction(c, ActionKey.Intel, Grade.Good);
            Assert.AreEqual(20, r.State.Xp);
            Assert.AreEqual(1, r.State.Turn);
            Assert.AreEqual(3, r.State[StatKey.Intel]);
            Assert.AreEqual(1, r.State[StatKey.Sense]);
            Assert.AreEqual(0, c.Xp);
            Assert.AreEqual(0, c[StatKey.Intel]);
        }

        [Test] public void 미니게임_등급이_주스탯_상승량을_바꾼다_GREAT는_웹처럼_5()
        {
            Assert.AreEqual((6, 1), Rules.StatGain(0, Grade.Perfect));
            Assert.AreEqual((5, 1), Rules.StatGain(0, Grade.Great)); // 3 × 1.5 = 4.5 → JS Math.round = 5 (Mathf.RoundToInt 는 4)
            Assert.AreEqual((2, 1), Rules.StatGain(0, Grade.Bad));   // 1.5 → 2
            Assert.AreEqual((1, 0), Rules.StatGain(70, Grade.Perfect));
            Assert.AreEqual((0, 0), Rules.StatGain(100, Grade.Perfect));
        }

        [Test] public void JS_반올림()
        {
            Assert.AreEqual(5, JsMath.RoundToInt(4.5));
            Assert.AreEqual(3, JsMath.RoundToInt(2.5));
            Assert.AreEqual(-2, JsMath.RoundToInt(-2.5)); // JS Math.round(-2.5) = -2
            Assert.AreEqual(-3, JsMath.RoundToInt(-2.51));
        }

        [Test] public void 날씨_보너스는_탈진했을_때는_붙지_않는다()
        {
            Assert.AreEqual(4, Rules.ApplyAction(Rules.NewCharacter(), ActionKey.Strength, Grade.Good, 1).Gain("strength"));
            var tired = Rules.NewCharacter();
            tired.Fatigue = 100;
            var r = Rules.ApplyAction(tired, ActionKey.Strength, Grade.Good, 1);
            Assert.AreEqual(0, r.Gain("strength"));
            Assert.IsTrue(r.Exhausted);
        }

        [Test] public void 휴식_메시지는_실제로_회복한_양을_적는다()
        {
            var c = Rules.NewCharacter();
            c.Fatigue = 25;
            StringAssert.Contains("피로 -25", Rules.ApplyAction(c, ActionKey.Rest).Message);
            StringAssert.Contains("이미 기운이 넘쳐요", Rules.ApplyAction(Rules.NewCharacter(), ActionKey.Rest).Message);
        }

        [Test] public void 저녁_행동_뒤에는_밤잠으로_피로가_줄고_날이_바뀐다()
        {
            var c = Rules.NewCharacter();
            c.Turn = 2;
            c.Fatigue = 50;
            var r = Rules.ApplyAction(c, ActionKey.Intel);
            Assert.IsTrue(r.NewDay);
            Assert.AreEqual(2, Rules.Day(r.State));
            Assert.AreEqual(50 + 20 - Rules.SleepRecovery, r.State.Fatigue);
            Assert.AreEqual(r.State.Fatigue - 50, r.Gain("fatigue"));
        }

        [Test] public void 대학_레벨에_닿으면_대학_학과_엔딩이_정해진다()
        {
            var c = TestData.WithXp(1290, 100, 60, 60, 70);
            c.Fatigue = 50;
            var r = Rules.ApplyAction(c, ActionKey.Rest);
            Assert.IsTrue(r.Admitted);
            Assert.AreEqual("[S] 한빛대학교", r.State.University);
            Assert.AreEqual("컴퓨터공학과", r.State.Major);
            Assert.AreEqual("allrounder", r.State.Ending);
            Assert.AreEqual(0, r.State.Fatigue);
            Assert.AreEqual(-50, r.Gain("fatigue"));
            Assert.Throws<InvalidOperationException>(() => Rules.ApplyAction(r.State, ActionKey.Intel));
        }

        [Test] public void 엔딩_규칙()
        {
            Assert.AreEqual("top_student", Rules.EndingFor(new[] { 100, 90, 80, 80 }).Key);
            Assert.AreEqual("genius_dev", Rules.EndingFor(new[] { 95, 10, 10, 10 }).Key);
            Assert.AreEqual("slow_life", Rules.EndingFor(new[] { 10, 10, 10, 10 }).Key);
            Assert.AreEqual("ordinary", Rules.EndingFor(new[] { 50, 40, 40, 40 }).Key);
            Assert.AreEqual(10, Rules.Endings.Length);
        }

        [Test] public void 나이와_대학_학년()
        {
            Assert.AreEqual(0, Rules.Age(Rules.NewCharacter()));
            Assert.AreEqual(19, Rules.Age(TestData.WithXp(1300)));
            Assert.AreEqual(4, Rules.UniversityYear(26));
        }

        [Test] public void 업적()
        {
            var c = TestData.WithXp(400, 80, 40, 40, 40);
            c.Turn = 21;
            var keys = Rules.AchievementsFor(c, null, true);
            foreach (var k in new[] { "first_step", "week", "school_kid", "specialist", "balanced", "first_grade" }) CollectionAssert.Contains(keys, k);
            CollectionAssert.DoesNotContain(keys, "teenager");
            Assert.AreEqual(20, Rules.Achievements.Length);
        }

        [Test] public void 행운_부적은_등급을_한_단계_올린다()
        {
            Assert.AreEqual(Grade.Good, Rules.UpgradeGrade(Grade.Bad));
            Assert.AreEqual(Grade.Perfect, Rules.UpgradeGrade(Grade.Perfect));
        }

        [Test] public void 성적_반영_비율_합이_100이_아니면_입력된_항목_기준으로_정규화()
        {
            Assert.AreEqual(90, Rules.CourseTotal(new (double?, double, double)[] { (45, 50, 30), (null, 100, 70) }).Value, 1e-9);
            Assert.IsNull(Rules.CourseTotal(new (double?, double, double)[0]));
        }

        [Test] public void 성적_잘못된_값은_거부한다()
        {
            Assert.Throws<ArgumentException>(() => Rules.ValidateAssessment(60, 50, 10));
            Assert.Throws<ArgumentException>(() => Rules.ValidateAssessment(1, 0, 10));
            Assert.Throws<ArgumentException>(() => Rules.ValidateAssessment(1, 10, 120));
            Assert.Throws<ArgumentException>(() => Rules.ValidateAssessment(double.NaN, 10, 10));
        }

        [Test] public void 선수카드_OVR()
        {
            var c = Rules.NewCharacter("하늘");
            Assert.AreEqual(40, Rules.Overall(c));
            c.Stats = new[] { 100, 100, 100, 100 };
            Assert.AreEqual(99, Rules.Overall(c));
            c.Stats = new[] { 300, 0, 0, 0 };
            Assert.AreEqual(84, Rules.Overall(c));
            c.Stats = new[] { 40, 40, 40, 40 };
            Assert.Greater(Rules.Overall(c), 40);
        }

        [Test] public void 카페_알바는_중학생부터_대학생_전까지()
        {
            Assert.IsFalse(Rules.CanWork(TestData.WithXp(500)));
            Assert.IsTrue(Rules.CanWork(TestData.WithXp(750)));
            Assert.Throws<InvalidOperationException>(() => Rules.ApplyAction(TestData.WithXp(500), ActionKey.Job));
            var r = Rules.ApplyAction(TestData.WithXp(750), ActionKey.Job, Grade.Perfect);
            Assert.AreEqual(1, r.Gain("social"));
            Assert.AreEqual(770, r.State.Xp);
            Assert.AreEqual(15, r.State.Fatigue);
            Assert.Greater(Extras.JobPay(Grade.Perfect), Extras.JobPay(Grade.Bad));
        }

        [Test] public void 새_엔딩()
        {
            var stats = new[] { 40, 40, 40, 40 };
            Assert.AreEqual("town_star", Rules.EndingFor(stats, new LifeContext(25, 0)).Key);
            Assert.AreEqual("ceo", Rules.EndingFor(stats, new LifeContext(0, 10)).Key);
            Assert.AreEqual("top_student", Rules.EndingFor(new[] { 100, 90, 80, 80 }, new LifeContext(50, 50)).Key);
        }

        /// <summary>행동 한 번 = 1턴 = 20 XP, 하루 3턴. 대학(Lv.14 = 1300 XP)은 정확히 65번째 행동, 22일차 오후 행동으로 합격 (웹판과 같은 규칙)</summary>
        [Test] public void 대학_합격까지_65번_행동_22일차()
        {
            Assert.AreEqual(65, (Rules.StageForLevel(14).MinLevel - 1) * Rules.XpPerLevel / Rules.XpPerAction);
            var c = Rules.NewCharacter();
            var keys = new[] { ActionKey.Intel, ActionKey.Strength, ActionKey.Sense, ActionKey.Social };
            int actions = 0;
            ActionResult r = null;
            int dayBefore = 0; string slotBefore = "";
            while (Rules.StageOf(c).Key != StageKey.University)
            {
                dayBefore = Rules.Day(c); slotBefore = Rules.Slot(c);
                var key = c.Fatigue >= 70 ? ActionKey.Rest : keys[actions % keys.Length];
                r = Rules.ApplyAction(c, key, Grade.Good);
                c = r.State;
                actions++;
                Assert.AreEqual(actions, c.Turn, "행동마다 1턴");
                Assert.AreEqual(actions * Rules.XpPerAction, c.Xp, "행동마다 20 XP (휴식 포함)");
                Assert.Less(actions, 66);
            }
            Assert.AreEqual(65, actions);
            Assert.IsTrue(r.Admitted);
            Assert.AreEqual(22, dayBefore, "합격한 행동은 22일차");
            Assert.AreEqual("오후", slotBefore);
            Assert.AreEqual("저녁", Rules.Slot(c), "합격 뒤에는 22일차 저녁");
        }
    }
}
