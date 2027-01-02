// 본편 테니스: 받아치기 (중학생 · 고등학생 체력 행동에서 고른다).
//   ← → 로 움직여 공을 따라가고, 공이 라켓에 올 때 Space 로 친다. 빨리 치면 왼쪽, 늦게 치면 오른쪽으로 간다.
//   이어서 받아칠수록 한 번에 얻는 점수가 커진다 (1 · 2 · 3 · 4점). 네 번 받아치면 그 랠리를 이긴다.
//   구석으로 보내면 상대가 겨우 받아서 다음 공이 느려진다.
using System;
using System.Collections.Generic;
using System.Linq;

namespace LifeRpg.Core
{
    public enum RallyEnd { Win, Missed, Out, Late }

    public sealed class RallyConfig
    {
        public int Rallies = 5, Returns = 4;
        // 코트 (m): 가운데가 원점, 내 쪽이 −Z
        public double HalfLength = 8.5, HalfWidth = 3.8, NetHeight = 0.95, NetClear = 0.2, PlayerLine = 7.6, RivalLine = 7.8;
        public double MoveSpeed = 5.0, MoveRoom = 4.4, Reach = 1.35;
        /// <summary>상대가 치고 땅에 튕기기까지 (초). 이어질수록 Faster 배, 상대가 겨우 받았으면 Stretched 배</summary>
        public double FlightSeconds = 1.0, Faster = 0.96, Stretched = 1.16, PracticeSlow = 1.15, BounceAt = 4.4;
        public double ServeSeconds = 0.9, ResetSeconds = 1.3, BackSeconds = 1.05;
        /// <summary>공이 오는 자리: 가운데에서 이만큼까지</summary>
        public double WideMin = 0.7, WideMax = 2.7;
        public double SwingDelay = 0.1, SwingAgain = 0.45, Window = 0.16;
        /// <summary>가장 빨리 · 늦게 쳤을 때 옆으로 가는 만큼 (m). HalfWidth 보다 크면 아웃이 된다</summary>
        public double Spread = 4.3, StretchAt = 2.0;
        public double Gravity = 9.81, BounceUp = 0.74, BounceOn = 0.72, ContactHeight = 0.8;
        public int GradePerfect = 44, GradeGreat = 30, GradeGood = 13;
        public int MaxPoints => Rallies * Returns * (Returns + 1) / 2;
        public Grade GradeFor(int p) => p >= GradePerfect ? Grade.Perfect : p >= GradeGreat ? Grade.Great : p >= GradeGood ? Grade.Good : Grade.Bad;
    }

    /// <summary>한 번 친 공 (누가 쳤든). 코트 좌표: X 오른쪽, Z 상대 쪽</summary>
    public sealed class RallyBall
    {
        public BallPath Path = new();
        /// <summary>받는 사람 줄에 닿는 때와 자리</summary>
        public double Arrive, X;
        public bool FromRival;
    }

    public sealed class RallyGame : SportGame
    {
        /// <summary>Serve 상대가 준비 → Coming 공이 온다 → Going 내 공이 간다 → Over 랠리 끝 → Reset</summary>
        public enum Phases { Serve, Coming, Going, Over, Reset }

        public override string Kind => "rally";
        public override string Title => "받아치기";
        public override string Help => "← → 로 공을 따라가 Space로 받아쳐요";

        public readonly RallyConfig Config;
        public override int Rounds => Config.Rallies;
        public Phases Phase { get; private set; }
        public double PlayerX { get; private set; }
        public double RivalX { get; private set; }
        /// <summary>상대가 움직여 가는 곳</summary>
        public double RivalGoal { get; private set; }
        public int Moving { get; private set; }
        public RallyBall Ball { get; private set; }
        /// <summary>이번 랠리에서 받아친 횟수</summary>
        public int Hits { get; private set; }
        public readonly List<int> Counts = new();
        public RallyEnd End { get; private set; }
        public int Points { get; private set; }
        /// <summary>휘두르고 지난 시간 (안 휘둘렀으면 −1)</summary>
        public double SwingTime { get; private set; } = -1;
        /// <summary>방금 친 공이 어긋난 시간 (−: 빨리)</summary>
        public double Off { get; private set; }
        /// <summary>방금 공을 친 자리 (앞뒤). 몸이 그쪽으로 한 걸음 옮겨 친다</summary>
        public double HitZ { get; private set; }
        /// <summary>휘두르는 동안: 라켓이 지나갈 때 공이 있을 앞뒤 자리 (못 맞히면 내 자리 줄)</summary>
        public double MeetZ => pending && Ball != null && Math.Abs(planned) <= Config.Window ? Ball.Path.At(Ball.Arrive + planned).z : Phase == Phases.Going ? HitZ : -Config.PlayerLine;
        public bool RivalStretched { get; private set; }
        readonly Rng rng;
        bool left, right, pending;
        double planned;

