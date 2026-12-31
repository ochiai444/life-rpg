// 본편 화면: 타이틀 · HUD · 알림 · 이야기 카드 · 친구 대화 · 게시판 · 상점 · 가방 · 도감 · 일기 · 성적 관리 · 가져오기 · 메뉴.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LifeRpg.Core;
using UnityEngine;
using UnityEngine.UI;

public partial class LifeGame
{
    Canvas canvas;
    RectTransform titleRoot, hudRoot, modalRoot, cardRoot, toastRoot, labelRoot;
    Image fade;
    Text fadeText;
    // HUD
    Text hudName, hudLevel, hudStats, hudDay, hudCoins, hudQuests, hudPrompt, hudPlace;
    Image xpBar, fatigueBar;
    readonly List<Text> spotLabels = new();
    // 카드
    readonly Queue<StoryCard> cards = new();
    Action cardsDone;
    Text cardEmblem, cardTitle, cardText;
    RectTransform cardPanel;
    // 알림
    readonly List<(RectTransform rt, float until)> toasts = new();
    // 모달
    RectTransform modalPanel, modalContent;
    Text modalTitle;
    Action modalRefresh;

    static readonly Vector2 C = new(0.5f, 0.5f);

    void BuildUi()
    {
        canvas = UiKit.Canvas("LifeUI", 10);
        var t = canvas.transform;
        labelRoot = UiKit.Stretch(t, "Labels");
        hudRoot = UiKit.Stretch(t, "HUD");
        BuildHud();
        toastRoot = UiKit.Stretch(t, "Toasts");
        modalRoot = UiKit.Stretch(t, "Modal");
        BuildModal();
        cardRoot = UiKit.Stretch(t, "Cards");
        BuildCard();
        titleRoot = UiKit.Stretch(t, "Title");
        var mg = UiKit.Canvas("MinigameUI", 20);
        Minigame = gameObject.AddComponent<MinigameView>();
        Minigame.Build(mg.transform);
        FreeThrow = gameObject.AddComponent<FreeThrowView>();
        BookRead = gameObject.AddComponent<BookView>();
        BookRead.Build(mg.transform);
        Talk = gameObject.AddComponent<TalkView>();
        Talk.Build(mg.transform);
        BuildStoryUi(mg.transform);
        FreeThrow.Build(mg.transform);
        var fc = UiKit.Canvas("FadeUI", 30);
        fade = UiKit.Img(fc.transform, "Fade", Color.black, C, Vector2.zero, Vector2.zero);
        fade.rectTransform.anchorMin = Vector2.zero;
        fade.rectTransform.anchorMax = Vector2.one;
        fade.raycastTarget = true;
        fadeText = UiKit.Label(fade.transform, "Text", "", 64, UiKit.Ink, TextAnchor.MiddleCenter, C, Vector2.zero, new Vector2(1400, 120), true);
        fade.gameObject.SetActive(false);
        hudRoot.gameObject.SetActive(false);
        modalRoot.gameObject.SetActive(false);
        cardRoot.gameObject.SetActive(false);
    }

    // ---------------- 타이틀 ----------------
    string newName = "";
    string newLook = "female-b";

