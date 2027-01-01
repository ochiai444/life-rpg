// 성장 시뮬레이션 규칙 (화면·저장과 분리된 순수 로직). 웹판 web/src/core/rules.ts 와 같은 규칙.
//
// 아기 → 유치원생 → 초등학생 → 중학생 → 고등학생은 '행동'을 골라 키우고, 레벨이 오르면 다음 단계로 성장한다.
// 하루는 아침·오후·저녁 3칸이고 행동 1번이 1칸(=1턴). 저녁이 지나면 밤잠으로 피로가 회복된다.
// 고등학생을 마치면 스탯으로 진학 대학·학과·엔딩이 정해지고, 대학생부터는 실제 성적 입력으로 XP를 얻는다.
using System;
using System.Collections.Generic;
using System.Linq;

namespace LifeRpg.Core
{
    /// <summary>본편 스탯 (시즌 모드의 SeasonStat 과 다름). 순서는 웹의 STAT_KEYS 와 같다</summary>
    public enum StatKey { Intel, Strength, Sense, Social }

    /// <summary>미니게임 결과 등급. 순서는 웹의 GRADES 와 같다 (좋은 것부터)</summary>
    public enum Grade { Perfect, Great, Good, Bad }

    public enum StageKey { Baby, Kinder, Elementary, Middle, High, University }

    /// <summary>행동. 앞의 넷은 StatKey 와 같은 번호</summary>
    public enum ActionKey { Intel, Strength, Sense, Social, Rest, Job }

    public sealed class GameAction
    {
        public ActionKey Key;
        public string Name;
        public StatKey? Stat;
        public int Fatigue;
    }

    public sealed class Stage
    {
        public StageKey Key;
        public string Name;
        public string Icon;
        public int MinLevel;
        public GameAction[] Actions;
    }

    /// <summary>캐릭터 상태. 규칙 함수는 이것을 바꾸지 않고 새 상태를 돌려준다</summary>
    public sealed class Character
    {
        public string Name = "모험가";
        public int Xp;
        public int[] Stats = new int[4];
        public double Fatigue;
        public int Turn;
        public string University;
        public string Major;
        public string Ending;

        public int this[StatKey k]
        {
            get => Stats[(int)k];
            set => Stats[(int)k] = value;
        }

        public Character Clone()
        {
            var c = (Character)MemberwiseClone();
            c.Stats = (int[])Stats.Clone();
            return c;
        }
    }

    public sealed class Ending
    {
        public string Key, Title, Description, Icon;
    }

    public sealed class Achievement
    {
        public string Key, Title, Description;
    }

    /// <summary>엔딩을 정할 때 스탯 말고도 보는 것: 동네 사람들과 쌓은 하트 합, 알바 횟수</summary>
    public struct LifeContext
    {
        public int Hearts;
        public int Jobs;
        public LifeContext(int hearts, int jobs) { Hearts = hearts; Jobs = jobs; }
    }

    public sealed class ActionResult
    {
        public Character State;
        public string Message;
        public int XpGained;
        public Stage StageChanged;
        public bool Admitted;
        /// <summary>오른 양. 키는 웹과 같은 "intel" … "social", "fatigue" (넣은 순서를 지킨다)</summary>
        public List<KeyValuePair<string, double>> Gains = new();
        public bool NewDay;
        public Grade? Grade;
        public bool Exhausted;

        public double Gain(string key)
        {
            foreach (var kv in Gains) if (kv.Key == key) return kv.Value;
            return 0;
        }

        public bool HasGain(string key) => Gains.Any(kv => kv.Key == key);
    }

    public static class Rules
    {
        public static readonly StatKey[] StatKeys = { StatKey.Intel, StatKey.Strength, StatKey.Sense, StatKey.Social };
        public static readonly string[] StatIds = { "intel", "strength", "sense", "social" };
        public static readonly string[] StatNames = { "지능", "체력", "감성", "사회성" };
        public static readonly string[] StatIcons = { "📘", "💪", "🎨", "💬" };

        public const int XpPerLevel = 100;
        public const int XpPerAction = 20;
        public const int XpPerFirstScore = 20;
        public const int FatigueMax = 100;
        public const int TiredFatigue = 70;
        public const int RestRecovery = 40;
        public const int SleepRecovery = 25;
        const int BaseMainGain = 3;

        public static readonly string[] Slots = { "아침", "오후", "저녁" };

