// 본편: 아기 → 유치원 → 초등 → 중등 → 고등 → 대학생. 규칙은 LifeRpg.Core 의 LifeSession (웹판 game.ts 와 같은 규칙),
// 이 파일은 장면(아기 방 / 동네)과 플레이어 · 주민 · 고양이 · 줍기 아이템, 하루 흐름, 저장을 맡는다. 화면은 LifePanels.cs.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LifeRpg.Core;
using UnityEngine;
using UnityEngine.InputSystem;

public partial class LifeGame : MonoBehaviour
{
    public static LifeGame I { get; private set; }

    public enum Mode { Title, Play, Minigame, Modal, Card, Busy }
    public Mode State { get; private set; } = Mode.Title;

    [Header("장면 (BuildLife 가 채운다)")]
    public PlayerController player;
    public LifeCamera lifeCam;
    public DayCycle dayCycle;
    public Transform homeRoot, townRoot;
    public UnityEngine.UI.Text placeSign;
    /// <summary>아기 방은 동네와 겹치지 않게 떨어진 곳에 있다</summary>
    public Vector3 homeOrigin = new(200, 0, 0);

    public LifeSession Session { get; private set; }
    public SaveStore Store { get; private set; }
    public LoadResult Loaded { get; private set; }
    public MinigameView Minigame { get; private set; }
    public FreeThrowView FreeThrow { get; private set; }
    public FreeKickView FreeKick { get; private set; }
    public BattingView Batting { get; private set; }
    public RallyView Tennis { get; private set; }
    public BookView BookRead { get; private set; }
    /// <summary>행동의 실제 동작 미니게임 (야간 자율학습 · 댄스 · 봉사 · 피아노)</summary>
    public ActionView Acting { get; private set; }
    public TalkView Talk { get; private set; }
    public HeroGhost Ghost { get; private set; }
    public bool InHome => Session != null && Session.Stage.Key == StageKey.Baby;

    static readonly Dictionary<StageKey, string> Places = new()
    {
        [StageKey.Baby] = "우리 집", [StageKey.Kinder] = "햇살 유치원", [StageKey.Elementary] = "푸른 초등학교",
        [StageKey.Middle] = "한마음 중학교", [StageKey.High] = "새벽 고등학교", [StageKey.University] = "대학 캠퍼스",
    };
    public string Place => Session == null ? "" : Places[Session.Stage.Key];

    Transform dynamicRoot;
    readonly List<(Pickup p, Transform t)> pickups = new();
    readonly List<CatBot> cats = new();
    readonly Dictionary<string, Transform> npcFigures = new();
    StageKey shownStage = (StageKey)(-1);
    int shownSlot = -1;

    sealed class CatBot
    {
        public Transform t;
        public Vector3 target, min, max;
        public float wait, purr;
    }

    // ---------------- 시작 ----------------
    void Awake()
    {
        I = this;
        UiKit.Init();
        GameData.Current = GameData.FromJson(name => Resources.Load<TextAsset>("Data/" + name).text);
        FreeThrowConfig.Current = FreeThrowConfig.FromJson(Resources.Load<TextAsset>("Data/freethrow").text);
        SportsConfig.Current = SportsConfig.FromJson(Resources.Load<TextAsset>("Data/sports").text);
        Store = new SaveStore(Application.persistentDataPath);
        Loaded = Store.Load();
        PlayerController.MoveGate = () => State == Mode.Play || (StorySet && StorySet.Moving);
        PlayerController.UseOverride = Interact;
        BindCamera();
        BuildUi();
    }

    void OnDestroy()
    {
        if (I == this) I = null;
        PlayerController.MoveGate = null;
        PlayerController.UseOverride = null;
    }

    void Start()
    {
        dynamicRoot = new GameObject("Dynamic").transform;
        ShowTitle();
    }

    /// <summary>저장(또는 새 판)으로 게임을 시작한다</summary>
    public void Begin(SaveData save)
    {
        Session = new LifeSession(save, GameData.Current);
        Session.SettleStories();
        shownStage = (StageKey)(-1);
        takenFor = null;
        ApplyCameraPrefs();
        HideTitle();
        bool inside = save.Place == "home";   // EnterWorld 가 동네로 옮기기 전에 읽는다
        EnterWorld(true);
        if (inside) EnterHouse();
        Session.NewDaySetup(true);
        Persist();
        State = Mode.Play;
        var ev = Session.MaybeMorningEvent();
        if (ev != null) { Persist(); ShowCards(new List<StoryCard> { ev }, null); }
        RefreshHud();
    }

