// 웹판에서 늘어난 상호작용 규칙 (순수 로직): 코인·상점·일일 퀘스트·날씨·랜덤 이벤트·친구 호감도·구역·동네 사람.
// 웹판 web/src/core/extras.ts 와 같은 규칙. 대사 · 퀘스트 문구 · 주민 · 상점은 GameData(데이터 파일)에서 온다.
using System;
using System.Collections.Generic;
using System.Linq;

namespace LifeRpg.Core
{
    public enum Weather { Sunny, Rain, Breeze, Festival }

    public enum DistrictKey { Plaza, School, Park, Shops, Culture, Home }

    public sealed class WeatherInfo
    {
        public string Name, Icon, Text;
        public StatKey Stat;
    }

    public sealed class Quest
    {
        public string Id, Kind, Text;
        public StatKey? Stat;
        public DistrictKey? District;
        public int Goal, Progress, Reward;

        public Quest Clone() => (Quest)MemberwiseClone();
        public bool Done => Progress >= Goal;
    }

    /// <summary>퀘스트를 움직이는 일: action(행동) · pickup · talk · pet · buy · wave · job · memory · visit</summary>
    public struct QuestEvent
    {
        public string Type;
        public StatKey? Stat;
        public Grade? Grade;
        public DistrictKey? District;

        public static QuestEvent Of(string type) => new QuestEvent { Type = type };
        public static QuestEvent Action(StatKey? stat, Grade? grade) => new QuestEvent { Type = "action", Stat = stat, Grade = grade };
        public static QuestEvent Visit(DistrictKey d) => new QuestEvent { Type = "visit", District = d };
    }

    public sealed class DayEvent
    {
        public string Key, Icon, Title, Text;
        public int Coins, Fatigue;
        public StatKey? Stat;
    }

    public sealed class District
    {
        public DistrictKey Key;
        public string Name, Icon, Color;
        /// <summary>x0, z0, x1, z1 (Unity 좌표: 웹 사각형의 z 를 뒤집은 값)</summary>
        public double X0, Z0, X1, Z1;

        public bool Contains(double x, double z) => x >= X0 && x <= X1 && z >= Z0 && z <= Z1;
    }

    public static class Extras
    {
        // ---------------- 코인 ----------------
        static readonly int[] CoinForGradeTable = { 15, 10, 6, 3 };
        public static int CoinForGrade(Grade g) => CoinForGradeTable[(int)g];
        public const int CoinPickup = 5;
        public const int PickupsPerDay = 6;
        public const double StarChance = 0.25;

        // ---------------- 날씨 ----------------
        public static readonly WeatherInfo[] WeatherTable =
        {
            new WeatherInfo { Name = "맑음", Icon = "☀️", Stat = StatKey.Strength, Text = "햇살 가득! 체력 행동 +1" },
            new WeatherInfo { Name = "비", Icon = "🌧️", Stat = StatKey.Intel, Text = "빗소리에 집중이 잘 돼요. 지능 행동 +1" },
            new WeatherInfo { Name = "꽃바람", Icon = "🌸", Stat = StatKey.Sense, Text = "꽃잎이 날려요. 감성 행동 +1" },
            new WeatherInfo { Name = "동네 축제", Icon = "🎉", Stat = StatKey.Social, Text = "오늘은 축제! 사회성 행동 +1" },
        };
        public static readonly string[] WeatherIds = { "sunny", "rain", "breeze", "festival" };
        public static WeatherInfo Info(Weather w) => WeatherTable[(int)w];

        public static Weather WeatherFor(int day, string seed)
        {
            if (day == 1) return Weather.Sunny;
            var rng = JsRandom.FromString($"{seed}:weather:{day}");
            double roll = rng();
            // 맑음이 가장 흔하고 축제는 드물다
            return roll < 0.4 ? Weather.Sunny : roll < 0.65 ? Weather.Rain : roll < 0.88 ? Weather.Breeze : Weather.Festival;
        }

        // ---------------- 일일 퀘스트 ----------------
        public static int QuestReward => GameData.Require().QuestReward;
        public static int AllQuestsBonus => GameData.Require().AllQuestsBonus;

