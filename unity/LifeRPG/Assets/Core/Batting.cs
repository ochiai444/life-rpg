// 본편 야구: 타격 (중학생 · 고등학생 체력 행동에서 고른다).
//   투수가 던진 공을 보고 Space 로 휘두른다. 공이 몸 앞에 오는 순간에 방망이가 지나가면 잘 맞는다.
//   빠르면 왼쪽, 늦으면 오른쪽으로 가고, 많이 어긋나면 파울, 더 어긋나면 헛스윙. 공의 빠르기는 던질 때마다 다르다.
using System;
using System.Collections.Generic;

namespace LifeRpg.Core
{
    public enum BatOutcome { HomeRun, Hit, Foul, Whiff, Look }

    public sealed class BattingConfig
    {
        public int Pitches = 5;
        /// <summary>던지는 몸짓(보고 준비할 시간)과 다음 공까지</summary>
        public double WindupSeconds = 1.25, ResetSeconds = 1.0;
        // 공이 날아오는 시간 (초): 느린 공 · 보통 · 빠른 공, 그리고 조금씩 섞이는 차이
        public double Slow = 1.25, Normal = 1.02, Fast = 0.84, Jitter = 0.04, Practice = 1.2;
        public double Distance = 11.2, ReleaseHeight = 1.5, ContactHeight = 0.85;
        /// <summary>누르고 방망이가 공 자리에 오기까지</summary>
        public double SwingDelay = 0.11;
        // 어긋난 시간 (초): 이 안이면 잘 맞음 · 파울. 그 밖은 헛스윙
        public double HitWindow = 0.065, FoulWindow = 0.13;
        public double SpeedMin = 19, SpeedMax = 31, LiftMin = 11, LiftMax = 31, SprayAngle = 36;
        public double HomeRun = 45;   // 이만큼 날아가면 홈런 (m)
        public double Gravity = 9.81, Drag = 0.0062, Bounce = 0.45, Step = 0.002;
        public double WallDistance = 17.45, WallHeight = 1.6;
        public int GradePerfect = 5, GradeGreat = 4, GradeGood = 2;
        public Grade GradeFor(int hits) => hits >= GradePerfect ? Grade.Perfect : hits >= GradeGreat ? Grade.Great : hits >= GradeGood ? Grade.Good : Grade.Bad;
    }

    /// <summary>공 하나. 원점은 공을 치는 자리 바로 아래, Z 앞이 투수 쪽</summary>
    public sealed class Pitch
    {
        public double FlightTime;
        public string Name;
        /// <summary>날아온 길은 계산식 (PitchAt), 맞은 뒤의 길은 Path (안 맞으면 null)</summary>
        public BallPath Path;
        public BatOutcome Outcome;
        /// <summary>방망이가 지난 때 − 공이 온 때 (초). − 가 빠름</summary>
        public double Off;
        public bool Swung;
        /// <summary>땅에 처음 닿은 곳까지 (m)</summary>
        public double Carry;
        public bool Made => Outcome is BatOutcome.HomeRun or BatOutcome.Hit;
    }

    public sealed class BattingGame : SportGame
    {
        /// <summary>Windup 투수가 몸을 푼다 → Flying 공이 온다 → After 결과 → Reset 다음 공</summary>
        public enum Phases { Windup, Flying, After, Reset }

        public override string Kind => "batting";
        public override string Title => "타격";
        public override string Help => "공이 몸 앞에 올 때 Space로 휘둘러요";

        public readonly BattingConfig Config;
        public override int Rounds => Config.Pitches;
        public readonly List<Pitch> Pitches = new();
        public Phases Phase { get; private set; }
        public Pitch Current => Pitches[Math.Min(Round, Pitches.Count - 1)];
        public int Hits { get; private set; }
        /// <summary>휘두르기 시작하고 지난 시간 (안 휘둘렀으면 −1)</summary>
        public double SwingTime { get; private set; } = -1;
        readonly List<double> lift = new();
        double afterFor;

