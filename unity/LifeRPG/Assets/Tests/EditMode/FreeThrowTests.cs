using System.Linq;
using LifeRpg.Core;
using NUnit.Framework;

namespace LifeRpg.Tests
{
    /// <summary>본편 농구 자유투 (Core/FreeThrow.cs): 궤적 · 판정 · 결정성 · 등급</summary>
    public class FreeThrowTests
    {
        FreeThrowConfig cfg;

        [SetUp] public void SetUp()
        {
            TestData.Load();
            cfg = FreeThrowConfig.Current;
        }

        /// <summary>프레임마다 dt 로 굴리며, 공마다 hold 초 동안 Space 를 누른다</summary>
        static FreeThrowGame Play(FreeThrowGame g, System.Func<FreeThrowGame, double> hold, double dt = 1.0 / 60)
        {
            for (int frame = 0; frame < 60 * 60 && !g.Done; frame++)
            {
                if (g.Phase == FreeThrowGame.Phases.Ready && g.PhaseTime > 0.3) g.Press("space");
                g.Update(dt);
                if (g.Phase == FreeThrowGame.Phases.Charging && g.HoldTime >= hold(g)) g.Release("space");
            }
            return g;
        }

        static double HoldFor(FreeThrowGame g, double power) => power * g.Config.ChargeSeconds;

        [Test] public void 설정_파일을_읽는다()
        {
            Assert.AreEqual(5, cfg.Shots);
            Assert.Greater(cfg.SpeedMax, cfg.SpeedMin);
            Assert.Greater(cfg.ChargeSeconds, 0);
            Assert.AreEqual(3.05, cfg.RimHeight, 1e-9);
        }

        [Test] public void 고등학생_농구는_자유투()
        {
            var act = Activities.Make(StageKey.High, ActionKey.Strength, null, JsRandom.Seeded(1), TestData.Load());
            Assert.AreEqual("basketball", act.Id);
            Assert.IsInstanceOf<FreeThrowGame>(act.Game);
            StringAssert.Contains("Space", act.Help);
        }

        [Test] public void 연습_1개_뒤에_5개_거리가_조금씩_다르다()
        {
            for (uint seed = 1; seed < 40; seed++)
            {
                var g = new FreeThrowGame(JsRandom.Seeded(seed), cfg);
                Assert.AreEqual(1 + cfg.Shots, g.Distances.Count);
                Assert.AreEqual(cfg.PracticeDistance, g.Distances[0]);
                for (int i = 1; i < g.Distances.Count; i++)
                {
                    Assert.That(g.Distances[i], Is.InRange(cfg.DistanceMin, cfg.DistanceMax));
                    Assert.GreaterOrEqual(System.Math.Abs(g.Distances[i] - g.Distances[i - 1]), cfg.MinChange - 1e-9, $"seed {seed} shot {i}");
                }
            }
        }

        [Test] public void 같은_시드_같은_입력이면_같은_결과()
        {
            double[] holds = { 0.5, 0.62, 0.71, 0.4, 0.9, 0.55 };
            FreeThrowGame Run() => Play(new FreeThrowGame(JsRandom.Seeded(77), cfg), g => holds[g.Shot]);
            var a = Run();
            var b = Run();
            Assert.IsTrue(a.Done && b.Done);
            CollectionAssert.AreEqual(a.Distances, b.Distances);
            CollectionAssert.AreEqual(a.Results.Select(r => r.Outcome), b.Results.Select(r => r.Outcome));
            for (int i = 0; i < a.Results.Count; i++)
            {
                CollectionAssert.AreEqual(a.Results[i].X, b.Results[i].X);
                CollectionAssert.AreEqual(a.Results[i].Y, b.Results[i].Y);
                Assert.AreEqual(a.Results[i].Contacts.Count, b.Results[i].Contacts.Count);
            }
            Assert.AreEqual(a.Ratio, b.Ratio);
            Assert.AreEqual(a.Time, b.Time);
        }

        [Test] public void 약하면_짧고_세면_넘어간다()
        {
            foreach (var d in new[] { cfg.DistanceMin, cfg.PracticeDistance, cfg.DistanceMax })
            {
                Assert.AreEqual(ShotOutcome.Short, FreeThrowSim.Simulate(cfg, d, 0).Outcome, $"{d} m 힘 0");
                Assert.AreEqual(ShotOutcome.Long, FreeThrowSim.Simulate(cfg, d, 1).Outcome, $"{d} m 힘 최대");
                // 힘이 셀수록 멀리: 림 높이까지 떨어지는 자리가 앞으로 간다
                Assert.Less(Land(d, 0), Land(d, 0.05));
            }
        }