        /// <summary>그날의 퀘스트 3개. 아기는 상점이 없어서 'buy'를 빼고, 대학생에게는 행동 퀘스트가 없다</summary>
        public static List<Quest> QuestsForDay(int day, StageKey stage, string seed, GameData data = null)
        {
            data ??= GameData.Require();
            var rng = JsRandom.FromString($"{seed}:quest:{day}");
            var stat = Rules.StatKeys[(int)Math.Floor(rng() * 4)];
            var visitable = Districts.Where(d => d.Key != DistrictKey.Plaza).ToList();
            var district = visitable[(int)Math.Floor(rng() * visitable.Count)];
            bool working = stage == StageKey.Middle || stage == StageKey.High;
            bool town = stage != StageKey.Baby;
            var pool = data.QuestPool.Select(t => new Quest
            {
                Kind = t.Kind,
                Stat = t.UsesStat ? stat : (StatKey?)null,
                District = t.UsesDistrict ? district.Key : (DistrictKey?)null,
                Goal = t.Goal,
                Text = t.Text.Replace("{stat}", Rules.Name(stat)).Replace("{districtIcon}", district.Icon).Replace("{district}", district.Name),
            });
            var allowed = pool.Where(q =>
                !(q.Kind == "buy" && !town) &&
                !(q.Kind == "visit" && !town) &&
                !(q.Kind == "talk" && q.Goal > 1 && !town) &&
                !(q.Kind == "memory" && (!town || stage == StageKey.University)) &&
                !(q.Kind == "job" && !working) &&
                !(stage == StageKey.University && (q.Kind == "action" || q.Kind == "great"))).ToList();
            var shuffled = Minigames.Shuffle(allowed, rng);
            var unique = shuffled.Where((q, i) => shuffled.FindIndex(x => x.Kind == q.Kind) == i).Take(data.QuestsPerDay).ToList();
            for (int i = 0; i < unique.Count; i++)
            {
                unique[i].Id = $"{day}-{i}";
                unique[i].Progress = 0;
                unique[i].Reward = data.QuestReward;
            }
            return unique;
        }

        public static bool QuestMatches(Quest q, QuestEvent e)
        {
            switch (e.Type)
            {
                case "action":
                    if (q.Kind == "action") return e.Stat == q.Stat;
                    if (q.Kind == "great") return e.Grade == Grade.Great || e.Grade == Grade.Perfect;
                    if (q.Kind == "rest") return e.Stat == null;
                    return false;
                case "visit":
                    return q.Kind == "visit" && q.District == e.District;
                case "pickup":
                case "talk":
                case "pet":
                case "buy":
                case "wave":
                case "job":
                case "memory":
                    return q.Kind == e.Type;
                default:
                    return false;
            }
        }

        /// <summary>이벤트로 퀘스트를 진행시킨다. 방금 완료된 퀘스트들을 함께 돌려준다 (원래 목록은 바꾸지 않는다)</summary>
        public static (List<Quest> quests, List<Quest> completed) ProgressQuests(List<Quest> quests, QuestEvent e)
        {
            var completed = new List<Quest>();
            var next = quests.Select(q =>
            {
                if (q.Progress >= q.Goal || !QuestMatches(q, e)) return q;
                var updated = q.Clone();
                updated.Progress = q.Progress + 1;
                if (updated.Progress >= updated.Goal) completed.Add(updated);
                return updated;
            }).ToList();
            return (next, completed);
        }

        public static bool AllDone(List<Quest> quests) => quests.Count > 0 && quests.All(q => q.Progress >= q.Goal);

        // ---------------- 아침 랜덤 이벤트 ----------------
        public static readonly DayEvent[] DayEvents =
        {
            new DayEvent { Key = "allowance", Icon = "💰", Title = "용돈 받은 날", Text = "할머니가 용돈을 주셨어요!", Coins = 30 },
            new DayEvent { Key = "found", Icon = "🪙", Title = "길에서 주운 동전", Text = "주인을 못 찾아서 저금통에 넣었어요.", Coins = 10 },
            new DayEvent { Key = "goodsleep", Icon = "🛌", Title = "꿀잠", Text = "푹 자고 일어났어요. 몸이 가벼워요!", Fatigue = -20 },
            new DayEvent { Key = "cold", Icon = "🤧", Title = "감기 기운", Text = "콜록콜록… 오늘은 조금 무리하면 안 되겠어요.", Fatigue = 15 },
            new DayEvent { Key = "book", Icon = "📚", Title = "재미있는 책 발견", Text = "밤새 읽은 책이 머리에 쏙쏙!", Stat = StatKey.Intel },
            new DayEvent { Key = "rainbow", Icon = "🌈", Title = "무지개", Text = "창밖에 뜬 무지개를 오래 바라봤어요.", Stat = StatKey.Sense },
            new DayEvent { Key = "letter", Icon = "💌", Title = "친구의 편지", Text = "친구가 쪽지를 몰래 넣어 두었어요.", Stat = StatKey.Social },
            new DayEvent { Key = "stretch", Icon = "🤸", Title = "아침 체조", Text = "일어나자마자 쭉쭉 스트레칭!", Stat = StatKey.Strength },
        };
        public const double DayEventChance = 0.45;

        public static DayEvent DayEventFor(int day, string seed)
        {
            if (day <= 1) return null;
            var rng = JsRandom.FromString($"{seed}:event:{day}");
            if (rng() >= DayEventChance) return null;
            return DayEvents[(int)Math.Floor(rng() * DayEvents.Length)];
        }

        // ---------------- 친구 호감도 ----------------
        public const int HeartMax = 10;
        public const int GiftHearts = 3;
        /// <summary>이 하트에 처음 닿으면 친구가 보답한다 (코인)</summary>
        public static readonly SortedDictionary<int, int> HeartRewards = new() { { 3, 20 }, { 6, 40 }, { 10, 80 } };