        public static readonly Grade[] Grades = { Core.Grade.Perfect, Core.Grade.Great, Core.Grade.Good, Core.Grade.Bad };
        public static readonly string[] GradeIds = { "PERFECT", "GREAT", "GOOD", "BAD" };
        static readonly double[] Performance = { 2.0, 1.5, 1.0, 0.5 };

        public static string Id(StatKey k) => StatIds[(int)k];
        public static string Name(StatKey k) => StatNames[(int)k];
        public static string Id(Grade g) => GradeIds[(int)g];
        public static double PerformanceOf(Grade g) => Performance[(int)g];

        public static StatKey ParseStat(string id)
        {
            int i = Array.IndexOf(StatIds, id);
            if (i < 0) throw new ArgumentException($"알 수 없는 스탯입니다: {id}");
            return (StatKey)i;
        }

        public static Grade ParseGrade(string id)
        {
            int i = Array.IndexOf(GradeIds, id);
            if (i < 0) throw new ArgumentException($"알 수 없는 등급입니다: {id}");
            return (Grade)i;
        }

        public static readonly string[] ActionIds = { "intel", "strength", "sense", "social", "rest", "job" };
        public static string Id(ActionKey k) => ActionIds[(int)k];

        public static ActionKey ParseAction(string id)
        {
            int i = Array.IndexOf(ActionIds, id);
            if (i < 0) throw new ArgumentException($"알 수 없는 행동입니다: {id}");
            return (ActionKey)i;
        }

        public static readonly string[] StageIds = { "baby", "kinder", "elementary", "middle", "high", "university" };
        public static string Id(StageKey k) => StageIds[(int)k];

        public static StageKey ParseStage(string id)
        {
            int i = Array.IndexOf(StageIds, id);
            if (i < 0) throw new ArgumentException($"알 수 없는 단계입니다: {id}");
            return (StageKey)i;
        }

        static GameAction[] Acts(string intel, string strength, string sense, string social, string rest) => new[]
        {
            new GameAction { Key = ActionKey.Intel, Name = intel, Stat = StatKey.Intel, Fatigue = 20 },
            new GameAction { Key = ActionKey.Strength, Name = strength, Stat = StatKey.Strength, Fatigue = 15 },
            new GameAction { Key = ActionKey.Sense, Name = sense, Stat = StatKey.Sense, Fatigue = 15 },
            new GameAction { Key = ActionKey.Social, Name = social, Stat = StatKey.Social, Fatigue = 10 },
            new GameAction { Key = ActionKey.Rest, Name = rest, Stat = null, Fatigue = -RestRecovery },
        };

        public static readonly Stage[] Stages =
        {
            new Stage { Key = StageKey.Baby, Name = "아기", Icon = "👶", MinLevel = 1, Actions = Acts("그림책 보기", "우유 먹고 쑥쑥", "옹알이 노래", "까꿍 놀이", "낮잠 자기") },
            new Stage { Key = StageKey.Kinder, Name = "유치원생", Icon = "🧒", MinLevel = 3, Actions = Acts("블록 쌓기", "놀이터 뛰어놀기", "크레파스 그림", "소꿉놀이", "낮잠 자기") },
            new Stage { Key = StageKey.Elementary, Name = "초등학생", Icon = "🎒", MinLevel = 5, Actions = Acts("받아쓰기 공부", "태권도 학원", "피아노 학원", "친구 생일파티", "푹 쉬기") },
            new Stage { Key = StageKey.Middle, Name = "중학생", Icon = "📘", MinLevel = 8, Actions = Acts("시험 공부", "축구 하기", "밴드 동아리", "학생회 활동", "푹 쉬기") },
            new Stage { Key = StageKey.High, Name = "고등학생", Icon = "📝", MinLevel = 11, Actions = Acts("야간 자율학습", "농구 슛 연습", "댄스 실기", "봉사활동", "푹 쉬기") },
            new Stage { Key = StageKey.University, Name = "대학생", Icon = "🎓", MinLevel = 14, Actions = new GameAction[0] },
        };

        public static Stage StageOf(StageKey k) => Stages[(int)k];

