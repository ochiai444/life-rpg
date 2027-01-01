// 저장 데이터 (웹판 web/src/core/save.ts 의 SaveData 를 옮김). 업적·엔딩 도감은 새 게임을 해도 남는다.
//
// 버전
//   1: 웹판 저장 (localStorage "life-rpg-save-v1"). version 이 없으면 1 로 본다.
//   2: Unity판. 1 에 meta(어디서 왔는지·만든 때·저장한 때)를 더했다.
// 읽을 때: JSON → 버전 확인(더 새 버전이면 거절) → 1→2 이관 → 값 검사·기본값 채우기(Normalize).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace LifeRpg.Core
{
    public sealed class Assessment
    {
        public int Id;
        public string Name = "";
        public double? Score;
        public double MaxScore = 100;
        public double Weight;
        /// <summary>처음 점수를 입력해서 XP를 받았는지</summary>
        public bool XpGiven;
    }

    public sealed class Course
    {
        public int Id;
        public string Name = "";
        public int Credits = 3;
        public List<Assessment> Assessments = new();
    }

    public sealed class DiaryEntry
    {
        public int Day;
        public string Slot = "";
        public string Text = "";
    }

    public sealed class SaveMeta
    {
        /// <summary>unity · web · desktop</summary>
        public string Source = "unity";
        public string CreatedAt = "";
        public string SavedAt = "";
    }

    public sealed class QuestState
    {
        public int Day;
        public string Stage;
        public List<Quest> List = new();
        public bool BonusClaimed;
    }

    public sealed class SaveData
    {
        public const int CurrentVersion = 2;
        public const string WebSaveKey = "life-rpg-save-v1";
        public const int MaxCredits = 30;

        public int Version = CurrentVersion;
        /// <summary>날씨·퀘스트를 정하는 판마다의 시드 (문자열: 웹과 같은 값을 쓰려고)</summary>
        public string Seed = "";
        public Character Character;
        public string Look = "male-a";
        public double Coins;
        public Dictionary<string, int> Inventory = new();
        public List<string> Owned = new();
        public string Equipped;
        public bool Luck;
        public Dictionary<string, int> Hearts = new();
        public Dictionary<string, int> TalkedDay = new();
        /// <summary>고르는 대화: 고른 대답(대화 id[/next] → 몇 번째), 기억해 둔 값(memory id → value),
        /// NPC 마다 방금 한 대화 id 와 일상 대사, 방금 읽은 책. 예전 저장에는 없으니 빈 값으로 읽는다 (버전은 그대로 2)</summary>
        public Dictionary<string, int> TalkAnswers = new();
        public Dictionary<string, string> TalkMemory = new();
        public Dictionary<string, string> LastTalk = new();
        public Dictionary<string, string> LastLine = new();
        public string LastBook;
        /// <summary>줄거리: 끝낸 이벤트(id → 끝낸 날), 진행 중인 이벤트와 단계, 얻은 표시(rewind-learned …),
        /// 끝낸 덧붙임(id/next 다음 날 · id/missed 놓침 · id/end 시기 끝 장면). 예전 저장에는 없으니 빈 값 (버전은 그대로 2)</summary>
        public Dictionary<string, int> StorySeen = new();
        public string StoryActive;
        public int StoryStep;
        /// <summary>미뤄 둔 의뢰(id → 다시 할 단계)와 기다리는 단계에 닿은 날(id → 날). 예전 저장에는 없으니 빈 값</summary>
        public Dictionary<string, int> StoryParked = new(), StoryWait = new();
        public List<string> StorySets = new(), StoryDone = new();
        /// <summary>나이트 리그 기록. 예전 저장에는 없으니 빈 값, 한 번도 안 했으면 쓰지도 않는다 (버전은 그대로 2)</summary>
        public LeagueState League = new();
        /// <summary>대학생이 된 날. 예전 저장에는 없으니 0 (버전은 그대로 2)</summary>
        public int UniversityDay;
        public int Pets;
        public int PetDayDay, PetDayCount;
        public QuestState Quests = new();
        public int QuestsDone;
        public int Purchases;
        public int Jobs;
        public List<string> Visited = new();
        /// <summary>들은 동네 사람 이야기 ("baker:5")</summary>
        public List<string> Stories = new();
        public int PickedDay;
        public List<string> PickedIds = new();
        /// <summary>아침 이벤트를 이미 본 날</summary>
        public int EventDay = 1;
        public List<Course> Courses = new();
        public int NextId = 1;
        public List<DiaryEntry> Diary = new();
        /// <summary>키 → 달성한 날짜 (새 게임에도 남음)</summary>
        public Dictionary<string, string> Achievements = new();
        public Dictionary<string, string> Endings = new();
        public double Volume = 0.7;
        public bool Muted;
        /// <summary>카메라 시점 · 거리 · 마우스. 예전 저장에는 없으니 기본값으로 읽는다 (버전은 그대로 2)</summary>
        public CameraPrefs Camera = new();
        /// <summary>어디에서 저장했는지: "home" 이면 집(대학생은 기숙사) 안, 빈 글이면 동네. 예전 저장에는 없으니 동네 (버전은 그대로 2)</summary>
        public string Place = "";
        public SaveMeta Meta = new();

        // ---------------- 새 판 ----------------
        public static SaveData FreshRun(string name = "모험가", string look = "male-a", SaveData keep = null, Random random = null)
        {
            return new SaveData
            {
                Seed = JsRandom.NewSeed(random),
                Character = Rules.NewCharacter(name),
                Look = look,
                Pets = keep?.Pets ?? 0,
                QuestsDone = keep?.QuestsDone ?? 0,
                Purchases = keep?.Purchases ?? 0,
                Stories = keep != null ? new List<string>(keep.Stories) : new List<string>(),
                Achievements = keep != null ? new Dictionary<string, string>(keep.Achievements) : new Dictionary<string, string>(),
                Endings = keep != null ? new Dictionary<string, string>(keep.Endings) : new Dictionary<string, string>(),
                Volume = keep?.Volume ?? 0.7,
                Muted = keep?.Muted ?? false,
                Camera = keep?.Camera.Copy() ?? new CameraPrefs(),
                Meta = new SaveMeta { Source = "unity", CreatedAt = Now() },
            };
        }

        public static SaveData Empty()
        {
            var s = FreshRun();
            s.Character = null;
            return s;
        }

        public static string Now() => DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);

        // ---------------- JSON 쓰기 ----------------
        public string ToJson(bool pretty = false) => MiniJson.Serialize(ToObject(), pretty);

        public Dictionary<string, object> ToObject()
        {
            var d = new Dictionary<string, object>
            {
                ["version"] = Version,
                ["seed"] = Seed,
                ["character"] = Character == null ? null : CharacterToObject(Character),
                ["look"] = Look,
                ["coins"] = Coins,
                ["inventory"] = Inventory.ToDictionary(kv => kv.Key, kv => (object)kv.Value),
                ["owned"] = Owned.Cast<object>().ToList(),
                ["equipped"] = Equipped,
                ["luck"] = Luck,
                ["hearts"] = Hearts.ToDictionary(kv => kv.Key, kv => (object)kv.Value),
                ["talkedDay"] = TalkedDay.ToDictionary(kv => kv.Key, kv => (object)kv.Value),
                ["talkAnswers"] = TalkAnswers.ToDictionary(kv => kv.Key, kv => (object)kv.Value),
                ["talkMemory"] = TalkMemory.ToDictionary(kv => kv.Key, kv => (object)kv.Value),
                ["lastTalk"] = LastTalk.ToDictionary(kv => kv.Key, kv => (object)kv.Value),
                ["lastLine"] = LastLine.ToDictionary(kv => kv.Key, kv => (object)kv.Value),
                ["lastBook"] = LastBook,
                ["storySeen"] = StorySeen.ToDictionary(kv => kv.Key, kv => (object)kv.Value),
                ["storyActive"] = StoryActive,
                ["storyStep"] = StoryStep,
                ["storyParked"] = StoryParked.ToDictionary(kv => kv.Key, kv => (object)kv.Value),
                ["storyWait"] = StoryWait.ToDictionary(kv => kv.Key, kv => (object)kv.Value),
                ["storySets"] = StorySets.Cast<object>().ToList(),
                ["storyDone"] = StoryDone.Cast<object>().ToList(),
                ["universityDay"] = UniversityDay,
                ["pets"] = Pets,
                ["petDay"] = new Dictionary<string, object> { ["day"] = PetDayDay, ["count"] = PetDayCount },
                ["quests"] = new Dictionary<string, object>
                {
                    ["day"] = Quests.Day,
                    ["stage"] = Quests.Stage,
                    ["list"] = Quests.List.Select(QuestToObject).Cast<object>().ToList(),
                    ["bonusClaimed"] = Quests.BonusClaimed,
                },
                ["questsDone"] = QuestsDone,
                ["purchases"] = Purchases,
                ["jobs"] = Jobs,
                ["visited"] = Visited.Cast<object>().ToList(),
                ["stories"] = Stories.Cast<object>().ToList(),
                ["picked"] = new Dictionary<string, object> { ["day"] = PickedDay, ["ids"] = PickedIds.Cast<object>().ToList() },
                ["eventDay"] = EventDay,
                ["place"] = Place,
                ["courses"] = Courses.Select(c => (object)new Dictionary<string, object>
                {
                    ["id"] = c.Id,
                    ["name"] = c.Name,
                    ["credits"] = c.Credits,
                    ["assessments"] = c.Assessments.Select(a => (object)new Dictionary<string, object>
                    {
                        ["id"] = a.Id,
                        ["name"] = a.Name,
                        ["score"] = a.Score,
                        ["maxScore"] = a.MaxScore,
                        ["weight"] = a.Weight,
                        ["xpGiven"] = a.XpGiven,
                    }).ToList(),
                }).ToList(),
                ["nextId"] = NextId,
                ["diary"] = Diary.Select(d => (object)new Dictionary<string, object> { ["day"] = d.Day, ["slot"] = d.Slot, ["text"] = d.Text }).ToList(),
                ["achievements"] = Achievements.ToDictionary(kv => kv.Key, kv => (object)kv.Value),
                ["endings"] = Endings.ToDictionary(kv => kv.Key, kv => (object)kv.Value),
                ["settings"] = new Dictionary<string, object> { ["volume"] = Volume, ["muted"] = Muted, ["camera"] = Camera.ToObject() },
                ["meta"] = new Dictionary<string, object> { ["source"] = Meta.Source, ["createdAt"] = Meta.CreatedAt, ["savedAt"] = Meta.SavedAt },
            };
            if (!League.Empty) d["league"] = League.ToObject();
            return d;
        }

        public static Dictionary<string, object> CharacterToObject(Character c) => new()
        {
            ["name"] = c.Name,
            ["xp"] = c.Xp,
            ["stats"] = new Dictionary<string, object>
            {
                ["intel"] = c[StatKey.Intel], ["strength"] = c[StatKey.Strength], ["sense"] = c[StatKey.Sense], ["social"] = c[StatKey.Social],
            },
            ["fatigue"] = c.Fatigue,
            ["turn"] = c.Turn,
            ["university"] = c.University,
            ["major"] = c.Major,
            ["ending"] = c.Ending,
        };

        public static Dictionary<string, object> QuestToObject(Quest q)
        {
            var d = new Dictionary<string, object> { ["id"] = q.Id, ["kind"] = q.Kind };
            if (q.Stat != null) d["stat"] = Rules.Id(q.Stat.Value);
            if (q.District != null) d["district"] = Extras.Id(q.District.Value);
            d["goal"] = q.Goal;
            d["progress"] = q.Progress;
            d["reward"] = q.Reward;
            d["text"] = q.Text;
            return d;
        }

        // ---------------- JSON 읽기 ----------------
        public sealed class TooNewException : Exception
        {
            public readonly int Found;
            public TooNewException(int found) : base($"더 새 버전(v{found})의 게임에서 만든 저장이라 읽을 수 없어요. 게임을 업데이트하세요.") { Found = found; }
        }

        /// <summary>JSON 문자열 → 저장. 깨진 JSON 은 MiniJson.JsonException, 더 새 버전은 TooNewException</summary>
        public static SaveData FromJson(string json) => FromObject(MiniJson.Parse(json));

        public static SaveData FromObject(object raw)
        {
            if (!(raw is Dictionary<string, object> d)) return Empty();
            d = new Dictionary<string, object>(d);
            int version = J.Has(d, "version") ? (int)J.ToNumber(d["version"]) : 1;
            if (version > CurrentVersion) throw new TooNewException(version);
            if (version < 1) version = 1;
            while (version < CurrentVersion)
            {
                d = Migrations[version](d);
                version += 1;
                d["version"] = (double)version;
            }
            return Normalize(d);
        }

        /// <summary>버전 v → v+1. 지우지 말 것 (그 버전 저장을 못 읽게 된다)</summary>
        static readonly Dictionary<int, Func<Dictionary<string, object>, Dictionary<string, object>>> Migrations = new()
        {
            { 1, MigrateV1ToV2 },
        };

        static Dictionary<string, object> MigrateV1ToV2(Dictionary<string, object> d)
        {
            if (!(J.Get(d, "meta") is Dictionary<string, object>))
                d["meta"] = new Dictionary<string, object> { ["source"] = "web", ["createdAt"] = "", ["savedAt"] = "" };
            return d;
        }

        /// <summary>웹판 normalize() 와 같은 규칙: 빠진 값은 기본값, 이상한 값은 버린다</summary>
        static SaveData Normalize(Dictionary<string, object> r)
        {
            var s = Empty();
            s.Version = CurrentVersion;
            s.Seed = J.Get(r, "seed") is string seed ? seed : s.Seed;
            s.Character = ReadCharacter(J.Get(r, "character"));
            s.Look = J.Str(r, "look", s.Look);
            double coins = J.Num(r, "coins", 0);
            s.Coins = J.IsFinite(coins) ? coins : 0;
            s.Inventory = IntMap(J.Get(r, "inventory"));
            s.Owned = J.Strings(J.Get(r, "owned"));
            s.Equipped = J.Str(r, "equipped");
            s.Luck = J.Bool(r, "luck");
            s.Hearts = IntMap(J.Get(r, "hearts"));
            s.TalkedDay = IntMap(J.Get(r, "talkedDay"));
            s.TalkAnswers = IntMap(J.Get(r, "talkAnswers"));
            s.TalkMemory = StrMap(J.Get(r, "talkMemory"));
            s.LastTalk = StrMap(J.Get(r, "lastTalk"));
            s.LastLine = StrMap(J.Get(r, "lastLine"));
            s.LastBook = J.Str(r, "lastBook");
            s.StorySeen = IntMap(J.Get(r, "storySeen"));
            s.StoryActive = J.Str(r, "storyActive");
            s.StoryStep = Math.Max(0, J.Int(r, "storyStep"));
            s.StoryParked = IntMap(J.Get(r, "storyParked"));
            s.StoryWait = IntMap(J.Get(r, "storyWait"));
            s.StorySets = J.Strings(J.Get(r, "storySets"));
            s.StoryDone = J.Strings(J.Get(r, "storyDone"));
            s.League = LeagueState.Read(J.Get(r, "league"));
            s.UniversityDay = Math.Max(0, J.Int(r, "universityDay", 0));
            s.Pets = J.Int(r, "pets");
            s.PetDayDay = J.Int(J.Get(r, "petDay"), "day");
            s.PetDayCount = J.Int(J.Get(r, "petDay"), "count");
            var q = J.Get(r, "quests");
            s.Quests = new QuestState
            {
                Day = J.Int(q, "day"),
                Stage = J.Str(q, "stage"),
                BonusClaimed = J.Bool(q, "bonusClaimed"),
                List = (J.Arr(J.Get(q, "list")) ?? new List<object>()).Select(ReadQuest).Where(x => x != null).ToList(),
            };
            s.QuestsDone = J.Int(r, "questsDone");
            s.Purchases = J.Int(r, "purchases");
            s.Jobs = J.Int(r, "jobs");
            s.Visited = J.Strings(J.Get(r, "visited"));
            s.Stories = J.Strings(J.Get(r, "stories"));
            s.PickedDay = J.Int(J.Get(r, "picked"), "day");
            s.PickedIds = J.Strings(J.Get(J.Get(r, "picked"), "ids"));
            s.EventDay = J.Int(r, "eventDay", 1);
            s.Place = J.Str(r, "place") == "home" ? "home" : "";
            s.Courses = (J.Arr(J.Get(r, "courses")) ?? new List<object>()).Select(ReadCourse).Where(x => x != null).ToList();
            s.NextId = Math.Max(J.Int(r, "nextId", 1), 1 + s.Courses.SelectMany(c => c.Assessments.Select(a => a.Id).Append(c.Id)).DefaultIfEmpty(0).Max());
            s.Diary = (J.Arr(J.Get(r, "diary")) ?? new List<object>())
                .Select(e => new DiaryEntry { Day = J.Int(e, "day"), Slot = J.Str(e, "slot", ""), Text = J.Str(e, "text", "") }).ToList();
            s.Achievements = StrMap(J.Get(r, "achievements"));
            s.Endings = StrMap(J.Get(r, "endings"));
            var st = J.Get(r, "settings");
            double vol = J.Num(st, "volume", 0.7);
            s.Volume = J.IsFinite(vol) ? Math.Max(0, Math.Min(1, vol)) : 0.7;
            s.Muted = J.Bool(st, "muted");
            s.Camera = CameraPrefs.Read(J.Get(st, "camera"));
            var m = J.Get(r, "meta");
            s.Meta = new SaveMeta { Source = J.Str(m, "source", "unity"), CreatedAt = J.Str(m, "createdAt", ""), SavedAt = J.Str(m, "savedAt", "") };
            return s;
        }

        /// <summary>웹판 normalize 의 캐릭터 규칙 (xp 가 숫자가 아니면 캐릭터 없음)</summary>
        public static Character ReadCharacter(object o)
        {
            if (!(o is Dictionary<string, object> c) || !(J.Get(c, "xp") is double xp) || !J.IsFinite(xp)) return null;
            var name = J.Get(c, "name");
            var ch = Rules.NewCharacter(name == null ? "모험가" : name is string s ? s : Convert.ToString(name, CultureInfo.InvariantCulture));
            var stats = J.Get(c, "stats");
            foreach (var k in Rules.StatKeys)
                ch[k] = J.Get(stats, Rules.Id(k)) is double v && J.IsFinite(v) ? (int)Math.Max(0, Math.Floor(v)) : 0;
            ch.Xp = (int)Math.Max(0, Math.Floor(xp));
            double turn = J.ToNumber(J.Get(c, "turn"));
            ch.Turn = (int)Math.Max(0, Math.Floor(double.IsNaN(turn) ? 0 : turn));
            double fat = J.ToNumber(J.Get(c, "fatigue"));
            ch.Fatigue = Math.Min(100, Math.Max(0, double.IsNaN(fat) ? 0 : fat));
            ch.University = J.Str(c, "university");
            ch.Major = J.Str(c, "major");
            ch.Ending = J.Str(c, "ending");
            return ch;
        }

        static Quest ReadQuest(object o)
        {
            string kind = J.Str(o, "kind");
            if (kind == null) return null;
            var q = new Quest
            {
                Id = J.Str(o, "id", ""),
                Kind = kind,
                Goal = Math.Max(1, J.Int(o, "goal", 1)),
                Progress = Math.Max(0, J.Int(o, "progress")),
                Reward = J.Int(o, "reward", 20),
                Text = J.Str(o, "text", ""),
            };
            var stat = J.Str(o, "stat");
            if (stat != null && Array.IndexOf(Rules.StatIds, stat) >= 0) q.Stat = Rules.ParseStat(stat);
            var dist = J.Str(o, "district");
            if (dist != null && Array.IndexOf(Extras.DistrictIds, dist) >= 0) q.District = Extras.ParseDistrict(dist);
            return q;
        }

        static Course ReadCourse(object o)
        {
            if (!(o is Dictionary<string, object>)) return null;
            return new Course
            {
                Id = J.Int(o, "id"),
                Name = J.Str(o, "name", ""),
                Credits = J.Int(o, "credits", 3),
                Assessments = (J.Arr(J.Get(o, "assessments")) ?? new List<object>()).Where(a => a is Dictionary<string, object>).Select(a => new Assessment
                {
                    Id = J.Int(a, "id"),
                    Name = J.Str(a, "name", ""),
                    Score = J.Get(a, "score") is double sc && J.IsFinite(sc) ? sc : (double?)null,
                    MaxScore = J.Num(a, "maxScore", 100),
                    Weight = J.Num(a, "weight", 0),
                    XpGiven = J.Bool(a, "xpGiven"),
                }).ToList(),
            };
        }

        static Dictionary<string, int> IntMap(object o)
        {
            var r = new Dictionary<string, int>();
            if (o is Dictionary<string, object> d)
                foreach (var kv in d)
                    if (kv.Value is double v && J.IsFinite(v)) r[kv.Key] = (int)v;
            return r;
        }

        static Dictionary<string, string> StrMap(object o)
        {
            var r = new Dictionary<string, string>();
            if (o is Dictionary<string, object> d)
                foreach (var kv in d)
                    if (kv.Value is string s) r[kv.Key] = s;
            return r;
        }

        // ---------------- 성적 관리 (대학생) ----------------
        public static int ParseCredits(string text)
        {
            var t = (text ?? "").Trim();
            if (t.Length < 1 || t.Length > 3 || !t.All(ch => ch >= '0' && ch <= '9') || int.Parse(t) < 1 || int.Parse(t) > MaxCredits)
                throw new ArgumentException($"학점은 1~{MaxCredits} 사이의 정수로 입력하세요.");
            return int.Parse(t);
        }

        /// <summary>JS 의 Number(text) 처럼 읽는다 (빈칸은 allowEmpty 일 때만 null)</summary>
        public static double? ParseNumber(string text, string label, bool allowEmpty = false)
        {
            var t = (text ?? "").Trim();
            if (t == "")
            {
                if (allowEmpty) return null;
                throw new ArgumentException($"{label}을(를) 입력하세요.");
            }
            double v = J.ToNumber(t);
            if (!J.IsFinite(v)) throw new ArgumentException($"{label}은(는) 숫자로 입력하세요.");
            return v;
        }
    }
}