        public RallyGame(Rng rng = null, RallyConfig config = null)
        {
            Config = config ?? SportsConfig.Current?.Tennis ?? new RallyConfig();
            this.rng = rng ?? JsRandom.FromSystem();
        }

        static int Sum(int n) => n * (n + 1) / 2;
        public override double Ratio => (double)Points / Config.MaxPoints;
        public override Grade Grade => Config.GradeFor(Points);

        public override void Update(double dt)
        {
            base.Update(dt);
            if (Done) return;
            PhaseTime += dt;
            if (SwingTime >= 0 && (SwingTime += dt) > Config.SwingAgain) SwingTime = -1;
            Moving = (right ? 1 : 0) - (left ? 1 : 0);
            if (Phase != Phases.Over) PlayerX = Clamp(PlayerX + Moving * Config.MoveSpeed * dt, -Config.MoveRoom, Config.MoveRoom);
            RivalX += Clamp(RivalGoal - RivalX, -5.5 * dt, 5.5 * dt);
            switch (Phase)
            {
                case Phases.Serve:
                    if (PhaseTime < Config.ServeSeconds) break;
                    RivalHits(Config.FlightSeconds * (IsPractice ? Config.PracticeSlow : 1.06), true);
                    break;
                case Phases.Coming:
                    if (pending && SwingTime < 0) pending = false;
                    // 라켓이 공 자리를 지나는 순간에 가린다
                    if (pending && SwingTime >= Config.SwingDelay)
                    {
                        pending = false;
                        if (Math.Abs(planned) <= Config.Window && Math.Abs(PlayerX - Ball.X) <= Config.Reach) { Return(planned); break; }
                    }
                    if (PhaseTime > Ball.Arrive + Config.Window + 0.02) Finish(Math.Abs(PlayerX - Ball.X) > Config.Reach ? RallyEnd.Missed : RallyEnd.Late);
                    break;
                case Phases.Going:
                    if (PhaseTime < Ball.Arrive) break;
                    if (Math.Abs(Ball.X) > Config.HalfWidth) { Finish(RallyEnd.Out); break; }
                    if (Hits >= Config.Returns) { Finish(RallyEnd.Win); break; }
                    RivalX = Ball.X;
                    RivalHits(Config.FlightSeconds * Math.Pow(Config.Faster, Hits) * (RivalStretched ? Config.Stretched : 1) * (IsPractice ? Config.PracticeSlow : 1), false);
                    break;
                case Phases.Over:
                    if (PhaseTime < 1.2) break;
                    if (LastRound) Done = true; else { RivalGoal = 0; Enter(Phases.Reset); }
                    break;
                case Phases.Reset:
                    PlayerX -= Clamp(PlayerX, -4 * dt, 4 * dt) * (Moving == 0 ? 1 : 0);
                    if (PhaseTime < Config.ResetSeconds) break;
                    Round++;
                    Hits = 0;
                    RivalStretched = false;
                    Ball = null;
                    Enter(Phases.Serve);
                    break;
            }
        }

        public override void Press(string key)
        {
            if (key == "left") left = true;
            else if (key == "right") right = true;
            else if (key == "space" && !Done && Phase == Phases.Coming && SwingTime < 0)
            {
                SwingTime = 0;
                pending = true;
                planned = PhaseTime + Config.SwingDelay - Ball.Arrive;
            }
        }

        public override void Release(string key)
        {
            if (key == "left") left = false;
            else if (key == "right") right = false;
        }

        /// <summary>상대가 친다: 내가 갈 수 있는 곳으로만 보낸다</summary>
        void RivalHits(double flight, bool serve)
        {
            double side = PlayerX > 0.4 ? -1 : PlayerX < -0.4 ? 1 : rng() < 0.5 ? -1 : 1;
            if (rng() < 0.25) side = -side;   // 가끔은 같은 쪽으로
            double x = side * Range(rng, Config.WideMin, serve ? Config.WideMin + 0.8 : Config.WideMax);
            double room = Config.MoveSpeed * flight * 0.75;
            x = Clamp(x, PlayerX - room, PlayerX + room);
            Ball = Fly(RivalX, Config.ContactHeight, Config.RivalLine, x, -Config.PlayerLine, -Config.BounceAt, flight, true);
            RivalGoal = 0;
            Enter(Phases.Coming);
        }