        public const int UniversityLevel = 14;
        static readonly (int year, int min)[] UniversityYears = { (1, 14), (2, 18), (3, 22), (4, 26) };
        static readonly (int low, int high)[] StageAges = { (0, 3), (4, 6), (7, 12), (13, 15), (16, 18) };
        static readonly (int threshold, string rank, string name)[] UniversityTiers =
            { (280, "S", "한빛대학교"), (210, "A", "푸른숲대학교"), (140, "B", "새싹대학교"), (0, "C", "들꽃대학교") };
        public static readonly string[] Majors = { "컴퓨터공학과", "체육교육과", "시각디자인과", "경영학과" };
        static readonly StatKey[] SideStat = { StatKey.Sense, StatKey.Social, StatKey.Intel, StatKey.Strength };

        public static Character NewCharacter(string name = "모험가") => new Character { Name = name };

        public static int LevelForXp(int xp) => (int)Math.Floor((double)xp / XpPerLevel) + 1;
        public static (int, int) XpProgress(int xp) => (xp % XpPerLevel, XpPerLevel);
        public static int Level(Character c) => LevelForXp(c.Xp);

        /// <summary>선수 카드의 종합 능력치(OVR): 스탯 평균 0 → 40, 100 → 99</summary>
        public static int Overall(Character c)
        {
            double avg = c.Stats.Sum() / 4.0;
            return (int)Math.Min(99, JsMath.Round(40 + Math.Min(avg, 100) * 0.59));
        }

        public static int Day(Character c) => (int)Math.Floor((double)c.Turn / Slots.Length) + 1;
        public static string Slot(Character c) => Slots[c.Turn % Slots.Length];
        public static int SlotIndex(Character c) => c.Turn % Slots.Length;

        public static Stage StageForLevel(int lv)
        {
            var current = Stages[0];
            foreach (var s in Stages) if (lv >= s.MinLevel) current = s;
            return current;
        }

        public static Stage StageOf(Character c) => StageForLevel(Level(c));

        public static Stage NextStage(Stage s)
        {
            int i = Array.IndexOf(Stages, s);
            return i + 1 < Stages.Length ? Stages[i + 1] : null;
        }

        public static int UniversityYear(int lv)
        {
            int year = 1;
            foreach (var (y, min) in UniversityYears) if (lv >= min) year = y;
            return year;
        }

        public static int Age(Character c)
        {
            var s = StageOf(c);
            if (s.Key == StageKey.University) return 18 + UniversityYear(Level(c));
            var (low, high) = StageAges[(int)s.Key];
            var nxt = NextStage(s);
            int start = (s.MinLevel - 1) * XpPerLevel;
            int end = (nxt.MinLevel - 1) * XpPerLevel;
            double fraction = (double)(c.Xp - start) / (end - start);
            return (int)Math.Min(high, low + Math.Floor(fraction * (high - low + 1)));
        }

        public static int StatTotal(int[] s) => s.Sum();

        /// <summary>가장 높은 스탯 (동점이면 StatKeys 순서)</summary>
        public static StatKey TopStat(int[] s)
        {
            var best = StatKey.Intel;
            foreach (var k in StatKeys) if (s[(int)k] > s[(int)best]) best = k;
            return best;
        }

        public static (string university, string major) Admission(int[] stats)
        {
            int total = StatTotal(stats);
            var tier = UniversityTiers.First(t => total >= t.threshold);
            return ($"[{tier.rank}] {tier.name}", Majors[(int)TopStat(stats)]);
        }

        public static string StageTitle(Character c)
        {
            var s = StageOf(c);
            if (s.Key == StageKey.University && c.University != null) return $"{c.University} {c.Major} {UniversityYear(Level(c))}학년";
            return s.Name;
        }

        public static string GoalText(Character c)
        {
            var nxt = NextStage(StageOf(c));
            if (nxt == null) return "컴퓨터에서 성적을 입력하면 처음 입력할 때마다 +20 XP";
            int xpLeft = (nxt.MinLevel - 1) * XpPerLevel - c.Xp;
            int turnsLeft = (int)Math.Ceiling((double)xpLeft / XpPerAction);
            if (nxt.Key == StageKey.University)
            {
                var (u, m) = Admission(c.Stats);
                return $"대학 입시까지 {turnsLeft}턴 · 예상 진학: {u} {m}";
            }
            return $"다음 성장: {nxt.Name} (Lv.{nxt.MinLevel})까지 {turnsLeft}턴";
        }

        /// <summary>주 스탯 · 관련 스탯 상승량. GREAT 는 3 × 1.5 = 4.5 → 웹과 같이 5 (JS Math.round)</summary>
        public static (int main, int side) StatGain(double fatigue, Grade grade = Core.Grade.Good)
        {
            if (fatigue >= FatigueMax) return (0, 0);
            if (fatigue >= TiredFatigue) return (1, 0);
            return (Math.Max(1, JsMath.RoundToInt(BaseMainGain * PerformanceOf(grade))), 1);
        }