        public static int HeartTier(int hearts) => hearts >= HeartMax ? 3 : hearts >= 7 ? 2 : hearts >= 4 ? 1 : 0;

        public static string FriendLine(Friend friend, int hearts, Rng rng = null)
        {
            rng ??= JsRandom.FromSystem();
            var lines = friend.Lines[HeartTier(hearts)];
            return lines[(int)Math.Floor(rng() * lines.Length)];
        }

        /// <summary>
        /// 일상 대사 고르기 (Unity판): 하트 단계의 대사 전부 + 지금 날씨 · 시간대 · 시기에 맞는 조건 대사 중에서,
        /// 방금 한 말(last)은 빼고 하나. (웹판은 주민이 앞의 두 마디 중에서만 고른다)
        /// </summary>
        public static string DailyLine(string[][] lines, TalkLine[][] conditional, int hearts, string weather, string slot, string stage, string last, Rng rng)
        {
            int t = HeartTier(hearts);
            var pool = new List<string>(t < lines.Length ? lines[t] : Array.Empty<string>());
            if (conditional != null && t < conditional.Length)
                foreach (var c in conditional[t])
                    if (c.Matches(weather, slot, stage)) pool.Add(c.Text);
            if (last != null && pool.Count > 1 && pool.Any(x => x != last)) pool.RemoveAll(x => x == last);
            if (pool.Count == 0) return last ?? "";
            return pool[(int)Math.Floor(rng() * pool.Count)];
        }

        /// <summary>하트를 더한 결과와, 새로 닿은 보상 하트들의 코인 합</summary>
        public static (int hearts, int reward) AddHearts(int before, int amount)
        {
            int hearts = Math.Min(HeartMax, before + amount);
            int reward = 0;
            foreach (var kv in HeartRewards) if (before < kv.Key && hearts >= kv.Key) reward += kv.Value;
            return (hearts, reward);
        }

        public const int PetRelief = 5; // 고양이를 쓰다듬으면 피로 -5 (하루 3번까지)
        public const int PetDailyLimit = 3;

        // ---------------- 열린 동네: 구역 (Unity 좌표, 웹 사각형의 z 를 뒤집음) ----------------
        public static readonly double[] WorldBounds = { -56, -46, 56, 46 };

        static District D(DistrictKey key, string name, string icon, double x0, double webZ0, double x1, double webZ1, string color) =>
            new District { Key = key, Name = name, Icon = icon, X0 = x0, Z0 = -webZ1, X1 = x1, Z1 = -webZ0, Color = color };

        public static readonly District[] Districts =
        {
            D(DistrictKey.Plaza, "중앙 광장", "⛲", -13, -11, 13, 22, "#e9dcbf"),
            D(DistrictKey.School, "학교 앞", "🏫", -24, -46, 24, -11, "#ffd8a8"),
            D(DistrictKey.Park, "햇살 공원", "🌳", -56, -30, -13, 20, "#8fd18b"),
            D(DistrictKey.Shops, "상점가", "🛍️", 13, -30, 56, 10, "#ffc9de"),
            D(DistrictKey.Culture, "문화 거리", "🎭", 13, 10, 56, 46, "#d0bfff"),
            D(DistrictKey.Home, "우리 동네", "🏡", -56, 20, -13, 46, "#b2e0f7"),
        };
        public static readonly string[] DistrictIds = { "plaza", "school", "park", "shops", "culture", "home" };
        public static string Id(DistrictKey k) => DistrictIds[(int)k];
        public static District DistrictOf(DistrictKey k) => Districts[(int)k];

        public static DistrictKey ParseDistrict(string id)
        {
            int i = Array.IndexOf(DistrictIds, id);
            if (i < 0) throw new ArgumentException($"알 수 없는 구역입니다: {id}");
            return (DistrictKey)i;
        }

        /// <summary>Unity 좌표 (x, z) 의 구역. 광장은 가운데라 다른 구역보다 나중에 본다</summary>
        public static District DistrictAt(double x, double z)
        {
            foreach (var d in Districts) if (d.Key != DistrictKey.Plaza && d.Contains(x, z)) return d;
            return Districts[0].Contains(x, z) ? Districts[0] : null;
        }

        // ---------------- 카페 알바 ----------------
        static readonly int[] JobPayTable = { 60, 45, 30, 15 };
        public static int JobPay(Grade g) => JobPayTable[(int)g];

        // ---------------- 동네 사람들 ----------------
        /// <summary>하트가 before → after 로 오를 때 새로 열린 이야기들</summary>
        public static List<ResidentStory> StoriesUnlocked(Resident r, int before, int after, GameData data = null)
        {
            data ??= GameData.Require();
            return data.StoryHearts.Where(h => before < h && after >= h && r.Stories.ContainsKey(h)).Select(h => r.Stories[h]).ToList();
        }
    }
}