        void Return(double off)
        {
            Off = off;
            Hits++;
            double x = PlayerX * 0.1 + off / Config.Window * Config.Spread;
            RivalStretched = Math.Abs(x - RivalX) >= Config.StretchAt;
            var (bx, by, bz) = Ball.Path.At(PhaseTime);   // 공이 지금 있는 바로 그 자리에서
            HitZ = bz;
            Ball = Fly(bx, by, bz, x, Config.RivalLine, Config.BounceAt + 0.4, Config.BackSeconds * 0.9, false);
            // 마지막 공은 상대가 못 따라간다
            RivalGoal = Hits >= Config.Returns ? Clamp(x - (x >= RivalX ? 1 : -1) * 2.2, -4.5, 4.5) : Clamp(x, -Config.HalfWidth, Config.HalfWidth);
            Enter(Phases.Going);
        }

        /// <summary>포물선 → 한 번 튕김 → 받는 사람 줄을 지나 조금 더</summary>
        RallyBall Fly(double x0, double y0, double z0, double x1, double z1, double bounceZ, double flight, bool rival)
        {
            var b = new RallyBall { X = x1, FromRival = rival };
            double g = Config.Gravity, h = Config.ContactHeight;
            // 그물 위를 넉넉히 넘을 때까지 조금씩 높이 (천천히) 띄운다
            double At(double T) { double t = T * z0 / (z0 - bounceZ); return y0 + (0.05 - y0 + 0.5 * g * T * T) / T * t - 0.5 * g * t * t; }
            while (At(flight) < Config.NetHeight + Config.NetClear && flight < 2) flight += 0.02;
            double vz = (bounceZ - z0) / flight, vy = (0.05 - y0 + 0.5 * g * flight * flight) / flight;
            double vz2 = vz * Config.BounceOn, vy2 = (g * flight - vy) * Config.BounceUp;
            b.Arrive = flight + (z1 - bounceZ) / vz2;
            double vx = (x1 - x0) / b.Arrive, end = b.Arrive + 0.9, dt = b.Path.SampleStep;
            // 튕긴 뒤 받는 사람 줄에서 딱 치기 좋은 높이가 되게 둘째 포물선의 떨어지는 힘을 맞춘다
            double left = b.Arrive - flight, g2 = Math.Max(2, 2 * (vy2 * left - h + 0.05) / (left * left));
            for (int i = 0; i * dt <= end; i++)
            {
                double t = i * dt, u = t - flight;
                double y = u < 0 ? y0 + vy * t - 0.5 * g * t * t : 0.05 + vy2 * u - 0.5 * g2 * u * u;
                b.Path.Add(x0 + vx * t, Math.Max(0.05, y), u < 0 ? z0 + vz * t : bounceZ + vz2 * u);
            }
            b.Path.Contacts.Add(new BallContact { Kind = BallHit.Ground, Time = flight, Speed = g * flight - vy, X = x0 + vx * flight, Z = bounceZ });
            return b;
        }

        void Finish(RallyEnd end)
        {
            End = end;
            int good = end == RallyEnd.Out ? Hits - 1 : Hits;   // 밖으로 나간 공은 받아친 것으로 치지 않는다
            Counts.Add(good);
            if (!IsPractice) Points += Sum(good);
            Marks.Add(good >= Config.Returns ? SportMark.Best : good >= 2 ? SportMark.Good : good == 1 ? SportMark.Half : SportMark.Miss);
            Enter(Phases.Over);
        }

        /// <summary>이번 랠리에서 지금까지 얻은 점수</summary>
        public int RallyPoints => Sum(Hits);
        void Enter(Phases p) { Phase = p; PhaseTime = 0; }

        public static string Label(RallyEnd e, double off) => e switch
        {
            RallyEnd.Win => "랠리 승리!",
            RallyEnd.Out => off < 0 ? "아웃 · 조금 빨랐어요" : "아웃 · 조금 늦었어요",
            RallyEnd.Missed => "공에 닿지 못했어요",
            _ => "공을 놓쳤어요",
        };
    }
}
