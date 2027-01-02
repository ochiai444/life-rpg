// 본편 축구: 프리킥 (중학생 체력 행동).
//   ← → 로 찰 곳을 정하고, Space 를 꾹 눌러 힘을 모았다 떼면 찬다. 힘을 모으는 동안 ← → 를 누르면 그쪽으로 공이 휜다.
//   공은 중력 · 공기 저항 · 회전(휘는 힘)으로 날아가 땅 · 골대 · 그물 · 골키퍼와 부딪친다.
//   골키퍼는 골문 앞에서 좌우로 움직이다가, 차고 조금 뒤에 공이 올 자리로 몸을 날린다. 느린 공일수록 멀리까지 막는다.
using System;
using System.Collections.Generic;

namespace LifeRpg.Core
{
    public enum KickOutcome { Goal, PostGoal, Saved, Post, Wide, Over, Weak }

    public sealed class FreeKickConfig
    {
        public int Kicks = 5;
        public double ChargeSeconds = 1.5, MaxHoldSeconds = 2.6;
        // 찰 곳: 골대 가운데에서 좌우로 (m), 움직이는 빠르기 (m/s)
        public double AimMax = 2.9, AimSpeed = 2.6, CurlSpeed = 1.6;
        // 힘 0 → 1
        public double SpeedMin = 11, SpeedMax = 22, LiftMin = 4, LiftMax = 19.5;
        /// <summary>휘는 힘: 회전 1 일 때 옆으로 미는 가속 = Curl x 속도. 안쪽으로 저절로 감기는 만큼은 NaturalCurl</summary>
        public double Curl = 0.42, NaturalCurl = 0.25;
        // 차는 자리: 골대까지 거리, 좌우
        public double DistanceMin = 9.6, DistanceMax = 11.4, SideMax = 1.6, PracticeDistance = 10.2;
        // 골대
        public double GoalWidth = 4.6, GoalHeight = 2.1, PostRadius = 0.06, NetDepth = 1.0, FenceBehind = 3.2;
        public double BallRadius = 0.13;
        // 골키퍼
        public double KeeperSway = 0.55, KeeperSwaySeconds = 3.4, KeeperReact = 0.27, KeeperBody = 0.32, KeeperHigh = 2.0, KeeperLow = 1.35, KeeperMax = 1.75;
        /// <summary>몸을 날리는 빠르기: 첫 공 → 마지막 공. 연습은 KeeperPractice</summary>
        public double KeeperFirst = 3.0, KeeperLast = 4.0, KeeperPractice = 2.0;
        public double Gravity = 9.81, Drag = 0.008, Bounce = 0.58, Roll = 1.6, PostBounce = 0.62, Step = 0.002;
        /// <summary>떼고 나서 발이 공에 닿기까지</summary>
        public double StrikeSeconds = 0.18, ResetSeconds = 1.5;
        public int GradePerfect = 5, GradeGreat = 4, GradeGood = 2;

        public double SpeedFor(double p) => SpeedMin + (SpeedMax - SpeedMin) * p;
        public double LiftFor(double p) => LiftMin + (LiftMax - LiftMin) * p;
        public Grade GradeFor(int goals) => goals >= GradePerfect ? Grade.Perfect : goals >= GradeGreat ? Grade.Great : goals >= GradeGood ? Grade.Good : Grade.Bad;
    }

    /// <summary>한 번 찬 공. 원점은 공이 놓인 자리 바로 아래, Z = Distance 가 골라인, 골대 가운데는 X = GoalX</summary>
    public sealed class Kick
    {
        public BallPath Path = new();
        public KickOutcome Outcome;
        public double Power, Aim, Spin, Distance, GoalX;
        /// <summary>결과가 보이는 순간</summary>
        public double ResultTime;
        /// <summary>골키퍼: 선 자리, 몸을 날려 간 만큼(옆), 손이 가는 높이, 날리기 시작 · 공과 만나는 때</summary>
        public double KeeperX, DiveX, DiveY, DiveStart, DiveTime;
        public bool Made => Outcome is KickOutcome.Goal or KickOutcome.PostGoal;
    }

