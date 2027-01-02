using System;
using System.Linq;
using LifeRpg.Core;
using NUnit.Framework;

namespace LifeRpg.Tests
{
    /// <summary>축구 프리킥: 공의 길 · 골키퍼 · 연습과 다섯 번 · 등급 · 어려움</summary>
    public class FreeKickTests
    {
        const double DT = 1.0 / 60;
        FreeKickConfig C => SportsConfig.Current.Soccer;
        [SetUp] public void SetUp() => TestData.Load();

        FreeKickGame New(uint seed = 7) => new(JsRandom.Seeded(seed), C);

        /// <summary>사람처럼: 방향을 맞추고 힘을 모았다 뗀다</summary>
        static void Shoot(FreeKickGame g, double aim, double power, string hold = null)
        {
            for (int i = 0; i < 600 && g.Phase != FreeKickGame.Phases.Aim; i++) g.Update(DT);
            for (int i = 0; i < 400 && Math.Abs(g.Aim - aim) > 0.05; i++)
            {
                string k = g.Aim < aim ? "right" : "left";
                g.Press(k); g.Update(DT); g.Release(k);
            }
            g.Press("space");
            if (hold != null) g.Press(hold);
            while (g.Power < power && g.Phase == FreeKickGame.Phases.Charging) g.Update(DT);
            if (hold != null) g.Release(hold);
            g.Release("space");
        }

        static void Settle(FreeKickGame g) { for (int i = 0; i < 900 && g.Phase == FreeKickGame.Phases.Flight && !g.Done; i++) g.Update(DT); }

        Kick Sim(double aim, double power, double spin = 0, double keeperX = 0, bool keeper = false) => FreeKickSim.Simulate(C, 10.4, 0, aim, power, spin, keeperX, C.KeeperFirst, keeper);

        [Test] public void 힘과_방향이_맞으면_들어가고_세면_넘어가고_약하면_못_간다()
        {
            Assert.AreEqual(KickOutcome.Goal, Sim(0, 0.6).Outcome);
            Assert.AreEqual(KickOutcome.Goal, Sim(1.7, 0.7).Outcome);
            Assert.AreEqual(KickOutcome.Over, Sim(0, 1).Outcome);
            Assert.AreEqual(KickOutcome.Wide, Sim(C.AimMax, 0.6).Outcome);
            Assert.IsFalse(Sim(0, 0).Path.Z.Max() > 30);
            Assert.IsTrue(Sim(0, 0.6).Path.Contacts.Any(c => c.Kind == BallHit.Net));
        }

        [Test] public void 모으며_누른_쪽으로_공이_휘고_땅에서_튄다()
        {
            double X(double spin) => Sim(0, 0.6, spin).Path.At(0.5).x;
            Assert.Less(X(-1), X(0) - 0.3);
            Assert.Greater(X(1), X(0) + 0.3);
            var low = Sim(0, 0.2);
            Assert.IsTrue(low.Path.Contacts.Any(c => c.Kind == BallHit.Ground));
            Assert.IsTrue(low.Path.Y.All(y => y >= C.BallRadius - 1e-6));
        }

        [Test] public void 골대에_맞으면_튕긴다()
        {
            bool post = false;
            for (double a = 2.0; a < 2.9 && !post; a += 0.01) post = Sim(a, 0.55).Path.Contacts.Any(c => c.Kind == BallHit.Post);
            Assert.IsTrue(post);
        }

        [Test] public void 골키퍼는_가운데를_막고_구석은_못_막고_공이_막힌_곳에_손이_간다()
        {
            var mid = Sim(0.2, 0.6, 0, 0, true);
            Assert.AreEqual(KickOutcome.Saved, mid.Outcome);
            var side = Sim(0.9, 0.55, 0, 0, true);
            Assert.AreEqual(KickOutcome.Saved, side.Outcome);
            Assert.Greater(side.DiveX, 0.2);
            Assert.Greater(side.DiveTime, side.DiveStart);
            Assert.IsTrue(Sim(1.9, 0.72, 0, -0.4, true).Made);
            Assert.Less(Sim(-1.9, 0.72, 0, 0.4, true).DiveX, 0);
        }

