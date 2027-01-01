// 데이터 파일(Resources/Data/*.json)에서 읽는 대사 · 퀘스트 · 주민 · 상점.
// 일상 대사(daily_talk.json, docs/content 에서 옮김)는 읽을 때 친구 · 주민의 하트 단계별 대사 뒤에 이어 붙이고,
// 날씨 · 시간대 · 시기 조건이 붙은 대사는 Conditional 에 따로 둔다 (고르는 것은 Extras.DailyLine).
// 고르는 대화(conversations.json, docs/content 에서 옮김): 하트 단계마다 대화 3개, NPC 말 → 대답 2~3개 → 반응 (→ 이어지는 말).
// Core 는 UnityEngine 을 모르므로 파일 내용을 문자열로 받는다 (Unity 는 Resources, 테스트는 파일에서 읽어 넘긴다).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace LifeRpg.Core
{
    /// <summary>조건이 맞을 때만 고르는 대사. When 의 갈래(weather · slot · stage)는 모두 맞아야 하고, 한 갈래 안에서는 하나만 맞으면 된다.</summary>
    public sealed class TalkLine
    {
        public string Text;
        public Dictionary<string, string[]> When = new();

        public bool Matches(string weather, string slot, string stage)
        {
            foreach (var kv in When)
            {
                string v = kv.Key switch { "weather" => weather, "slot" => slot, "stage" => stage, _ => null };
                if (v == null || Array.IndexOf(kv.Value, v) < 0) return false;
            }
            return true;
        }
    }

    /// <summary>고르는 대답 하나. tone 은 성격 차이일 뿐 점수가 아니다 (하트에 영향 없음)</summary>
    public sealed class ConvChoice
    {
        public string Tone = "", Text = "", Reply = "";
        public Dictionary<string, string> TextByStage = new();
        /// <summary>고르면 기억해 두는 값 (memory id → value). 없으면 null</summary>
        public string RememberMemory, RememberValue;
        public string TextFor(string stage) => stage != null && TextByStage.TryGetValue(stage, out var t) ? t : Text;
    }

    public sealed class ConvStep
    {
        public string Npc = "";
        public List<ConvChoice> Choices = new();
    }

    /// <summary>고르는 대화: First(NPC 말 → 대답) 뒤에 Next 가 있으면 한 번 더. Recall 이 있으면 예전에 고른 값에 맞춰 첫마디가 바뀐다</summary>
    public sealed class Conversation
    {
        public string Id;
        public ConvStep First = new();
        public ConvStep Next;
        public string RecallMemory;
        public Dictionary<string, string> RecallLines = new();
    }

    public sealed class Friend
    {
        public string Id, Name, Look, Face;
        /// <summary>하트 단계(0~3, 4~6, 7~9, 10)별 대사 (일상 대사 포함)</summary>
        public string[][] Lines;
        /// <summary>하트 단계별 조건 대사</summary>
        public TalkLine[][] Conditional = Array.Empty<TalkLine[]>();
        /// <summary>하트 단계별 고르는 대화</summary>
        public Conversation[][] Conversations = Array.Empty<Conversation[]>();
        /// <summary>일상 대사 뒤에 붙이는 짧은 대답</summary>
        public List<ConvChoice> QuickReplies = new();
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
        /// <summary>해설 (책 읽기 질문)</summary>
        public string Why = "";
    }

    /// <summary>도서관 책 읽기 (books.json, docs/content 에서 옮김): 한 쪽에 두세 줄, 다 읽으면 질문 2개</summary>
    public sealed class Book
    {
        public string Id, Title, Hook;
        public StageKey Stage;
        public string[] Pages;
        public List<Question> Questions = new();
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
        public TalkLine[][] Conditional = Array.Empty<TalkLine[]>();
        public Conversation[][] Conversations = Array.Empty<Conversation[]>();
        public List<ConvChoice> QuickReplies = new();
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
        /// <summary>집에서 엄마와 고르는 대화 (유치원생~고등학생, home_talk.json)</summary>
        public Dictionary<StageKey, Conversation[]> HomeTalks = new();
        public List<Book> Books = new();
        public Dictionary<StageKey, string> StageTexts = new();
        public List<string> WaveMine = new(), WaveReplies = new(), CatLines = new();
        public Dictionary<string, string> WaveResidents = new();
        public string WaveOther = "👋 안녕!";

        public List<QuestTemplate> QuestPool = new();
        public int QuestReward = 20, AllQuestsBonus = 30, QuestsPerDay = 3;

        public int[] StoryHearts = { 5, 10 };
        public List<Resident> Residents = new();
        public List<ShopItem> ShopItems = new();
        /// <summary>큰 줄거리 이벤트 (story_events.json). 게임에서 열리는 것은 StoryEvent.Ready 뿐</summary>
        public List<StoryEvent> StoryEvents = new();
        /// <summary>나이트 리그 (league.json). 없으면 null: 대회 없이</summary>
        public LeagueData League;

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

            string daily = null;
            try { daily = read("daily_talk"); } catch (Exception) { }   // 없으면 원래 대사만
            if (!string.IsNullOrEmpty(daily)) AddDailyTalk(d, MiniJson.Parse(daily));

            string convs = null;
            try { convs = read("conversations"); } catch (Exception) { }   // 없으면 일상 대사만
            if (!string.IsNullOrEmpty(convs)) AddConversations(d, MiniJson.Parse(convs));

            string home = null;
            try { home = read("home_talk"); } catch (Exception) { }   // 없으면 집에서도 일상 대사만
            if (!string.IsNullOrEmpty(home) && J.Get(MiniJson.Parse(home), "mom") is Dictionary<string, object> byStage)
                foreach (var kv in byStage) d.HomeTalks[Rules.ParseStage(kv.Key)] = Convs(new List<object> { kv.Value })[0];

            // 도서관 책: books.json 뒤에 books_more.json(같은 형식, 15권 더)을 이어 붙인다. 같은 id 는 한 번만
            foreach (var file in new[] { "books", "books_more" })
            {
            string books = null;
            try { books = read(file); } catch (Exception) { }
            if (!string.IsNullOrEmpty(books))
                foreach (var b in (J.Arr(J.Get(MiniJson.Parse(books), "books")) ?? new List<object>()).Where(b => d.Books.All(x => x.Id != J.Str(b, "id"))))
                    d.Books.Add(new Book
                    {
                        Id = J.Str(b, "id"),
                        Title = J.Str(b, "title"),
                        Hook = J.Str(b, "hook", ""),
                        Stage = Rules.ParseStage(J.Str(b, "stage")),
                        Pages = J.Strings(J.Get(b, "pages")).ToArray(),
                        Questions = (J.Arr(J.Get(b, "questions")) ?? new List<object>()).Select(q => new Question
                        {
                            Q = J.Str(q, "q"),
                            Choices = J.Strings(J.Get(q, "choices")).ToArray(),
                            Answer = J.Int(q, "answer"),
                            Why = J.Str(q, "why", ""),
                        }).ToList(),
                    });
            }

            string story = null;
            try { story = read("story_events"); } catch (Exception) { }   // 없으면 줄거리 없이
            if (!string.IsNullOrEmpty(story)) d.StoryEvents = StoryEvent.Parse(MiniJson.Parse(story));
            string league = null;
            try { league = read("league"); } catch (Exception) { }
            if (!string.IsNullOrEmpty(league)) d.League = LeagueData.Parse(MiniJson.Parse(league));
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

        /// <summary>일상 대사: 같은 하트 단계 대사 뒤에 이어 붙이고 조건 대사는 따로</summary>
        static void AddDailyTalk(GameData d, object dt)
        {
            if (J.Get(dt, "friends") is Dictionary<string, object> fr)
                foreach (var kv in fr)
                {
                    if (!d.Friends.TryGetValue(Rules.ParseStage(kv.Key), out var f) || f.Id != J.Str(kv.Value, "id")) continue;
                    f.Lines = Append(f.Lines, Lines(J.Get(kv.Value, "lines")));
                    f.Conditional = Conditional(J.Get(kv.Value, "conditional"));
                }
            foreach (var r in J.Arr(J.Get(dt, "residents")) ?? new List<object>())
            {
                var res = d.Residents.FirstOrDefault(x => x.Id == J.Str(r, "id"));
                if (res == null) continue;
                res.Lines = Append(res.Lines, Lines(J.Get(r, "lines")));
                res.Conditional = Conditional(J.Get(r, "conditional"));
            }
        }

        /// <summary>고르는 대화: friends 는 시기, residents 는 id 로 맞춘다</summary>
        static void AddConversations(GameData d, object cv)
        {
            if (J.Get(cv, "friends") is Dictionary<string, object> fr)
                foreach (var kv in fr)
                {
                    if (!d.Friends.TryGetValue(Rules.ParseStage(kv.Key), out var f) || f.Id != J.Str(kv.Value, "id")) continue;
                    f.Conversations = Convs(J.Get(kv.Value, "conversations"));
                    f.QuickReplies = Choices(J.Get(kv.Value, "quickReplies"));
                }
            foreach (var r in J.Arr(J.Get(cv, "residents")) ?? new List<object>())
            {
                var res = d.Residents.FirstOrDefault(x => x.Id == J.Str(r, "id"));
                if (res == null) continue;
                res.Conversations = Convs(J.Get(r, "conversations"));
                res.QuickReplies = Choices(J.Get(r, "quickReplies"));
            }
        }

        static Conversation[][] Convs(object o) =>
            (J.Arr(o) ?? new List<object>()).Select(tier => (J.Arr(tier) ?? new List<object>()).Select(ReadConversation)
                .Where(c => c.Id != null && c.First.Choices.Count > 0).ToArray()).ToArray();

        /// <summary>고르는 대화 하나 (줄거리 대본의 talk 도 같은 형식)</summary>
        internal static Conversation ReadConversation(object c)
        {
            var conv = new Conversation
            {
                Id = J.Str(c, "id"),
                First = new ConvStep { Npc = J.Str(c, "npc", ""), Choices = Choices(J.Get(c, "choices")) },
            };
            var next = J.Get(c, "next");
            if (next is Dictionary<string, object>)
                conv.Next = new ConvStep { Npc = J.Str(next, "npc", ""), Choices = Choices(J.Get(next, "choices")) };
            var recall = J.Get(c, "recall");
            if (recall is Dictionary<string, object>)
            {
                conv.RecallMemory = J.Str(recall, "memory");
                if (J.Get(recall, "lines") is Dictionary<string, object> lines)
                    foreach (var kv in lines) if (kv.Value is string line) conv.RecallLines[kv.Key] = line;
            }
            return conv;
        }

        static List<ConvChoice> Choices(object o) =>
            (J.Arr(o) ?? new List<object>()).Select(ch =>
            {
                var c = new ConvChoice { Tone = J.Str(ch, "tone", ""), Text = J.Str(ch, "text", ""), Reply = J.Str(ch, "reply", "") };
                if (J.Get(ch, "textByStage") is Dictionary<string, object> tb)
                    foreach (var kv in tb) if (kv.Value is string t) c.TextByStage[kv.Key] = t;
                var rem = J.Get(ch, "remember");
                if (rem is Dictionary<string, object>) { c.RememberMemory = J.Str(rem, "memory"); c.RememberValue = J.Str(rem, "value"); }
                return c;
            }).ToList();

        static string[][] Append(string[][] a, string[][] b) =>
            Enumerable.Range(0, Math.Max(a.Length, b.Length))
                .Select(i => (i < a.Length ? a[i] : Array.Empty<string>()).Concat(i < b.Length ? b[i] : Array.Empty<string>()).ToArray()).ToArray();

        static TalkLine[][] Conditional(object o) =>
            (J.Arr(o) ?? new List<object>()).Select(tier => (J.Arr(tier) ?? new List<object>()).Select(l =>
            {
                var t = new TalkLine { Text = J.Str(l, "text") };
                if (J.Get(l, "when") is Dictionary<string, object> w)
                    foreach (var kv in w) t.When[kv.Key] = J.Strings(kv.Value).ToArray();
                return t;
            }).ToArray()).ToArray();

        static string[][] Lines(object o) =>
            (J.Arr(o) ?? new List<object>()).Select(tier => J.Strings(tier).ToArray()).ToArray();
    }
}
