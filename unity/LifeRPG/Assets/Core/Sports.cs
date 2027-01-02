// 본편 운동 미니게임의 공통 뼈대: 공의 길(BallPath) · 연습 1번 + 본 게임 5번(SportGame) · 설정(SportsConfig).
// 종목 규칙은 FreeKick.cs(축구 프리킥) · Batting.cs(야구 타격) · Rally.cs(테니스 받아치기), 화면은 Scripts/Life 의 SportView 와 그 아래 세 화면.
// 자유투처럼 같은 시드 · 같은 입력이면 결과가 늘 같다 (고정 간격 적분). 초록 칸 · 정답 표시는 없다.
// 숫자는 모두 Assets/Resources/Data/sports.json 에 모여 있다.
using System;
using System.Collections.Generic;
using System.Linq;

namespace LifeRpg.Core
{
    /// <summary>한 번의 결과를 화면의 작은 칸에 남기는 색: 놓침 · 아쉬움 · 좋음 · 아주 좋음</summary>
    public enum SportMark { Miss, Half, Good, Best }

    public enum BallHit { Ground, Post, Keeper, Net, Wall }

    public struct BallContact
    {
        public double Time, Speed, X, Y, Z;
        public BallHit Kind;
    }

    /// <summary>공이 지나간 길 (m, 초). X 오른쪽 · Y 위 · Z 앞 (치는 사람이 보는 쪽)</summary>
    public sealed class BallPath
    {
        public double SampleStep = 1.0 / 120;
        public readonly List<double> X = new(), Y = new(), Z = new();
        public readonly List<BallContact> Contacts = new();
        public double Duration => Math.Max(0, (X.Count - 1) * SampleStep);

        public void Add(double x, double y, double z) { X.Add(x); Y.Add(y); Z.Add(z); }

        public (double x, double y, double z) At(double t)
        {
            if (X.Count == 0) return (0, 0, 0);
            double f = t / SampleStep;
            if (f <= 0) return (X[0], Y[0], Z[0]);
            int i = (int)Math.Floor(f), n = X.Count - 1;
            if (i >= n) return (X[n], Y[n], Z[n]);
            double u = f - i;
            return (X[i] + (X[i + 1] - X[i]) * u, Y[i] + (Y[i + 1] - Y[i]) * u, Z[i] + (Z[i + 1] - Z[i]) * u);
        }
    }

    /// <summary>연습 1번 + 본 게임 Rounds 번을 하는 운동 게임</summary>
    public abstract class SportGame : Minigame
    {
        public abstract int Rounds { get; }
        /// <summary>지금 몇 번째인지: 0 = 연습</summary>
        public int Round { get; protected set; }
        public bool IsPractice => Round == 0;
        protected bool LastRound => Round >= Rounds;
        /// <summary>끝난 차례마다 하나씩 ([0] 은 연습)</summary>
        public readonly List<SportMark> Marks = new();
        public double PhaseTime { get; protected set; }

        protected static double Clamp(double v, double lo, double hi) => Math.Max(lo, Math.Min(hi, v));
        protected static double Lerp(double a, double b, double t) => a + (b - a) * t;
        protected static double Range(Rng rng, double lo, double hi) => lo + (hi - lo) * rng();
    }

    public sealed class SportsConfig
    {
        public FreeKickConfig Soccer = new();
        public BattingConfig Baseball = new();
        public RallyConfig Tennis = new();

        /// <summary>게임이 쓰는 설정 (본편 시작 때 sports.json 에서 읽는다. 비어 있으면 기본값)</summary>
        public static SportsConfig Current { get; set; }

        public static SportsConfig FromJson(string json)
        {
            var c = new SportsConfig();
            var o = MiniJson.Parse(json);
            Fill(c.Soccer, J.Get(o, "soccer"));
            Fill(c.Baseball, J.Get(o, "baseball"));
            Fill(c.Tennis, J.Get(o, "tennis"));
            return c;
        }

        /// <summary>이름이 같은 숫자 칸을 채운다. 설정에 없는 이름이 적혀 있으면 알려 준다 ("설명" 은 뺀다)</summary>
        static void Fill(object target, object from)
        {
            if (from is not IEnumerable<KeyValuePair<string, object>> map) return;
            foreach (var kv in map)
            {
                if (kv.Key == "설명") continue;
                var f = target.GetType().GetField(kv.Key) ?? throw new FormatException($"sports.json 에 모르는 칸: {kv.Key}");
                double v = J.ToNumber(kv.Value);
                f.SetValue(target, f.FieldType == typeof(int) ? (int)Math.Round(v) : (object)v);
            }
        }
    }
}