        [Test] public void 같은_시드_같은_입력이면_같은_결과()
        {
            (string, int) Play()
            {
                var g = New(31);
                for (int i = 0; i < 6; i++) { Shoot(g, i % 2 == 0 ? 1.7 : -1.6, 0.68, i == 3 ? "left" : null); Settle(g); }
                Assert.IsTrue(g.Done);
                return (string.Join(",", g.Results.Select(r => $"{r.Outcome}{r.Path.X[^1]:R}{r.Path.Y[^1]:R}{r.Path.Z[^1]:R}")), g.Goals);
            }
            Assert.AreEqual(Play(), Play());
        }

        [Test] public void 연습은_세지_않고_다섯_번_차면_끝난다()
        {
            var g = New();
            Assert.IsTrue(g.IsPractice);
            Shoot(g, g.KeeperX > 0 ? -1.8 : 1.8, 0.7); Settle(g);
            Assert.AreEqual(1, g.Marks.Count);
            Assert.AreEqual(0, g.Goals);
            for (int i = 0; i < 5; i++) { Assert.IsFalse(g.Done); Shoot(g, g.KeeperX > 0 ? -1.8 : 1.8, 0.7); Settle(g); }
            Assert.IsTrue(g.Done);
            Assert.AreEqual(6, g.Marks.Count);
            Assert.AreEqual(g.Results.Skip(1).Count(r => r.Made), g.Goals);
            Assert.AreEqual(C.GradeFor(g.Goals), g.Grade);
        }

        [Test] public void 결과는_공이_닿은_다음에_나온다()
        {
            var g = New();
            Shoot(g, 1.8, 0.7);
            Assert.AreEqual(0, g.Marks.Count);
            double when = Math.Min(g.Current.ResultTime, g.Current.Path.Duration);
            for (int i = 0; i < 600 && g.BallTime < when - 2 * DT; i++) { g.Update(DT); Assert.AreEqual(0, g.Marks.Count); }
            for (int i = 0; i < 5; i++) g.Update(DT);
            Assert.AreEqual(1, g.Marks.Count);
        }

        [Test] public void 소리와_그림의_시각이_맞다()
        {
            var k = Sim(0, 0.2);
            foreach (var c in k.Path.Contacts.Where(c => c.Kind == BallHit.Ground)) Assert.AreEqual(c.Z, k.Path.At(c.Time).z, 0.25);
        }

        [Test] public void 계속_누르고_있으면_저절로_차고_날아가는_동안은_또_찰_수_없다()
        {
            var g = New();
            g.Press("space");
            for (double t = 0; t < C.MaxHoldSeconds + 0.1; t += DT) g.Update(DT);
            Assert.AreEqual(FreeKickGame.Phases.Flight, g.Phase);
            g.Press("space"); g.Release("space");
            Assert.AreEqual(1, g.Results.Count);
        }

        [Test] public void 등급은_넣은_수로()
        {
            Assert.AreEqual(Grade.Perfect, C.GradeFor(5));
            Assert.AreEqual(Grade.Great, C.GradeFor(4));
            Assert.AreEqual(Grade.Good, C.GradeFor(3));
            Assert.AreEqual(Grade.Good, C.GradeFor(2));
            Assert.AreEqual(Grade.Bad, C.GradeFor(1));
        }

        [Test] public void 처음이면_어렵고_익숙해지면_잘_들어간다()
        {
            double Mean(double aimErr, double powErr, bool look)
            {
                var r = new Random(4); double N(double s) => s * (r.NextDouble() + r.NextDouble() + r.NextDouble() - 1.5) * 2;
                int goals = 0;
                for (uint s = 0; s < 40; s++)
                {
                    var g = New(s + 100);
                    for (int i = 0; i < 6; i++)
                    {
                        for (int k = 0; k < 600 && g.Phase != FreeKickGame.Phases.Aim; k++) g.Update(DT);
                        double at = look ? (g.KeeperX > 0 ? -1.85 : 1.85) : (r.NextDouble() < 0.5 ? -1.5 : 1.5);
                        Shoot(g, Math.Max(-2.8, Math.Min(2.8, at + N(aimErr))), Math.Min(0.99, 0.7 + N(powErr))); Settle(g);
                    }
                    goals += g.Goals;
                }
                return goals / 40.0;
            }
            double first = Mean(0.7, 0.2, false), later = Mean(0.3, 0.1, true);
            Assert.That(first, Is.InRange(0.8, 3.2), "처음");
            Assert.That(later, Is.InRange(3, 4.9), "익숙해진 뒤");
        }
    }
}