        /// <summary>카페 알바: 중학생부터. 스탯 대신 코인을 벌고(Extras.JobPay) 사회성이 조금 오른다</summary>
        public static readonly GameAction JobAction = new GameAction { Key = ActionKey.Job, Name = "카페 알바", Stat = StatKey.Social, Fatigue = 15 };
        public const StageKey JobMinStage = StageKey.Middle;

        public static bool CanWork(Character c)
        {
            var k = StageOf(c).Key;
            return k >= JobMinStage && k < StageKey.University;
        }

        public static GameAction FindAction(Stage stage, ActionKey key) => stage.Actions.FirstOrDefault(a => a.Key == key);

        /// <summary>행동 하나를 수행한 새 상태. 원래 상태는 바꾸지 않는다. bonus: 날씨 등으로 주 스탯에 더해지는 값</summary>
        public static ActionResult ApplyAction(Character state, ActionKey key, Grade grade = Core.Grade.Good, int bonus = 0, LifeContext? ctx = null)
        {
            var stage = StageOf(state);
            if (stage.Key == StageKey.University) throw new InvalidOperationException("대학생은 성적 입력으로 성장합니다.");
            if (key == ActionKey.Job && !CanWork(state)) throw new InvalidOperationException("알바는 중학생부터 할 수 있어요.");
            var action = key == ActionKey.Job ? JobAction : FindAction(stage, key);
            if (action == null) throw new InvalidOperationException($"알 수 없는 행동입니다: {Id(key)}");

            var stats = (int[])state.Stats.Clone();
            var result = new ActionResult();
            var gains = result.Gains;
            bool exhausted = state.Fatigue >= FatigueMax && action.Stat != null;
            string message = "";
            Grade? usedGrade = grade;
            if (action.Stat == null)
            {
                usedGrade = null;
            }
            else
            {
                var stat = action.Stat.Value;
                var (main, side) = StatGain(state.Fatigue, grade);
                if (key == ActionKey.Job) (main, side) = (main > 0 ? 1 : 0, 0); // 알바는 사회성 +1 고정
                else if (main > 0) main += bonus;
                stats[(int)stat] += main;
                var sideStat = SideStat[(int)stat];
                stats[(int)sideStat] += side;
                gains.Add(new KeyValuePair<string, double>(Id(stat), main));
                if (side != 0) gains.Add(new KeyValuePair<string, double>(Id(sideStat), side));
                var parts = gains.Select(kv => $"{StatNames[Array.IndexOf(StatIds, kv.Key)]} +{MiniJson.Number(kv.Value)}").ToList();
                message = parts.Count > 0 ? $"{action.Name}! {string.Join(", ", parts)}" : $"{action.Name}!";
                if (main == 0) message += " (탈진해서 아무것도 얻지 못했어요… 쉬어야 해요)";
                else if (state.Fatigue >= TiredFatigue) message += " (지쳐서 효율이 떨어졌어요)";
            }
            double fatigue = Math.Min(FatigueMax, Math.Max(0, state.Fatigue + action.Fatigue));
            if (action.Stat == null)
            {
                double recovered = state.Fatigue - fatigue;
                message = recovered != 0 ? $"{action.Name} 😴 피로 -{MiniJson.Number(recovered)}" : $"{action.Name} 😴 (이미 기운이 넘쳐요)";
            }
            int turn = state.Turn + 1;
            bool newDay = turn % Slots.Length == 0;
            if (newDay) fatigue = Math.Max(0, fatigue - SleepRecovery);
            var next = state.Clone();
            next.Xp = state.Xp + XpPerAction;
            next.Stats = stats;
            next.Fatigue = fatigue;
            next.Turn = turn;
            var newStage = StageOf(next);
            var stageChanged = newStage.Key != stage.Key ? newStage : null;
            bool admitted = false;
            if (newStage.Key == StageKey.University && next.University == null)
            {
                var (university, major) = Admission(next.Stats);
                next.University = university;
                next.Major = major;
                next.Fatigue = 0;
                next.Ending = EndingFor(next.Stats, ctx).Key;
                admitted = true;
            }
            gains.Add(new KeyValuePair<string, double>("fatigue", next.Fatigue - state.Fatigue));
            result.State = next;
            result.Message = message;
            result.XpGained = XpPerAction;
            result.StageChanged = stageChanged;
            result.Admitted = admitted;
            result.NewDay = newDay;
            result.Grade = usedGrade;
            result.Exhausted = exhausted;
            return result;
        }

