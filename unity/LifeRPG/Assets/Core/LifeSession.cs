// 본편 한 판의 진행 (화면과 분리). 웹판 web/src/game.ts 의 규칙 부분을 옮겼다:
// 하루 준비 · 아침 이벤트 · 줍기 · 고양이 · 인사 · 행동/미니게임 결과 · 퀘스트 · 업적 · 친구/주민 호감도 · 상점 · 가방 · 성적.
// 화면(Unity)은 이 클래스를 부르고, 돌려받은 알림(Notices)과 이야기 카드(Cards)를 보여 준 뒤 저장한다.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace LifeRpg.Core
{
    /// <summary>화면 구석에 잠깐 뜨는 알림</summary>
    public sealed class Notice
    {
        public string Icon, Title, Text, Tone;
        public Notice(string icon, string title, string text, string tone = "") { Icon = icon; Title = title; Text = text; Tone = tone; }
    }

    /// <summary>화면 가운데 큰 이야기 카드 (성장 · 합격 · 엔딩 · 아침 이벤트 · 주민 이야기)</summary>
    public sealed class StoryCard
    {
        public string Emblem, Title, Text, Tone = "pink";
        public bool Big, Confetti;
    }

    /// <summary>행동 하나의 결과 (화면에 떠오를 숫자들)</summary>
    public sealed class ActionOutcome
    {
        public ActionResult Result;
        public Grade? Shown;
        public string Lucky = "";
        public int Coins, Pay;
        public bool WeatherBonus, LevelUp;
        public List<StoryCard> Cards = new();
        /// <summary>시기가 바뀔 때 성장 카드보다 먼저 보여 줄 줄거리 장면 (없으면 null)</summary>
        public StoryEvent StageEnd;
    }

    public sealed class TalkOutcome
    {
        public string Line;
        public int Gained, Reward;
        public List<ResidentStory> Stories = new();
    }

    public sealed class Pickup
    {
        public string Id;
        public double X, Z;
        public bool Star;
    }

    public sealed partial class LifeSession
    {
        public readonly SaveData Save;
        public readonly GameData Data;
        public Weather Weather { get; private set; } = Weather.Sunny;
        public DistrictKey? District { get; private set; }
        public readonly List<Notice> Notices = new();
        readonly Random random;

        public LifeSession(SaveData save, GameData data = null, Random random = null)
        {
            Save = save ?? throw new ArgumentNullException(nameof(save));
            Data = data ?? GameData.Require();
            this.random = random ?? new Random();
        }

        public static LifeSession NewGame(string name, string look, SaveData keep = null, GameData data = null, Random random = null) =>
            new LifeSession(SaveData.FreshRun(name, look, keep, random), data, random);

        public Character C => Save.Character;
        public Stage Stage => Rules.StageOf(C);
        public int Day => Rules.Day(C);
        public string Slot => Rules.Slot(C);
        public WeatherInfo WeatherInfo => Extras.Info(Weather);
        static string Today() => DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        public List<Notice> DrainNotices()
        {
            var n = Notices.ToList();
            Notices.Clear();
            return n;
        }

        // ---------------- 하루 ----------------
        /// <summary>날씨·퀘스트·줍기 아이템을 그날에 맞춘다</summary>
        public void NewDaySetup(bool announce)
        {
            int day = Day;
            string stage = Rules.Id(Stage.Key);
            if (Save.Quests.Day != day || Save.Quests.Stage != stage)
            {
                // 단계가 바뀌면(예: 대학 입학) 그 단계에서 할 수 있는 퀘스트로 다시 뽑는다
                Save.Quests = new QuestState { Day = day, Stage = stage, List = Extras.QuestsForDay(day, Stage.Key, Save.Seed, Data), BonusClaimed = false };
            }
            if (Save.PickedDay != day)
            {
                Save.PickedDay = day;
                Save.PickedIds = new List<string>();
            }
            Weather = Extras.WeatherFor(day, Save.Seed);
            WriteLaterDiary();
            if (announce) Notices.Add(new Notice(WeatherInfo.Icon, $"{day}일차 날씨: {WeatherInfo.Name}", WeatherInfo.Text, "mint"));
        }

        /// <summary>아침이고 오늘 이벤트를 아직 안 봤으면 그날의 이벤트를 적용한다 (없으면 null)</summary>
        public StoryCard MaybeMorningEvent()
        {
            int day = Day;
            if (Save.EventDay >= day || Slot != "아침") return null;
            Save.EventDay = day;
            var ev = Extras.DayEventFor(day, Save.Seed);
            if (ev == null) return null;
            var c = C.Clone();
            var parts = new List<string>();
            if (ev.Coins != 0)
            {
                Save.Coins += ev.Coins;
                parts.Add($"코인 +{ev.Coins}");
            }
            if (ev.Fatigue != 0)
            {
                c.Fatigue = Math.Min(Rules.FatigueMax, Math.Max(0, c.Fatigue + ev.Fatigue));
                parts.Add($"피로 {(ev.Fatigue > 0 ? "+" : "")}{ev.Fatigue}");
            }
            if (ev.Stat != null)
            {
                c[ev.Stat.Value] += 1;
                parts.Add($"{Rules.Name(ev.Stat.Value)} +1");
            }
            Save.Character = c;
            AddDiary($"{ev.Icon} {ev.Title} — {string.Join(", ", parts)}");
            return new StoryCard { Emblem = ev.Icon, Title = ev.Title, Text = $"{ev.Text}\n\n{string.Join(" · ", parts)}", Tone = "mint" };
        }

        public void AddDiary(string text)
        {
            Save.Diary.Add(new DiaryEntry { Day = Day, Slot = Slot, Text = text });
            if (Save.Diary.Count > 400) Save.Diary.RemoveRange(0, Save.Diary.Count - 400);
        }

        // ---------------- 줍기 ----------------
        /// <summary>오늘 줍기 아이템 자리 (웹판과 같은 시드: seed:pick:day:world). blocked(x, z) 면 다시 뽑는다. 이미 주운 것은 빠진다</summary>
        public List<Pickup> Pickups(string world, double x0, double z0, double x1, double z1, int count, Func<double, double, bool> blocked = null)
        {
            var rng = JsRandom.FromString($"{Save.Seed}:pick:{Day}:{world}");
            int starIndex = rng() < Extras.StarChance ? (int)Math.Floor(rng() * count) : -1;
            var list = new List<Pickup>();
            for (int i = 0; i < count; i++)
            {
                double x = 0, z = 0;
                for (int t = 0; t < 60; t++)
                {
                    x = x0 + rng() * (x1 - x0);
                    z = z0 + rng() * (z1 - z0);
                    if (blocked == null || !blocked(x, z)) break;
                }
                string id = $"{world}-{i}";
                if (Save.PickedIds.Contains(id)) continue;
                list.Add(new Pickup { Id = id, X = x, Z = z, Star = i == starIndex });
            }
            return list;
        }

        /// <summary>줍기. 별이면 무작위 스탯 +1 (돌려준다), 코인이면 +5</summary>
        public StatKey? Collect(Pickup p)
        {
            if (Save.PickedIds.Contains(p.Id)) return null;
            Save.PickedIds.Add(p.Id);
            StatKey? stat = null;
            if (p.Star)
            {
                var s = Rules.StatKeys[random.Next(4)];
                var c = C.Clone();
                c[s] += 1;
                Save.Character = c;
                AddDiary($"⭐ 반짝이는 별을 주웠다! {Rules.Name(s)} +1");
                stat = s;
            }
            else Save.Coins += Extras.CoinPickup;
            OnQuest(QuestEvent.Of("pickup"));
            AfterChange();
            return stat;
        }

        // ---------------- 고양이 · 인사 · 구역 ----------------
        /// <summary>고양이 쓰다듬기: 대사와 줄어든 피로</summary>
        public (string line, double relief) PetCat()
        {
            int day = Day;
            if (Save.PetDayDay != day)
            {
                Save.PetDayDay = day;
                Save.PetDayCount = 0;
            }
            Save.Pets += 1;
            double relief = 0;
            if (Save.PetDayCount < Extras.PetDailyLimit)
            {
                Save.PetDayCount++;
                double before = C.Fatigue;
                var c = C.Clone();
                c.Fatigue = Math.Max(0, before - Extras.PetRelief);
                Save.Character = c;
                relief = before - c.Fatigue;
            }
            OnQuest(QuestEvent.Of("pet"));
            AfterChange();
            var lines = Data.CatLines.Count > 0 ? Data.CatLines : new List<string> { "야옹~" };
            return (lines[random.Next(lines.Count)], relief);
        }

        public string WaveLine() => Data.WaveMine.Count > 0 ? Data.WaveMine[random.Next(Data.WaveMine.Count)] : "안녕!";
        public string WaveReply() => Data.WaveReplies.Count > 0 ? Data.WaveReplies[random.Next(Data.WaveReplies.Count)] : "👋";
        public string WaveResident(string id) => Data.WaveResidents.TryGetValue(id, out var s) ? s : Data.WaveOther;

        /// <summary>손 흔들기: 근처에서 받아 준 사람이 있으면 퀘스트가 진행된다</summary>
        public void Waved(int answered)
        {
            if (answered <= 0) return;
            OnQuest(QuestEvent.Of("wave"));
            AfterChange();
        }

        /// <summary>플레이어 위치(Unity 좌표)의 구역이 바뀌면 방문 처리. 처음 가 본 구역이면 true</summary>
        public bool EnterArea(double x, double z)
        {
            var d = Extras.DistrictAt(x, z);
            if (d == null || d.Key == District) return false;
            District = d.Key;
            string id = Extras.Id(d.Key);
            bool first = !Save.Visited.Contains(id);
            if (first) Save.Visited.Add(id);
            OnQuest(QuestEvent.Visit(d.Key));
            AfterChange();
            return first;
        }

        // ---------------- 행동 ----------------
        public GameAction ActionFor(ActionKey key) => key == ActionKey.Job ? (Rules.CanWork(C) ? Rules.JobAction : null) : Rules.FindAction(Stage, key);

        /// <summary>행동을 시작할 미니게임 (휴식은 Game 이 null). 할 수 없는 행동이면 null</summary>
        public Activity StartAction(ActionKey key, string variant = null, Rng rng = null)
        {
            if (ActionFor(key) == null) return null;
            var act = Activities.Make(Stage.Key, key, variant, rng ?? JsRandom.FromSystem(random), Data, LastBook);
            if (act.Game is BookGame bg) Save.LastBook = bg.Book.Id;
            return act;
        }

        public string ActionTitle(ActionKey key, string variant = null) => variant == "memory" ? "도서관 공부" : variant == "book" ? "도서관 책 읽기" : Activities.ChosenSport(Stage.Key, key, variant) is { } sport && sport != Activities.SportsFor(Stage.Key)[0] ? Activities.SportName(sport) : ActionFor(key)?.Name ?? "";
        /// <summary>책 읽기에서 방금 읽은 책 (저장하지 않는다)</summary>
        /// <summary>방금 읽은 책 (저장된다: 다시 켜도 같은 책이 연달아 나오지 않는다)</summary>
        public string LastBook => Save.LastBook;

        /// <summary>동네 사람들과 쌓은 하트 합, 알바 횟수 (엔딩에 쓰인다)</summary>
        public LifeContext Context() => new LifeContext(Data.Residents.Sum(r => Save.Hearts.TryGetValue(r.Id, out var h) ? h : 0), Save.Jobs);

        /// <summary>미니게임이 끝났을 때 (휴식은 grade 를 무시하고 GOOD). 행운 부적이 있으면 등급을 한 단계 올린다</summary>
        public ActionOutcome FinishAction(ActionKey key, Grade grade, string variant = null, bool hadGame = true)
        {
            var o = new ActionOutcome();
            NoteStoryAction(key);
            var g = hadGame ? grade : Grade.Good;
            if (hadGame)
            {
                if (Save.Luck && g != Grade.Perfect)
                {
                    var up = Rules.UpgradeGrade(g);
                    o.Lucky = $"🍀 행운! {Rules.Id(g)} → {Rules.Id(up)}";
                    g = up;
                }
                Save.Luck = false;
                o.Shown = g;
            }
            var before = C;
            StatKey? stat = key == ActionKey.Job ? null : Rules.FindAction(Rules.StageOf(before), key)?.Stat;
            int bonus = stat != null && WeatherInfo.Stat == stat ? 1 : 0;
            if (key == ActionKey.Job) Save.Jobs += 1;
            string title = ActionTitle(key, variant), plain = ActionFor(key)?.Name ?? "";   // 저장을 바꾸기 전 시기의 이름
            var result = Rules.ApplyAction(before, key, g, bonus, Context());
            // 고른 운동의 이름으로 알리고 일기에 적는다 (오르는 양은 그대로)
            if (Activities.ChosenSport(Rules.StageOf(before).Key, key, variant) != null && plain != "" && result.Message.StartsWith(plain)) result.Message = title + result.Message.Substring(plain.Length);
            Save.Character = result.State;
            o.Result = result;
            o.WeatherBonus = bonus > 0;
            if (o.WeatherBonus) Notices.Add(new Notice(WeatherInfo.Icon, "날씨 보너스", $"{Rules.Name(stat.Value)} +1", "mint"));
            if (stat != null && result.Grade != null)
            {
                o.Coins = Extras.CoinForGrade(result.Grade.Value);
                Save.Coins += o.Coins;
            }
            AddDiary(result.Message);
            if (Rules.Level(result.State) > Rules.Level(before))
            {
                o.LevelUp = true;
                Notices.Add(new Notice("⬆️", "레벨 업!", $"Lv.{Rules.Level(result.State)} 달성", "mint"));
            }
            if (key == ActionKey.Job && result.Grade != null)
            {
                o.Pay = Extras.JobPay(result.Grade.Value);
                Save.Coins += o.Pay;
                OnQuest(QuestEvent.Of("job"));
            }
            if (variant == "memory") OnQuest(QuestEvent.Of("memory"));
            OnQuest(QuestEvent.Action(stat, result.Grade));
            CheckAchievements(result);
            AfterChange();

            if (result.StageChanged != null)
            {
                var s = result.StageChanged;
                if (s.Key == StageKey.University) Save.UniversityDay = Day;
                o.StageEnd = CloseStage(Rules.StageOf(before).Key);
                AddDiary($"{s.Icon} {s.Name}이(가) 되었다!");
                if (s.Key != StageKey.University)
                    o.Cards.Add(new StoryCard { Emblem = s.Icon, Title = $"{s.Name}이 되었어요!", Text = Data.StageTexts.TryGetValue(s.Key, out var t) ? t : "", Tone = "pink", Confetti = true });
            }
            if (result.Admitted)
            {
                var c = C;
                var ending = Rules.EndingByKey(c.Ending);
                bool isNew = !Save.Endings.ContainsKey(ending.Key);
                if (isNew) Save.Endings[ending.Key] = Today();
                AddDiary($"🏫 {c.University} {c.Major}에 입학했다!");
                AddDiary($"{ending.Icon} 엔딩: {ending.Title}");
                o.Cards.Add(new StoryCard { Emblem = "🎓", Title = "대학 합격!", Text = $"{c.University}\n{c.Major}에 합격했어요!\n\n스탯 총합 {c.Stats.Sum()}", Tone = "sky", Confetti = true });
                o.Cards.Add(new StoryCard { Emblem = ending.Icon, Title = ending.Title, Text = $"{ending.Description}{(isNew ? "\n\n📖 새 엔딩을 도감에 기록했어요!" : "")}\n\n이제 캠퍼스에서 성적을 입력하며 대학 생활을 이어 가요.", Tone = "pink", Confetti = true, Big = true });
            }
            return o;
        }

        /// <summary>대학생: 기숙사에서 자고 다음 날 아침으로</summary>
        public void DormSleep()
        {
            var c = C.Clone();
            c.Turn = c.Turn + (Rules.Slots.Length - (c.Turn % Rules.Slots.Length));
            c.Fatigue = 0;
            Save.Character = c;
            AddDiary("🛏️ 기숙사에서 푹 잤다.");
            CheckAchievements(null);
        }

        // ---------------- 퀘스트 / 업적 ----------------
        public void OnQuest(QuestEvent e)
        {
            var (quests, completed) = Extras.ProgressQuests(Save.Quests.List, e);
            Save.Quests.List = quests;
            foreach (var q in completed)
            {
                Save.Coins += q.Reward;
                Save.QuestsDone += 1;
                Notices.Add(new Notice("📜", "퀘스트 완료!", $"{q.Text} (+{q.Reward} 코인)", "mint"));
            }
            if (!Save.Quests.BonusClaimed && Extras.AllDone(quests))
            {
                Save.Quests.BonusClaimed = true;
                Save.Coins += Data.AllQuestsBonus;
                Notices.Add(new Notice("🏆", "오늘의 퀘스트 올클리어!", $"보너스 +{Data.AllQuestsBonus} 코인", "pink"));
            }
        }

        public bool HasGrades => Save.Courses.Any(c => c.Assessments.Any(a => a.Score != null));

        public List<string> CheckAchievements(ActionResult result)
        {
            var keys = Rules.AchievementsFor(C, result, HasGrades);
            void Add(string k) { if (!keys.Contains(k)) keys.Add(k); }
            if (Save.Coins >= 200) Add("rich");
            if (Save.Hearts.Values.Any(h => h >= Extras.HeartMax)) Add("best_friend");
            if (Save.Pets >= 10) Add("pet_lover");
            if (Save.QuestsDone >= 10) Add("quest_master");
            if (Save.Purchases >= 5) Add("shopper");
            if (Save.Jobs >= 5) Add("part_timer");
            if (Extras.DistrictIds.All(d => Save.Visited.Contains(d))) Add("explorer");
            if (Data.Residents.Count(r => (Save.Hearts.TryGetValue(r.Id, out var h) ? h : 0) >= 5) >= 3) Add("popular");
            if (Save.Stories.Count >= 3) Add("story");
            if (League.Won >= 2) Add("league_final");
            if (League.Champion) Add("league_champion");
            var fresh = new List<string>();
            foreach (var k in keys)
            {
                if (Save.Achievements.ContainsKey(k)) continue;
                Save.Achievements[k] = Today();
                fresh.Add(k);
                Notices.Add(new Notice("🏅", "업적 달성!", Rules.AchievementByKey(k).Title));
            }
            return fresh;
        }

        /// <summary>바뀐 뒤 업적 확인 (저장은 화면 쪽에서)</summary>
        public void AfterChange()
        {
            if (Save.Character != null) CheckAchievements(null);
        }

        // ---------------- 친구 · 동네 사람 ----------------
        public sealed class NpcInfo
        {
            public string Key, Name, Face;
            public Friend Friend;
            public Resident Resident;
        }

        /// <summary>"stage" 면 그 단계의 친구, "mom" 이면 집에 있는 엄마, 아니면 동네 사람</summary>
        public NpcInfo Npc(string id)
        {
            if (id == "mom") { var m = Data.Friends[StageKey.Baby]; return new NpcInfo { Key = m.Id, Name = m.Name, Face = m.Face, Friend = m }; }
            var r = id == "stage" ? null : Data.ResidentById(id);
            if (r == null)
            {
                var f = Data.Friends[Stage.Key];
                return new NpcInfo { Key = f.Id, Name = f.Name, Face = f.Face, Friend = f };
            }
            return new NpcInfo { Key = r.Id, Name = r.Name, Face = r.Face, Resident = r };
        }

        public int Hearts(string key) => Save.Hearts.TryGetValue(key, out var h) ? h : 0;

        (int gained, int reward, List<ResidentStory> stories) AddNpcHearts(NpcInfo info, int amount)
        {
            int before = Hearts(info.Key);
            var (hearts, reward) = Extras.AddHearts(before, amount);
            Save.Hearts[info.Key] = hearts;
            Save.Coins += reward;
            var stories = info.Resident != null ? Extras.StoriesUnlocked(info.Resident, before, hearts, Data) : new List<ResidentStory>();
            foreach (var st in stories)
            {
                Save.Coins += st.Coins;
                Save.Stories.Add($"{info.Key}:{st.Title}");
                AddDiary($"📖 {info.Name}의 이야기: {st.Title}");
            }
            return (hearts - before, reward, stories);
        }

        /// <summary>이야기하기 한 번의 하트 · 보상: 하루 한 번 +1 (예전 그대로)</summary>
        TalkOutcome TalkHearts(NpcInfo info)
        {
            var o = new TalkOutcome();
            if (!Save.TalkedDay.TryGetValue(info.Key, out var talked) || talked != Day)
            {
                Save.TalkedDay[info.Key] = Day;
                (o.Gained, o.Reward, o.Stories) = AddNpcHearts(info, 1);
            }
            OnQuest(QuestEvent.Of("talk"));
            AfterChange();
            return o;
        }

        /// <summary>일상 대사: 하트 단계 대사 전부 + 날씨 · 시간대 · 시기에 맞는 대사, 방금 한 말(저장됨)은 바로 다시 안 나온다</summary>
        string NextDailyLine(NpcInfo info, Rng rng)
        {
            var lines = info.Friend != null ? info.Friend.Lines : info.Resident.Lines;
            var cond = info.Friend != null ? info.Friend.Conditional : info.Resident.Conditional;
            Save.LastLine.TryGetValue(info.Key, out var last);
            var line = Extras.DailyLine(lines, cond, Hearts(info.Key), Extras.WeatherIds[(int)Weather], Slot, Rules.Id(Stage.Key), last, rng);
            Save.LastLine[info.Key] = line;
            return line;
        }

        public TalkOutcome Talk(string id)
        {
            var info = Npc(id);
            var o = TalkHearts(info);
            o.Line = NextDailyLine(info, JsRandom.FromSystem(random));
            return o;
        }

        /// <summary>고르는 대화 시작: 하트는 예전처럼 하루 한 번 +1, 대화는 지금 하트 단계의 것 중 방금 한 대화가 아닌 것</summary>
        public TalkRun BeginTalk(string id, Rng rng = null)
        {
            rng ??= JsRandom.FromSystem(random);
            var info = Npc(id);
            var o = TalkHearts(info);
            int tier = Extras.HeartTier(Hearts(info.Key));
            var all = info.Friend != null ? info.Friend.Conversations : info.Resident.Conversations;
            var quick = info.Friend != null ? info.Friend.QuickReplies : info.Resident.QuickReplies;
            var convs = tier < all.Length ? all[tier] : Array.Empty<Conversation>();
            // 아기 때의 엄마 말은 큰 아이에게 맞지 않는다: 유치원생부터는 시기마다 따로 있는 집 대화
            bool grown = info.Key == "mom" && Stage.Key != StageKey.Baby && Data.HomeTalks.ContainsKey(Stage.Key);
            if (grown) { convs = Data.HomeTalks[Stage.Key]; quick = new List<ConvChoice>(); }
            Save.LastTalk.TryGetValue(info.Key, out var last);
            string pick = TalkRun.PickId(convs, quick.Count > 0, last, rng);
            Save.LastTalk[info.Key] = pick;
            string stage = Rules.Id(Stage.Key);
            var conv = Array.Find(convs, c => c.Id == pick);
            if (conv == null)
            {
                o.Line = NextDailyLine(info, rng);
                return new TalkRun(Save, info, stage, o, null, o.Line, TalkRun.PickQuick(quick, rng));
            }
            string line = conv.First.Npc;
            if (conv.RecallMemory != null && Save.TalkMemory.TryGetValue(conv.RecallMemory, out var v) && conv.RecallLines.TryGetValue(v, out var recalled))
                line = recalled;
            o.Line = line;
            return new TalkRun(Save, info, stage, o, conv, line, conv.First.Choices);
        }

        public TalkOutcome GiveGift(string id)
        {
            var info = Npc(id);
            if (Count("gift") <= 0) throw new InvalidOperationException("선물 상자가 없어요.");
            Save.Inventory["gift"] = Count("gift") - 1;
            var o = new TalkOutcome();
            (o.Gained, o.Reward, o.Stories) = AddNpcHearts(info, Extras.GiftHearts);
            AddDiary($"🎁 {info.Name}에게 선물을 줬다. 하트 {Hearts(info.Key)}개!");
            AfterChange();
            return o;
        }

        // ---------------- 상점 · 가방 ----------------
        public int Count(string item) => Save.Inventory.TryGetValue(item, out var n) ? n : 0;

        /// <summary>사기. 실패하면 이유, 성공하면 null</summary>
        public string Buy(string key)
        {
            var item = Data.Item(key);
            if (item == null) return "없는 물건이에요.";
            if (Save.Coins < item.Price) return "코인이 부족해요!";
            if (item.Kind == ItemKind.Wearable && Save.Owned.Contains(key)) return "이미 가지고 있어요.";
            Save.Coins -= item.Price;
            Save.Purchases += 1;
            if (item.Kind == ItemKind.Wearable) Save.Owned.Add(key);
            else Save.Inventory[key] = Count(key) + 1;
            AddDiary($"{item.Icon} {item.Name}을(를) 샀다.");
            OnQuest(QuestEvent.Of("buy"));
            AfterChange();
            return null;
        }

        /// <summary>쓰기. (성공했는지, 알림 문구)</summary>
        public (bool ok, string message) UseItem(string key)
        {
            var item = Data.Item(key);
            if (item == null || Count(key) <= 0) return (false, "가지고 있지 않아요.");
            string msg;
            if (item.Relief > 0)
            {
                double before = C.Fatigue;
                var c = C.Clone();
                c.Fatigue = Math.Max(0, before - item.Relief);
                Save.Character = c;
                msg = $"{item.Name}! 피로 -{MiniJson.Number(before - c.Fatigue)}";
            }
            else if (key == "charm")
            {
                if (Save.Luck) return (false, "이미 행운 부적이 발동 중이에요.");
                Save.Luck = true;
                msg = "행운 부적 발동! 다음 미니게임 등급이 한 단계 올라가요.";
            }
            else return (false, "친구에게 말을 걸어서 줄 수 있어요.");
            Save.Inventory[key] = Count(key) - 1;
            AfterChange();
            return (true, msg);
        }

        public void Equip(string key)
        {
            if (key != null && !Save.Owned.Contains(key)) return;
            Save.Equipped = key;
            AfterChange();
        }

        // ---------------- 성적 (대학) ----------------
        public bool InUniversity => Stage.Key == StageKey.University;

        public Course AddCourse(string name, string creditsText)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0) throw new ArgumentException("과목 이름을 입력하세요.");
            int credits = SaveData.ParseCredits(creditsText);
            var course = new Course { Id = Save.NextId++, Name = name, Credits = credits };
            Save.Courses.Add(course);
            AfterChange();
            return course;
        }

        public void DeleteCourse(int courseId)
        {
            Save.Courses.RemoveAll(c => c.Id == courseId);
            AfterChange();
        }

        /// <summary>평가 항목 추가(itemId null) 또는 수정. 처음 점수를 넣으면 +20 XP (돌려주는 값)</summary>
        public (Assessment item, int xp) SaveAssessment(int courseId, int? itemId, string name, string scoreText, string maxText, string weightText)
        {
            var c = Save.Courses.FirstOrDefault(x => x.Id == courseId) ?? throw new ArgumentException("과목을 먼저 골라 주세요.");
            name = (name ?? "").Trim();
            if (name.Length == 0) throw new ArgumentException("항목 이름을 입력하세요.");
            var score = SaveData.ParseNumber(scoreText, "취득 점수", true);
            var maxScore = SaveData.ParseNumber(maxText, "만점").Value;
            var weight = SaveData.ParseNumber(weightText, "반영 비율").Value;
            Rules.ValidateAssessment(score, maxScore, weight);
            Assessment target = null;
            if (itemId != null)
            {
                target = c.Assessments.FirstOrDefault(x => x.Id == itemId) ?? throw new ArgumentException("수정할 항목을 골라 주세요.");
                target.Name = name;
                target.Score = score;
                target.MaxScore = maxScore;
                target.Weight = weight;
            }
            else
            {
                target = new Assessment { Id = Save.NextId++, Name = name, Score = score, MaxScore = maxScore, Weight = weight };
                c.Assessments.Add(target);
            }
            int xp = 0;
            if (score != null && !target.XpGiven)
            {
                target.XpGiven = true;
                xp = Rules.XpPerFirstScore;
                GradeXp(xp);
                AddDiary($"📝 {c.Name} {name} 성적 입력 (+{xp} XP)");
            }
            AfterChange();
            return (target, xp);
        }

        public void DeleteAssessment(int courseId, int itemId)
        {
            Save.Courses.FirstOrDefault(x => x.Id == courseId)?.Assessments.RemoveAll(a => a.Id == itemId);
            AfterChange();
        }

        public void GradeXp(int amount)
        {
            var before = C;
            var c = before.Clone();
            c.Xp += amount;
            Save.Character = c;
            int yb = Rules.UniversityYear(Rules.Level(before)), ya = Rules.UniversityYear(Rules.Level(c));
            Notices.Add(new Notice("✨", $"+{amount} XP", "처음 입력한 성적", "sky"));
            if (ya > yb)
            {
                Notices.Add(new Notice("🎓", "진급!", $"{ya}학년이 되었어요", "pink"));
                AddDiary($"🎓 {ya}학년으로 진급했다!");
            }
            WriteLaterDiary();
            CheckAchievements(null);
        }

        public static string Fmt(double? v) => v == null ? "-" : v.Value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
