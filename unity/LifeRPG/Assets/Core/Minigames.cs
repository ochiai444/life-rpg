// 미니게임 규칙 (화면과 분리). 웹판 web/src/core/minigames.ts 와 같은 규칙.
//   game.Update(dt) / game.Press(key) / game.Release(key) / game.Done / game.Grade
// key: "space" | "left" | "right" | "up" | "down" | "1" … "8"
// 시간은 웹과 같게 double 로 센다 (float 로 바꾸면 경계에서 결과가 달라질 수 있다).
using System;
using System.Collections.Generic;
using System.Linq;

namespace LifeRpg.Core
{
    /// <summary>한 번의 판정 (한 라운드 · 음표 하나)</summary>
    public enum Judge { Perfect, Good, Miss }

    public abstract class Minigame
    {
        public abstract string Kind { get; }
        public abstract string Title { get; }
        public abstract string Help { get; }
        public bool Done;
        public double Time;
        public abstract double Ratio { get; }
        public virtual Grade Grade => Minigames.GradeFromRatio(Ratio);

        public virtual void Update(double dt) { Time += dt; }
        public abstract void Press(string key);
        /// <summary>키를 뗄 때 (힘 모으기·이동처럼 누르고 있는 게임만 쓴다)</summary>
        public virtual void Release(string key) { }
    }

    public static class Minigames
    {
        public static Grade GradeFromRatio(double r) => r >= 0.95 ? Grade.Perfect : r >= 0.7 ? Grade.Great : r >= 0.4 ? Grade.Good : Grade.Bad;

        public static string Id(Judge j) => j == Judge.Perfect ? "PERFECT" : j == Judge.Good ? "GOOD" : "MISS";

        /// <summary>웹판 shuffle() 과 같은 Fisher–Yates (원래 목록은 그대로)</summary>
        public static List<T> Shuffle<T>(IEnumerable<T> items, Rng rng)
        {
            var a = items.ToList();
            for (int i = a.Count - 1; i > 0; i--)
            {
                int j = (int)Math.Floor(rng() * (i + 1));
                (a[i], a[j]) = (a[j], a[i]);
            }
            return a;
        }

        /// <summary>스탯마다의 기본 미니게임 (데스크톱판과 같은 4종)</summary>
        public static Minigame Make(StatKey stat, Rng rng = null)
        {
            rng ??= JsRandom.FromSystem();
            switch (stat)
            {
                case StatKey.Intel: return new TimingGame(rng);
                case StatKey.Strength: return new MashGame();
                case StatKey.Sense: return new RhythmGame(rng);
                default: return new TalkGame(rng);
            }
        }

        /// <summary>시험 공부: 방정식·계산 문제</summary>
        public static Question MathQuestion(Rng rng)
        {
            int kind = (int)Math.Floor(rng() * 3);
            string q;
            int a;
            if (kind == 0)
            {
                int x = 2 + (int)Math.Floor(rng() * 8);
                int m = 2 + (int)Math.Floor(rng() * 4);
                int b = 1 + (int)Math.Floor(rng() * 9);
                q = $"{m}x + {b} = {m * x + b} 일 때 x는?";
                a = x;
            }
            else if (kind == 1)
            {
                int m = 3 + (int)Math.Floor(rng() * 7);
                int n = 4 + (int)Math.Floor(rng() * 6);
                q = $"{m} × {n} = ?";
                a = m * n;
            }
            else
            {
                int m = 2 + (int)Math.Floor(rng() * 6);
                int n = 2 + (int)Math.Floor(rng() * 6);
                q = $"(−{m}) × {n} = ?";
                a = -m * n;
            }
            var wrong = Shuffle(new[] { a + 1, a - 1, a + 2, a - 2, a + 10 }, rng).Take(2);
            var choices = Shuffle(new[] { a }.Concat(wrong), rng);
            string Fmt(int v) => v < 0 ? $"−{-v}" : v.ToString();
            return new Question { Q = q, Choices = choices.Select(Fmt).ToArray(), Answer = choices.IndexOf(a) };
        }