        // ---------------- 엔딩 ----------------
        public static readonly Ending[] Endings =
        {
            new Ending { Key = "top_student", Icon = "🏆", Title = "전교 1등, 수석 입학", Description = "모든 걸 해낸 노력의 아이콘. 입학식 대표 연설은 당연히 내 차지!" },
            new Ending { Key = "allrounder", Icon = "🌈", Title = "만능 엔터테이너", Description = "공부도 운동도 예술도 친구도 고루고루. 어디서든 환영받는 사람으로 자랐다." },
            new Ending { Key = "genius_dev", Icon = "💻", Title = "천재 개발자의 꿈", Description = "밤새 문제를 풀던 아이는 세상을 바꿀 코드를 꿈꾸게 되었다." },
            new Ending { Key = "athlete", Icon = "🏅", Title = "국가대표 유망주", Description = "운동장에서 흘린 땀은 거짓말하지 않는다. 다음 목표는 국가대표!" },
            new Ending { Key = "artist", Icon = "🎨", Title = "떠오르는 아티스트", Description = "그림과 음악으로 마음을 표현하는 법을 배웠다. 첫 전시회가 기다려진다." },
            new Ending { Key = "leader", Icon = "👑", Title = "모두의 리더", Description = "어디서든 친구들이 먼저 찾는 사람. 사람을 모으는 힘이 생겼다." },
            new Ending { Key = "town_star", Icon = "🌟", Title = "동네 인기스타", Description = "빵집 아저씨도, 도서관 사서도, 공원 할머니도 모두 내 이름을 안다. 어딜 가도 인사가 쏟아진다." },
            new Ending { Key = "ceo", Icon = "☕", Title = "카페 사장님의 꿈", Description = "알바하며 배운 커피 향과 손님들의 미소. 언젠가 나만의 카페를 열 거야." },
            new Ending { Key = "slow_life", Icon = "🛋️", Title = "느긋한 행복러", Description = "조금 지치고, 조금 쉬어 가며 자랐다. 그래도 하루하루가 즐거웠다." },
            new Ending { Key = "ordinary", Icon = "🌱", Title = "평범해서 더 특별한", Description = "특별한 한 방은 없었지만, 차곡차곡 쌓은 하루들이 나를 만들었다." },
        };

        public static Ending EndingByKey(string key) => Endings.FirstOrDefault(e => e.Key == key);

        static readonly string[] Specialist = { "genius_dev", "athlete", "artist", "leader" };
        public const int TownStarHearts = 25;
        public const int CeoJobs = 10;

        public static Ending EndingFor(int[] stats, LifeContext? ctx = null)
        {
            int total = StatTotal(stats);
            var top = TopStat(stats);
            string key = "ordinary";
            if (total >= 340) key = "top_student";
            else if (stats.Min() >= 50) key = "allrounder";
            else if (ctx is LifeContext a && a.Hearts >= TownStarHearts) key = "town_star";
            else if (ctx is LifeContext b && b.Jobs >= CeoJobs) key = "ceo";
            else if (stats[(int)top] >= 90) key = Specialist[(int)top];
            else if (total < 140) key = "slow_life";
            return EndingByKey(key);
        }