    public void NewGame(string name, string look)
    {
        var keep = Loaded?.Data;
        Begin(SaveData.FreshRun(string.IsNullOrWhiteSpace(name) ? "모험가" : name.Trim(), look, keep));
    }

    /// <summary>이야기 바로 보기: 본편 저장 대신 다른 폴더에 저장한다</summary>
    public void UseStore(SaveStore store) { Store = store; Loaded = null; }

    public void Persist()
    {
        if (Session == null) return;
        if (Loaded != null && !Loaded.CanWrite) return; // 더 새 버전의 저장은 덮어쓰지 않는다
        string err = Store.TrySave(Session.Save);
        if (err != null) Toast("⚠️", "저장 실패", err, "pink");
    }

    // ---------------- 장면 ----------------
    /// <summary>단계에 맞는 장소(아기 방 / 동네)를 켜고, 자리 · 주민 · 고양이 · 줍기를 다시 놓는다</summary>
    void EnterWorld(bool moveToSpawn)
    {
        var stage = Session.Stage.Key;
        bool home = stage == StageKey.Baby;
        homeRoot.gameObject.SetActive(home);
        townRoot.gameObject.SetActive(!home);
        bool uni = stage == StageKey.University;
        foreach (var s in Resources.FindObjectsOfTypeAll<LifeSpot>())
        {
            if (!s.gameObject.scene.IsValid()) continue;
            bool inWorld = s.world == (home ? "home" : "town");
            bool ok = inWorld && s.show switch
            {
                "uni" => uni,
                "teen" => Activities.SportsFor(stage).Count > 0,
                "notUni" => !uni,
                "work" => Rules.CanWork(Session.C),
                _ => true,
            };
            if (ok && IsActionKey(s.key, out var ak) && s.key != "rest" && Session.ActionFor(ak) == null) ok = false;
            s.gameObject.SetActive(ok);
            if (ok) s.label = SpotLabel(s);
        }
        if (placeSign) placeSign.text = Place;

        UiKit.Clear(dynamicRoot);
        pickups.Clear();
        cats.Clear();
        npcFigures.Clear();
        float scale = Figure.Scale(stage);
        player.transform.localScale = Vector3.one * scale;
        // 주인공 피규어: 시기와 처음 고른 모습(남/여)에 맞는 몸 하나만 켠다. 없으면 블록 몸 그대로
        if (player.heroes != null && player.heroes.Length > 0)
        {
            string id = $"hero-{stage.ToString().ToLowerInvariant()}-{(Session.Save.Look != null && Session.Save.Look.StartsWith("female") ? "girl" : "boy")}";
            HeroRig on = player.heroes.FirstOrDefault(h => h && h.name == id);
            foreach (var h in player.heroes) if (h) h.gameObject.SetActive(h == on);
            player.hero = on;
            if (player.body) player.body.gameObject.SetActive(!on);
            // 몸 크기에 맞춘 충돌 캡슐 (피규어: 키 1.7 단위, 머리 반폭만큼 굵게. 시기 배율은 transform 이 곱한다)
            var cc = player.GetComponent<CharacterController>();
            cc.height = on ? on.ccHeight : 1.6f;
            cc.radius = on ? on.ccRadius : 0.3f;
            cc.center = new Vector3(0, cc.height / 2, 0);
            if (lifeCam) lifeCam.figure = on;
        }
        TakePortrait();
        // 사람: 단계 친구 + (동네면) 주민. 피규어 프리팹(BuildFigures)이 있으면 그걸, 없으면 블록 사람
        foreach (var s in LifeSpot.All.Where(s => s.key == "friend").ToList())
        {
            var friend = s.npc == "stage" ? Session.Data.Friends[stage] : null;
            string look = friend != null ? friend.Look : Session.Data.ResidentById(s.npc)?.Look;
            float fs = s.npc == "stage" ? (stage == StageKey.Baby ? 1.06f : scale) : 1.06f;
            float yaw = Quaternion.LookRotation(new Vector3(-s.transform.position.x, 0, -10 - s.transform.position.z)).eulerAngles.y;
            var prefab = Resources.Load<GameObject>("Life/Figures/npc-" + (friend != null ? friend.Id : s.npc));
            if (prefab)
            {
                var t = Instantiate(prefab, s.transform.position, Quaternion.Euler(0, yaw, 0), dynamicRoot).transform;
                t.localScale = Vector3.one * fs;
                npcFigures[s.npc] = t;
            }
            else npcFigures[s.npc] = Figure.Person(look, dynamicRoot, s.transform.position, yaw, fs);
        }
        // 고양이 (웹판과 같은 자리, z 뒤집음)
        if (home) AddCat(homeOrigin + new Vector3(-2, 0, -4), homeOrigin + new Vector3(-6, 0, -5.5f), homeOrigin + new Vector3(6, 0, 0), Palette.Hex(0x9A9A9A));
        else
        {
            AddCat(new Vector3(-26, 0, -4), new Vector3(-50, 0, -18), new Vector3(-16, 0, 20), Palette.Hex(0xF2A65A));
            AddCat(new Vector3(-30, 0, -38), new Vector3(-52, 0, -44), new Vector3(-16, 0, -32), Palette.Hex(0x333333));
            AddCat(new Vector3(26, 0, -26), new Vector3(18, 0, -44), new Vector3(54, 0, -22), Palette.Hex(0xFFFFFF));
        }
        RefreshStory();
        SpawnPickups();
        if (moveToSpawn) { LeaveHouse(); ToSpawn(); }
        else lifeCam.Snap(scale, lifeCam.Yaw);
        if (shownStage != stage && Sfx.I != null) Sfx.I.Play("win");
        shownStage = stage;
        SyncSlot(true);
    }