        /// <summary>기억력 카드 그림 (도서관)</summary>
        public static readonly string[] MemoryFaces = { "📕", "🔭", "🧪", "🌍", "🎻", "🦉" };
        /// <summary>카페 메뉴</summary>
        public static readonly string[] Menu = { "☕", "🧋", "🍰", "🥐" };
        /// <summary>소꿉놀이 장난감 음식</summary>
        public static readonly string[] ToyMenu = { "🍙", "🍳", "🍓", "🧃" };
    }

    /// <summary>집중력 게이지 (지능): 왕복하는 바늘을 초록 구간에서 멈춘다. 3번</summary>
    public sealed class TimingGame : Minigame
    {
        public override string Kind => "timing";
        public override string Title => "집중력 게이지";
        public override string Help => "바늘이 초록 칸 한가운데 올 때 Space!";
        public const int ROUNDS = 3;
        public const double ZONE = 0.18;
        public const double PAUSE = 0.6;
        public int Round, Points;
        public double Needle, Direction = 1, Speed = 0.9, Pause, Target = 0.5;
        public Judge? Last;
        readonly Rng rng;

        public TimingGame(Rng rng = null)
        {
            this.rng = rng ?? JsRandom.FromSystem();
            NewTarget();
        }

        void NewTarget() => Target = 0.2 + rng() * 0.6;
        public override double Ratio => (double)Points / (2 * ROUNDS);

        public override void Update(double dt)
        {
            base.Update(dt);
            if (Done) return;
            if (Pause > 0)
            {
                Pause -= dt;
                if (Pause <= 0)
                {
                    if (Round >= ROUNDS) Done = true;
                    else NewTarget();
                }
                return;
            }
            Needle += Direction * Speed * dt;
            if (Needle >= 1) { Needle = 1; Direction = -1; }
            else if (Needle <= 0) { Needle = 0; Direction = 1; }
        }

        public override void Press(string key)
        {
            if (key != "space" || Done || Pause > 0) return;
            double d = Math.Abs(Needle - Target);
            if (d <= ZONE / 4) { Points += 2; Last = Judge.Perfect; }
            else if (d <= ZONE / 2) { Points += 1; Last = Judge.Good; }
            else Last = Judge.Miss;
            Round += 1;
            Speed += 0.35;
            Pause = PAUSE;
        }
    }

    /// <summary>달리기 연타 (체력): 제한 시간 동안 ←→를 번갈아 누른다. tap 이면 Space 연타 (우유 마시기)</summary>
    public sealed class MashGame : Minigame
    {
        public override string Kind => "mash";
        public override string Title => "달리기 연타";
        public override string Help => "← → 를 번갈아 빠르게!";
        public const double DURATION = 4;
        public const int TARGET = 26;
        public int Count;
        public string Expect;
        public readonly bool Tap;

        public MashGame(bool tap = false) { Tap = tap; }
        public double Remaining => Math.Max(0, DURATION - Time);
        public override double Ratio => Math.Min(1, (double)Count / TARGET);

        public override void Update(double dt)
        {
            base.Update(dt);
            if (Time >= DURATION) Done = true;
        }

        public override void Press(string key)
        {
            if (Tap)
            {
                if (!Done && key == "space") Count += 1;
                return;
            }
            if (Done || (key != "left" && key != "right")) return;
            if (Expect == null || key == Expect)
            {
                Count += 1;
                Expect = key == "left" ? "right" : "left";
            }
        }
    }

    /// <summary>리듬 연주 (감성): 다가오는 음표가 판정선에 닿을 때 누른다. 줄 1~3개</summary>
    public sealed class RhythmGame : Minigame
    {
        public override string Kind => "rhythm";
        public override string Title => "리듬 연주";
        public override string Help => "음표가 가운데 원에 닿을 때 Space!";
        public const int NOTES = 8;
        public const double LEAD = 1.2;
        public const double PERFECT = 0.09;
        public const double GOOD = 0.18;
        public readonly List<double> Notes = new();
        /// <summary>음표마다 줄 번호 (줄이 하나면 모두 0)</summary>
        public readonly List<int> Lanes = new();
        public readonly Judge?[] Judged;
        public Judge? Last;
        public int LastLane;
        public readonly int LaneCount;

