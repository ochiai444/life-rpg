using System;
using System.Collections.Generic;
using System.Linq;
using LifeRpg.Core;
using NUnit.Framework;

namespace LifeRpg.Tests
{
    /// <summary>나이트 리그 (Core/League.cs): 열리는 조건 · 하루 한 경기 · 지고 다시 · 성장 규칙 그대로 · 저장 · 일기 · 업적 · 안 해도 대학</summary>
    public class LeagueTests
    {
        GameData data;
        [SetUp] public void SetUp() => data = TestData.Load();

        static LifeSession High(int xp = 1230, bool open = true, int turn = 3)
        {
            var save = SaveData.FreshRun("하늘", "male-a", null, new Random(3));
            save.Character.Xp = xp; save.Character.Turn = turn;
            foreach (var k in Rules.StatKeys) save.Character[k] = 40;
            if (open) { save.StorySeen["high-main"] = 1; save.StoryDone.Add("high-main/next"); }
            return new LifeSession(save, null, new Random(3));
        }

        /// <summary>끝까지 던진다. err: 내 힘의 오차 (공마다)</summary>
        static LeagueMatch Play(LeagueMatch m, Func<double> err)
        {
            double goal = 0;
            for (int f = 0; f < 60 * 400 && !m.Done; f++)
            {
                if (m.Phase == FreeThrowGame.Phases.Ready && !m.RivalTurn && m.PhaseTime > 0.3) { goal = FreeThrowSim.IdealPower(m.Config, m.Distance) + err(); m.Press("space"); }
                m.Update(1 / 60.0);
                if (m.Phase == FreeThrowGame.Phases.Charging && !m.RivalTurn && m.Power >= goal) m.Release("space");
            }
            Assert.IsTrue(m.Done, "경기가 끝난다");
            return m;
        }
        static LeagueMatch Win(LifeSession s, int seed = 5) { for (; ; seed++) { var m = Play(s.StartLeagueMatch(JsRandom.FromString("w" + seed)), () => 0.006); if (m.Won) return m; } }
        static LeagueMatch Lose(LifeSession s) => Play(s.StartLeagueMatch(JsRandom.FromString("l")), () => -0.3);

        [Test] public void 대본과_설정을_읽는다()
        {
            var d = data.League;
            Assert.AreEqual(3, d.Rounds.Count);
            CollectionAssert.AreEqual(new[] { "예선", "준결승", "결승" }, d.Rounds.Select(r => r.Name));
            foreach (var e in d.Rounds.Select(r => r.Scene).Append(d.Invite)) { Assert.NotNull(e); Assert.IsEmpty(e.Missing, e.Id); Assert.AreEqual(1, e.Steps.Count); }
            foreach (var r in d.Rounds)
            {
                Assert.AreEqual(1, r.Scene.Steps[0].Beats.Count(b => b.Cue != null && b.Cue.Contains("미니게임")), r.Id);
                var by = r.Scene.Steps[0].Beats.Single(b => b.ByGrade != null);
                foreach (Grade g in Enum.GetValues(typeof(Grade))) Assert.IsNotEmpty(by.ForGrade(g), r.Id + g);
                Assert.Less(r.DistanceMin, r.DistanceMax);
                Assert.LessOrEqual(FreeThrowSim.IdealPower(FreeThrowConfig.Current, r.DistanceMax), 0.95, "닿는 거리");
            }
            for (int i = 1; i < 3; i++) { Assert.Greater(d.Rounds[i].DistanceMax, d.Rounds[i - 1].DistanceMax); Assert.Less(d.Rounds[i].Charge, d.Rounds[i - 1].Charge); Assert.Less(d.Rounds[i].RivalError, d.Rounds[i - 1].RivalError); }
        }

        [Test] public void 결승_전날과_체육대회를_본_고등학생에게만_열린다()
        {
            Assert.IsFalse(High(open: false).LeagueInviteOpen);
            var s = High();
            Assert.IsTrue(s.LeagueInviteOpen); Assert.IsNull(s.LeagueNext, "코치 이야기를 먼저");
            s.AcceptLeague();
            Assert.AreEqual("league-prelim", s.LeagueNext.Id);
            s.Save.StoryDone.Clear();
            Assert.IsNull(s.LeagueNext, "체육대회 전");
            Assert.IsFalse(High(1300).LeagueOpen, "대학생");
        }