    public static class FreeKickSim
    {
        /// <param name="aim">골라인에서 노리는 곳 (골대 가운데 기준, m)</param>
        /// <param name="keeperX">차는 순간 골키퍼 자리 (골대 가운데 기준). keeper 가 false 면 골키퍼 없이</param>
        public static Kick Simulate(FreeKickConfig c, double distance, double goalX, double aim, double power, double spin, double keeperX, double diveSpeed, bool keeper = true)
        {
            var k = new Kick { Power = power, Aim = aim, Spin = spin, Distance = distance, GoalX = goalX, KeeperX = keeperX };
            double v = c.SpeedFor(power), lift = c.LiftFor(power) * Math.PI / 180, yaw = Math.Atan2(goalX + aim, distance);
            double vx = v * Math.Cos(lift) * Math.Sin(yaw), vz = v * Math.Cos(lift) * Math.Cos(yaw), vy = v * Math.Sin(lift);
            double x = 0, y = c.BallRadius, z = 0, r = c.BallRadius, half = c.GoalWidth / 2, H = c.GoalHeight, hit = r + c.PostRadius, postX = half + c.PostRadius, barY = H + c.PostRadius;
            double curl = (spin - c.NaturalCurl * aim / c.AimMax) * c.Curl;
            double keeperZ = distance - 0.45;
            var path = k.Path;
            path.Add(x, y, z);
            bool decided = false, inside = false, post = false, keeperDone = !keeper, saved = false;
            double lastPost = -1;
            int every = (int)Math.Round(path.SampleStep / c.Step), steps = (int)(5 / c.Step);
            path.SampleStep = every * c.Step;   // 그림과 소리가 어긋나지 않게
            k.DiveStart = c.KeeperReact;

            void Touch(BallHit kind, double t, double speed) => path.Contacts.Add(new BallContact { Kind = kind, Time = t, Speed = speed, X = x, Y = y, Z = z });
            void Decide(KickOutcome o, double t) { if (decided) return; decided = true; k.Outcome = o; k.ResultTime = t; }
            void Round(double dx, double dy, double dz, double t)   // 골대 기둥 · 가로대
            {
                double d2 = dx * dx + dy * dy + dz * dz;
                if (d2 >= hit * hit || d2 < 1e-12) return;
                double d = Math.Sqrt(d2), nx = dx / d, ny = dy / d, nz = dz / d, vn = vx * nx + vy * ny + vz * nz;
                x += nx * (hit - d); y += ny * (hit - d); z += nz * (hit - d);
                if (vn >= 0) return;
                vx -= (1 + c.PostBounce) * vn * nx; vy -= (1 + c.PostBounce) * vn * ny; vz -= (1 + c.PostBounce) * vn * nz;
                curl = 0;
                post = true;
                if (t - lastPost > 0.05) Touch(BallHit.Post, t, -vn);
                lastPost = t;
            }

            for (int i = 1; i <= steps; i++)
            {
                double t = i * c.Step, sp = Math.Sqrt(vx * vx + vy * vy + vz * vz), pz = z;
                bool ground = y <= r + 1e-6 && Math.Abs(vy) < 0.3;
                vy -= c.Gravity * c.Step;
                double drag = c.Drag * sp * c.Step;
                vx -= vx * drag; vy -= vy * drag; vz -= vz * drag;
                if (!saved && !inside && vz > 1) vx += curl * vz * c.Step * (ground ? 0.3 : 1);
                x += vx * c.Step; y += vy * c.Step; z += vz * c.Step;
                if (y < r)
                {
                    y = r;
                    if (vy < 0)
                    {
                        if (-vy > 0.7) { Touch(BallHit.Ground, t, -vy); vx *= 0.9; vz *= 0.9; }
                        vy = -vy * c.Bounce;
                        if (vy < 0.45) vy = 0;
                    }
                    double flat = Math.Sqrt(vx * vx + vz * vz), slow = Math.Max(0, flat - c.Roll * c.Step);
                    if (flat > 1e-9) { vx *= slow / flat; vz *= slow / flat; }
                }

                // 골키퍼: 공이 몸 앞을 지나는 순간, 그때까지 닿을 수 있는 곳이면 막는다
                if (!keeperDone && pz < keeperZ && z >= keeperZ)
                {
                    keeperDone = true;
                    double off = x - goalX - keeperX, room = Math.Min(c.KeeperMax, diveSpeed * Math.Max(0, t - c.KeeperReact)), far = Math.Abs(off);
                    k.DiveTime = t;
                    k.DiveX = Math.Sign(off) * Math.Min(Math.Max(0, far - c.KeeperBody * 0.5), room);
                    k.DiveY = y;
                    double top = c.KeeperHigh + (c.KeeperLow - c.KeeperHigh) * Math.Min(1, far / c.KeeperMax);
                    if (far <= c.KeeperBody + room && y - r <= top)
                    {
                        saved = true;
                        Touch(BallHit.Keeper, t, sp);
                        Decide(KickOutcome.Saved, t);
                        // 쳐 낸다: 온 쪽으로 튀고 옆으로 밀린다
                        vz = -vz * 0.28; vx = vx * 0.3 + Math.Sign(off == 0 ? 1 : off) * 2.6; vy = 1.6 + y * 0.6;
                    }
                }

                // 골대
                if (Math.Abs(z - distance) < 0.4)
                {
                    foreach (int s in new[] { -1, 1 }) if (y < barY) Round(x - (goalX + s * postX), 0, z - distance, t);
                    if (Math.Abs(x - goalX) < postX) Round(0, y - barY, z - distance, t);
                }
                double gx = x - goalX;
                if (!inside && pz < distance + r && z >= distance + r)
                {
                    if (Math.Abs(gx) < half && y < H) { inside = true; Decide(post ? KickOutcome.PostGoal : KickOutcome.Goal, t); }
                    else if (!saved) Decide(post ? KickOutcome.Post : Math.Abs(gx) >= half ? KickOutcome.Wide : KickOutcome.Over, t);
                }
                if (inside)
                {
                    // 그물: 뒤와 옆에서 멈춰 흘러내린다
                    bool net = false;
                    if (z > distance + c.NetDepth - r) { z = distance + c.NetDepth - r; if (vz > 0) { net = vz > 1; vz = -vz * 0.12; } vx *= 0.9; }
                    if (Math.Abs(gx) > half - r) { x = goalX + Math.Sign(gx) * (half - r); net |= Math.Abs(vx) > 1; vx = -vx * 0.15; }
                    if (y > H - r && vy > 0) { y = H - r; vy = 0; }
                    if (z < distance + r && vz < 0) vz = 0;
                    if (net) Touch(BallHit.Net, t, sp);
                }
                else if (z > distance + c.FenceBehind) { z = distance + c.FenceBehind; if (vz > 1) Touch(BallHit.Wall, t, vz); vz = -Math.Abs(vz) * 0.25; vx *= 0.6; }

                if (i % every == 0) path.Add(x, y, z);
                double rest = Math.Sqrt(vx * vx + vz * vz);
                if (!decided && z < distance && (rest < 0.4 && y <= r + 1e-6 || t > 3.4 || vz < 0)) Decide(post ? KickOutcome.Post : KickOutcome.Weak, t);
                if (decided && t > k.ResultTime + 1.1) break;
            }
            if (!decided) { k.Outcome = KickOutcome.Weak; k.ResultTime = path.Duration; }
            if (k.DiveTime <= 0) { k.DiveTime = Math.Max(k.DiveStart + 0.3, k.ResultTime); k.DiveX = 0; k.DiveY = 0.5; }
            return k;
        }
    }

