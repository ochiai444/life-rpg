using System;
using System.Linq;
using LifeRpg.Core;
using NUnit.Framework;

namespace LifeRpg.Tests
{
    /// <summary>테니스 받아치기: 따라가서 때맞춰 치기 · 이어질수록 커지는 점수 · 방향</summary>
    public class RallyTests
    {
        const double DT = 1.0 / 120;
        RallyConfig C => SportsConfig.Current.Tennis;
        [SetUp] public void SetUp() => TestData.Load();
        RallyGame New(uint seed = 7) => new(JsRandom.Seeded(seed), C);

        /// <summary>한 번 나아간다: 공으로 가서(stay 면 안 움직인다) 온 때에서 off 초 어긋나게 친다</summary>
        static void Step(RallyGame g, double off = 0, bool stay = false, double aside = 0)
        {
            g.Release("left"); g.Release("right");
            if (g.Phase == RallyGame.Phases.Coming)
            {
                double d = g.Ball.X + aside - g.PlayerX;
                if (!stay && Math.Abs(d) > 0.1) g.Press(d > 0 ? "right" : "left");
                if (g.PhaseTime >= g.Ball.Arrive - g.Config.SwingDelay + off) g.Press("space");
            }
            g.Update(DT);
        }

        /// <summary>랠리 하나를 끝까지</summary>
        static void Rally(RallyGame g, double off = 0, bool stay = false)
        {
            int n = g.Counts.Count;
            for (int i = 0; i < 20000 && g.Counts.Count == n; i++) Step(g, off, stay);
            for (int i = 0; i < 2000 && !g.Done && g.Phase is RallyGame.Phases.Over or RallyGame.Phases.Reset; i++) Step(g);
        }

        [Test] public void 이어질수록_점수가_커지고_연습은_세지_않는다()
        {
            var g = New();
            Rally(g);
            Assert.AreEqual(C.Returns, g.Counts[0]);
            Assert.AreEqual(RallyEnd.Win, g.End);
            Assert.AreEqual(0, g.Points);
            Rally(g);
            Assert.AreEqual(1 + 2 + 3 + 4, g.Points);
            for (int i = 0; i < 4; i++) { Assert.IsFalse(g.Done); Rally(g); }
            Assert.IsTrue(g.Done);
            Assert.AreEqual(C.MaxPoints, g.Points);
            Assert.AreEqual(1, g.Ratio);
            Assert.AreEqual(Grade.Perfect, g.Grade);
        }

        [Test] public void 빨리_치면_왼쪽_늦게_치면_오른쪽으로_가고_너무_어긋나면_밖으로_나간다()
        {
            double Where(double off, out RallyGame g)
            {
                g = New();
                for (int i = 0; i < 4000 && g.Phase != RallyGame.Phases.Going; i++) Step(g, off);
                return g.Ball.X;
            }
            Assert.Less(Where(-0.05, out _), -1);
            Assert.Greater(Where(0.05, out _), 1);
            double far = C.Window - 0.012;
            Assert.Less(Where(-far, out var a), -C.HalfWidth);
            while (a.Counts.Count == 0) a.Update(DT);
            Assert.AreEqual(RallyEnd.Out, a.End);
            Assert.AreEqual(0, a.Counts[0]);
        }

        [Test] public void 공에_못_가거나_때를_놓치면_랠리가_끝난다()
        {
            var g = New();
            g.Press("left");
            for (int i = 0; i < 200; i++) g.Update(DT);
            g.Release("left");
            for (int i = 0; i < 4000 && g.Counts.Count == 0; i++) Step(g, 0, true);
            Assert.AreEqual(0, g.Counts[0]);
            Assert.AreEqual(RallyEnd.Missed, g.End);
            var late = New(9);
            for (int i = 0; i < 4000 && late.Counts.Count == 0; i++) Step(late, C.Window + 0.05);
            Assert.AreEqual(RallyEnd.Late, late.End);
        }

        [Test] public void 상대는_내가_갈_수_있는_곳으로만_보낸다()
        {
            for (uint s = 0; s < 40; s++)
            {
                var g = New(s);
                RallyBall was = null;
                for (int i = 0; i < 30000 && !g.Done; i++)
                {
                    if (g.Phase == RallyGame.Phases.Coming && g.Ball != was)
                    {
                        was = g.Ball;
                        Assert.Less((Math.Abs(was.X - g.PlayerX) - C.Reach) / C.MoveSpeed, was.Arrive - C.SwingDelay - 0.25, "사람이 보고 움직일 틈");
                        Assert.Less(Math.Abs(was.X), C.MoveRoom);
                    }
                    Step(g, (i / 500 % 3 - 1) * 0.06);
                }
                Assert.IsTrue(g.Done);
            }
        }