        [Test] public void 세_경기를_서로_다른_날에_하고_성장은_그대로()
        {
            var s = High(); s.AcceptLeague();
            var before = s.C.Clone(); var days = new List<int>();
            foreach (var name in new[] { "league-prelim", "league-semi", "league-final" })
            {
                Assert.AreEqual(name, s.LeagueNext.Id);
                days.Add(s.Day);
                int lines = s.Save.Diary.Count;
                s.FinishLeagueMatch(Win(s));
                Assert.AreEqual(days[^1] + 1, s.Day); Assert.AreEqual("아침", s.Slot);
                Assert.AreEqual(lines + 1, s.Save.Diary.Count);
                Assert.AreEqual("저녁", s.Save.Diary[^1].Slot); Assert.AreEqual(days[^1], s.Save.Diary[^1].Day);
                StringAssert.DoesNotContain("{", s.Save.Diary[^1].Text);
            }
            Assert.AreEqual(3, days.Distinct().Count());
            Assert.AreEqual(before.Xp, s.C.Xp); Assert.AreEqual(before.Fatigue, s.C.Fatigue); CollectionAssert.AreEqual(before.Stats, s.C.Stats);
            Assert.IsTrue(s.League.Champion); Assert.IsNull(s.LeagueNext);
            Assert.IsTrue(s.Save.Achievements.ContainsKey("league_final") && s.Save.Achievements.ContainsKey("league_champion"));
            Assert.AreEqual(180, s.Save.Coins);
        }

        [Test] public void 지면_다음_날_같은_경기를_다시_한다()
        {
            var s = High(); s.AcceptLeague();
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual("league-prelim", s.LeagueNext.Id);
                s.FinishLeagueMatch(Lose(s));
                Assert.AreEqual(0, s.League.Won);
            }
            s.FinishLeagueMatch(Win(s)); s.FinishLeagueMatch(Win(s));
            s.FinishLeagueMatch(Lose(s));
            Assert.IsTrue(s.League.FinalLost); Assert.IsFalse(s.League.Champion);
            Assert.AreEqual("league-final", s.LeagueNext.Id, "결승에서 져도 다시 할 수 있다");
            s.FinishLeagueMatch(Win(s));
            Assert.IsTrue(s.League.Champion);
        }

        [Test] public void 저장하고_읽어도_그대로고_안_했으면_저장에_쓰지_않는다()
        {
            StringAssert.DoesNotContain("\"league\"", High().Save.ToJson());
            var s = High(); s.AcceptLeague(); s.FinishLeagueMatch(Win(s));
            var back = SaveData.FromJson(s.Save.ToJson());
            Assert.AreEqual(2, back.Version);
            Assert.AreEqual(1, back.League.Won); Assert.AreEqual(1, back.League.Played); Assert.IsTrue(back.League.Invited);
            Assert.AreEqual("league-semi", new LifeSession(back).LeagueNext.Id);
        }

        [Test] public void 대회를_안_해도_하다_말아도_대학에_간다()
        {
            foreach (bool tried in new[] { false, true })
            {
                var s = High(1280);
                if (tried) { s.AcceptLeague(); s.FinishLeagueMatch(Lose(s)); }
                var o = s.FinishAction(ActionKey.Rest, Grade.Good, null, false);
                Assert.IsTrue(o.Result.Admitted);
                Assert.AreEqual(tried ? 1 : 0, s.Save.Diary.Count(d => d.Text.Contains(data.League.UnfinishedDiary)));
                s.SettleStories();
                Assert.AreEqual(tried ? 1 : 0, s.Save.Diary.Count(d => d.Text.Contains(data.League.UnfinishedDiary)), "한 번만");
            }
        }

        [Test] public void 경험치가_다_찼어도_체육대회까지_자고_갈_수_있다()
        {
            var s = High(1290, false, 4); s.Save.StorySeen["high-main"] = s.Day;
            Assert.IsTrue(s.CanSleepToMeet);
            int xp = s.C.Xp; s.SleepToMeet();
            Assert.AreEqual(xp, s.C.Xp); Assert.AreEqual("아침", s.Slot); Assert.IsFalse(s.CanSleepToMeet);
            var e = s.StoryNextDay(); Assert.AreEqual("high-main", e.Id); s.FinishNextDay(e);
            Assert.IsTrue(s.LeagueInviteOpen);
        }

        [Test] public void 번갈아_던지고_같은_시드면_결과가_같다()
        {
            var s = High(); s.AcceptLeague();
            string Run() { var m = Play(s.StartLeagueMatch(JsRandom.FromString("same")), () => 0.01); return m.My + ":" + m.Theirs + ":" + string.Join(",", m.Distances); }
            Assert.AreEqual(Run(), Run());
            var g = Play(s.StartLeagueMatch(JsRandom.FromString("x")), () => 0.01);
            Assert.AreEqual(g.MyPoints.Count, g.TheirPoints.Count); Assert.GreaterOrEqual(g.MyPoints.Count, 5);
            for (int i = 1; i < g.Distances.Count; i += 2) Assert.AreEqual(g.Distances[i], g.Distances[i + 1], "같은 자리에서");
        }