        // 림 높이를 지나 내려오는 자리 (안 닿는 힘에서)
        double Land(double d, double p)
        {
            var s = FreeThrowSim.Simulate(cfg, d, p);
            for (int i = 1; i < s.Y.Count; i++)
                if (s.Y[i] < 2.5 && s.Y[i - 1] >= 2.5 && s.Y[i] < s.Y[i - 1]) return s.X[i];
            return 0;
        }

        [Test] public void 알맞은_힘이면_깨끗하게_들어간다()
        {
            foreach (var d in new[] { 3.6, 4.0, 4.2, 4.6, 5.0, 5.2 })
            {
                var s = FreeThrowSim.Simulate(cfg, d, FreeThrowSim.IdealPower(cfg, d) + 0.01);
                Assert.AreEqual(ShotOutcome.Clean, s.Outcome, $"{d} m");
                Assert.IsTrue(s.Contacts.Any(c => c.Kind == ContactKind.Net));
                Assert.IsFalse(s.Contacts.Any(c => c.Kind == ContactKind.Rim));
            }
        }

        [Test] public void 네_가지_결과가_모두_나온다()
        {
            var seen = Enumerable.Range(0, 1001).Select(i => FreeThrowSim.Simulate(cfg, 4.2, i / 1000.0)).ToList();
            foreach (ShotOutcome o in System.Enum.GetValues(typeof(ShotOutcome)))
                Assert.IsTrue(seen.Any(s => s.Outcome == o), o.ToString());
            // 림 맞고 들어간 공은 림(또는 백보드)에 닿았고 그물을 지났다, 림 맞고 나온 공은 그물이 없다
            foreach (var s in seen.Where(s => s.Outcome == ShotOutcome.RimIn))
                Assert.IsTrue(s.Contacts.Any(c => c.Kind is ContactKind.Rim or ContactKind.Board) && s.Contacts.Any(c => c.Kind == ContactKind.Net));
            foreach (var s in seen.Where(s => s.Outcome == ShotOutcome.RimOut))
                Assert.IsTrue(s.Contacts.Any(c => c.Kind is ContactKind.Rim or ContactKind.Board) && !s.Contacts.Any(c => c.Kind == ContactKind.Net));
            foreach (var s in seen.Where(s => s.Outcome is ShotOutcome.Short or ShotOutcome.Long))
                Assert.IsFalse(s.Contacts.Any(c => c.Kind is ContactKind.Rim or ContactKind.Board or ContactKind.Net));
        }

        [Test] public void 공은_바닥_아래로_가지_않고_백보드를_뚫지_않는다()
        {
            for (int i = 0; i <= 200; i++)
            {
                var s = FreeThrowSim.Simulate(cfg, 4.6, i / 200.0);
                double front = 4.6 + cfg.BoardOffset - cfg.BallRadius;
                for (int k = 0; k < s.X.Count; k++)
                {
                    Assert.GreaterOrEqual(s.Y[k], cfg.BallRadius - 1e-9);
                    // 백보드 높이에서 앞면을 지나 뒤로 가면 안 된다 (위로 넘어간 공만 뒤에 떨어진다)
                    if (k > 0 && s.Y[k] > cfg.BoardBottom && s.Y[k] < cfg.BoardTop)
                        Assert.IsFalse(s.X[k - 1] <= front + 1e-6 && s.X[k] > front + 0.03, $"힘 {i / 200.0} 샘플 {k}");
                }
            }
        }

        [Test] public void 힘은_누른_시간만큼_차고_오래_누르면_저절로_던진다()
        {
            var g = new FreeThrowGame(JsRandom.Seeded(3), cfg);
            g.Press("space");
            g.Update(cfg.ChargeSeconds / 2);
            Assert.AreEqual(0.5, g.Power, 1e-9);
            g.Update(cfg.ChargeSeconds * 0.6);
            Assert.AreEqual(1, g.Power);
            Assert.AreEqual(FreeThrowGame.Phases.Charging, g.Phase);
            g.Update(cfg.MaxHoldSeconds);
            Assert.AreEqual(FreeThrowGame.Phases.Flight, g.Phase);
            Assert.AreEqual(1, g.Results.Count);
        }