        /// <summary>줄마다 누르는 키</summary>
        public static readonly Dictionary<int, string[][]> LaneKeys = new()
        {
            { 1, new[] { new[] { "space" } } },
            { 2, new[] { new[] { "left", "1" }, new[] { "right", "2" } } },
            { 3, new[] { new[] { "left", "1" }, new[] { "down", "2" }, new[] { "right", "3" } } },
        };

        public RhythmGame(Rng rng = null, int laneCount = 1)
        {
            rng ??= JsRandom.FromSystem();
            LaneCount = laneCount;
            double t = LEAD + 0.3;
            double[] gaps = laneCount > 1 ? new[] { 0.6, 0.6, 0.75, 0.9 } : new[] { 0.45, 0.6, 0.6, 0.9 };
            for (int i = 0; i < NOTES; i++)
            {
                Notes.Add(t);
                Lanes.Add((int)Math.Floor(rng() * laneCount));
                t += gaps[(int)Math.Floor(rng() * gaps.Length)];
            }
            Judged = new Judge?[Notes.Count];
        }

        public int LaneOf(string key)
        {
            var lanes = LaneKeys[LaneCount];
            for (int i = 0; i < lanes.Length; i++)
                if (lanes[i].Contains(key) || (LaneCount == 1 && key == "space")) return i;
            return -1;
        }

        public int Points => Judged.Sum(j => j == Judge.Perfect ? 2 : j == Judge.Good ? 1 : 0);
        public override double Ratio => (double)Points / (2 * NOTES);

        public override void Update(double dt)
        {
            base.Update(dt);
            for (int i = 0; i < Notes.Count; i++)
            {
                if (Judged[i] == null && Time - Notes[i] > GOOD)
                {
                    Judged[i] = Judge.Miss;
                    Last = Judge.Miss;
                }
            }
            if (Time > Notes[Notes.Count - 1] + 0.5) Done = true;
        }

        public override void Press(string key)
        {
            int lane = LaneOf(key);
            if (lane < 0 || Done) return;
            int best = -1;
            for (int k = 0; k < Notes.Count; k++)
            {
                if (Judged[k] != null || Lanes[k] != lane) continue;
                if (best < 0 || Math.Abs(Notes[k] - Time) < Math.Abs(Notes[best] - Time)) best = k;
            }
            if (best < 0) return;
            double off = Math.Abs(Notes[best] - Time);
            if (off <= PERFECT) Judged[best] = Judge.Perfect;
            else if (off <= GOOD) Judged[best] = Judge.Good;
            else if (off <= 0.3) Judged[best] = Judge.Miss;
            else return;
            Last = Judged[best];
            LastLane = lane; // 판정이 난 줄만 (빈 줄을 눌러도 동작이 바뀌지 않게)
        }
    }

    /// <summary>대화 (사회성): 1·2·3으로 대답을 고른다. 문제는 데이터 파일(dialogue.json talks)</summary>
    public sealed class TalkGame : Minigame
    {
        public override string Kind => "talk";
        public override string Title => "친구와 대화";
        public override string Help => "1 · 2 · 3 으로 대답을 고르세요";
        public readonly string QuestionText;
        public readonly List<(string text, int score)> Answers;
        public int? Chosen;

        public TalkGame(Rng rng = null, GameData data = null)
        {
            rng ??= JsRandom.FromSystem();
            var talks = (data ?? GameData.Require()).Talks;
            var talk = talks[(int)Math.Floor(rng() * talks.Count)];
            QuestionText = talk.Question;
            Answers = Minigames.Shuffle(talk.Answers, rng);
        }