        [Test] public void 점수가_같으면_연장하고_언젠가는_끝난다()
        {
            var s = High(); s.AcceptLeague(); int extra = 0;
            for (int i = 0; i < 60; i++) { var m = Play(s.StartLeagueMatch(JsRandom.FromString("e" + i)), () => (i % 3) * 0.02 - 0.06); if (m.MyPoints.Count > 5) extra++; Assert.AreNotEqual(m.My, m.Theirs, "동점으로 끝나지 않는다"); Assert.AreEqual(m.My > m.Theirs, m.Won); }
            Assert.Greater(extra, 0);
        }

        [Test] public void 아무리_길어져도_동점으로는_끝나지_않는다()
        {
            // 둘 다 언제나 깨끗하게 넣으면 점수가 계속 같다
            var s = High(); s.AcceptLeague(); var round = s.LeagueNext; double was = round.RivalError; round.RivalError = 0;
            var m = s.StartLeagueMatch(JsRandom.FromString("tie")); int n = 0; round.RivalError = was;
            while (m.MyPoints.Count < 60 && n++ < 400000)
            {
                if (!m.RivalTurn && m.Phase == FreeThrowGame.Phases.Ready) m.Press("space");
                else if (!m.RivalTurn && m.Phase == FreeThrowGame.Phases.Charging && m.Power >= FreeThrowSim.IdealPower(m.Config, m.Distance)) m.Release("space");
                m.Update(1 / 240.0);
                if (m.Done) break;
            }
            TestContext.WriteLine($"{m.My} : {m.Theirs} ({m.MyPoints.Count}번)");
            Assert.IsFalse(m.Done); Assert.GreaterOrEqual(m.MyPoints.Count, 60); Assert.LessOrEqual(Math.Abs(m.My - m.Theirs), 3);
        }

        [Test] public void 갈수록_어렵고_키운_능력치는_조금만_돕는다()
        {
            double Rate(int round, int stat)
            {
                var s = High(); s.AcceptLeague(); s.League.Won = round; foreach (var k in Rules.StatKeys) s.C[k] = stat;
                var r = new Random(11); int win = 0; const int N = 300;
                for (int i = 0; i < N; i++)
                {
                    // 사람의 손: 떼는 순간이 75 ms 쯤 흔들리고 거리도 조금 잘못 본다
                    var m = s.StartLeagueMatch(JsRandom.FromString(round + "r" + i));
                    double G() => Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());
                    if (Play(m, () => G() * 0.075 / m.Config.ChargeSeconds + G() * 0.025).Won) win++;
                }
                return win / (double)N;
            }
            var low = new[] { Rate(0, 0), Rate(1, 0), Rate(2, 0) }; var high = new[] { Rate(0, 80), Rate(1, 80), Rate(2, 80) };
            TestContext.WriteLine($"이긴 비율: 스탯 0 = {string.Join(" / ", low.Select(x => x.ToString("P0")))}, 스탯 80 = {string.Join(" / ", high.Select(x => x.ToString("P0")))}");
            Assert.That(low[0], Is.GreaterThan(low[1]).And.GreaterThan(low[2])); Assert.Greater(low[1], low[2]);
            for (int i = 0; i < 3; i++) Assert.That(high[i] - low[i], Is.InRange(0.01, 0.25), data.League.Rounds[i].Name);
            Assert.Greater(low[2], 0.25, "스탯이 없어도 결승을 이길 수 있다");
        }

        [Test] public void 에필로그_한_줄은_대회_기록을_따른다()
        {
            var oven = data.StoryEvents.Single(e => e.Id == "epilogue").Steps.SelectMany(x => x.Beats).Single(b => b.IfKind == "league");
            string Line(Action<LeagueState> set)
            {
                var s = High(); set(s.League);
                var b = oven;
                while (b != null && b.IfKind != null) b = (s.StoryIf(b) ? b.Then : b.Else).FirstOrDefault();
                return b?.Line;
            }
            StringAssert.Contains("우승컵", Line(l => { l.Won = 3; l.Played = 4; l.FinalLost = true; }));
            StringAssert.Contains("결승 선수", Line(l => { l.Won = 2; l.Played = 3; l.FinalLost = true; }));
            StringAssert.Contains("떨어뜨린", Line(l => l.Played = 1));
            Assert.IsNull(Line(_ => { }), "안 했으면 아무 말도 없다");
        }

        [Test] public void 친한_사람이_응원하러_온다()
        {
            var s = High();
            CollectionAssert.AreEqual(new[] { "mom" }, s.LeagueCheer());
            s.Save.Hearts["yuna"] = 3; s.Save.Hearts["baker"] = 5; s.Save.Hearts["minjun"] = 10; s.Save.Hearts["cafe"] = 2;
            CollectionAssert.AreEquivalent(new[] { "mom", "yuna", "baker" }, s.LeagueCheer());
        }
    }
}