    public sealed class FreeKickGame : SportGame
    {
        public enum Phases { Aim, Charging, Flight, Reset }

        public override string Kind => "freekick";
        public override string Title => "프리킥";
        public override string Help => "← → 로 방향, Space를 꾹 눌렀다 떼면 슛";

        public readonly FreeKickConfig Config;
        public override int Rounds => Config.Kicks;
        public Phases Phase { get; private set; }
        /// <summary>차는 자리마다: 골대까지 거리, 골대 가운데가 오른쪽으로 얼마나 있는지</summary>
        public readonly List<(double distance, double goalX)> Spots = new();
        readonly double swayPhase;
        public double Aim { get; private set; }
        public double Spin { get; private set; }
        public double Power { get; private set; }
        public double HoldTime { get; private set; }
        public Kick Current { get; private set; }
        public readonly List<Kick> Results = new();
        public int Goals { get; private set; }
        /// <summary>지금 날아가는 공의 결과가 나왔는지</summary>
        public bool Judged { get; private set; }
        public double Distance => Spots[Math.Min(Round, Spots.Count - 1)].distance;
        public double GoalX => Spots[Math.Min(Round, Spots.Count - 1)].goalX;
        public double DiveSpeed => IsPractice ? Config.KeeperPractice : Lerp(Config.KeeperFirst, Config.KeeperLast, Rounds < 2 ? 0 : (Round - 1) / (double)(Rounds - 1));
        /// <summary>골키퍼가 지금 서 있는 자리 (골대 가운데 기준)</summary>
        public double KeeperX { get; private set; }
        /// <summary>공이 발을 떠난 뒤 지난 시간 (아직 달려오는 중이면 −)</summary>
        public double BallTime => PhaseTime - Config.StrikeSeconds;
        bool left, right;