        public BattingGame(Rng rng = null, BattingConfig config = null)
        {
            Config = config ?? SportsConfig.Current?.Baseball ?? new BattingConfig();
            rng ??= JsRandom.FromSystem();
            Pitches.Add(new Pitch { FlightTime = Config.Practice, Name = "느린 공" });
            lift.Add(0);
            // 세 빠르기가 한 번씩은 나오고, 나머지는 섞는다
            var kinds = new List<int> { 0, 1, 2 };
            while (kinds.Count < Config.Pitches) kinds.Add((int)Math.Floor(rng() * 3));
            kinds = Minigames.Shuffle(kinds, rng);
            for (int i = 0; i < Config.Pitches; i++)
            {
                double t = kinds[i] switch { 0 => Config.Slow, 1 => Config.Normal, _ => Config.Fast };
                Pitches.Add(new Pitch { FlightTime = t + Range(rng, -Config.Jitter, Config.Jitter), Name = kinds[i] switch { 0 => "느린 공", 1 => "보통 공", _ => "빠른 공" } });
                lift.Add(Range(rng, -3, 3));
            }
        }

        public override double Ratio => Rounds == 0 ? 0 : (double)Hits / Rounds;
        public override Grade Grade => Config.GradeFor(Hits);

        /// <summary>던진 공의 자리: t 초 뒤 (공을 치는 자리를 지나 뒤로도 이어진다)</summary>
        public (double x, double y, double z) PitchAt(Pitch p, double t)
        {
            const double g = 3;   // 던진 공은 덜 떨어져 보이게
            double T = p.FlightTime, vy = (Config.ContactHeight - Config.ReleaseHeight + 0.5 * g * T * T) / T;
            return (-0.35 * (1 - t / T), Math.Max(0.06, Config.ReleaseHeight + vy * t - 0.5 * g * t * t), Config.Distance * (1 - t / T));
        }

        public override void Update(double dt)
        {
            base.Update(dt);
            if (Done) return;
            PhaseTime += dt;
            if (SwingTime >= 0) SwingTime += dt;
            switch (Phase)
            {
                case Phases.Windup:
                    if (PhaseTime >= Config.WindupSeconds) { double over = PhaseTime - Config.WindupSeconds; Enter(Phases.Flying); PhaseTime = over; }
                    break;
                case Phases.Flying:
                {
                    var p = Current;
                    bool touch = p.Swung && Math.Abs(p.Off) <= Config.FoulWindow;
                    // 맞는 공은 방망이가 지나는 때, 안 맞는 공은 뒤로 지나간 다음에 결과가 난다
                    double end = touch ? p.FlightTime + p.Off : p.FlightTime + 0.28;
                    if (PhaseTime >= end) Settle(touch);
                    break;
                }
                case Phases.After:
                    if (PhaseTime < afterFor) break;
                    if (LastRound) Done = true; else Enter(Phases.Reset);
                    break;
                case Phases.Reset:
                    if (PhaseTime < Config.ResetSeconds) break;
                    Round++;
                    SwingTime = -1;
                    Enter(Phases.Windup);
                    break;
            }
        }

        public override void Press(string key)
        {
            if (key != "space" || Done || Phase != Phases.Flying || Current.Swung) return;
            Current.Swung = true;
            Current.Off = PhaseTime + Config.SwingDelay - Current.FlightTime;
            SwingTime = 0;
        }

        void Settle(bool touch)
        {
            var p = Current;
            if (!p.Swung) p.Outcome = BatOutcome.Look;
            else if (!touch) p.Outcome = BatOutcome.Whiff;
            else Strike(Config, p, lift[Round]);
            Marks.Add(p.Outcome switch { BatOutcome.HomeRun => SportMark.Best, BatOutcome.Hit => SportMark.Good, BatOutcome.Foul => SportMark.Half, _ => SportMark.Miss });
            if (!IsPractice && p.Made) Hits++;
            afterFor = p.Path == null ? 1.0 : p.Outcome == BatOutcome.Foul ? 1.7 : Math.Min(p.Path.Duration, 4.2) + 0.3;
            Enter(Phases.After);
        }