        public override double Ratio => Chosen == null ? 0 : Answers[Chosen.Value].score / 2.0;

        public override void Press(string key)
        {
            if (Done || (key != "1" && key != "2" && key != "3")) return;
            Chosen = int.Parse(key) - 1;
            Done = true;
        }
    }

    /// <summary>기억력 카드 (도서관, 지능): 8장 중 같은 그림 두 장을 찾는다. 틀릴수록, 시간이 다 되면 점수가 깎인다</summary>
    public sealed class MemoryGame : Minigame
    {
        public override string Kind => "memory";
        public override string Title => "기억력 카드";
        public override string Help => "1~8 (또는 클릭)으로 카드를 뒤집어 같은 그림 짝을 찾으세요!";
        public const double TIME = 25;
        public const double PEEK = 0.7;
        public readonly List<string> Cards;
        public readonly bool[] Matched;
        public List<int> Open = new();
        public int Mistakes;
        /// <summary>틀린 두 장을 보여 주는 남은 시간</summary>
        public double Hide;

        public MemoryGame(Rng rng = null)
        {
            rng ??= JsRandom.FromSystem();
            var faces = Minigames.Shuffle(Minigames.MemoryFaces, rng).Take(4).ToList();
            Cards = Minigames.Shuffle(faces.Concat(faces), rng);
            Matched = new bool[Cards.Count];
        }

        public int Pairs => Matched.Count(m => m) / 2;
        public double Remaining => Math.Max(0, TIME - Time);

        public override double Ratio
        {
            get
            {
                if (Pairs < 4) return Pairs / 4.0 * 0.6;
                return Math.Max(0.4, 1 - Mistakes * 0.1);
            }
        }

        public override void Update(double dt)
        {
            base.Update(dt);
            if (Done) return;
            if (Hide > 0)
            {
                Hide -= dt;
                if (Hide <= 0) Open = new List<int>();
            }
            if (Time >= TIME) Done = true;
        }

        public bool IsFaceUp(int i) => Matched[i] || Open.Contains(i);

        public override void Press(string key)
        {
            if (!int.TryParse(key, out int n)) return;
            int i = n - 1;
            if (Done || !(i >= 0 && i < Cards.Count) || Hide > 0 || IsFaceUp(i)) return;
            Open.Add(i);
            if (Open.Count < 2) return;
            int a = Open[0], b = Open[1];
            if (Cards[a] == Cards[b])
            {
                Matched[a] = Matched[b] = true;
                Open = new List<int>();
                if (Pairs == 4) Done = true;
            }
            else
            {
                Mistakes += 1;
                Hide = PEEK;
            }
        }
    }

    /// <summary>주문 받기 (카페 알바 · 소꿉놀이): 주문을 잠깐 보고 기억해서 1~4로 같은 순서대로 담는다. 손님 3명</summary>
    public sealed class OrderGame : Minigame
    {
        public override string Kind => "order";
        public override string Title => "주문 받기";
        public override string Help => "주문을 기억했다가 1~4로 같은 순서대로 담으세요!";
        public const int CUSTOMERS = 3;
        public const double SHOW = 2.2;
        public readonly List<List<int>> Orders;
        public readonly string[] MenuItems;
        public int Customer;
        public double Showing = SHOW;
        public List<int> Input = new();
        public int Correct;
        public readonly List<bool> Results = new();
        public double Pause;

        public OrderGame(Rng rng = null, string[] menu = null)
        {
            rng ??= JsRandom.FromSystem();
            MenuItems = menu ?? Minigames.Menu;
            Orders = Enumerable.Range(0, CUSTOMERS)
                .Select(c => Enumerable.Range(0, 2 + c).Select(_ => (int)Math.Floor(rng() * MenuItems.Length)).ToList())
                .ToList();
        }

        public int Total => Orders.Sum(o => o.Count);
        public override double Ratio => (double)Correct / Total;
        public List<int> Order => Orders[Math.Min(Customer, Orders.Count - 1)];

