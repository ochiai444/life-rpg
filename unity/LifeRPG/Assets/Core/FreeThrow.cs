// 본편 농구 미니게임: 자유투 (Unity 본편 전용. 시즌 모드는 PowerGame 그대로).
//   Space 를 누르는 동안 힘이 차고(무릎을 굽힌다), 떼면 그 힘으로 공을 던진다. 초록 칸 · 바늘 같은 표시는 없다.
//   공의 궤적과 판정은 여기서 계산한다: 힘 → 공 속도, 고정 각도로 던져 중력 · 림 · 백보드 · 그물 · 바닥과 부딪친다.
//   같은 설정 · 같은 시드 · 같은 입력(누른 프레임, 뗀 프레임)이면 결과가 늘 같다 (double, 고정 간격 적분).
//   연습 공 1개 다음 5개를 던지고, 던질 때마다 거리가 조금씩 바뀐다. 들어간 개수로 등급: 5 PERFECT · 4 GREAT · 2~3 GOOD · 0~1 BAD.
// 숫자는 모두 Assets/Resources/Data/freethrow.json (FreeThrowConfig) 에 모여 있다.
using System;
using System.Collections.Generic;

namespace LifeRpg.Core
{
    /// <summary>던진 힘이 어땠는지 (힘 게이지에 남기는 말): 짧음 · 들어감 · 넘어감</summary>
    public enum ShotFeel { Short, In, Long }

    /// <summary>한 번 던진 공의 결과</summary>
    public enum ShotOutcome
    {
        /// <summary>림에 안 닿고 깨끗하게 들어감</summary>
        Clean,
        /// <summary>림(또는 백보드)에 맞고 들어감</summary>
        RimIn,
        /// <summary>림(또는 백보드)에 맞고 나옴</summary>
        RimOut,
        /// <summary>아무 데도 안 닿음: 짧음</summary>
        Short,
        /// <summary>아무 데도 안 닿음: 넘어감</summary>
        Long,
    }

    public enum ContactKind { Rim, Board, Net, Floor }

    /// <summary>공이 무언가에 닿은 순간 (화면에서 소리 · 그물 흔들림에 쓴다)</summary>
    public struct ShotContact
    {
        public double Time;
        public ContactKind Kind;
        /// <summary>부딪친 속도 (m/s, 소리 크기)</summary>
        public double Speed;
        /// <summary>닿은 자리 (던진 사람 발 기준 앞쪽 거리, 높이)</summary>
        public double X, Y;
    }

    /// <summary>자유투 설정: 힘이 차는 속도, 공 속도, 거리, 점수, 골대 치수, 물리 값</summary>
    public sealed class FreeThrowConfig
    {
        // 힘
        public double ChargeSeconds = 1.25;   // 힘이 0 → 최대까지 차는 시간 (초)
        public double MaxHoldSeconds = 2.5;   // 이만큼 누르고 있으면 저절로 던진다
        // 공
        public double SpeedMin = 5.6;         // 힘 0 일 때 공 속도 (m/s)
        public double SpeedMax = 8.8;         // 힘 최대일 때 공 속도
        public double LaunchAngle = 52;       // 던지는 각도 (도)
        public double ReleaseHeight = 2.05;   // 손을 떠나는 높이 (m)
        public double ReleaseForward = 0.3;   // 손을 떠나는 자리: 발보다 앞 (m)
        // 거리 (발 → 림 가운데, m)
        public double PracticeDistance = 4.2;
        public double DistanceMin = 3.6, DistanceMax = 5.2, DistanceStep = 0.1, MinChange = 0.2;
        public int Shots = 5;
        // 등급: 본 게임에서 들어간 개수가 이만큼 이상이면 (깨끗하게 · 림 맞고 모두 1개)
        public int GradePerfect = 5, GradeGreat = 4, GradeGood = 2;
        // 흐름
        public double ResetSeconds = 1.2;     // 공이 굴러 돌아오고 다음 자리로 옮기는 시간
        // 골대 (정식 규격)
        public double RimHeight = 3.05, RimRadius = 0.2286, RimTube = 0.01, BallRadius = 0.12;
        public double BoardOffset = 0.38;     // 림 가운데 → 백보드 앞면
        public double BoardBottom = 2.9, BoardTop = 3.95, BoardWidth = 1.8, NetLength = 0.42;
        // 물리
        public double Gravity = 9.81, RimBounce = 0.6, RimFriction = 0.85, BoardBounce = 0.55, FloorBounce = 0.65, FloorFriction = 0.8;
        public double NetDrag = 5.0, Step = 0.002, SampleStep = 1.0 / 120, MaxTime = 3.2;