        // ---------------- 업적 ----------------
        public static readonly Achievement[] Achievements =
        {
            new Achievement { Key = "first_step", Title = "첫 걸음", Description = "처음으로 행동하기" },
            new Achievement { Key = "perfect", Title = "완벽주의자", Description = "미니게임에서 PERFECT 받기" },
            new Achievement { Key = "exhausted", Title = "번아웃 주의", Description = "탈진 상태에서 무리하기" },
            new Achievement { Key = "week", Title = "일주일 생존", Description = "8일차 맞이하기" },
            new Achievement { Key = "school_kid", Title = "책가방 메고", Description = "초등학생 되기" },
            new Achievement { Key = "teenager", Title = "사춘기", Description = "중학생 되기" },
            new Achievement { Key = "specialist", Title = "한 우물 파기", Description = "스탯 하나를 80 이상으로" },
            new Achievement { Key = "balanced", Title = "골고루 성장", Description = "모든 스탯 40 이상" },
            new Achievement { Key = "freshman", Title = "새내기", Description = "대학생 되기" },
            new Achievement { Key = "s_rank", Title = "S랭크 합격", Description = "S랭크 대학에 합격하기" },
            new Achievement { Key = "first_grade", Title = "첫 성적표", Description = "대학에서 성적을 처음 입력하기" },
            new Achievement { Key = "rich", Title = "용돈 부자", Description = "코인 200개 모으기" },
            new Achievement { Key = "best_friend", Title = "단짝 친구", Description = "친구 한 명과 하트 10개" },
            new Achievement { Key = "pet_lover", Title = "동물 친구", Description = "고양이를 10번 쓰다듬기" },
            new Achievement { Key = "quest_master", Title = "퀘스트 마스터", Description = "일일 퀘스트 10개 완료" },
            new Achievement { Key = "shopper", Title = "단골 손님", Description = "상점에서 물건 5번 사기" },
            new Achievement { Key = "part_timer", Title = "알바 신입", Description = "카페 알바 5번 하기" },
            new Achievement { Key = "explorer", Title = "동네 탐험가", Description = "동네의 모든 구역 가 보기" },
            new Achievement { Key = "popular", Title = "인싸", Description = "동네 사람 3명과 하트 5개 이상" },
            new Achievement { Key = "league_final", Title = "결승의 저녁", Description = "나이트 리그 결승에 오르기" },
            new Achievement { Key = "league_champion", Title = "나이트 리그 우승", Description = "나이트 리그 결승에서 이기기" },
            new Achievement { Key = "story", Title = "이야기 수집가", Description = "동네 사람의 숨은 이야기 3개 듣기" },
        };

        public static Achievement AchievementByKey(string key) => Achievements.FirstOrDefault(a => a.Key == key);

        /// <summary>순서는 웹과 같다 (Set 에 넣는 순서)</summary>
        public static List<string> AchievementsFor(Character c, ActionResult result = null, bool hasGrades = false)
        {
            var keys = new List<string>();
            void Add(string k) { if (!keys.Contains(k)) keys.Add(k); }
            int idx = (int)StageOf(c).Key;
            if (c.Turn >= 1) Add("first_step");
            if (Day(c) >= 8) Add("week");
            if (idx >= 2) Add("school_kid");
            if (idx >= 3) Add("teenager");
            if (c.Stats.Max() >= 80) Add("specialist");
            if (c.Stats.Min() >= 40) Add("balanced");
            if (c.University != null)
            {
                Add("freshman");
                if (c.University.StartsWith("[S]", StringComparison.Ordinal)) Add("s_rank");
            }
            if (hasGrades) Add("first_grade");
            if (result != null)
            {
                if (result.Grade == Core.Grade.Perfect) Add("perfect");
                if (result.Exhausted) Add("exhausted");
            }
            return keys;
        }

        // ---------------- 성적 계산 ----------------
        public static void ValidateAssessment(double? score, double maxScore, double weight)
        {
            var checks = new (double? v, string label)[] { (maxScore, "만점"), (weight, "반영 비율"), (score, "취득 점수") };
            foreach (var (v, label) in checks)
                if (v is double d && !J.IsFinite(d)) throw new ArgumentException($"{label}은(는) 올바른 숫자로 입력하세요.");
            if (maxScore <= 0) throw new ArgumentException("만점은 0보다 커야 합니다.");
            if (weight < 0 || weight > 100) throw new ArgumentException("반영 비율은 0~100 사이여야 합니다.");
            if (score is double s && (s < 0 || s > maxScore)) throw new ArgumentException("취득 점수는 0 이상, 만점 이하여야 합니다.");
        }

        public static double ItemConverted(double score, double maxScore, double weight)
        {
            ValidateAssessment(score, maxScore, weight);
            return score / maxScore * weight;
        }

        public static double? CourseTotal(IEnumerable<(double? score, double maxScore, double weight)> items)
        {
            double earned = 0, weightSum = 0;
            foreach (var it in items)
            {
                if (it.score == null) continue;
                earned += ItemConverted(it.score.Value, it.maxScore, it.weight);
                weightSum += it.weight;
            }
            return weightSum == 0 ? (double?)null : earned / weightSum * 100;
        }

        /// <summary>등급을 한 단계 올린다 (행운 부적)</summary>
        public static Grade UpgradeGrade(Grade g) => Grades[Math.Max(0, (int)g - 1)];
    }
}