        public override void Update(double dt)
        {
            base.Update(dt);
            if (Done) return;
            if (Pause > 0)
            {
                Pause -= dt;
                if (Pause <= 0)
                {
                    Customer += 1;
                    Input = new List<int>();
                    if (Customer >= Orders.Count) Done = true;
                    else Showing = SHOW;
                }
                return;
            }
            if (Showing > 0) Showing -= dt;
        }

        public override void Press(string key)
        {
            if (!int.TryParse(key, out int n)) return;
            int item = n - 1;
            if (Done || Showing > 0 || Pause > 0 || !(item >= 0 && item < MenuItems.Length)) return;
            Input.Add(item);
            var order = Order;
            if (Input.Count == order.Count)
            {
                int hits = order.Where((x, i) => Input[i] == x).Count();
                Correct += hits;
                Results.Add(hits == order.Count);
                Pause = 0.9;
            }
        }
    }

    /// <summary>
    /// 힘 조절 (농구 슛 · 축구 · 태권도 격파): Space를 누르고 있으면 힘이 0→1→0 으로 오르내리고,
    /// 떼는 순간의 힘이 초록 칸에 들어가면 성공. 한가운데면 PERFECT. 라운드마다 칸 위치가 바뀐다
    /// </summary>
    public sealed class PowerGame : Minigame
    {
        public override string Kind => "power";
        public override string Title => "힘 조절";
        public override string Help => "Space를 꾹 눌러 힘을 모으고, 초록 칸에서 떼세요!";
        public const double PAUSE = 1.5; // 공이 날아가는 시간
        public int Round, Points;
        public double Power, Dir = 1, Speed = 0.9, Pause, Center = 0.6;
        public bool Holding;
        public Judge? Last;
        public readonly int Rounds;
        public readonly double Width;

        public struct ShotInfo
        {
            public double Power;
            public Judge Judge;
            public bool Short;
        }

        /// <summary>마지막 슛: 힘과 결과 (화면에서 공 궤적에 쓴다)</summary>
        public ShotInfo? Shot;
        readonly Rng rng;

        public PowerGame(Rng rng = null, int rounds = 3, double width = 0.18)
        {
            this.rng = rng ?? JsRandom.FromSystem();
            Rounds = rounds;
            Width = width;
            NewZone();
        }

        void NewZone() => Center = 0.4 + rng() * 0.45;
        public (double lo, double hi) Zone => (Center - Width / 2, Center + Width / 2);
        public override double Ratio => (double)Points / (2 * Rounds);

        public override void Update(double dt)
        {
            base.Update(dt);
            if (Done) return;
            if (Pause > 0)
            {
                Pause -= dt;
                if (Pause <= 0)
                {
                    Shot = null;
                    if (Round >= Rounds) Done = true;
                    else NewZone();
                }
                return;
            }
            if (!Holding) return;
            Power += Dir * Speed * dt;
            if (Power >= 1) { Power = 1; Dir = -1; }
            else if (Power <= 0) { Power = 0; Dir = 1; }
        }

        public override void Press(string key)
        {
            if (key != "space" || Done || Pause > 0 || Holding) return;
            Holding = true;
            Power = 0;
            Dir = 1;
        }

        public override void Release(string key)
        {
            if (key != "space" || !Holding) return;
            Holding = false;
            double d = Math.Abs(Power - Center);
            if (d <= Width / 4) { Points += 2; Last = Judge.Perfect; }
            else if (d <= Width / 2) { Points += 1; Last = Judge.Good; }
            else Last = Judge.Miss;
            Shot = new ShotInfo { Power = Power, Judge = Last.Value, Short = Power < Center };
            Round += 1;
            Speed += 0.25;
            Pause = PAUSE;
        }

        /// <summary>모으던 힘을 쏘지 않고 버린다 (창이 포커스를 잃었을 때)</summary>
        public void Cancel()
        {
            Holding = false;
            Power = 0;
        }
    }