        /// <summary>게임이 쓰는 설정 (본편 시작 때 freethrow.json 에서 읽는다. 비어 있으면 기본값)</summary>
        public static FreeThrowConfig Current { get; set; }

        public static FreeThrowConfig FromJson(string json)
        {
            var c = new FreeThrowConfig();
            var o = MiniJson.Parse(json);
            double N(object g, string k, double d) => J.Num(g, k, d);
            var charge = J.Get(o, "charge");
            c.ChargeSeconds = N(charge, "seconds", c.ChargeSeconds);
            c.MaxHoldSeconds = N(charge, "autoReleaseSeconds", c.MaxHoldSeconds);
            var ball = J.Get(o, "ball");
            c.SpeedMin = N(ball, "speedMin", c.SpeedMin);
            c.SpeedMax = N(ball, "speedMax", c.SpeedMax);
            c.LaunchAngle = N(ball, "angle", c.LaunchAngle);
            c.ReleaseHeight = N(ball, "releaseHeight", c.ReleaseHeight);
            c.ReleaseForward = N(ball, "releaseForward", c.ReleaseForward);
            var dist = J.Get(o, "distance");
            c.PracticeDistance = N(dist, "practice", c.PracticeDistance);
            c.DistanceMin = N(dist, "min", c.DistanceMin);
            c.DistanceMax = N(dist, "max", c.DistanceMax);
            c.DistanceStep = N(dist, "step", c.DistanceStep);
            c.MinChange = N(dist, "minChange", c.MinChange);
            c.Shots = J.Int(o, "shots", c.Shots);
            var grade = J.Get(o, "grade");
            c.GradePerfect = J.Int(grade, "perfect", c.GradePerfect);
            c.GradeGreat = J.Int(grade, "great", c.GradeGreat);
            c.GradeGood = J.Int(grade, "good", c.GradeGood);
            c.ResetSeconds = N(o, "resetSeconds", c.ResetSeconds);
            var hoop = J.Get(o, "hoop");
            c.RimHeight = N(hoop, "rimHeight", c.RimHeight);
            c.RimRadius = N(hoop, "rimRadius", c.RimRadius);
            c.RimTube = N(hoop, "rimTube", c.RimTube);
            c.BallRadius = N(hoop, "ballRadius", c.BallRadius);
            c.BoardOffset = N(hoop, "boardOffset", c.BoardOffset);
            c.BoardBottom = N(hoop, "boardBottom", c.BoardBottom);
            c.BoardTop = N(hoop, "boardTop", c.BoardTop);
            c.BoardWidth = N(hoop, "boardWidth", c.BoardWidth);
            c.NetLength = N(hoop, "netLength", c.NetLength);
            var ph = J.Get(o, "physics");
            c.Gravity = N(ph, "gravity", c.Gravity);
            c.RimBounce = N(ph, "rimBounce", c.RimBounce);
            c.RimFriction = N(ph, "rimFriction", c.RimFriction);
            c.BoardBounce = N(ph, "boardBounce", c.BoardBounce);
            c.FloorBounce = N(ph, "floorBounce", c.FloorBounce);
            c.FloorFriction = N(ph, "floorFriction", c.FloorFriction);
            c.NetDrag = N(ph, "netDrag", c.NetDrag);
            c.Step = N(ph, "step", c.Step);
            c.SampleStep = N(ph, "sampleStep", c.SampleStep);
            c.MaxTime = N(ph, "maxTime", c.MaxTime);
            return c;
        }

        public FreeThrowConfig Copy() => (FreeThrowConfig)MemberwiseClone();

        /// <summary>힘(0~1) → 공 속도</summary>
        public double SpeedFor(double power) => SpeedMin + (SpeedMax - SpeedMin) * Math.Max(0, Math.Min(1, power));

        /// <summary>들어간 개수 → 등급</summary>
        public Grade GradeFor(int made) => made >= GradePerfect ? Grade.Perfect : made >= GradeGreat ? Grade.Great : made >= GradeGood ? Grade.Good : Grade.Bad;
    }