        /// <summary>맞은 공이 날아가는 길: 어긋난 만큼 옆으로, 정확할수록 빠르고 높이</summary>
        public static void Strike(BattingConfig c, Pitch p, double liftNoise)
        {
            double off = Math.Abs(p.Off), side = p.Off < 0 ? -1 : 1, v, lift, yaw;
            bool foul = off > c.HitWindow;
            if (foul)
            {
                double u = (off - c.HitWindow) / Math.Max(1e-9, c.FoulWindow - c.HitWindow);
                (v, lift, yaw) = (Lerp(17, 12, u), Lerp(28, 52, u), side * Lerp(54, 82, u));
            }
            else
            {
                double q = 1 - off / c.HitWindow;
                (v, lift, yaw) = (Lerp(c.SpeedMin, c.SpeedMax, q), Lerp(c.LiftMin, c.LiftMax, q) + liftNoise, side * (1 - q) * c.SprayAngle);
            }
            double a = lift * Math.PI / 180, b = yaw * Math.PI / 180;
            double vx = v * Math.Cos(a) * Math.Sin(b), vz = v * Math.Cos(a) * Math.Cos(b), vy = v * Math.Sin(a);
            double x = 0, y = c.ContactHeight, z = 0;
            p.Path = new BallPath();
            p.Path.Add(x, y, z);
            p.Carry = -1;
            bool wall = false;
            int every = (int)Math.Round(p.Path.SampleStep / c.Step);
            p.Path.SampleStep = every * c.Step;
            for (int i = 1; i * c.Step < 9; i++)
            {
                double sp = Math.Sqrt(vx * vx + vy * vy + vz * vz), d = c.Drag * sp * c.Step, t = i * c.Step, pz = z;
                vx -= vx * d; vy -= (vy * c.Drag * sp + c.Gravity) * c.Step; vz -= vz * d;
                x += vx * c.Step; y += vy * c.Step; z += vz * c.Step;
                if (!wall && pz < c.WallDistance && z >= c.WallDistance)
                {
                    wall = true;   // 낮은 공은 운동장 담장에 튕긴다
                    if (y < c.WallHeight) { z = c.WallDistance; p.Path.Contacts.Add(new BallContact { Kind = BallHit.Wall, Time = t, Speed = vz, X = x, Y = y, Z = z }); vz = -vz * 0.35; vx *= 0.6; if (p.Carry < 0) p.Carry = Math.Sqrt(x * x + z * z); }
                }
                if (y < 0.06 && vy < 0)
                {
                    y = 0.06;
                    if (p.Carry < 0) p.Carry = Math.Sqrt(x * x + z * z);
                    if (-vy > 0.8) p.Path.Contacts.Add(new BallContact { Kind = BallHit.Ground, Time = t, Speed = -vy, X = x, Y = y, Z = z });
                    vy = -vy * c.Bounce; vx *= 0.78; vz *= 0.78;
                    if (vy < 0.5) vy = 0;
                }
                if (i % every == 0) p.Path.Add(x, y, z);
                if (y <= 0.061 && vx * vx + vz * vz < 0.5) break;
            }
            if (p.Carry < 0) p.Carry = Math.Sqrt(x * x + z * z);
            p.Outcome = foul ? BatOutcome.Foul : p.Carry >= c.HomeRun ? BatOutcome.HomeRun : BatOutcome.Hit;
        }

        void Enter(Phases p) { Phase = p; PhaseTime = 0; }

        public static string Label(Pitch p) => p.Outcome switch
        {
            BatOutcome.HomeRun => $"홈런! {Math.Round(p.Carry)}m",
            BatOutcome.Hit => $"안타! {Math.Round(p.Carry)}m",
            BatOutcome.Foul => p.Off < 0 ? "파울 · 조금 빨랐어요" : "파울 · 조금 늦었어요",
            BatOutcome.Whiff => p.Off < 0 ? "헛스윙 · 너무 빨랐어요" : "헛스윙 · 너무 늦었어요",
            _ => "공이 지나갔어요",
        };
    }
}