    /// <summary>블록 쌓기: 좌우로 움직이는 블록을 Space로 떨어뜨려 탑에 맞춰 쌓는다. 어긋난 만큼 블록이 작아진다</summary>
    public sealed class StackGame : Minigame
    {
        public override string Kind => "stack";
        public override string Title => "블록 쌓기";
        public override string Help => "움직이는 블록이 탑 위에 딱 맞을 때 Space!";
        public const int DROPS = 6;
        public const double PAUSE = 0.55;

        public struct Block
        {
            public double X, W;
            public Block(double x, double w) { X = x; W = w; }
        }

        /// <summary>쌓인 블록: 가운데 x와 너비 (1이 처음 너비)</summary>
        public readonly List<Block> Tower = new() { new Block(0, 1) };
        public double X = -1.2, Dir = 1, Speed = 1.4, Pause;
        public int Drops, Points;
        public Judge? Last;
        /// <summary>마지막에 떨어진 조각 (화면에서 떨어지는 연출)</summary>
        public Block? Fell;

        public Block Top => Tower[Tower.Count - 1];
        public override double Ratio => (double)Points / (2 * DROPS);

        public override void Update(double dt)
        {
            base.Update(dt);
            if (Done) return;
            if (Pause > 0)
            {
                Pause -= dt;
                if (Pause <= 0)
                {
                    if (Drops >= DROPS) Done = true;
                    else
                    {
                        X = Drops % 2 != 0 ? 1.2 : -1.2;
                        Dir = Drops % 2 != 0 ? -1 : 1;
                    }
                }
                return;
            }
            X += Dir * Speed * dt;
            if (X > 1.2) { X = 1.2; Dir = -1; }
            else if (X < -1.2) { X = -1.2; Dir = 1; }
        }

        public override void Press(string key)
        {
            if (key != "space" || Done || Pause > 0) return;
            var top = Top;
            double dx = X - top.X;
            double overlap = top.W - Math.Abs(dx);
            Drops += 1;
            Pause = PAUSE;
            Speed += 0.2;
            if (Math.Abs(dx) <= 0.06)
            {
                Tower.Add(new Block(top.X, top.W));
                Points += 2;
                Last = Judge.Perfect;
                Fell = null;
            }
            else if (overlap > 0)
            {
                double cut = Math.Abs(dx);
                Tower.Add(new Block(top.X + dx / 2, overlap));
                Fell = new Block(dx > 0 ? top.X + top.W / 2 + cut / 2 : top.X - top.W / 2 - cut / 2, cut);
                Points += 1;
                Last = Judge.Good;
            }
            else
            {
                Fell = new Block(X, top.W);
                Last = Judge.Miss;
            }
        }
    }

    /// <summary>문제 풀기: 1·2·3으로 답을 고른다. 빨리 맞힐수록 높은 점수. 한 문제 제한 시간이 있다</summary>
    public sealed class QuizGame : Minigame
    {
        public override string Kind => "quiz";
        public override string Title => "문제 풀기";
        public override string Help => "1 · 2 · 3 으로 정답을 고르세요!";
        public const double LIMIT = 8;
        public const double FAST = 4;
        public const double PAUSE = 1.0;
        public readonly List<Question> Questions;
        public int Idx;
        /// <summary>지금 문제를 낸 시각</summary>
        public double Started;
        public readonly bool?[] Results;
        public int? Picked;
        public double Pause, Score;
        public Judge? Last;

        public QuizGame(IEnumerable<Question> questions)
        {
            Questions = questions.ToList();
            Results = new bool?[Questions.Count];
        }

        public Question Current => Questions[Math.Min(Idx, Questions.Count - 1)];
        public double Remaining => Math.Max(0, LIMIT - (Time - Started));
        public override double Ratio => Score / Questions.Count;