    /// <summary>한 번 던진 공의 궤적 (던진 사람 발 기준 2D: X = 골대 쪽 앞 거리, Y = 높이)</summary>
    public sealed class ShotPath
    {
        public double Distance, Power;
        public ShotOutcome Outcome;
        public bool Made => Outcome == ShotOutcome.Clean || Outcome == ShotOutcome.RimIn;
        /// <summary>SampleStep 마다 공 가운데 자리</summary>
        public readonly List<double> X = new(), Y = new();
        public double SampleStep;
        public readonly List<ShotContact> Contacts = new();
        /// <summary>결과가 눈에 보이는 순간 (그물을 지남 · 림 높이 아래로 떨어짐)</summary>
        public double ResultTime;
        /// <summary>궤적 끝 (바닥에 거의 멈춤)</summary>
        public double Duration => (X.Count - 1) * SampleStep;

        /// <summary>t 초 뒤 공 자리 (샘플 사이는 선형 보간)</summary>
        public (double x, double y) At(double t)
        {
            if (X.Count == 0) return (0, 0);
            double f = t / SampleStep;
            if (f <= 0) return (X[0], Y[0]);
            int i = (int)Math.Floor(f);
            if (i >= X.Count - 1) return (X[X.Count - 1], Y[Y.Count - 1]);
            double u = f - i;
            return (X[i] + (X[i + 1] - X[i]) * u, Y[i] + (Y[i + 1] - Y[i]) * u);
        }
    }

    public static class FreeThrowSim
    {
        /// <summary>거리 distance(발 → 림 가운데) 에서 힘 power 로 던진 공을 끝까지 계산한다</summary>
        public static ShotPath Simulate(FreeThrowConfig c, double distance, double power)
        {
            var path = new ShotPath { Distance = distance, Power = power, SampleStep = c.SampleStep };
            double a = c.LaunchAngle * Math.PI / 180, v0 = c.SpeedFor(power);
            double x = c.ReleaseForward, y = c.ReleaseHeight, vx = v0 * Math.Cos(a), vy = v0 * Math.Sin(a);
            double r = c.BallRadius, H = c.RimHeight, rimF = distance - c.RimRadius, rimB = distance + c.RimRadius;
            double boardX = distance + c.BoardOffset, hit = r + c.RimTube;
            bool made = false, decided = false, below = false;
            int touches = 0;
            double madeT = -1, belowT = -1, belowX = 0, lastContact = -1, restT = -1;
            int steps = (int)Math.Round(c.MaxTime / c.Step), every = Math.Max(1, (int)Math.Round(c.SampleStep / c.Step));
            path.X.Add(x); path.Y.Add(y);
            double[] lastHit = { -1, -1, -1, -1 };   // 같은 곳에 계속 닿는 소리를 줄인다 (림 앞 · 림 뒤 · 보드 · 바닥)

            void Contact(ContactKind k, int slot, double t, double speed, double cx, double cy)
            {
                if (made && k == ContactKind.Rim) return;   // 그물 속에서 림 안쪽을 스친 것: 깨끗하게 들어간 공
                if (!made && k != ContactKind.Floor && k != ContactKind.Net) { touches++; lastContact = t; }
                if (t - lastHit[slot] < 0.05) { lastHit[slot] = t; return; }
                lastHit[slot] = t;
                path.Contacts.Add(new ShotContact { Time = t, Kind = k, Speed = speed, X = cx, Y = cy });
            }

            // 점(림 단면)과 공의 충돌
            bool Point(double px, double py, int slot, double t)
            {
                double dx = x - px, dy = y - py, d2 = dx * dx + dy * dy;
                if (d2 >= hit * hit || d2 < 1e-12) return false;
                double d = Math.Sqrt(d2), nx = dx / d, ny = dy / d;
                double vn = vx * nx + vy * ny;
                x = px + nx * hit; y = py + ny * hit;   // 겉면으로 밀어낸다
                if (vn >= 0) return false;
                double tx = -ny, ty = nx, vt = vx * tx + vy * ty;
                double vn2 = -vn * c.RimBounce, vt2 = vt * c.RimFriction;
                vx = nx * vn2 + tx * vt2; vy = ny * vn2 + ty * vt2;
                Contact(slot == 2 ? ContactKind.Board : ContactKind.Rim, slot, t, -vn, px, py);
                return true;
            }

            for (int i = 1; i <= steps; i++)
            {
                double t = i * c.Step, py0 = y;
                vy -= c.Gravity * c.Step;
                if (made && y < H && y > H - c.NetLength)
                {
                    // 그물: 속도를 줄이고 가운데로 모은다
                    double k = Math.Exp(-c.NetDrag * c.Step);
                    vx *= k; vy = vy * (0.5 + 0.5 * k);
                    vx += (distance - x) * 8 * c.Step;
                }
                x += vx * c.Step; y += vy * c.Step;

                Point(rimF, H, 0, t);
                Point(rimB, H, 1, t);
                // 백보드 앞면 (아래 · 위 모서리는 점으로)
                if (x + r > boardX && x < boardX + 0.05)
                {
                    if (y >= c.BoardBottom && y <= c.BoardTop)
                    {
                        if (vx > 0)
                        {
                            Contact(ContactKind.Board, 2, t, vx, boardX, y);
                            vx = -vx * c.BoardBounce; vy *= c.RimFriction;
                        }
                        x = boardX - r;
                    }
                    else if (!Point(boardX, c.BoardBottom, 2, t)) Point(boardX, c.BoardTop, 2, t);
                }
                // 들어감: 공 가운데가 림 사이를 위에서 아래로 지난다
                if (!made && !decided && py0 >= H && y < H && vy < 0 && Math.Abs(x - distance) < c.RimRadius)
                {
                    made = decided = true;
                    madeT = t;
                    path.Contacts.Add(new ShotContact { Time = t, Kind = ContactKind.Net, Speed = -vy, X = x, Y = y });
                }
                // 림 높이 아래로 떨어짐 (못 넣음): 림보다 공 하나 아래
                if (!decided && !below && vy < 0 && y < H - r * 2)
                {
                    below = true;
                    belowT = t;
                    belowX = x;
                }
                if (!decided && below && (Math.Abs(x - distance) > c.RimRadius + r * 2 || y < H - 0.6)) decided = true;
                // 바닥
                if (y < r)
                {
                    y = r;
                    if (vy < 0)
                    {
                        if (-vy > 0.6) Contact(ContactKind.Floor, 3, t, -vy, x, 0);
                        vy = -vy * c.FloorBounce;
                        vx *= c.FloorFriction;
                        if (vy < 0.4) vy = 0;
                    }
                }
                if (i % every == 0) { path.X.Add(x); path.Y.Add(y); }
                if (decided && y <= r + 1e-9 && vy == 0 && Math.Abs(vx) < 0.6)
                {
                    if (restT < 0) restT = t;
                    if (t - restT > 0.25) break;
                }
            }

            if (made) path.Outcome = touches == 0 ? ShotOutcome.Clean : ShotOutcome.RimIn;
            else if (touches > 0) path.Outcome = ShotOutcome.RimOut;
            else path.Outcome = below && belowX < distance ? ShotOutcome.Short : below ? ShotOutcome.Long : ShotOutcome.Short;
            path.ResultTime = made ? madeT : belowT >= 0 ? Math.Max(belowT, lastContact) : path.Duration;
            return path;
        }

