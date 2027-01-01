// 나이트 리그 (고등학생): 「결승 전날」을 끝내면 박 코치가 권하는 저녁 농구장의 자유투 대회.
//   예선 → 준결승 → 결승을 서로 다른 날에 한다. 상대와 번갈아 다섯 개씩, 같은 자리에서 던져 점수를 겨룬다 (깨끗하게 3점, 스치고 2점).
//   지면 다른 날 같은 경기를 다시 한다. 결승은 이겨도 져도 마무리 장면이 있다. 하지 않아도 대학에 간다.
//   경기하는 날은 경험치 · 스탯 · 피로가 바뀌지 않고 다음 날 아침이 된다 (성장 규칙은 그대로).
// 대본과 숫자는 Resources/Data/league.json. 공의 궤적과 판정은 자유투(FreeThrow.cs) 그대로다.
using System;
using System.Collections.Generic;
using System.Linq;

namespace LifeRpg.Core
{
    /// <summary>저장에 남는 대회 기록. 예전 저장에는 없으니 빈 값으로 읽는다 (저장 버전은 그대로 2)</summary>
    public sealed class LeagueState
    {
        /// <summary>코치의 이야기를 들었다</summary>
        public bool Invited;
        /// <summary>이긴 경기 수 (0 예선 차례, 1 준결승, 2 결승, 3 우승)</summary>
        public int Won;
        /// <summary>던진 경기 수, 마지막으로 경기한 날, 결승에서 진 적이 있는지, 못 끝내고 졸업한 것을 일기에 적었는지</summary>
        public int Played, LastDay;
        public bool FinalLost, Closed;
        public bool Champion => Won >= 3;
        public bool Empty => !Invited && Won == 0 && Played == 0 && LastDay == 0 && !FinalLost && !Closed;

        public Dictionary<string, object> ToObject() => new()
        {
            ["invited"] = Invited, ["won"] = Won, ["played"] = Played, ["lastDay"] = LastDay, ["finalLost"] = FinalLost, ["closed"] = Closed,
        };
        public static LeagueState Read(object o) => new()
        {
            Invited = J.Bool(o, "invited"), Won = Math.Max(0, Math.Min(3, J.Int(o, "won"))), Played = Math.Max(0, J.Int(o, "played")), LastDay = Math.Max(0, J.Int(o, "lastDay")),
            FinalLost = J.Bool(o, "finalLost"), Closed = J.Bool(o, "closed"),
        };
    }

    /// <summary>경기 하나의 설정</summary>
    public sealed class LeagueRound
    {
        public string Id, Name, RivalId, Rival, RivalLook, WinDiary, LoseDiary;
        public double DistanceMin, DistanceMax, Charge, RivalError;
        public int Coins;
        /// <summary>경기 앞뒤의 장면 (가운데에 "미니게임" 연출)</summary>
        public StoryEvent Scene;
    }

    public sealed class LeagueData
    {
        public List<LeagueRound> Rounds = new();
        public StoryEvent Invite;
        public int Shots = 5, MaxExtra = 6, CheerHearts = 3, Clean = 3, RimIn = 2;
        public double HelpHalf = 40, HelpCharge = 0.16, HelpStep = 0.5, HelpError = 0.25, HelpCheer = 0.2;
        public string UnfinishedDiary = "";