    Vector3 Spawn => InHome ? homeOrigin + new Vector3(0, 0.1f, -1) : new Vector3(0, 0.1f, -10);

    static bool IsActionKey(string key, out ActionKey k)
    {
        int i = Array.IndexOf(Rules.ActionIds, key);
        k = i >= 0 ? (ActionKey)i : ActionKey.Rest;
        return i >= 0;
    }

    string SpotLabel(LifeSpot s)
    {
        bool uni = Session.InUniversity;
        switch (s.key)
        {
            case "friend": return Session.Npc(s.npc).Name;
            case "board": return "퀘스트 게시판";
            case "shop": return uni ? "학생 매점" : "햇님 매점";
            case "job": return "카페 알바";
            case "grades": return "컴퓨터 (성적 관리)";
            case "door": return uni ? "기숙사" : "우리 집";
            case "exit": return "나가는 문";
            case "rest": return uni ? "침대" : Session.ActionFor(ActionKey.Rest)?.Name ?? s.label;
        }
        if (s.variant == "memory") return "도서관 공부";
        if (s.IsSport) return s.variant == "field" ? "작은 운동장" : "테니스장";
        if (s.key == "strength" && !InHome && Activities.SportsFor(Session.Stage.Key).Count > 0) return "운동 고르기";
        return IsActionKey(s.key, out var k) ? Session.ActionFor(k)?.Name ?? s.label : s.label;
    }

    void AddCat(Vector3 at, Vector3 min, Vector3 max, Color fur)
    {
        var t = Figure.Cat(dynamicRoot, at, fur);
        cats.Add(new CatBot { t = t, target = at, min = min, max = max, wait = UnityEngine.Random.Range(1f, 3f) });
    }

    /// <summary>오늘의 줍기 아이템 (웹판과 같은 시드 · 같은 영역, 웹 좌표로 뽑아 z 를 뒤집어 놓는다)</summary>
    void SpawnPickups()
    {
        foreach (var (_, t) in pickups) if (t) Destroy(t.gameObject);
        pickups.Clear();
        bool home = InHome;
        string world = Rules.Id(Session.Stage.Key);
        var origin = home ? homeOrigin : Vector3.zero;
        var area = home ? new[] { -6.0, -3, 6, 5.5 } : new[] { Extras.WorldBounds[0] + 4, Extras.WorldBounds[1] + 18, Extras.WorldBounds[2] - 4, Extras.WorldBounds[3] - 4 };
        int count = home ? 6 : 14;
        bool Blocked(double x, double z) => Physics.CheckSphere(origin + new Vector3((float)x, 0.6f, -(float)z), 0.7f, ~0, QueryTriggerInteraction.Ignore);
        foreach (var p in Session.Pickups(world, area[0], area[1], area[2], area[3], count, Blocked))
            pickups.Add((p, Figure.Pickup(dynamicRoot, origin + new Vector3((float)p.X, 0, -(float)p.Z), p.Star)));
    }