        public FreeKickGame(Rng rng = null, FreeKickConfig config = null)
        {
            Config = config ?? SportsConfig.Current?.Soccer ?? new FreeKickConfig();
            rng ??= JsRandom.FromSystem();
            Spots.Add((Config.PracticeDistance, 0));
            double was = 0;
            for (int i = 0; i < Config.Kicks; i++)
            {
                double s = Range(rng, -Config.SideMax, Config.SideMax);
                if (Math.Abs(s - was) < 0.5) s = was + (was > 0 ? -1 : 1) * 0.8;   // 앞 공과 다른 자리에서
                Spots.Add((Math.Round(Range(rng, Config.DistanceMin, Config.DistanceMax) * 10) / 10, was = Math.Round(s * 10) / 10));
            }
            swayPhase = rng() * Math.PI * 2;
            KeeperX = Sway();
        }

        double Sway() => Config.KeeperSway * Math.Sin(swayPhase + Time * 2 * Math.PI / Config.KeeperSwaySeconds);

        public override double Ratio => Rounds == 0 ? 0 : (double)Goals / Rounds;
        public override Grade Grade => Config.GradeFor(Goals);

        public override void Update(double dt)
        {
            base.Update(dt);
            if (Done) return;
            PhaseTime += dt;
            int dir = (right ? 1 : 0) - (left ? 1 : 0);
            if (Phase != Phases.Flight) KeeperX = Sway();
            switch (Phase)
            {
                case Phases.Aim: Aim = Clamp(Aim + dir * Config.AimSpeed * dt, -Config.AimMax, Config.AimMax); break;
                case Phases.Charging:
                    Spin = Clamp(Spin + dir * Config.CurlSpeed * dt, -1, 1);
                    HoldTime += dt;
                    Power = Math.Min(1, HoldTime / Config.ChargeSeconds);
                    if (HoldTime >= Config.MaxHoldSeconds) Shoot();
                    break;
                case Phases.Flight:
                    if (!Judged && BallTime >= Math.Min(Current.ResultTime, Current.Path.Duration)) Judge();
                    if (BallTime < Current.Path.Duration) break;
                    if (LastRound) Done = true; else Enter(Phases.Reset);
                    break;
                case Phases.Reset:
                    if (PhaseTime < Config.ResetSeconds) break;
                    Round++;
                    Aim = Spin = Power = 0;
                    Enter(Phases.Aim);
                    break;
            }
        }

        public override void Press(string key)
        {
            if (key == "left") left = true;
            else if (key == "right") right = true;
            else if (key == "space" && !Done && Phase == Phases.Aim) { HoldTime = Power = Spin = 0; Enter(Phases.Charging); }
        }

        public override void Release(string key)
        {
            if (key == "left") left = false;
            else if (key == "right") right = false;
            else if (key == "space" && Phase == Phases.Charging) Shoot();
        }

        void Shoot()
        {
            Current = FreeKickSim.Simulate(Config, Distance, GoalX, Aim, Power, Spin, KeeperX, DiveSpeed);
            Results.Add(Current);
            Judged = false;
            Enter(Phases.Flight);
        }

        /// <summary>공이 들어가거나 막힌 순간에 센다 (차자마자 결과가 보이지 않게)</summary>
        void Judge()
        {
            Judged = true;
            Marks.Add(Current.Made ? SportMark.Best : Current.Outcome is KickOutcome.Saved or KickOutcome.Post ? SportMark.Half : SportMark.Miss);
            if (!IsPractice && Current.Made) Goals++;
        }

        void Enter(Phases p) { Phase = p; PhaseTime = 0; }

        public static string Label(KickOutcome o) => o switch
        {
            KickOutcome.Goal => "골!",
            KickOutcome.PostGoal => "골대 맞고 골!",
            KickOutcome.Saved => "골키퍼가 막았어요",
            KickOutcome.Post => "골대를 맞혔어요",
            KickOutcome.Wide => "옆으로 빗나갔어요",
            KickOutcome.Over => "위로 넘어갔어요",
            _ => "힘이 약했어요",
        };
    }
}