        [Test] public void 공은_그물을_넘어_코트_안에_한_번_튀고_치기_좋은_높이로_온다()
        {
            var g = New(5);
            RallyBall was = null;
            int seen = 0;
            for (int i = 0; i < 30000 && !g.Done; i++)
            {
                if (g.Ball != null && g.Ball != was)
                {
                    was = g.Ball; seen++;
                    var p = was.Path;
                    int net = Enumerable.Range(1, p.Z.Count - 1).First(k => p.Z[k - 1] * p.Z[k] <= 0);
                    Assert.Greater(p.Y[net], C.NetHeight + 0.1, "그물");
                    Assert.Less(Math.Abs(p.Contacts[0].Z), C.HalfLength, "튄 자리");
                    Assert.AreEqual(C.ContactHeight, p.At(was.Arrive).y, 0.15, "치는 높이");
                }
                Step(g);
            }
            Assert.Greater(seen, 20);
        }

        [Test] public void 빨리_치든_늦게_치든_공은_있던_자리에서_이어진다()
        {
            foreach (double off in new[] { -0.11, -0.05, 0, 0.05, 0.11 })
            {
                var g = New(4);
                (double x, double y, double z) was = default;
                for (int i = 0; i < 4000 && g.Phase != RallyGame.Phases.Going; i++) { if (g.Phase == RallyGame.Phases.Coming) was = g.Ball.Path.At(g.PhaseTime); Step(g, off); }
                var now = g.Ball.Path.At(0);
                Assert.AreEqual(was.x, now.x, 0.05); Assert.AreEqual(was.y, now.y, 0.08); Assert.AreEqual(was.z, now.z, 0.15);
                if (off != 0) Assert.AreEqual(Math.Sign(-off), Math.Sign(now.z + C.PlayerLine), "빨리 치면 앞, 늦게 치면 뒤");
            }
        }

        [Test] public void 구석으로_보내면_다음_공이_느려진다()
        {
            double Next(double off)
            {
                var g = New(3);
                int hits = 0;
                for (int i = 0; i < 8000; i++)
                {
                    Step(g, off);
                    if (g.Hits > hits) hits = g.Hits;
                    if (hits == 1 && g.Phase == RallyGame.Phases.Coming) return g.Ball.Arrive;
                }
                throw new Exception("랠리가 이어지지 않음");
            }
            Assert.Greater(Next(0.07), Next(0) + 0.05);
        }

        [Test] public void 같은_시드_같은_입력이면_같다()
        {
            string Play() { var g = New(12); int k = 0; while (!g.Done && k++ < 40000) Step(g, (k / 400 % 5 - 2) * 0.05); return $"{g.Points} {string.Join(",", g.Counts)} {g.Time:R}"; }
            Assert.AreEqual(Play(), Play());
        }

        [Test] public void 처음이면_어렵고_익숙해지면_오래_이어진다()
        {
            double Mean(double sd)
            {
                var r = new Random(8); double sum = 0;
                for (uint s = 0; s < 30; s++)
                {
                    var g = New(s); RallyBall was = null; double off = 0, aside = 0; int k = 0;
                    double N(double q) => q * (r.NextDouble() + r.NextDouble() + r.NextDouble() - 1.5) * 2;
                    while (!g.Done && k++ < 60000) { if (g.Ball != was) { was = g.Ball; off = N(sd); aside = N(sd * 7); } Step(g, off, g.Phase == RallyGame.Phases.Coming && g.PhaseTime < 0.3, aside); }
                    sum += g.Points;
                }
                return sum / 30;
            }
            Assert.That(Mean(0.085), Is.InRange(12, 30), "처음");
            Assert.That(Mean(0.05), Is.InRange(32, 49), "익숙해진 뒤");
        }

        [Test] public void 등급은_점수로()
        {
            Assert.AreEqual(50, C.MaxPoints);
            Assert.AreEqual(Grade.Perfect, C.GradeFor(C.GradePerfect));
            Assert.AreEqual(Grade.Great, C.GradeFor(C.GradePerfect - 1));
            Assert.AreEqual(Grade.Good, C.GradeFor(C.GradeGreat - 1));
            Assert.AreEqual(Grade.Bad, C.GradeFor(C.GradeGood - 1));
        }
    }
}