        public override void Update(double dt)
        {
            base.Update(dt);
            if (Done) return;
            if (Pause > 0)
            {
                Pause -= dt;
                if (Pause <= 0)
                {
                    Idx += 1;
                    Picked = null;
                    Started = Time;
                    if (Idx >= Questions.Count) Done = true;
                }
                return;
            }
            if (Remaining <= 0) Answer(-1);
        }

        void Answer(int i)
        {
            bool ok = i == Current.Answer;
            bool fast = Time - Started <= FAST;
            Picked = i;
            Results[Idx] = ok;
            Score += ok ? (fast ? 1 : 0.75) : 0;
            Last = ok ? (fast ? Judge.Perfect : Judge.Good) : Judge.Miss;
            Pause = PAUSE;
        }

        public override void Press(string key)
        {
            if (!int.TryParse(key, out int n)) return;
            int i = n - 1;
            if (Done || Pause > 0 || !(i >= 0 && i < Current.Choices.Length)) return;
            Answer(i);
        }
    }

    /// <summary>반응 속도 (까꿍 놀이): 숨어 있다가 얼굴이 나타나는 순간 Space. 너무 일찍 누르면 실패</summary>
    public sealed class ReactGame : Minigame
    {
        public override string Kind => "react";
        public override string Title => "까꿍!";
        public override string Help => "얼굴이 ‘까꿍!’ 나타나면 바로 Space!";
        public const int ROUNDS = 4;
        public const double WINDOW = 0.75;
        public const double PAUSE = 1.0;
        public int Round, Points;
        /// <summary>나타나기까지 남은 시간</summary>
        public double Wait;
        /// <summary>나타난 뒤 지난 시간 (나타나지 않았으면 -1)</summary>
        public double Shown;
        public double Pause;
        public Judge? Last;
        readonly Rng rng;

        public ReactGame(Rng rng = null)
        {
            this.rng = rng ?? JsRandom.FromSystem();
            Next();
        }

        void Next()
        {
            Wait = 0.9 + rng() * 1.6;
            Shown = -1;
        }

        public override double Ratio => (double)Points / (2 * ROUNDS);
        public bool Visible => Shown >= 0 || Pause > 0;

        void Finish(Judge j)
        {
            Last = j;
            Points += j == Judge.Perfect ? 2 : j == Judge.Good ? 1 : 0;
            Round += 1;
            Pause = PAUSE;
        }

        public override void Update(double dt)
        {
            base.Update(dt);
            if (Done) return;
            if (Pause > 0)
            {
                Pause -= dt;
                if (Pause <= 0)
                {
                    if (Round >= ROUNDS) Done = true;
                    else Next();
                }
                return;
            }
            if (Shown < 0)
            {
                Wait -= dt;
                if (Wait <= 0) Shown = 0;
            }
            else
            {
                Shown += dt;
                if (Shown > WINDOW) Finish(Judge.Miss);
            }
        }

        public override void Press(string key)
        {
            if (key != "space" || Done || Pause > 0) return;
            if (Shown < 0) Finish(Judge.Miss);
            else Finish(Shown <= 0.35 ? Judge.Perfect : Judge.Good);
        }
    }

    /// <summary>
    /// 졸음 참기 (야간 자율학습): 졸음 게이지가 차오른다. 빨간 칸(0.6 이상)에서 Space로 정신을 차리면 OK,
    /// 너무 일찍 누르면 딴짓, 게이지가 꽉 차면 꾸벅 존다. 깨어 있는 동안 책장이 넘어간다
    /// </summary>
    public sealed class AwakeGame : Minigame
    {
        public override string Kind => "awake";
        public override string Title => "졸음 참기";
        public override string Help => "졸음 게이지가 빨간 칸에 오면 Space로 정신 차리기!";
        public const double DURATION = 10;
        public const double RED = 0.6;
        public const double GOAL = 1.0;
        public double Sleepy, Rate = 0.3, Pages;
        public int Dozes, Fidgets;
        /// <summary>제때 정신 차린 횟수</summary>
        public int Wakes;
        /// <summary>조는 중 남은 시간</summary>
        public double Doze;
        public Judge? Last;
        readonly Rng rng;