        public static LeagueData Parse(object o)
        {
            var d = new LeagueData();
            var scenes = StoryEvent.Parse(o);
            d.Invite = scenes.FirstOrDefault(e => e.Id == "league-invite");
            d.Shots = J.Int(o, "shots", d.Shots);
            d.MaxExtra = J.Int(o, "maxExtra", d.MaxExtra);
            d.CheerHearts = J.Int(o, "cheerHearts", d.CheerHearts);
            d.UnfinishedDiary = J.Str(o, "unfinishedDiary", "");
            var h = J.Get(o, "help");
            d.HelpHalf = J.Num(h, "half", d.HelpHalf);
            d.HelpCharge = J.Num(h, "strengthCharge", d.HelpCharge);
            d.HelpStep = J.Num(h, "intelStep", d.HelpStep);
            d.HelpError = J.Num(h, "senseError", d.HelpError);
            d.HelpCheer = J.Num(h, "socialRival", d.HelpCheer);
            foreach (var r in J.Arr(J.Get(o, "rounds")) ?? new List<object>())
                d.Rounds.Add(new LeagueRound
                {
                    Id = J.Str(r, "id"), Name = J.Str(r, "name", ""), RivalId = J.Str(r, "rivalId"), Rival = J.Str(r, "rival", ""), RivalLook = J.Str(r, "look", ""),
                    DistanceMin = J.Num(r, "distanceMin", 3.6), DistanceMax = J.Num(r, "distanceMax", 5.2), Charge = J.Num(r, "chargeSeconds", 2.1), RivalError = J.Num(r, "rivalError", 0.06),
                    Coins = J.Int(r, "coins"), WinDiary = J.Str(r, "winDiary", ""), LoseDiary = J.Str(r, "loseDiary", ""),
                    Scene = scenes.FirstOrDefault(e => e.Id == J.Str(r, "id")),
                });
            return d;
        }
    }

    /// <summary>키운 능력치가 주는 작은 도움 (0~1 로 눌러 담는다: 0 이면 0, half 만큼이면 절반)</summary>
    public readonly struct LeagueHelp
    {
        public readonly double Strength, Intel, Sense, Social;
        public LeagueHelp(double strength, double intel, double sense, double social) { Strength = strength; Intel = intel; Sense = sense; Social = social; }
        public static LeagueHelp From(Character c, double half)
        {
            double K(StatKey k) => c[k] / (c[k] + half);
            return new LeagueHelp(K(StatKey.Strength), K(StatKey.Intel), K(StatKey.Sense), K(StatKey.Social));
        }
    }

    /// <summary>
    /// 번갈아 던지는 자유투 경기: 연습 공 하나 뒤, 상대 → 나 차례로 같은 자리에서 한 번씩.
    /// 다섯 번씩 던지고 점수가 같으면 승부가 날 때까지 한 번씩 더. 같은 시드 · 같은 입력이면 결과가 늘 같다.
    /// </summary>
    public sealed class LeagueMatch : FreeThrowGame
    {
        public readonly LeagueRound Round;
        public readonly LeagueData Data;
        public readonly LeagueHelp Help4;
        readonly Rng rng;
        readonly double rivalError, maxStep;
        double aim;

        public int My { get; private set; }
        public int Theirs { get; private set; }
        public readonly List<int> MyPoints = new(), TheirPoints = new();

        public override string Title => "나이트 리그 " + Round.Name;
        public override string Help => "상대와 번갈아 던져요. 깨끗하면 3점, 스치고 들어가면 2점!";

        public LeagueMatch(LeagueData data, LeagueRound round, LeagueHelp help, Rng rng, FreeThrowConfig config = null)
            : base(rng, ForRound(config ?? FreeThrowConfig.Current ?? new FreeThrowConfig(), data, round, help))
        {
            Data = data; Round = round; Help4 = help; this.rng = rng;
            rivalError = round.RivalError * (1 + data.HelpCheer * help.Social);
            maxStep = Math.Max(0.4, (round.DistanceMax - round.DistanceMin) * (1 - data.HelpStep * help.Intel));
            Distances.RemoveRange(1, Distances.Count - 1);
            AddPair();
        }

        static FreeThrowConfig ForRound(FreeThrowConfig b, LeagueData d, LeagueRound r, LeagueHelp help)
        {
            var c = b.Copy();
            c.ChargeSeconds = r.Charge * (1 + d.HelpCharge * help.Strength);
            c.MaxHoldSeconds = c.ChargeSeconds + 0.4;
            c.ResetSeconds = 1.7;   // 두 사람이 자리를 바꾸는 시간
            c.DistanceMin = r.DistanceMin; c.DistanceMax = r.DistanceMax; c.Shots = d.Shots;
            c.PracticeDistance = Math.Round((r.DistanceMin + r.DistanceMax) * 5) / 10;
            return c;
        }