        /// <summary>
        /// 던진 힘이 짧았는지 · 알맞았는지 · 셌는지. 들어갔으면 들어감, 안 닿았으면 그 방향,
        /// 림 맞고 나왔으면 림 가운데를 지나는 힘보다 약했는지 셌는지로 나눈다. (판정은 그대로, 게이지에 남기는 말만)
        /// </summary>
        public static ShotFeel Feel(FreeThrowConfig c, ShotPath s) => s.Outcome switch
        {
            ShotOutcome.Clean or ShotOutcome.RimIn => ShotFeel.In,
            ShotOutcome.Short => ShotFeel.Short,
            ShotOutcome.Long => ShotFeel.Long,
            _ => s.Power < IdealPower(c, s.Distance) ? ShotFeel.Short : ShotFeel.Long,
        };

        public static string Label(ShotFeel f) => f switch { ShotFeel.Short => "짧음", ShotFeel.In => "들어감", _ => "넘어감" };

        /// <summary>림 가운데를 지나는 힘 (테스트 · 데모용. 게임 화면에는 보이지 않는다)</summary>
        public static double IdealPower(FreeThrowConfig c, double distance)
        {
            double a = c.LaunchAngle * Math.PI / 180, dx = distance - c.ReleaseForward, dy = c.RimHeight - c.ReleaseHeight;
            double den = 2 * Math.Cos(a) * Math.Cos(a) * (dx * Math.Tan(a) - dy);
            if (den <= 0) return 1;
            double v = Math.Sqrt(c.Gravity * dx * dx / den);
            return (v - c.SpeedMin) / (c.SpeedMax - c.SpeedMin);
        }
    }

    /// <summary>
    /// 자유투 미니게임 규칙: 연습 1개 + 본 게임 5개. Space 를 누르는 동안 힘이 차고 떼면 던진다.
    /// 화면은 Phase · Power · Current(궤적) · PhaseTime 을 읽어 공과 몸을 움직인다.
    /// </summary>
    public class FreeThrowGame : Minigame
    {
        public enum Phases { Ready, Charging, Flight, Reset }

