using System;
using System.Linq;
using LifeRpg.Core;
using NUnit.Framework;

namespace LifeRpg.Tests
{
    /// <summary>야구 타격: 때맞춰 치면 멀리, 빠르면 왼쪽 · 늦으면 오른쪽, 어긋나면 파울 · 헛스윙</summary>
    public class BattingTests
    {
        const double DT = 1.0 / 120;
        BattingConfig C => SportsConfig.Current.Baseball;
        [SetUp] public void SetUp() => TestData.Load();
        BattingGame New(uint seed = 7) => new(JsRandom.Seeded(seed), C);

        /// <summary>공이 온 때에서 off 초 어긋나게 친다 (null 이면 안 친다)</summary>
        static Pitch Hit(BattingGame g, double? off)
        {
            for (int i = 0; i < 2000 && g.Phase != BattingGame.Phases.Flying; i++) g.Update(DT);
            var p = g.Current;
            while (g.Phase == BattingGame.Phases.Flying) { if (off != null && g.PhaseTime >= p.FlightTime - g.Config.SwingDelay + off) g.Press("space"); g.Update(DT); }
            while (g.Phase == BattingGame.Phases.After && !g.Done) g.Update(DT);
            return p;
        }

        [Test] public void 때맞춰_치면_홈런_조금_어긋나면_안타_더_어긋나면_파울_아니면_헛스윙()
        {
            Assert.AreEqual(BatOutcome.HomeRun, Hit(New(), 0).Outcome);
            foreach (int s in new[] { -1, 1 })
            {
                Assert.AreEqual(BatOutcome.Hit, Hit(New(), s * (C.HitWindow - 0.012)).Outcome);
                Assert.AreEqual(BatOutcome.Foul, Hit(New(), s * (C.HitWindow + C.FoulWindow) / 2).Outcome);
                Assert.AreEqual(BatOutcome.Whiff, Hit(New(), s * (C.FoulWindow + 0.03)).Outcome);
            }
            Assert.AreEqual(BatOutcome.Look, Hit(New(), null).Outcome);
        }

        [Test] public void 빠르면_왼쪽_늦으면_오른쪽으로_가고_잘_맞을수록_멀리_간다()
        {
            double X(double off) => Hit(New(), off).Path.X[^1];
            Assert.Less(X(-0.04), -2);
            Assert.Greater(X(0.04), 2);
            Assert.Greater(Hit(New(), 0).Carry, Hit(New(), 0.03).Carry);
            Assert.Greater(Hit(New(), 0.03).Carry, Hit(New(), 0.055).Carry);
        }

        [Test] public void 던지기_전에는_휘두를_수_없고_한_공에_한_번만_휘두른다()
        {
            var g = New();
            g.Press("space"); g.Update(DT);
            Assert.IsFalse(g.Current.Swung);
            for (int i = 0; i < 2000 && g.Phase != BattingGame.Phases.Flying; i++) g.Update(DT);
            g.Press("space");
            double off = g.Current.Off;
            for (int i = 0; i < 20; i++) g.Update(DT);
            g.Press("space");
            Assert.AreEqual(off, g.Current.Off);
        }

        [Test] public void 공의_빠르기가_섞여_나오고_같은_시드면_같다()
        {
            for (uint s = 0; s < 30; s++)
            {
                var g = New(s);
                var real = g.Pitches.Skip(1).ToList();
                Assert.AreEqual(3, real.Select(p => p.Name).Distinct().Count());
                Assert.IsTrue(real.All(p => p.FlightTime >= C.Fast - C.Jitter - 1e-9 && p.FlightTime <= C.Slow + C.Jitter + 1e-9));
                CollectionAssert.AreEqual(g.Pitches.Select(p => p.FlightTime), New(s).Pitches.Select(p => p.FlightTime));
            }
        }

        [Test] public void 던진_공은_손에서_나와_치는_자리로_온다()
        {
            var g = New();
            foreach (var p in g.Pitches)
            {
                var a = g.PitchAt(p, 0); var b = g.PitchAt(p, p.FlightTime);
                Assert.AreEqual(C.ReleaseHeight, a.y, 1e-9); Assert.AreEqual(C.Distance, a.z, 1e-9);
                Assert.AreEqual(C.ContactHeight, b.y, 1e-9); Assert.AreEqual(0, b.z, 1e-9);
            }
        }

        [Test] public void 연습은_세지_않고_다섯_공을_치면_끝난다()
        {
            var g = New();
            Hit(g, 0);
            Assert.AreEqual(0, g.Hits);
            double?[] off = { 0, 0.05, null, -0.1, -0.04 };
            foreach (var o in off) { Assert.IsFalse(g.Done); Hit(g, o); }
            Assert.IsTrue(g.Done);
            Assert.AreEqual(3, g.Hits);
            Assert.AreEqual(6, g.Marks.Count);
            Assert.AreEqual(Grade.Good, g.Grade);
            Assert.AreEqual(Grade.Perfect, C.GradeFor(5)); Assert.AreEqual(Grade.Great, C.GradeFor(4)); Assert.AreEqual(Grade.Bad, C.GradeFor(1));
        }

        [Test] public void 처음이면_어렵고_익숙해지면_잘_맞는다()
        {
            double Mean(double sd, double late)
            {
                var r = new Random(6); int hits = 0;
                for (uint s = 0; s < 60; s++) { var g = New(s); while (!g.Done) Hit(g, late + sd * (r.NextDouble() + r.NextDouble() + r.NextDouble() - 1.5) * 2); hits += g.Hits; }
                return hits / 60.0;
            }
            Assert.That(Mean(0.08, 0.03), Is.InRange(1.5, 3.5), "처음");
            Assert.That(Mean(0.045, 0), Is.InRange(3.4, 4.9), "익숙해진 뒤");
        }
    }
}