        /// <summary>홀수 번째는 상대, 짝수 번째는 나 (0 은 내 연습 공)</summary>
        public static bool IsRival(int shot) => shot % 2 == 1;
        public bool RivalTurn => IsRival(Shot);
        /// <summary>지금 몇 번째 짝인지 (1부터). Shots 를 넘으면 연장</summary>
        public int Pair => (Shot + 1) / 2;
        public bool Extra => Pair > Data.Shots;
        public bool Won => My != Theirs ? My > Theirs : MyPoints.Count(p => p > 0) >= TheirPoints.Count(p => p > 0);

        void AddPair()
        {
            double prev = Distances[Distances.Count - 1], d = prev;
            for (int i = 0; i < 12; i++)
            {
                d = Math.Round((Round.DistanceMin + rng() * (Round.DistanceMax - Round.DistanceMin)) * 10) / 10;
                if (Math.Abs(d - prev) >= Config.MinChange - 1e-9 && Math.Abs(d - prev) <= maxStep + 1e-9) break;
                d = Math.Max(Round.DistanceMin, Math.Min(Round.DistanceMax, prev + Math.Max(-maxStep, Math.Min(maxStep, d - prev))));
            }
            d = Math.Round(d * 10) / 10;
            Distances.Add(d); Distances.Add(d);
        }

        protected override bool LastShot
        {
            get
            {
                if (Shot < Data.Shots * 2 || IsRival(Shot)) return false;
                return My != Theirs || Pair >= Data.Shots + Data.MaxExtra;
            }
        }

        protected override void NextShot() { if (Shot + 1 >= Distances.Count) AddPair(); }

        protected override void Scored(ShotPath s)
        {
            if (IsPractice) return;
            int p = s.Outcome == ShotOutcome.Clean ? Data.Clean : s.Made ? Data.RimIn : 0;
            if (RivalTurn) { Theirs += p; TheirPoints.Add(p); } else { My += p; MyPoints.Add(p); base.Scored(s); }
        }

        /// <summary>감성: 손끝이 기억하는 만큼 어긋난 힘이 조금 줄어든다 (공이 날아가는 힘 그대로 게이지에 남는다)</summary>
        protected override double Steady(double power)
        {
            if (RivalTurn) return aim;
            double off = power - FreeThrowSim.IdealPower(Config, Distance);
            return Math.Max(0, Math.Min(1, power - off * Data.HelpError * Help4.Sense));
        }

        public override void Press(string key) { if (!RivalTurn) base.Press(key); }
        public override void Release(string key) { if (!RivalTurn) base.Release(key); }

        public override void Update(double dt)
        {
            base.Update(dt);
            if (Done || !RivalTurn) return;
            if (Phase == Phases.Ready && PhaseTime > 0.7)
            {
                // 가우스 (두 번 뽑기)
                double u = Math.Max(1e-9, rng()), v = rng();
                aim = FreeThrowSim.IdealPower(Config, Distance) + rivalError * Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v);
                aim = Math.Max(0.02, Math.Min(0.99, aim));
                base.Press("space");
            }
            else if (Phase == Phases.Charging && Power >= aim) base.Release("space");
        }