        [Test] public void 연습_공은_점수에_안_들어간다_모두_깨끗하면_PERFECT()
        {
            // 연습만 일부러 짧게, 본 게임은 알맞은 힘
            var g = Play(new FreeThrowGame(JsRandom.Seeded(9), cfg), x => x.IsPractice ? 0.05 : HoldFor(x, FreeThrowSim.IdealPower(cfg, x.Distance) + 0.01));
            Assert.IsTrue(g.Done);
            Assert.AreEqual(ShotOutcome.Short, g.Results[0].Outcome);
            Assert.IsTrue(g.Results.Skip(1).All(r => r.Outcome == ShotOutcome.Clean));
            Assert.AreEqual(1.0, g.Ratio);
            Assert.AreEqual(Grade.Perfect, g.Grade);
        }

        [Test] public void 등급은_들어간_개수로()
        {
            var bad = Play(new FreeThrowGame(JsRandom.Seeded(9), cfg), x => 0.02);
            Assert.AreEqual(0, bad.Made);
            Assert.AreEqual(Grade.Bad, bad.Grade);
            Grade[] want = { Grade.Bad, Grade.Bad, Grade.Good, Grade.Good, Grade.Great, Grade.Perfect };
            for (int made = 0; made <= 5; made++)
            {
                Assert.AreEqual(want[made], cfg.GradeFor(made), $"{made}개");
                // 실제로 앞의 made 개만 알맞게, 나머지는 짧게 던져도 같은 등급 (림 맞고 들어가도 1개)
                int m = made;
                var g = Play(new FreeThrowGame(JsRandom.Seeded(21), cfg), x => !x.IsPractice && x.Shot <= m ? HoldFor(x, FreeThrowSim.IdealPower(cfg, x.Distance) + 0.01) : 0.02);
                Assert.AreEqual(made, g.Made);
                Assert.AreEqual(want[made], g.Grade, $"{made}개 던짐");
            }
        }

        [Test] public void 림_맞고_들어가도_1개()
        {
            // 림 맞고 들어간 공도 들어간 것(Made)으로 센다
            var rimIn = Enumerable.Range(0, 2001).Select(i => i / 2000.0).First(p => FreeThrowSim.Simulate(cfg, 4.2, p).Outcome == ShotOutcome.RimIn);
            Assert.IsTrue(FreeThrowSim.Simulate(cfg, 4.2, rimIn).Made);
        }

        [Test] public void 게이지에_남기는_말은_짧음_들어감_넘어감()
        {
            for (double d = cfg.DistanceMin; d <= cfg.DistanceMax + 1e-9; d += 0.4)
            {
                double ideal = FreeThrowSim.IdealPower(cfg, d);
                for (int i = 0; i <= 400; i++)
                {
                    var s = FreeThrowSim.Simulate(cfg, d, i / 400.0);
                    var f = FreeThrowSim.Feel(cfg, s);
                    if (s.Made) Assert.AreEqual(ShotFeel.In, f);
                    else if (s.Outcome == ShotOutcome.Short) Assert.AreEqual(ShotFeel.Short, f);
                    else if (s.Outcome == ShotOutcome.Long) Assert.AreEqual(ShotFeel.Long, f);
                    else Assert.AreEqual(s.Power < ideal ? ShotFeel.Short : ShotFeel.Long, f);
                }
            }
            Assert.AreEqual("짧음", FreeThrowSim.Label(ShotFeel.Short));
            Assert.AreEqual("들어감", FreeThrowSim.Label(ShotFeel.In));
            Assert.AreEqual("넘어감", FreeThrowSim.Label(ShotFeel.Long));
        }

        [Test] public void 들어가는_구간은_어느_거리에서도_0초12_이상()
        {
            const int N = 2000;
            for (double d = cfg.DistanceMin; d <= cfg.DistanceMax + 1e-9; d += 0.1)
            {
                int ideal = (int)System.Math.Round(FreeThrowSim.IdealPower(cfg, d) * N);
                bool Made(int i) => FreeThrowSim.Simulate(cfg, d, i / (double)N).Made;
                Assert.IsTrue(Made(ideal), $"{d:0.0} m");
                int lo = ideal, hi = ideal;
                while (lo > 0 && Made(lo - 1)) lo--;
                while (hi < N && Made(hi + 1)) hi++;
                double seconds = (hi - lo + 1) / (double)N * cfg.ChargeSeconds;
                Assert.GreaterOrEqual(seconds, 0.12, $"{d:0.0} m: {seconds * 1000:0} ms");
            }
        }
    }
}
