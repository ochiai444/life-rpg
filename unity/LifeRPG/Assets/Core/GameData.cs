// 데이터 파일(Resources/Data/*.json)에서 읽는 대사 · 퀘스트 · 주민 · 상점.
// Core 는 UnityEngine 을 모르므로 파일 내용을 문자열로 받는다 (Unity 는 Resources, 테스트는 파일에서 읽어 넘긴다).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace LifeRpg.Core
{
    public sealed class Friend
    {
        public string Id, Name, Look, Face;
        /// <summary>하트 단계(0~3, 4~6, 7~9, 10)별 대사</summary>
        public string[][] Lines;
    }

    public sealed class Talk
    {
        public string Question;
        public (string text, int score)[] Answers;
    }

    public sealed class Question
    {
        public string Q;
        public string[] Choices;
        public int Answer;
    }

    public sealed class ResidentStory
    {
        public string Title, Text;
        public int Coins;
    }

    public sealed class Resident
    {
        public string Id, Name, Look, Face;
        public DistrictKey District;
        /// <summary>Unity 좌표 (웹 좌표의 z 를 뒤집은 값)</summary>
        public double X, Z;
        public string[][] Lines;
        public SortedDictionary<int, ResidentStory> Stories = new();
    }

    public enum ItemKind { Consumable, Wearable }

    public sealed class ShopItem
    {
        public string Key, Name, Icon, Text;
        public int Price;
        public ItemKind Kind;
        /// <summary>먹으면 줄어드는 피로 (없으면 0)</summary>
        public int Relief;
    }

    public sealed class QuestTemplate
    {
        public string Kind;
        public bool UsesStat, UsesDistrict;
        public int Goal;
        public string Text;
    }

    public sealed class GameData
    {
        public Dictionary<StageKey, Friend> Friends = new();
        public List<Talk> Talks = new();
        public List<Question> Spelling = new();
        public Dictionary<StageKey, string> StageTexts = new();
        public List<string> WaveMine = new(), WaveReplies = new(), CatLines = new();
        public Dictionary<string, string> WaveResidents = new();
        public string WaveOther = "👋 안녕!";

        public List<QuestTemplate> QuestPool = new();
        public int QuestReward = 20, AllQuestsBonus = 30, QuestsPerDay = 3;

        public int[] StoryHearts = { 5, 10 };
        public List<Resident> Residents = new();
        public List<ShopItem> ShopItems = new();

        public static readonly string[] FileNames = { "dialogue", "quests", "residents", "shop" };

        /// <summary>지금 쓰는 데이터 (게임 시작 때, 테스트 SetUp 에서 정한다)</summary>
        public static GameData Current { get; set; }

        public static GameData Require() => Current ?? throw new InvalidOperationException("GameData.Current 가 비어 있어요. 데이터 파일을 먼저 읽으세요.");

        public Resident ResidentById(string id) => Residents.FirstOrDefault(r => r.Id == id);
        public ShopItem Item(string key) => ShopItems.FirstOrDefault(i => i.Key == key);

        /// <summary>폴더 안의 dialogue.json · quests.json · residents.json · shop.json 을 읽는다</summary>
        public static GameData FromFolder(string folder) =>
            FromJson(name => File.ReadAllText(Path.Combine(folder, name + ".json")));

        /// <summary>read("dialogue") 처럼 이름으로 JSON 문자열을 돌려주는 함수를 받는다</summary>
        public static GameData FromJson(Func<string, string> read)
        {
            var d = new GameData();
            var dia = MiniJson.Parse(read("dialogue"));
            if (J.Get(dia, "friends") is Dictionary<string, object> friends)
                foreach (var kv in friends)
                    d.Friends[Rules.ParseStage(kv.Key)] = new Friend
                    {
                        Id = J.Str(kv.Value, "id"),
                        Name = J.Str(kv.Value, "name"),
                        Look = J.Str(kv.Value, "look"),
                        Face = J.Str(kv.Value, "face", "🙂"),
                        Lines = Lines(J.Get(kv.Value, "lines")),
                    };
            foreach (var t in J.Arr(J.Get(dia, "talks")) ?? new List<object>())
                d.Talks.Add(new Talk
                {
                    Question = J.Str(t, "question"),
                    Answers = (J.Arr(J.Get(t, "answers")) ?? new List<object>()).Select(a => (J.Str(a, "text"), J.Int(a, "score"))).ToArray(),
                });
            foreach (var q in J.Arr(J.Get(dia, "spelling")) ?? new List<object>())
                d.Spelling.Add(new Question { Q = J.Str(q, "q"), Choices = J.Strings(J.Get(q, "choices")).ToArray(), Answer = J.Int(q, "answer") });
            if (J.Get(dia, "stageTexts") is Dictionary<string, object> texts)
                foreach (var kv in texts) d.StageTexts[Rules.ParseStage(kv.Key)] = kv.Value as string;
            var waves = J.Get(dia, "waves");
            d.WaveMine = J.Strings(J.Get(waves, "mine"));
            d.WaveReplies = J.Strings(J.Get(waves, "replies"));
            if (J.Get(waves, "residents") is Dictionary<string, object> wr)
                foreach (var kv in wr) d.WaveResidents[kv.Key] = kv.Value as string;
            d.WaveOther = J.Str(waves, "other", d.WaveOther);
            d.CatLines = J.Strings(J.Get(dia, "cat"));

            var quests = MiniJson.Parse(read("quests"));
            d.QuestReward = J.Int(quests, "reward", 20);
            d.AllQuestsBonus = J.Int(quests, "allBonus", 30);
            d.QuestsPerDay = J.Int(quests, "perDay", 3);
            foreach (var q in J.Arr(J.Get(quests, "pool")) ?? new List<object>())
                d.QuestPool.Add(new QuestTemplate
                {
                    Kind = J.Str(q, "kind"),
                    UsesStat = J.Bool(q, "stat"),
                    UsesDistrict = J.Bool(q, "district"),
                    Goal = J.Int(q, "goal", 1),
                    Text = J.Str(q, "text", ""),
                });

            var res = MiniJson.Parse(read("residents"));
            var hearts = J.Arr(J.Get(res, "storyHearts"));
            if (hearts != null) d.StoryHearts = hearts.Select(h => (int)J.ToNumber(h)).ToArray();
            foreach (var r in J.Arr(J.Get(res, "residents")) ?? new List<object>())
            {
                var pos = J.Arr(J.Get(r, "pos"));
                var resident = new Resident
                {
                    Id = J.Str(r, "id"),
                    Name = J.Str(r, "name"),
                    Look = J.Str(r, "look"),
                    Face = J.Str(r, "face"),
                    District = Extras.ParseDistrict(J.Str(r, "district")),
                    X = J.ToNumber(pos[0]),
                    Z = J.ToNumber(pos[1]),
                    Lines = Lines(J.Get(r, "lines")),
                };
                if (J.Get(r, "stories") is Dictionary<string, object> st)
                    foreach (var kv in st)
                        resident.Stories[int.Parse(kv.Key)] = new ResidentStory { Title = J.Str(kv.Value, "title"), Text = J.Str(kv.Value, "text"), Coins = J.Int(kv.Value, "coins") };
                d.Residents.Add(resident);
            }

            var shop = MiniJson.Parse(read("shop"));
            foreach (var i in J.Arr(J.Get(shop, "items")) ?? new List<object>())
                d.ShopItems.Add(new ShopItem
                {
                    Key = J.Str(i, "key"),
                    Name = J.Str(i, "name"),
                    Icon = J.Str(i, "icon"),
                    Price = J.Int(i, "price"),
                    Kind = J.Str(i, "kind") == "wearable" ? ItemKind.Wearable : ItemKind.Consumable,
                    Text = J.Str(i, "text", ""),
                    Relief = J.Int(i, "relief"),
                });
            return d;
        }

        static string[][] Lines(object o) =>
            (J.Arr(o) ?? new List<object>()).Select(tier => J.Strings(tier).ToArray()).ToArray();
    }
}