    void ShowTitle()
    {
        State = Mode.Title;
        hudRoot.gameObject.SetActive(false);
        titleRoot.gameObject.SetActive(true);
        UiKit.Clear(titleRoot);
        var bg = UiKit.Img(titleRoot, "Dim", new Color(0.04f, 0.05f, 0.09f, 0.78f), C, Vector2.zero, Vector2.zero);
        bg.rectTransform.anchorMin = Vector2.zero; bg.rectTransform.anchorMax = Vector2.one;
        bg.raycastTarget = true;
        var logo = UiKit.Label(titleRoot, "Logo", "LIFE RPG", 170, Palette.Sodium, TextAnchor.MiddleCenter, C, new Vector2(0, 330), new Vector2(1400, 200), true);
        logo.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(6, -6);
        UiKit.Label(titleRoot, "Sub", "아기에서 대학생까지, 한 사람의 성장 이야기", 34, UiKit.Ink, TextAnchor.MiddleCenter, C, new Vector2(0, 205), new Vector2(1400, 50));
        var save = Loaded?.Data;
        float y = 90;
        string status = Loaded == null ? "" : Loaded.Status switch
        {
            LoadStatus.Ok => "",
            LoadStatus.NoSave => "저장이 아직 없어요. 새로 시작하거나 다른 판의 기록을 가져오세요.",
            _ => Loaded.Message,
        };
        if (save?.Character != null)
        {
            var c = save.Character;
            UiKit.Button(titleRoot, "Continue", $"이어하기 — {c.Name} · Lv.{Rules.Level(c)} {Rules.StageTitle(c)}", C, new Vector2(0, y), new Vector2(760, 84), () => Begin(save), null, 34);
            y -= 104;
        }
        var input = UiKit.Input(titleRoot, "Name", "이름 (비우면 '모험가')", C, new Vector2(-190, y), new Vector2(380, 84), newName);
        input.onValueChanged.AddListener(v => newName = v);
        UiKit.Button(titleRoot, "Look", newLook.StartsWith("female") ? "👧 여자" : "👦 남자", C, new Vector2(110, y), new Vector2(180, 84), () => { newLook = newLook.StartsWith("female") ? "male-a" : "female-b"; ShowTitle(); }, UiKit.Fill2, 30);
        UiKit.Button(titleRoot, "New", "새로 시작", C, new Vector2(300, y), new Vector2(160, 84), () => NewGame(newName, newLook), Palette.Social, 32);
        y -= 104;
        UiKit.Button(titleRoot, "Import", "📥 다른 판의 기록 가져오기", C, new Vector2(0, y), new Vector2(760, 84), ShowImport, UiKit.Fill2, 32);
        y -= 104;
        UiKit.Button(titleRoot, "Season", "🏀 시즌 모드 (7일 나이트 리그)", C, new Vector2(0, y), new Vector2(760, 84), OpenSeasonMode, Palette.Court, 32);
        y -= 90;
        if (status != "") UiKit.Label(titleRoot, "Status", status, 26, Palette.Hazard, TextAnchor.MiddleCenter, C, new Vector2(0, y), new Vector2(1300, 60), false, true);
        UiKit.Label(titleRoot, "Keys", "이동 WASD · 달리기 Shift · 행동 E · 시점 V · 커서 Alt · 인사 Q · 가방 B · 도감 C · 일기 J · 메뉴 Esc", 24, UiKit.Soft, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 50), new Vector2(1600, 40));
    }

    void HideTitle()
    {
        titleRoot.gameObject.SetActive(false);
        hudRoot.gameObject.SetActive(true);
        modalRoot.gameObject.SetActive(false);
    }

    // ---------------- HUD ----------------
    void BuildHud()
    {
        var tl = UiKit.Panel(hudRoot, "Player", new Vector2(0, 1), new Vector2(24, -24), new Vector2(560, 300));
        hudName = UiKit.Label(tl, "Name", "", 38, UiKit.Ink, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(28, -20), new Vector2(510, 50), true);
        hudLevel = UiKit.Label(tl, "Level", "", 26, Palette.Hazard, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(28, -72), new Vector2(510, 36));
        xpBar = UiKit.Bar(tl, "XP", new Vector2(0, 1), new Vector2(28, -114), new Vector2(504, 12), Palette.Hazard, out _);
        hudStats = UiKit.Label(tl, "Stats", "", 28, UiKit.Ink, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(28, -138), new Vector2(510, 90));
        UiKit.Label(tl, "FatigueL", "피로", 24, UiKit.Soft, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(28, -254), new Vector2(80, 30));
        fatigueBar = UiKit.Bar(tl, "Fatigue", new Vector2(0, 1), new Vector2(100, -262), new Vector2(432, 14), Palette.Sense, out _);

        var tr = UiKit.Panel(hudRoot, "Day", new Vector2(1, 1), new Vector2(-24, -24), new Vector2(470, 160), Palette.Court);
        hudDay = UiKit.Label(tr, "Day", "", 34, UiKit.Ink, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(26, -18), new Vector2(430, 46), true);
        hudPlace = UiKit.Label(tr, "Place", "", 26, UiKit.Soft, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(26, -68), new Vector2(430, 36));
        hudCoins = UiKit.Label(tr, "Coins", "", 28, Palette.Hazard, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(26, -108), new Vector2(430, 40));

        var q = UiKit.Panel(hudRoot, "Quests", new Vector2(1, 1), new Vector2(-24, -200), new Vector2(470, 210), Palette.Social);
        UiKit.Label(q, "T", "📜 오늘의 퀘스트", 26, Palette.Social, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(26, -16), new Vector2(430, 36), true);
        hudQuests = UiKit.Label(q, "List", "", 23, UiKit.Ink, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(26, -58), new Vector2(430, 140), false, true);

        BuildCameraHud();
        hudPrompt = UiKit.Label(hudRoot, "Prompt", "", 34, UiKit.Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(1200, 60), true);
        hudPrompt.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);

        var bar = UiKit.Rect(hudRoot, "Buttons", new Vector2(0, 0), new Vector2(24, 24), new Vector2(900, 70));
        string[] names = { "🎒 가방 B", "📖 도감 C", "📝 일기 J", "☰ 메뉴" };
        Action[] acts = { ShowBag, ShowCollection, ShowDiary, ShowMenu };
        for (int i = 0; i < names.Length; i++)
        {
            int k = i;
            UiKit.Button(bar, names[i], names[i], new Vector2(0, 0), new Vector2(i * 200, 0), new Vector2(188, 64), () => { if (State == Mode.Play) acts[k](); }, UiKit.Fill2, 26);
        }
    }

    public void RefreshHud()
    {
        if (Session == null) return;
        var c = Session.C;
        var s = Session.Stage;
        IconText.Set(hudName, $"{s.Icon} {c.Name}");
        var (xpIn, xpLen) = Rules.XpProgress(c.Xp);
        hudLevel.text = $"Lv.{Rules.Level(c)}  {Rules.StageTitle(c)}  ·  {Rules.Age(c)}살  ·  OVR {Rules.Overall(c)}";
        xpBar.fillAmount = (float)xpIn / xpLen;
        IconText.Set(hudStats, string.Join("    ", Rules.StatKeys.Take(2).Select(k => $"{Rules.StatIcons[(int)k]} {Rules.Name(k)} {c[k]}")) + "\n" +
            string.Join("    ", Rules.StatKeys.Skip(2).Select(k => $"{Rules.StatIcons[(int)k]} {Rules.Name(k)} {c[k]}")));
        fatigueBar.fillAmount = (float)(c.Fatigue / Rules.FatigueMax);
        fatigueBar.color = c.Fatigue >= 80 ? Palette.Strength : Palette.Sense;
        var w = Session.WeatherInfo;
        IconText.Set(hudDay, $"{Session.Day}일차 {Session.Slot}  {w.Icon} {w.Name}");
        string district = Session.District != null && !InHome ? $" · {Extras.DistrictOf(Session.District.Value).Name}" : "";
        hudPlace.text = Place + district;
        IconText.Set(hudCoins, $"🪙 {MiniJson.Number(Session.Save.Coins)}{(Session.Save.Luck ? "   🍀 행운" : "")}");
        var qs = Session.Save.Quests.List;
        IconText.Set(hudQuests, qs.Count == 0 ? "오늘은 퀘스트가 없어요" : string.Join("\n", qs.Select(x => $"{(x.Done ? "✅" : "▫")} {x.Text} ({Math.Min(x.Progress, x.Goal)}/{x.Goal})")));
    }

    float hudTimer;
    void UpdateUi()
    {
        // 알림
        for (int i = toasts.Count - 1; i >= 0; i--)
            if (Time.unscaledTime > toasts[i].until) { Destroy(toasts[i].rt.gameObject); toasts.RemoveAt(i); }
        for (int i = 0; i < toasts.Count; i++)
        {
            var rt = toasts[i].rt;
            rt.anchoredPosition = Vector2.Lerp(rt.anchoredPosition, new Vector2(-24, -430 - i * 100), 12 * Time.unscaledDeltaTime);
        }
        if (Session == null || State == Mode.Title) { hudPrompt.text = ""; return; }
        if ((hudTimer -= Time.unscaledDeltaTime) <= 0) { hudTimer = 0.25f; RefreshHud(); }
        // E 안내
        if (State == Mode.Play)
        {
            var (spot, cat) = Target();
            string p = StoryPrompt() is { } story ? story : cat >= 0 ? "고양이 쓰다듬기" : spot == null ? "" : spot.key switch
            {
                "friend" => $"{spot.label}에게 말 걸기",
                "board" => "퀘스트 게시판 보기",
                "shop" => $"{spot.label} 구경하기",
                "grades" => "성적 관리",
                "job" => $"카페 알바 ({Session.Slot})",
                "rest" when Session.InUniversity => "기숙사에서 하루 마무리",
                _ => $"{spot.label} ({Session.Slot})",
            };
            IconText.Set(hudPrompt, p == "" ? "" : $"<color=#FF6B1A>E</color>  {p}");
        }
        else hudPrompt.text = "";
        // 자리 이름표 (가까운 것만)
        var cam = Camera.main;
        int n = 0;
        if (cam && State == Mode.Play)
            foreach (var s in LifeSpot.All)
            {
                float d = Vector3.Distance(s.transform.position, player.transform.position);
                if (d > 16) continue;
                var sp = cam.WorldToScreenPoint(s.key == "friend" ? FriendLabelAt(s) : s.transform.position + Vector3.up * 2.6f);
                if (sp.z < 0) continue;
                while (spotLabels.Count <= n)
                {
                    var l = UiKit.Label(labelRoot, "Spot", "", 24, UiKit.Ink, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero, new Vector2(400, 40), true);
                    l.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.85f);
                    l.rectTransform.pivot = new Vector2(0.5f, 0f);   // 가리키는 점 바로 위 가운데에 (전에는 왼쪽 아래 모서리라 오른쪽으로 밀려 보였다)
                    spotLabels.Add(l);
                }
                var lab = spotLabels[n++];
                lab.gameObject.SetActive(true);
                var scaler = canvas.GetComponent<RectTransform>();
                lab.rectTransform.anchoredPosition = new Vector2(sp.x / scaler.lossyScale.x, sp.y / scaler.lossyScale.y);
                string txt = $"{s.icon} {s.label}";
                if (s.key == "friend") txt += $"  ❤{Session.Hearts(Session.Npc(s.npc).Key)}";
                if (lab.name != txt) { lab.name = txt; IconText.Set(lab, txt); }
                lab.color = new Color(1, 1, 1, Mathf.Clamp01((16 - d) / 4));
            }
        for (int i = n; i < spotLabels.Count; i++) spotLabels[i].gameObject.SetActive(false);
    }

    /// <summary>대화 중에 생긴 알림(퀘스트 완료 · 새 구역 등)은 모아 두었다가 대화가 끝난 뒤에 보여 준다</summary>
    bool holdToasts;
    readonly List<(string icon, string title, string text, string tone)> heldToasts = new();

    public void Toast(string icon, string title, string text, string tone)
    {
        if (holdToasts) { heldToasts.Add((icon, title, text, tone)); return; }
        var col = UiKit.ToneColor(tone);
        var rt = UiKit.Panel(toastRoot, "Toast", new Vector2(1, 1), new Vector2(-24, -430), new Vector2(560, 92), col);
        UiKit.Label(rt, "Icon", icon, 46, UiKit.Ink, TextAnchor.MiddleCenter, new Vector2(0, 0.5f), new Vector2(20, 0), new Vector2(70, 70));
        UiKit.Label(rt, "Title", title, 28, col, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(96, -12), new Vector2(440, 36), true);
        UiKit.Label(rt, "Text", text, 22, UiKit.Ink, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(96, -50), new Vector2(440, 36));
        toasts.Insert(0, (rt, Time.unscaledTime + 3.4f));
        if (toasts.Count > 5) { Destroy(toasts[^1].rt.gameObject); toasts.RemoveAt(toasts.Count - 1); }
    }

    // ---------------- 이야기 카드 ----------------
    void BuildCard()
    {
        var dim = UiKit.Img(cardRoot, "Dim", new Color(0.03f, 0.04f, 0.07f, 0.75f), C, Vector2.zero, Vector2.zero);
        dim.rectTransform.anchorMin = Vector2.zero; dim.rectTransform.anchorMax = Vector2.one;
        dim.raycastTarget = true;
        cardPanel = UiKit.Panel(cardRoot, "Card", C, Vector2.zero, new Vector2(900, 640));
        cardEmblem = UiKit.Label(cardPanel, "Emblem", "", 110, UiKit.Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -100), new Vector2(300, 130));
        cardTitle = UiKit.Label(cardPanel, "Title", "", 56, Palette.Sodium, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -265), new Vector2(840, 70), true);
        cardText = UiKit.Label(cardPanel, "Text", "", 30, UiKit.Ink, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0, -320), new Vector2(780, 220), false, true);
        UiKit.Button(cardPanel, "Next", "계속 (Space)", new Vector2(0.5f, 0), new Vector2(0, 56), new Vector2(320, 76), NextCard, null, 32);
    }

    void ShowCards(List<StoryCard> list, Action done)
    {
        foreach (var c in list) cards.Enqueue(c);
        cardsDone = done;
        State = Mode.Card;
        cardRoot.gameObject.SetActive(true);
        cardRoot.SetAsLastSibling();
        NextCard(true);
    }

    public void NextCard() => NextCard(false);

    void NextCard(bool first)
    {
        if (!first) Sfx.I?.Play("click");
        if (cards.Count == 0)
        {
            cardRoot.gameObject.SetActive(false);
            State = Mode.Play;
            var d = cardsDone;
            cardsDone = null;
            d?.Invoke();
            return;
        }
        var c = cards.Dequeue();
        IconText.Set(cardEmblem, c.Emblem);
        IconText.Set(cardTitle, c.Title);
        IconText.Set(cardText, c.Text);
        cardTitle.color = UiKit.ToneColor(c.Tone);
        cardPanel.GetComponent<Image>().color = UiKit.ToneColor(c.Tone);
        cardPanel.sizeDelta = c.Big ? new Vector2(1000, 780) : new Vector2(900, 660);
        if (c.Confetti) Sfx.I?.Play("win");
    }

    public bool CardsOpen => cardRoot.gameObject.activeSelf;

    // ---------------- 모달 (목록 화면 공용) ----------------
    void BuildModal()
    {
        var dim = UiKit.Img(modalRoot, "Dim", new Color(0.03f, 0.04f, 0.07f, 0.7f), C, Vector2.zero, Vector2.zero);
        dim.rectTransform.anchorMin = Vector2.zero; dim.rectTransform.anchorMax = Vector2.one;
        dim.raycastTarget = true;
        modalPanel = UiKit.Panel(modalRoot, "Panel", C, Vector2.zero, new Vector2(1240, 900));
        modalTitle = UiKit.Label(modalPanel, "Title", "", 46, Palette.Sodium, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(40, -30), new Vector2(1000, 64), true);
        UiKit.Button(modalPanel, "Close", "닫기 Esc", new Vector2(1, 1), new Vector2(-30, -30), new Vector2(170, 60), CloseModal, UiKit.Fill2, 26);
        var view = UiKit.Rect(modalPanel, "View", C, new Vector2(0, -40), new Vector2(1160, 760));
        view.gameObject.AddComponent<RectMask2D>();
        var sr = view.gameObject.AddComponent<ScrollRect>();
        sr.horizontal = false;
        sr.scrollSensitivity = 40;
        var vimg = view.gameObject.AddComponent<Image>();
        vimg.color = new Color(0, 0, 0, 0.01f);
        modalContent = UiKit.Rect(view, "Content", new Vector2(0.5f, 1), Vector2.zero, new Vector2(1160, 0));
        var vl = modalContent.gameObject.AddComponent<VerticalLayoutGroup>();
        vl.spacing = 10;
        vl.childControlHeight = true;
        vl.childControlWidth = true;
        vl.childForceExpandHeight = false;
        vl.padding = new RectOffset(0, 0, 6, 20);
        modalContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        sr.content = modalContent;
        sr.viewport = view;
    }

    void OpenModal(string title, Action fill)
    {
        if (State != Mode.Play && State != Mode.Modal && State != Mode.Title) return;
        bool fromTitle = State == Mode.Title;
        if (!fromTitle) State = Mode.Modal;
        modalReturnTitle = fromTitle;
        modalRoot.gameObject.SetActive(true);
        modalRoot.SetAsLastSibling();
        IconText.Set(modalTitle, title);
        modalRefresh = () => { UiKit.Clear(modalContent); fill(); };
        modalRefresh();
        modalContent.anchoredPosition = Vector2.zero;
    }

    bool modalReturnTitle;

    void Redraw() { modalRefresh?.Invoke(); RefreshHud(); }

    public void CloseModal()
    {
        modalRoot.gameObject.SetActive(false);
        modalRefresh = null;
        if (modalReturnTitle) { ShowTitle(); return; }
        if (State == Mode.Modal) State = Mode.Play;
        RefreshHud();
    }

    public bool ModalOpen => modalRoot.gameObject.activeSelf;

    /// <summary>목록 한 줄: 왼쪽 글, 오른쪽 버튼들</summary>
    RectTransform Row(string text, float height = 76, Color? edge = null, params (string label, Action act, bool ok)[] buttons)
    {
        var row = UiKit.Img(modalContent, "Row", edge ?? UiKit.Fill2, C, Vector2.zero, new Vector2(1160, height), UiKit.Cut).rectTransform;
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        float bw = buttons.Length == 0 ? 0 : buttons.Sum(b => Mathf.Max(150, b.label.Length * 22 + 40) + 12);
        var t = UiKit.Label(row, "Text", text, 26, UiKit.Ink, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(1120 - bw - 24, height - 10), false, true);
        float x = -14;
        foreach (var (label, act, ok) in buttons.Reverse())
        {
            float w = Mathf.Max(150, label.Length * 22 + 40);
            var b = UiKit.Button(row, label, label, new Vector2(1, 0.5f), new Vector2(x, 0), new Vector2(w, Mathf.Min(62, height - 14)), () => { act(); }, ok ? Palette.Sodium : UiKit.Fill, 24);
            b.interactable = ok;
            x -= w + 12;
        }
        return row;
    }

    /// <summary>화질 고르기: 지금 단계는 주황, 누르면 바로 바뀌고 저장된다</summary>
    void GfxRow()
    {
        var row = Row("🖥 화질 <size=20>낮음: 내장 그래픽용 · 높음: 반사·그림자 전부</size>", 80);
        float x = -14;
        for (int i = 2; i >= 0; i--)
        {
            int k = i;
            UiKit.Button(row, "Gfx" + i, LifeQuality.Names[i], new Vector2(1, 0.5f), new Vector2(x, 0), new Vector2(130, 62),
                () => { LifeQuality.Set(k); CloseModal(); ShowMenu(); }, LifeQuality.Tier == i ? Palette.Sodium : UiKit.Fill, 24);
            x -= 142;
        }
    }

    void Heading(string text)
    {
        var t = UiKit.Label(modalContent, "Heading", text, 32, Palette.Hazard, TextAnchor.MiddleLeft, C, Vector2.zero, new Vector2(1160, 52), true);
        t.gameObject.AddComponent<LayoutElement>().preferredHeight = 52;
    }

    static float Lines(string s, int perLine = 46) => s.Split('\n').Sum(l => Mathf.Max(1, Mathf.CeilToInt(l.Length / (float)perLine)));

    // ---------------- 친구 · 주민 ----------------
    string friendLine = "";

    void ShowFriend(string npc)
    {
        var info = Session.Npc(npc);
        friendLine = "";
        var stageAction = npc == "stage" ? Session.ActionFor(ActionKey.Social) : null;
        var pending = new List<ResidentStory>();
        OpenModal($"{info.Face} {info.Name}", () =>
        {
            int h = Session.Hearts(info.Key);
            string hearts = new string('♥', h) + new string('♡', Math.Max(0, Extras.HeartMax - h));
            Row($"<size=34><color=#FF6B9A>{hearts}</color></size>   하트 {h}/{Extras.HeartMax}", 70);
            Row(friendLine == "" ? "무슨 이야기를 할까?" : $"“{friendLine}”", 40 + 34 * Lines(friendLine == "" ? "x" : friendLine, 44));
            foreach (var story in Session.StoriesToStart(info.Key))
                Row($"« 「{story.Title}」   (이야기 · 시간이 흐르지 않아요)", 76, Palette.Sodium * new Color(1, 1, 1, 0.35f), ("시작하기", () =>
                {
                    afterModal = null;
                    CloseModal();
                    StartStory(story);
                }, true));
            if (Session.StoryCatchUp(info.Key) is { } late)
                Row("« 비 오는 밤 이야기   (이야기 · 시간이 흐르지 않아요)", 76, Palette.Sodium * new Color(1, 1, 1, 0.35f), ("이야기 듣기", () =>
                {
                    afterModal = null;
                    CloseModal();
                    PlayCatchUp(late, info.Key);
                }, true));
            bool talked = Session.Save.TalkedDay.TryGetValue(info.Key, out var td) && td == Session.Day;
            int? next = info.Resident != null ? Session.Data.StoryHearts.Cast<int?>().FirstOrDefault(x => x > h) : null;
            Row("💬 이야기하기   " + (talked ? "(오늘은 이미 하트를 받았어요)" : $"(하트 +1{(next != null ? $" · {next}개면 숨은 이야기" : "")})"), 76, null, ("이야기하기", () =>
            {
                var gifted = pending.ToList();   // 선물로 먼저 열린 이야기는 대화가 끝난 뒤에 같이
                pending.Clear();
                afterModal = null;
                CloseModal();
                StartTalk(npc, gifted);
            }, true));
            int gifts = Session.Count("gift");
            Row($"🎁 선물 주기   (가진 선물 {gifts}개 · 하트 +{Extras.GiftHearts})", 76, null, ("선물 주기", () =>
            {
                var o = Session.GiveGift(npc);
                friendLine = $"우와, 나한테 주는 거야? 고마워! (❤ +{o.Gained})" + (o.Reward > 0 ? $"\n🪙 +{o.Reward}" : "");
                pending.AddRange(o.Stories);
                Sfx.I?.Play("great");
                Persist();
                Redraw();
            }, gifts > 0));
            if (stageAction != null)
                Row($"🎮 {stageAction.Name}   (사회성 행동 · {Session.Slot} 1턴)", 76, null, ("같이 하기", () =>
                {
                    CloseModal();
                    DoAction(ActionKey.Social);
                }, true));
            Row("👋 다음에 봐요!", 76, null, ("닫기", CloseModal, true));
        });
        // 대화를 마치면 열린 이야기를 카드로
        var prev = modalRefresh;
        afterModal = () =>
        {
            if (pending.Count == 0) return;
            var list = pending.Select(st => new StoryCard { Emblem = info.Face, Title = $"{info.Name}: {st.Title}", Text = $"{st.Text}\n\n🪙 +{st.Coins} 코인 · 📖 이야기 수집", Tone = "mint", Confetti = true }).ToList();
            pending.Clear();
            ShowCards(list, null);
        };
    }

    Action afterModal;

    /// <summary>고르는 대화: 두 사람이 마주 서고 카메라가 가까이 간다. 하트는 예전처럼 하루 한 번 +1 (대답과 상관없음)</summary>
    public void StartTalk(string npc, List<ResidentStory> earlier = null)
    {
        npcFigures.TryGetValue(npc, out var fig);
        var info = Session.Npc(npc);
        holdToasts = true;   // 대화를 시작하며 생기는 퀘스트 알림부터 모은다
        var run = Session.BeginTalk(npc);
        Persist();
        State = Mode.Minigame;
        hudRoot.gameObject.SetActive(false);
        labelRoot.gameObject.SetActive(false);
        toastRoot.gameObject.SetActive(false);   // 알림이 두 사람을 가리지 않게 (대화가 끝나면 다시)
        Talk.Begin(run, player, fig, r =>
        {
            labelRoot.gameObject.SetActive(true);
            toastRoot.gameObject.SetActive(true);
            holdToasts = false;
            foreach (var t in heldToasts) Toast(t.icon, t.title, t.text, t.tone);
            heldToasts.Clear();
            hudRoot.gameObject.SetActive(true);
            State = Mode.Play;
            Persist();
            var stories = (earlier ?? new List<ResidentStory>()).Concat(r != null ? r.Outcome.Stories : new List<ResidentStory>()).ToList();
            if (stories.Count > 0)
                ShowCards(stories.Select(st => new StoryCard { Emblem = info.Face, Title = $"{info.Name}: {st.Title}", Text = $"{st.Text}\n\n🪙 +{st.Coins} 코인 · 📖 이야기 수집", Tone = "mint", Confetti = true }).ToList(), null);
        });
    }

    void LateUpdate()
    {
        if (afterModal != null && !ModalOpen && State == Mode.Play)
        {
            var a = afterModal;
            afterModal = null;
            a();
        }
        else if (afterModal != null && State != Mode.Modal && State != Mode.Play) afterModal = null;
    }

    // ---------------- 도서관 ----------------
    /// <summary>도서관 자리: 책 읽기와 기억력 카드 중에서 고른다 (둘 다 지능 행동, 보상 같음)</summary>
    void ShowLibrary()
    {
        OpenModal("📚 동네 도서관", () =>
        {
            Row($"무엇을 할까요?   (지능 행동 · {Session.Slot} 1턴)", 70);
            Row("📖 책 읽기   책상에 앉아 책장을 넘기며 읽고, 질문 2개에 답해요", 90, null, ("책 읽기", () => { CloseModal(); DoAction(ActionKey.Intel, "book"); }, true));
            Row("🃏 기억력 카드   카드를 뒤집어 같은 그림 짝을 찾아요", 90, null, ("기억력 카드", () => { CloseModal(); DoAction(ActionKey.Intel, "memory"); }, true));
            Row("다음에 할래요", 70, null, ("닫기", CloseModal, true));
        });
    }

    // ---------------- 게시판 ----------------
    void ShowBoard()
    {
        OpenModal("📜 퀘스트 게시판", () =>
        {
            var w = Session.WeatherInfo;
            Row($"{w.Icon} 오늘의 날씨: {w.Name}\n{w.Text}", 100, Palette.Court * new Color(1, 1, 1, 0.35f));
            Heading($"{Session.Day}일차 퀘스트 (하나에 🪙 {Session.Data.QuestReward}, 모두 끝내면 보너스 🪙 {Session.Data.AllQuestsBonus})");
            foreach (var q in Session.Save.Quests.List)
                Row($"{(q.Done ? "✅" : "▫")} {q.Text}   ({Math.Min(q.Progress, q.Goal)}/{q.Goal})", 72, q.Done ? Palette.Social * new Color(1, 1, 1, 0.35f) : null);
            if (Session.Save.Quests.BonusClaimed) Row("🏆 오늘의 퀘스트를 모두 끝냈어요!", 64, Palette.Hazard * new Color(1, 1, 1, 0.35f));
            Heading("지금의 목표");
            Row(Rules.GoalText(Session.C), 90);
        });
    }

    // ---------------- 상점 · 가방 ----------------
    void ShowShop()
    {
        string msg = "";
        OpenModal(Session.InUniversity ? "🛒 학생 매점" : "🛒 햇님 매점", () =>
        {
            Row($"🪙 가진 코인 {MiniJson.Number(Session.Save.Coins)}" + (msg != "" ? $"     {msg}" : ""), 64, Palette.Hazard * new Color(1, 1, 1, 0.3f));
            foreach (var it in Session.Data.ShopItems)
            {
                bool owned = it.Kind == ItemKind.Wearable && Session.Save.Owned.Contains(it.Key);
                string have = it.Kind == ItemKind.Wearable ? (owned ? " · 가지고 있음" : "") : $" · 가방에 {Session.Count(it.Key)}개";
                Row($"{it.Icon} <b>{it.Name}</b>  🪙{it.Price}{have}\n<size=22>{it.Text}</size>", 96, null, (owned ? "보유" : "사기", () =>
                {
                    var err = Session.Buy(it.Key);
                    msg = err ?? $"{it.Name}을(를) 샀어요!";
                    Sfx.I?.Play(err == null ? "great" : "miss");
                    Persist();
                    Redraw();
                }, !owned && Session.Save.Coins >= it.Price));
            }
        });
    }

    void ShowBag()
    {
        string msg = "";
        OpenModal("🎒 가방", () =>
        {
            if (msg != "") Row(msg, 64, Palette.Social * new Color(1, 1, 1, 0.35f));
            bool any = false;
            foreach (var it in Session.Data.ShopItems.Where(i => i.Kind != ItemKind.Wearable && Session.Count(i.Key) > 0))
            {
                any = true;
                bool usable = it.Key != "gift";
                Row($"{it.Icon} <b>{it.Name}</b> × {Session.Count(it.Key)}\n<size=22>{it.Text}</size>", 96, null, (usable ? "쓰기" : "친구에게", () =>
                {
                    var (ok, m) = Session.UseItem(it.Key);
                    msg = m;
                    Sfx.I?.Play(ok ? "good" : "miss");
                    Persist();
                    Redraw();
                }, usable));
            }
            foreach (var it in Session.Data.ShopItems.Where(i => i.Kind == ItemKind.Wearable && Session.Save.Owned.Contains(i.Key)))
            {
                any = true;
                bool on = Session.Save.Equipped == it.Key;
                Row($"{it.Icon} <b>{it.Name}</b>{(on ? "  (착용 중)" : "")}", 76, null, (on ? "벗기" : "착용", () => { Session.Equip(on ? null : it.Key); Persist(); Redraw(); }, true));
            }
            if (!any) Row("가방이 비어 있어요. 매점에서 물건을 사 보세요.", 70);
        });
    }

    // ---------------- 도감 · 일기 ----------------
    void ShowCollection()
    {
        OpenModal("📖 도감", () =>
        {
            var s = Session.Save;
            Heading($"엔딩 {s.Endings.Count}/{Rules.Endings.Length}");
            foreach (var e in Rules.Endings)
                Row(s.Endings.TryGetValue(e.Key, out var d) ? $"{e.Icon} <b>{e.Title}</b>  <size=22>({d})</size>\n<size=22>{e.Description}</size>" : "🔒 ???", s.Endings.ContainsKey(e.Key) ? 96 : 60);
            Heading($"업적 {s.Achievements.Count}/{Rules.Achievements.Length}");
            foreach (var a in Rules.Achievements)
                Row(s.Achievements.TryGetValue(a.Key, out var d) ? $"🏅 <b>{a.Title}</b>  <size=22>({d}) {a.Description}</size>" : $"🔒 <color=#A9ADB4>{a.Title}</color>  <size=22>{a.Description}</size>", 64);
            Heading($"숨은 이야기 {s.Stories.Count}개");
            foreach (var st in s.Stories) Row("📖 " + st.Replace(":", " — "), 56);
            Heading("동네 사람 하트");
            foreach (var r in Session.Data.Residents) Row($"{r.Face} {r.Name}  ❤ {Session.Hearts(r.Id)}", 56);
        });
    }

    void ShowDiary()
    {
        OpenModal("📝 성장 일기", () =>
        {
            var list = Session.Save.Diary;
            if (Session.SoundSlots() is { } slots)
                Row("« 비 오는 밤의 소리   " + string.Join("  ", slots.Select(x => x.Found ? $"<color=#FF8A2A>「{x.Text}」</color>" : "<color=#A9ADB4>[      ]</color>")), 60);
            if (list.Count == 0) Row("아직 쓴 일기가 없어요.", 60);
            foreach (var d in Enumerable.Reverse(list).Take(80))
                Row($"<size=22><color=#A9ADB4>{d.Day}일차 {d.Slot}</color></size>  {d.Text}", 30 + 32 * Lines(d.Text, 52));
        });
    }

    // ---------------- 성적 관리 (대학생) ----------------
    int gradeCourse = -1;
    int? editItem;
    string fCourse = "", fCredits = "3", fName = "", fScore = "", fMax = "100", fWeight = "", gradeMsg = "";

    void ShowGrades()
    {
        gradeMsg = "";
        OpenModal("💻 성적 관리", FillGrades);
    }

    void FillGrades()
    {
        var courses = Session.Save.Courses;
        if (gradeCourse >= 0 && courses.All(c => c.Id != gradeCourse)) gradeCourse = -1;
        if (gradeMsg != "") Row(gradeMsg, 60, Palette.Social * new Color(1, 1, 1, 0.35f));
        Heading($"{Session.C.University ?? ""} {Session.C.Major ?? ""} · {Rules.UniversityYear(Rules.Level(Session.C))}학년");
        foreach (var c in courses)
        {
            var total = Rules.CourseTotal(c.Assessments.Select(a => (a.Score, a.MaxScore, a.Weight)));
            bool sel = c.Id == gradeCourse;
            int id = c.Id;
            Row($"📚 <b>{c.Name}</b>  {c.Credits}학점 · 평가 {c.Assessments.Count}개 · 지금 점수 {LifeSession.Fmt(total)}", 76, sel ? Palette.Court * new Color(1, 1, 1, 0.5f) : null,
                (sel ? "접기" : "열기", () => { gradeCourse = sel ? -1 : id; editItem = null; Redraw(); }, true),
                ("삭제", () => { Session.DeleteCourse(id); Persist(); gradeMsg = "과목을 지웠어요."; Redraw(); }, true));
            if (!sel) continue;
            foreach (var a in c.Assessments)
            {
                int aid = a.Id;
                Row($"    ▸ {a.Name}   {LifeSession.Fmt(a.Score)} / {LifeSession.Fmt(a.MaxScore)}   비중 {LifeSession.Fmt(a.Weight)}%", 64, null,
                    ("고치기", () => { editItem = aid; fName = a.Name; fScore = a.Score == null ? "" : LifeSession.Fmt(a.Score); fMax = LifeSession.Fmt(a.MaxScore); fWeight = LifeSession.Fmt(a.Weight); Redraw(); }, true),
                    ("삭제", () => { Session.DeleteAssessment(id, aid); Persist(); Redraw(); }, true));
            }
            FormRow(editItem == null ? "새 평가 항목" : "평가 항목 고치기", new[] { ("이름 (예: 중간고사)", fName, 300f), ("점수", fScore, 140f), ("만점", fMax, 140f), ("비중 %", fWeight, 140f) },
                v => { fName = v[0]; fScore = v[1]; fMax = v[2]; fWeight = v[3]; },
                "저장", () =>
                {
                    try
                    {
                        var (item, xp) = Session.SaveAssessment(id, editItem, fName, fScore, fMax, fWeight);
                        gradeMsg = $"'{item.Name}' 저장" + (xp > 0 ? $" · +{xp} XP (처음 입력한 성적)" : "");
                        editItem = null;
                        fName = fScore = fWeight = "";
                        fMax = "100";
                        Sfx.I?.Play("great");
                        Persist();
                    }
                    catch (Exception e) { gradeMsg = "⚠️ " + e.Message; Sfx.I?.Play("miss"); }
                    Redraw();
                });
        }
        Heading("과목 추가");
        FormRow("", new[] { ("과목 이름", fCourse, 420f), ("학점", fCredits, 120f) }, v => { fCourse = v[0]; fCredits = v[1]; }, "추가", () =>
        {
            try
            {
                var c = Session.AddCourse(fCourse, fCredits);
                gradeCourse = c.Id;
                fCourse = "";
                gradeMsg = $"'{c.Name}' 과목을 만들었어요. 평가 항목을 넣어 보세요.";
                Persist();
            }
            catch (Exception e) { gradeMsg = "⚠️ " + e.Message; }
            Redraw();
        });
    }

    /// <summary>입력 칸 여러 개 + 버튼 한 줄. 입력은 바뀔 때마다 set 으로 돌려준다</summary>
    void FormRow(string label, (string ph, string value, float width)[] fields, Action<string[]> set, string button, Action act)
    {
        var row = Row(label, 84);
        var values = fields.Select(f => f.value).ToArray();
        float x = label == "" ? 20 : 260;
        for (int i = 0; i < fields.Length; i++)
        {
            int k = i;
            var f = UiKit.Input(row, "Field", fields[i].ph, new Vector2(0, 0.5f), new Vector2(x, 0), new Vector2(fields[i].width, 62), fields[i].value);
            f.onValueChanged.AddListener(v => { values[k] = v; set(values); });
            x += fields[i].width + 10;
        }
        UiKit.Button(row, button, button, new Vector2(1, 0.5f), new Vector2(-14, 0), new Vector2(150, 62), act, Palette.Social, 26);
    }

    // ---------------- 가져오기 ----------------
    string importPath = "";
    ImportResult importFound;
    string importMsg = "";

    void ShowImport()
    {
        importFound = null;
        importMsg = "";
        OpenModal("📥 다른 판의 기록 가져오기", FillImport);
    }

    void FillImport()
    {
        Row("데스크톱판(life_rpg.db)이나 웹판 저장 JSON 에서 캐릭터와 성적을 가져와요.\n원본 파일은 읽기만 하고 바꾸지 않아요. 지금 저장의 업적 · 엔딩 도감은 합쳐져요.", 100);
        string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
        foreach (var p in Importers.DesktopCandidates(repo).Where(File.Exists))
            Row($"💾 데스크톱판 저장 발견\n<size=22>{p}</size>", 92, null, ("읽기", () => TryImport(p), true));
        FormRow("파일 경로", new[] { ("life_rpg.db 또는 저장 .json 의 전체 경로", importPath, 640f) }, v => importPath = v[0], "읽기", () => TryImport(importPath.Trim().Trim('"')));
        if (importMsg != "") Row(importMsg, 30 + 32 * Lines(importMsg, 50), Palette.Hazard * new Color(1, 1, 1, 0.25f));
        if (importFound != null)
            Row("이 기록으로 이어서 할까요? (지금 판은 바뀌어요)", 80, Palette.Social * new Color(1, 1, 1, 0.35f), ("이 기록으로 시작", () =>
            {
                var merged = Importers.MergeInto(Session?.Save ?? Loaded?.Data, importFound.Data);
                modalReturnTitle = false;
                CloseModal();
                Begin(merged);
                Toast("📥", "기록을 가져왔어요", importFound.Summary, "sky");
            }, true));
    }

    void TryImport(string path)
    {
        try
        {
            importFound = Importers.FromFile(path);
            importMsg = importFound.Summary + (importFound.Warnings.Count > 0 ? "\n⚠️ " + string.Join("\n⚠️ ", importFound.Warnings) : "");
            Sfx.I?.Play("good");
        }
        catch (Exception e)
        {
            importFound = null;
            importMsg = "⚠️ 읽지 못했어요: " + e.Message;
            Sfx.I?.Play("miss");
        }
        Redraw();
    }

    // ---------------- 메뉴 ----------------
    /// <summary>긴 경로는 뒤쪽(폴더 이름과 파일 이름)만</summary>
    static string ShortPath(string p) => "…" + Path.DirectorySeparatorChar + Path.Combine(Path.GetFileName(Path.GetDirectoryName(p)), Path.GetFileName(p));

    void ShowMenu()
    {
        OpenModal("☰ 메뉴", () =>
        {
            Row($"💾 저장 위치: <size=22>{ShortPath(Store.PathMain)}</size>", 80, null, ("지금 저장", () => { Persist(); Toast("💾", "저장했어요", "", "mint"); }, true));
            Row("🎒 가방", 70, null, ("열기", () => { CloseModal(); ShowBag(); }, true));
            Row("📖 도감", 70, null, ("열기", () => { CloseModal(); ShowCollection(); }, true));
            Row("📝 성장 일기", 70, null, ("열기", () => { CloseModal(); ShowDiary(); }, true));
            Row("📥 다른 판의 기록 가져오기", 70, null, ("열기", () => { CloseModal(); ShowImport(); }, true));
            Row("🏀 시즌 모드 (7일 나이트 리그)", 70, null, ("하러 가기", OpenSeasonMode, true));
            CameraRows();
            GfxRow();
            Row("🏠 타이틀로", 70, null, ("타이틀", () => { Persist(); Loaded = Store.Load(); CloseModal(); Session = null; UiKit.Clear(dynamicRoot); ShowTitle(); }, true));
        });
    }
}