        public override string Kind => "freethrow";
        public override string Title => "자유투";
        public override string Help => "Space를 누르면 무릎을 굽히며 힘을 모으고, 떼면 던져요";

        public readonly FreeThrowConfig Config;
        /// <summary>던질 자리: [0] 연습, [1..Shots] 본 게임</summary>
        public readonly List<double> Distances = new();
        public readonly List<ShotPath> Results = new();
        public Phases Phase { get; private set; } = Phases.Ready;
        /// <summary>지금 던지는(던진) 공 번호: 0 = 연습</summary>
        public int Shot { get; private set; }
        public bool IsPractice => Shot == 0;
        public double Distance => Distances[Math.Min(Shot, Distances.Count - 1)];
        public double Power { get; private set; }
        public double HoldTime { get; private set; }
        public double PhaseTime { get; private set; }
        public bool Holding => Phase == Phases.Charging;
        /// <summary>날아가는 중인(방금 던진) 공</summary>
        public ShotPath Current { get; private set; }
        /// <summary>본 게임에서 들어간 개수</summary>
        public int Made { get; private set; }

        public FreeThrowGame(Rng rng = null, FreeThrowConfig config = null)
        {
            Config = config ?? FreeThrowConfig.Current ?? new FreeThrowConfig();
            rng ??= JsRandom.FromSystem();
            Distances.Add(Config.PracticeDistance);
            double prev = Config.PracticeDistance;
            int slots = (int)Math.Round((Config.DistanceMax - Config.DistanceMin) / Config.DistanceStep);
            for (int i = 0; i < Config.Shots; i++)
            {
                double d = prev;
                for (int tries = 0; tries < 8; tries++)
                {
                    d = Math.Round((Config.DistanceMin + Math.Floor(rng() * (slots + 1)) * Config.DistanceStep) * 100) / 100;
                    if (Math.Abs(d - prev) >= Config.MinChange - 1e-9) break;
                }
                Distances.Add(d);
                prev = d;
            }
        }

        /// <summary>들어간 비율 (등급은 Grade: 개수로 정한다)</summary>
        public override double Ratio => Config.Shots == 0 ? 0 : (double)Made / Config.Shots;
        public override Grade Grade => Config.GradeFor(Made);

        public override void Update(double dt)
        {
            base.Update(dt);
            if (Done) return;
            PhaseTime += dt;
            switch (Phase)
            {
                case Phases.Charging:
                    HoldTime += dt;
                    Power = Math.Min(1, HoldTime / Config.ChargeSeconds);
                    if (HoldTime >= Config.MaxHoldSeconds) Throw();
                    break;
                case Phases.Flight:
                    if (PhaseTime >= Current.Duration)
                    {
                        if (LastShot) Done = true;
                        else { NextShot(); Enter(Phases.Reset); }
                    }
                    break;
                case Phases.Reset:
                    if (PhaseTime >= Config.ResetSeconds)
                    {
                        Shot++;
                        Enter(Phases.Ready);
                    }
                    break;
            }
        }

        public override void Press(string key)
        {
            if (key != "space" || Done || Phase != Phases.Ready) return;
            HoldTime = 0;
            Power = 0;
            Enter(Phases.Charging);
        }

        public override void Release(string key)
        {
            if (key != "space" || Phase != Phases.Charging) return;
            Throw();
        }

        void Throw()
        {
            Power = Steady(Power);
            Current = FreeThrowSim.Simulate(Config, Distance, Power);
            Results.Add(Current);
            Scored(Current);
            Enter(Phases.Flight);
        }

        // 나이트 리그(LeagueMatch)가 바꿔 쓰는 곳
        protected virtual bool LastShot => Shot >= Config.Shots;
        protected virtual void NextShot() { }
        protected virtual void Scored(ShotPath s) { if (!IsPractice && s.Made) Made++; }
        protected virtual double Steady(double power) => power;

        void Enter(Phases p) { Phase = p; PhaseTime = 0; }

        public static string Label(ShotOutcome o) => o switch
        {
            ShotOutcome.Clean => "클린슛!",
            ShotOutcome.RimIn => "림 맞고 골!",
            ShotOutcome.RimOut => "림 맞고 나옴",
            ShotOutcome.Short => "안 닿음 (짧아요)",
            _ => "안 닿음 (넘어갔어요)",
        };
    }
}