        public AwakeGame(Rng rng = null) { this.rng = rng ?? JsRandom.FromSystem(); }

        public double Remaining => Math.Max(0, DURATION - Time);
        public override double Ratio => Math.Max(0, Math.Min(1, Pages / GOAL - Fidgets * 0.06 - Dozes * 0.15));

        public override void Update(double dt)
        {
            base.Update(dt);
            if (Done) return;
            if (Time >= DURATION)
            {
                Done = true;
                return;
            }
            if (Doze > 0)
            {
                Doze -= dt;
                if (Doze <= 0) Sleepy = 0.2;
                return;
            }
            Pages += dt * 0.11;
            Sleepy += Rate * dt;
            if (Sleepy >= 1)
            {
                Dozes += 1;
                Doze = 1.2;
                Last = Judge.Miss;
            }
        }

        public override void Press(string key)
        {
            if (key != "space" || Done || Doze > 0) return;
            if (Sleepy >= RED)
            {
                Last = Sleepy >= 0.85 ? Judge.Good : Judge.Perfect;
                Sleepy = 0;
                Wakes += 1;
                Rate = 0.28 + rng() * 0.22;
            }
            else
            {
                Fidgets += 1;
                Last = Judge.Miss;
            }
        }
    }

    /// <summary>
    /// 줍기 (봉사활동): 제한 시간 안에 방향키로 움직여 쓰레기를 모두 줍는다.
    /// 좌표는 웹과 같다 ("up" = -z). Unity 화면에 그릴 때 z 를 뒤집는다.
    /// </summary>
    public sealed class CollectGame : Minigame
    {
        public override string Kind => "collect";
        public override string Title => "쓰레기 줍기";
        public override string Help => "방향키(WASD)로 움직여 쓰레기를 모두 주우세요!";
        public const double TIME = 14;
        public const int COUNT = 8;
        public const double AREA = 4.2;
        public const double SPEED = 3.4;
        public double X, Z;

        public sealed class Item
        {
            public double X, Z;
            public bool Got;
        }

        public readonly List<Item> Items = new();
        public readonly HashSet<string> Held = new();

        public CollectGame(Rng rng = null)
        {
            rng ??= JsRandom.FromSystem();
            for (int i = 0; i < COUNT; i++)
            {
                double a = (double)i / COUNT * Math.PI * 2 + rng() * 0.5;
                double r = 1.6 + rng() * (AREA - 1.8);
                Items.Add(new Item { X = Math.Cos(a) * r, Z = Math.Sin(a) * r });
            }
        }

        public int Count => Items.Count(i => i.Got);
        public double Remaining => Math.Max(0, TIME - Time);
        public override double Ratio => (double)Count / COUNT;

        public override void Update(double dt)
        {
            base.Update(dt);
            if (Done) return;
            int dx = (Held.Contains("right") ? 1 : 0) - (Held.Contains("left") ? 1 : 0);
            int dz = (Held.Contains("down") ? 1 : 0) - (Held.Contains("up") ? 1 : 0);
            double len = Math.Sqrt(dx * dx + dz * dz);
            if (len > 0)
            {
                double lim = AREA + 0.4;
                X = Math.Max(-lim, Math.Min(lim, X + dx / len * SPEED * dt));
                Z = Math.Max(-lim, Math.Min(lim, Z + dz / len * SPEED * dt));
            }
            foreach (var it in Items)
                if (!it.Got && Hypot(it.X - X, it.Z - Z) < 0.65) it.Got = true;
            if (Count == COUNT || Time >= TIME) Done = true;
        }

        /// <summary>JS Math.hypot 과 같은 값</summary>
        static double Hypot(double a, double b) => Math.Sqrt(a * a + b * b);

        public override void Press(string key)
        {
            if (key == "left" || key == "right" || key == "up" || key == "down") Held.Add(key);
        }

        public override void Release(string key) => Held.Remove(key);
    }
}