    void SyncSlot(bool instant)
    {
        int slot = storyLight ?? Session.C.Turn % Rules.Slots.Length;   // 이야기 중에는 저녁으로 바꿀 때가 있다
        if (slot == shownSlot && !instant) return;
        shownSlot = slot;
        if (dayCycle) dayCycle.Go(slot);
        if (Inside) House.SetSlot(slot);
    }

    // ---------------- 매 프레임 ----------------
    void Update()
    {
        var kb = Keyboard.current;
        if (Session != null && State != Mode.Title)
        {
            UpdateWorld();
            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame) { if (State == Mode.Modal) CloseModal(); else if (State == Mode.Play) ShowMenu(); }
                if (kb.mKey.wasPressedThisFrame) ToggleMap();
                if (State == Mode.Play)
                {
                    if (kb.bKey.wasPressedThisFrame) ShowBag();
                    if (kb.cKey.wasPressedThisFrame) ShowCollection();
                    if (kb.jKey.wasPressedThisFrame) ShowDiary();
                    if (kb.qKey.wasPressedThisFrame) Wave();
                }
                if (State == Mode.Card && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) NextCard();
            }
        }
        foreach (var n in Session?.DrainNotices() ?? new List<Notice>()) Toast(n.Icon, n.Title, n.Text, n.Tone);
        UpdateUi();
        UpdateStory();
    }

    void UpdateWorld()
    {
        float dt = Time.deltaTime;
        var pp = player.transform.position;
        // 구역 (동네만, Unity 좌표 그대로)
        if (!InHome && !Inside && State == Mode.Play && Session.EnterArea(pp.x, pp.z))
        {
            var d = Extras.DistrictOf(Session.District.Value);
            Toast(d.Icon, "새 구역 발견!", d.Name, "sky");
            Persist();
        }
        // 줍기
        for (int i = pickups.Count - 1; i >= 0; i--)
        {
            var (p, t) = pickups[i];
            if (!t) { pickups.RemoveAt(i); continue; }
            t.Rotate(0, 0, 120 * dt, Space.Self);
            if (State != Mode.Play) continue;
            var d = t.position - pp;
            d.y = 0;
            if (d.magnitude > 0.9f) continue;
            var stat = Session.Collect(p);
            Destroy(t.gameObject);
            pickups.RemoveAt(i);
            Sfx.I?.Play(p.Star ? "perfect" : "hit");
            if (stat != null) Toast("⭐", "반짝이는 별!", $"{Rules.Name(stat.Value)} +1", "pink");
            else Toast("🪙", $"코인 +{Extras.CoinPickup}", "", "mint");
            Persist();
        }
        // 고양이
        foreach (var c in cats)
        {
            if (c.purr > 0) { c.purr -= dt; c.t.localPosition = new Vector3(c.t.localPosition.x, Mathf.Abs(Mathf.Sin(Time.time * 10)) * 0.06f, c.t.localPosition.z); continue; }
            if (c.wait > 0) { c.wait -= dt; continue; }
            var to = c.target - c.t.position;
            to.y = 0;
            if (to.magnitude < 0.15f)
            {
                c.target = new Vector3(UnityEngine.Random.Range(c.min.x, c.max.x), 0, UnityEngine.Random.Range(c.min.z, c.max.z));
                c.wait = UnityEngine.Random.Range(2f, 6f);
                continue;
            }
            var step = to.normalized * 1.1f * dt;
            if (Physics.CheckSphere(c.t.position + step + Vector3.up * 0.4f, 0.3f, ~0, QueryTriggerInteraction.Ignore)) { c.target = c.t.position; c.wait = 1; continue; }
            c.t.position += step;
            c.t.rotation = Quaternion.LookRotation(step);
        }
    }

    // ---------------- 상호작용 ----------------
    /// <summary>지금 E 로 쓸 수 있는 것: 가장 가까운 자리, 또는 고양이</summary>
    public (LifeSpot spot, int cat) Target()
    {
        var pp = player.transform.position;
        int cat = -1;
        float best = 1.7f;
        for (int i = 0; i < cats.Count; i++)
        {
            float d = Flat(cats[i].t.position - pp);
            if (d < best) { best = d; cat = i; }
        }
        LifeSpot spot = null;
        float sd = float.MaxValue;
        foreach (var s in LifeSpot.All)
        {
            float d = Flat(s.transform.position - pp);
            if (d < s.reach * Mathf.Max(0.8f, player.transform.localScale.x) + 0.4f && d < sd && !(Inside && WallBetween(pp, s.transform.position))) { sd = d; spot = s; }
        }
        if (cat >= 0 && (spot == null || best < sd)) return (null, cat);
        return (spot, -1);
    }

    static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }

    void Interact()
    {
        if (State == Mode.Card) { NextCard(); return; }
        if (State != Mode.Play || Session == null) return;
        if (StoryInteract()) return;
        var (spot, cat) = Target();
        if (cat >= 0) { PetCat(cat); return; }
        if (spot != null) UseSpot(spot);
    }

    public void UseSpot(LifeSpot s)
    {
        if (State != Mode.Play) return;
        Sfx.I?.Play("click");
        var look = s.transform.position - player.transform.position;
        look.y = 0;
        if (look.sqrMagnitude > 0.01f) player.transform.rotation = Quaternion.LookRotation(look);
        switch (s.key)
        {
            case "friend": ShowFriend(s.npc); return;
            case "board": ShowBoard(); return;
            case "shop": ShowShop(); return;
            case "grades": ShowGrades(); return;
            case "door": UseDoor(true); return;
            case "exit": UseDoor(false); return;
            case "rest" when Session.InUniversity: DormSleep(); return;
        }
        if (s.variant == "memory") { ShowLibrary(); return; }   // 도서관: 책 읽기와 기억력 카드 중에서
        var sports = s.key == "strength" && !InHome ? Activities.SportsFor(Session.Stage.Key) : null;
        if (sports != null && sports.Count > 0)
        {
            // 농구장: 이 시기의 모든 운동. 작은 운동장 · 테니스장: 거기서 하는 것만 (하나뿐이면 바로)
            var here = !s.IsSport ? sports.ToList() : sports.Where(x => s.variant == "field" ? x is "soccer" or "baseball" : x == s.variant).ToList();
            if (here.Count > 1) ShowSports(here); else if (here.Count == 1) DoAction(ActionKey.Strength, here[0]);
            return;
        }
        if (IsActionKey(s.key, out var k)) DoAction(k, s.variant);
    }

    void PetCat(int i)
    {
        var c = cats[i];
        c.purr = 1.6f;
        var to = player.transform.position - c.t.position;
        to.y = 0;
        if (to.sqrMagnitude > 0.01f) c.t.rotation = Quaternion.LookRotation(to);
        var (line, relief) = Session.PetCat();
        Sfx.I?.Play("good");
        Toast("🐱", line, relief > 0 ? $"피로 -{MiniJson.Number(relief)}" : "", "pink");
        Persist();
    }

    /// <summary>친구 · 주민 이름표 자리: 피규어면 그 몸의 머리 꼭대기(머리카락 · 모자 포함) 위 일정한 높이, 아니면 예전처럼 자리 위 2.3 m</summary>
    const float LabelGap = 0.4f;
    Vector3 FriendLabelAt(LifeSpot s)
    {
        if (npcFigures.TryGetValue(s.npc, out var t) && t)
        {
            var rig = t.GetComponent<HeroRig>();
            if (rig && rig.head) return rig.head.TransformPoint(0, rig.headTop, 0) + Vector3.up * LabelGap;
        }
        return s.transform.position + Vector3.up * 2.3f;
    }

    void Wave()
    {
        var pp = player.transform.position;
        player.Wave();
        Toast("👋", Session.C.Name, Session.WaveLine(), "");
        int answered = 0;
        foreach (var kv in npcFigures)
        {
            if (!kv.Value || Flat(kv.Value.position - pp) > 7f) continue;
            answered++;
            var rig = kv.Value.GetComponent<HeroRig>();
            if (rig && rig.animator) rig.animator.SetTrigger(HeroRig.WaveId);
            string who = Session.Npc(kv.Key).Name;
            Toast("💬", who, kv.Key == "stage" ? Session.WaveReply() : Session.WaveResident(kv.Key), "mint");
        }
        Session.Waved(answered);
        Persist();
    }

    // ---------------- 행동 ----------------
    /// <summary>행동하기: 미니게임(휴식은 잠깐 자기) → 규칙 적용 → 결과 · 카드 → 하루가 넘어가면 다음 날 아침</summary>
    public void DoAction(ActionKey key, string variant = null)
    {
        var act = Session.StartAction(key, variant);
        if (act == null) { Toast("🚫", "지금은 할 수 없어요", "", "pink"); return; }
        string title = Session.ActionTitle(key, variant);
        if (act.Game == null)
        {
            State = Mode.Busy;
            Sfx.I?.Play("rest");
            StartCoroutine(Fade(() => { }, "😴 쿨쿨…", () => Finish(key, Grade.Good, variant, false)));
            return;
        }
        State = Mode.Minigame;
        hudRoot.gameObject.SetActive(false);
        if (act.Game is FreeThrowGame ft && FreeThrow)
        {
            // 농구: 농구장 골대 앞에서 피규어가 직접 자유투를 던진다 (2D 화면 대신)
            labelRoot.gameObject.SetActive(false);
            FreeThrow.Begin(ft, player, title, act.Help, g =>
            {
                labelRoot.gameObject.SetActive(true);
                hudRoot.gameObject.SetActive(true);
                Finish(key, g, variant, true);
            });
            return;
        }
        if (act.Game is SportGame sport && SportFor(act.Id) is { } view)
        {
            // 축구 · 야구 · 테니스: 운동장이나 테니스장에서 피규어가 직접 한다
            labelRoot.gameObject.SetActive(false);
            foreach (var (_, t) in pickups) if (t) t.gameObject.SetActive(false);
            view.Begin(sport, player, title, act.Help, g =>
            {
                foreach (var (_, t) in pickups) if (t) t.gameObject.SetActive(true);
                labelRoot.gameObject.SetActive(true);
                hudRoot.gameObject.SetActive(true);
                Finish(key, g, variant, true);
            });
            return;
        }
        if (act.Game is BookGame bg && BookRead)
        {
            // 책 읽기: 도서관 책상에 앉아 큰 책을 넘기며 읽는다
            labelRoot.gameObject.SetActive(false);
            BookRead.Begin(bg, player, title, g =>
            {
                labelRoot.gameObject.SetActive(true);
                hudRoot.gameObject.SetActive(true);
                Finish(key, g, variant, true);
            });
            return;
        }
        if (ActionView.Can(act.Id) && Acting)
        {
            // 야간 자율학습 · 댄스 · 봉사 · 피아노: 그 자리에서 몸으로 한다
            labelRoot.gameObject.SetActive(false);
            foreach (var (_, t) in pickups) if (t) t.gameObject.SetActive(false);   // 동네의 줍기 표시와 헷갈리지 않게
            Acting.Begin(act.Id, act.Game, player, title, act.Help, g =>
            {
                foreach (var (_, t) in pickups) if (t) t.gameObject.SetActive(true);
                labelRoot.gameObject.SetActive(true);
                hudRoot.gameObject.SetActive(true);
                Finish(key, g, variant, true);
            });
            return;
        }
        Minigame.Begin(act.Id, act.Game, title, act.Help, g =>
        {
            hudRoot.gameObject.SetActive(true);
            Finish(key, g, variant, true);
        });
    }

    /// <summary>운동 장면마다 맞는 화면 (없으면 null)</summary>
    public SportView SportFor(string id) => Activities.SceneOf(id) switch
    {
        ActScene.FreeKick => FreeKick,
        ActScene.Batting => Batting,
        ActScene.Rally => Tennis,
        _ => null,
    };

    T AddSport<T>(Transform canvas) where T : SportView { var v = gameObject.AddComponent<T>(); v.Build(canvas); return v; }

    /// <summary>운동 상대로 나올 몸: 프리팹 · 지금 동네에 서 있는 그 사람 · 크기. npc "stage" 는 지금 시기의 친구</summary>
    public (GameObject prefab, Transform now, float size) SportFigure(string npc)
    {
        var friend = npc == "stage" ? Session.Data.Friends[Session.Stage.Key] : null;
        npcFigures.TryGetValue(npc, out var now);
        return (Resources.Load<GameObject>("Life/Figures/npc-" + (friend != null ? friend.Id : npc)), now, friend != null ? Figure.Scale(Session.Stage.Key) : 1.06f);
    }

    void Finish(ActionKey key, Grade grade, string variant, bool hadGame)
    {
        var o = Session.FinishAction(key, grade, variant, hadGame);
        // 평소 행동(쉬기)을 해야 하는 의뢰 단계였으면, 장면은 결과 · 카드 · 다음 날 아침이 다 지나간 뒤 UpdateStory 가 연다
        if (Session.StoryActed(Session.ActiveStep)) autoArmed = true;
        var r = o.Result;
        if (r.StageChanged != null) Session.Save.Place = "";   // 새 시기는 동네에서 시작한다: 카드를 보다가 꺼도 그렇게 이어지게
        if (o.Lucky != "") Toast("🍀", "행운 부적", o.Lucky, "mint");
        string extra = (o.Coins > 0 ? $"  🪙 +{o.Coins}" : "") + (o.Pay > 0 ? $"  💰 알바비 +{o.Pay}" : "");
        Toast(o.Shown != null ? GradeIcon(o.Shown.Value) : "😴", o.Shown != null ? Rules.Id(o.Shown.Value) : "휴식", r.Message + extra, o.Shown == Grade.Bad ? "pink" : "mint");
        if (r.Exhausted) Toast("😵", "너무 피곤해요", "쉬어야 스탯이 올라요.", "pink");
        Persist();
        lastOutcome = o;
        void After()
        {
            if (r.StageChanged != null) StartCoroutine(Fade(() => { EnterWorld(true); Session.NewDaySetup(r.NewDay); Persist(); }, r.NewDay ? $"🌙 {Session.Day}일차 아침" : $"{r.StageChanged.Icon} {r.StageChanged.Name}", Morning));
            else if (r.NewDay) Night();
            else { SyncSlot(false); State = Mode.Play; }
        }
        void Cards()
        {
            if (o.Cards.Count > 0) ShowCards(o.Cards, After);
            else After();
        }
        if (o.StageEnd != null) PlayStageEnd(o.StageEnd, Cards);   // 시기가 끝나는 장면이 성장 카드보다 먼저
        else Cards();
    }

    public ActionOutcome lastOutcome;

    static string GradeIcon(Grade g) => g switch { Grade.Perfect => "🌟", Grade.Great => "✨", Grade.Good => "🙂", _ => "😴" };

    void Night()
    {
        Sfx.I?.Play("rest");
        StartCoroutine(Fade(() =>
        {
            if (Inside) EnterHouse(true); else ToSpawn();   // 집에서 잤으면 침대 옆에서 일어난다
            Session.NewDaySetup(true);
            RefreshStory();
            SpawnPickups();
            SyncSlot(true);
            Persist();
        }, $"🌙 {Session.Day}일차 아침", Morning));
    }

    void Morning()
    {
        State = Mode.Play;
        var ev = Session.MaybeMorningEvent();
        Persist();
        if (ev != null) ShowCards(new List<StoryCard> { ev }, null);
    }

    void DormSleep()
    {
        if (Session.StoryAtRest() is { } story) { StartStory(story); return; }   // 에필로그는 쉬려고 할 때 열린다
        Session.DormSleep();
        Persist();
        State = Mode.Busy;
        Night();
    }

    IEnumerator Fade(Action middle, string text, Action done)
    {
        State = Mode.Busy;
        fade.gameObject.SetActive(true);
        IconText.Set(fadeText, text);
        for (float t = 0; t < 1; t += Time.unscaledDeltaTime / 0.35f) { fade.color = new Color(0.02f, 0.03f, 0.06f, t); yield return null; }
        fade.color = new Color(0.02f, 0.03f, 0.06f, 1);
        middle();
        RefreshHud();
        yield return new WaitForSecondsRealtime(0.7f);
        for (float t = 1; t > 0; t -= Time.unscaledDeltaTime / 0.35f) { fade.color = new Color(0.02f, 0.03f, 0.06f, t); yield return null; }
        fade.gameObject.SetActive(false);
        State = Mode.Play;
        done?.Invoke();
    }

    /// <summary>시작 자리로 옮기고 앞(+z)을 보게, 카메라도 바로 뒤로</summary>
    void ToSpawn()
    {
        player.Teleport(Spawn);
        player.transform.rotation = Quaternion.identity;
        lifeCam.Snap(Figure.Scale(Session.Stage.Key), 0f);
    }
}