        /// <summary>이기면 PERFECT(5점 넘게) · GREAT, 지면 GOOD(3점 안쪽) · BAD</summary>
        public override Grade Grade => Won ? (My - Theirs >= 5 ? Grade.Perfect : Grade.Great) : Theirs - My <= 3 ? Grade.Good : Grade.Bad;
        public override double Ratio => Won ? 1 : 0;
    }

    public sealed partial class LifeSession
    {
        public LeagueState League => Save.League;
        LeagueData LeagueInfo => Data.League;

        /// <summary>대회가 열렸는지: 고등학생이고 「결승 전날」과 그 다음 날 체육대회까지 봤다</summary>
        public bool LeagueOpen => LeagueInfo != null && LeagueInfo.Rounds.Count == 3 && Stage.Key == StageKey.High && StorySeen("high-main") && StoryDone("high-main", "next");
        /// <summary>메인 이야기를 하는 중이 아니어야 한다 (의뢰는 괜찮다)</summary>
        bool LeagueFree => ActiveStory is not { Quest: false };
        /// <summary>코치가 아직 이야기를 안 꺼냈다</summary>
        public bool LeagueInviteOpen => LeagueOpen && LeagueFree && !League.Invited;
        /// <summary>오늘 할 수 있는 경기 (없으면 null). 하루에 한 경기</summary>
        public LeagueRound LeagueNext => LeagueOpen && LeagueFree && League.Invited && !League.Champion && League.LastDay < Day ? LeagueInfo.Rounds[League.Won] : null;
        /// <summary>「결승 전날」을 막 끝낸 날: 경험치가 거의 찼어도 체육대회와 대회를 볼 수 있게, 그냥 자고 내일로 갈 수 있다</summary>
        public bool CanSleepToMeet => Stage.Key == StageKey.High && LeagueInfo != null && LeagueFree && StorySeen("high-main") && !StoryDone("high-main", "next") && Save.StorySeen["high-main"] == Day;

        public void AcceptLeague() { League.Invited = true; AfterChange(); }

        /// <summary>경험치 · 스탯 · 피로는 그대로 두고 다음 날 아침으로</summary>
        void ToMorning()
        {
            var c = C.Clone();
            c.Turn += Rules.Slots.Length - c.Turn % Rules.Slots.Length;
            Save.Character = c;
        }

        public void SleepToMeet()
        {
            if (!CanSleepToMeet) throw new InvalidOperationException("지금은 잘 수 없어요.");
            ToMorning();
        }

        /// <summary>응원하러 오는 사람 (엄마와 코치는 늘). 친한 사람 = 하트가 CheerHearts 이상. 이사 간 민준은 오지 않는다</summary>
        public List<string> LeagueCheer()
        {
            var list = new List<string> { "mom" };
            foreach (var k in new[] { StageKey.High, StageKey.Middle, StageKey.Elementary })
                if (Data.Friends.TryGetValue(k, out var f) && Hearts(f.Id) >= LeagueInfo.CheerHearts) list.Add(f.Id);
            foreach (var r in Data.Residents) if (r.Id != "coach" && Hearts(r.Id) >= LeagueInfo.CheerHearts) list.Add(r.Id);
            return list;
        }

        public LeagueMatch StartLeagueMatch(Rng rng = null)
        {
            var round = LeagueNext ?? throw new InvalidOperationException("오늘은 경기가 없어요.");
            return new LeagueMatch(LeagueInfo, round, LeagueHelp.From(C, LeagueInfo.HelpHalf), rng ?? JsRandom.FromSystem(random));
        }

        /// <summary>경기가 끝난 바로 뒤: 기록 · 일기 · 코인을 남기고 다음 날 아침으로. 마무리 장면을 보다가 꺼도 결과는 남는다</summary>
        public void FinishLeagueMatch(LeagueMatch m)
        {
            var round = LeagueNext;
            if (round == null || m == null || m.Round != round || !m.Done) throw new InvalidOperationException("끝난 경기가 아니에요.");
            League.Played++;
            League.LastDay = Day;
            bool final = League.Won == 2;
            if (m.Won) { League.Won++; Save.Coins += round.Coins; }
            else if (final) League.FinalLost = true;
            // 경기는 저녁이다: 일기도 저녁 칸에
            var c = C.Clone();
            c.Turn += Rules.Slots.Length - 1 - c.Turn % Rules.Slots.Length;
            Save.Character = c;
            AddDiary("🏀 " + (m.Won ? round.WinDiary : round.LoseDiary).Replace("{my}", m.My.ToString()).Replace("{their}", m.Theirs.ToString()));
            AfterChange();
            ToMorning();
        }

        /// <summary>대회를 하다 말고 졸업했을 때 일기 한 줄 (한 번만)</summary>
        void CloseLeague()
        {
            if (LeagueInfo == null || Stage.Key <= StageKey.High || League.Closed || League.Played == 0) return;
            League.Closed = true;
            if (!League.Champion && !League.FinalLost) AddDiary("« " + LeagueInfo.UnfinishedDiary);
        }

        /// <summary>에필로그의 한 줄이 보는 것: champion 우승 · final 결승에서 짐 · played 한 번이라도 던짐</summary>
        bool LeagueIf(string v) => v switch
        {
            "champion" => League.Champion,
            "final" => League.FinalLost,
            _ => League.Played > 0,
        };
    }
}
