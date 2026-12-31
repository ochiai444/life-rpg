// uGUI HUD (코드로 만든다): 선수 카드 · 날짜 배너 · 목표 · 상호작용 안내 · 미니게임 패널 · 결과 배너 · 타이틀/엔딩 화면.
// 모서리를 깎은 패널(셰브런 컷)과 주황 테두리가 나이트 리그 디자인의 핵심.
using System.Collections.Generic;
using UnityEngine;
using LifeRpg.Core;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class Hud : MonoBehaviour
{
    public PlayerController player;
    public string playerName = "하늘";

    Font display, body;
    Sprite cut, cutLine, solid;
    RectTransform root;

    Text ovrText, nameText, subText, dayText, goalText, promptText, bannerText, toastText, bestText;
    readonly List<Image>[] segs = { new(), new(), new(), new(), new() };
    readonly Text[] statNums = new Text[5];
    GameObject card, dayBox, prompt, gamePanel, titleScreen, endScreen, pauseMenu;
    RectTransform needle, zone, perfect, track;
    Text gameTitle, gameTab, helpText, statusText, countText, judgeText, endTitle, endOvr, endStats, endHint;
    float bannerT, toastT, judgeT;
    InputAction startA, startB;

    void Awake()
    {
        display = Resources.Load<Font>("Fonts/BlackHanSans");
        body = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Arial" }, 32);
        cut = MakeCut(false);
        cutLine = MakeCut(true);
        solid = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
        Build();
    }

    void OnEnable()
    {
        startA = InputSystem.actions.FindAction("Player/Jump");
        startB = InputSystem.actions.FindAction("Player/Interact");
        startA.started += OnStartKey;
        startB.started += OnStartKey;
    }

    public bool Paused => pauseMenu != null && pauseMenu.activeSelf;

    /// <summary>경기 중 메뉴. 열려 있는 동안 시간을 멈춘다</summary>
    public void SetPause(bool on)
    {
        if (pauseMenu == null) return;
        pauseMenu.SetActive(on);
        pauseMenu.transform.SetAsLastSibling();
        Time.timeScale = on ? 0f : 1f;
    }

    /// <summary>본편(Life 씬)으로 돌아간다. 본편 저장은 시즌 모드가 건드리지 않으니 그대로 이어서 한다</summary>
    public void ToMain()
    {
        Time.timeScale = 1f;
        LifeGame.ResumeOnLoad = true;
        UnityEngine.SceneManagement.SceneManager.LoadScene("Life");
    }

    void OnDisable()
    {
        if (startA != null) startA.started -= OnStartKey;
        if (startB != null) startB.started -= OnStartKey;
    }

    void OnStartKey(InputAction.CallbackContext _) => StartOrRestart();

    /// <summary>타이틀의 시작 / 엔딩의 다시 하기 (키 Space·E 또는 버튼)</summary>
    public void StartOrRestart()
    {
        var g = GameLoop.I;
        if (g == null || g.State == RunState.Running || Paused) return;
        player.Teleport(new Vector3(0, 0.1f, -4));
        g.StartRun();
    }

    void Start()
    {
        var g = GameLoop.I;
        g.Changed += Refresh;
        g.StateChanged += OnState;
        g.Trained += (s, gr, gain) => Toast($"+{gain} {GameLoop.StatNames[(int)s]}", Palette.Of(s));
        g.SlotAdvanced += s => { if (g.State == RunState.Running) Toast($"DAY {g.Day} · {GameLoop.SlotNames[s]}", Palette.Hazard); };
        var ag = ActivityGame.I;
        ag.Opened += () =>
        {
            // 미니게임 중에는 장면이 잘 보이게 선수 카드·날짜·목표를 숨긴다
            card.SetActive(false); dayBox.SetActive(false); goalText.gameObject.SetActive(false);
            gamePanel.SetActive(true);
            gameTitle.text = ag.Current.game;
            gameTab.text = $"+{GameLoop.StatNames[(int)ag.Current.stat]}";
            helpText.text = ag.Help;
            judgeT = 0;
            judgeText.gameObject.SetActive(false);
        };
        ag.Judged += ShowJudge;
        ag.Resolved += gr => Banner(gr);
        ag.Closed += () =>
        {
            gamePanel.SetActive(false);
            countText.gameObject.SetActive(false);
            OnState(GameLoop.I.State);
        };
        OnState(g.State);
        Refresh();
    }

    void OnState(RunState s)
    {
        titleScreen.SetActive(s == RunState.Ready);
        endScreen.SetActive(s == RunState.Won || s == RunState.Lost);
        bool play = s == RunState.Running;
        card.SetActive(play); dayBox.SetActive(play); goalText.gameObject.SetActive(play);
        if (s == RunState.Won || s == RunState.Lost)
        {
            var g = GameLoop.I;
            gamePanel.SetActive(false);
            endTitle.text = (s == RunState.Won ? "WIN · " : "") + g.EndingTitle();
            endTitle.color = s == RunState.Won ? Palette.Hazard : Palette.Chalk;
            endOvr.text = g.Overall().ToString();
            endStats.text = $"지능 {g.Stats[0]}   체력 {g.Stats[1]}   감성 {g.Stats[2]}   사회성 {g.Stats[3]}\n{g.Day}일차 · 최고 OVR {g.Best}";
        }
        Refresh();
    }

    void Refresh()
    {
        var g = GameLoop.I;
        if (g == null) return;
        int o = g.Overall();
        ovrText.text = o.ToString();
        nameText.text = playerName;
        subText.text = $"스트리트 루키 · 목표 OVR {g.targetOvr}";
        for (int k = 0; k < 4; k++) { SetSegs(k, g.Stats[k] / 100f); statNums[k].text = g.Stats[k].ToString(); }
        SetSegs(4, g.Fatigue / 100f);
        statNums[4].text = g.Fatigue.ToString();
        dayText.text = $"DAY {g.Day:00} <size=26><color=#A9ADB4>/ {g.maxDays:00}</color></size>   {GameLoop.SlotNames[g.Slot]}";
        goalText.text = $"<color=#FF6B1A>▶</color> 목표  OVR {o} → {g.targetOvr}   ·   남은 행동 {g.ActionsLeft}" + (g.Fatigue >= 70 ? "\n<color=#FF3B3B>지쳤다! 집에서 쉬자 (훈련 효과 절반)</color>" : "");
        bestText.text = g.Best > 0 ? $"최고 OVR {g.Best}" : "";
    }

    void SetSegs(int row, float v)
    {
        var list = segs[row];
        for (int i = 0; i < list.Count; i++)
        {
            float on = Mathf.Clamp01(v * list.Count - i);
            var c = row == 4 ? Palette.Sodium : Palette.Of((SeasonStat)row);
            list[i].color = on > 0.01f ? Color.Lerp(Palette.Asphalt2, c, 0.35f + on * 0.65f) : Palette.Hex(0x323A46);
        }
    }

    void Update()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame && GameLoop.I != null && GameLoop.I.State == RunState.Running && (ActivityGame.I == null || !ActivityGame.I.Open)) SetPause(!Paused);
        var ag = ActivityGame.I;
        if (ag != null && ag.Open) UpdateActivity(ag);
        var near = player != null ? player.Nearby : null;
        bool showPrompt = GameLoop.I.State == RunState.Running && near != null && (ag == null || !ag.Open);
        prompt.SetActive(showPrompt);
        if (showPrompt) promptText.text = near.stat == SeasonStat.Rest ? $"<color=#FF6B1A>E</color>  {near.title} — 피로 회복, 다음 날로" : $"<color=#FF6B1A>E</color>  {near.title} — {near.game}";

        if (bannerT > 0)
        {
            bannerT -= Time.deltaTime;
            float a = 1.1f - bannerT;
            float s = a < 0.12f ? Mathf.Lerp(1.6f, 1f, a / 0.12f) : 1f;
            bannerText.rectTransform.localScale = new Vector3(s, s, 1);
            bannerText.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(0, 40, a), 0);
            var c = bannerText.color; c.a = Mathf.Clamp01(bannerT * 3); bannerText.color = c;
            bannerText.gameObject.SetActive(bannerT > 0);
        }
        if (judgeT > 0)
        {
            judgeT -= Time.deltaTime;
            float a = 0.7f - judgeT;
            float s = a < 0.1f ? Mathf.Lerp(1.5f, 1f, a / 0.1f) : 1f;
            judgeText.rectTransform.localScale = new Vector3(s, s, 1);
            var c = judgeText.color; c.a = Mathf.Clamp01(judgeT * 4); judgeText.color = c;
            judgeText.gameObject.SetActive(judgeT > 0);
        }
        if (toastT > 0)
        {
            toastT -= Time.deltaTime;
            var rt = toastText.rectTransform;
            rt.anchoredPosition = new Vector2(0, 120 + (1.4f - toastT) * 40);
            var c = toastText.color; c.a = Mathf.Clamp01(toastT * 2); toastText.color = c;
            toastText.gameObject.SetActive(toastT > 0);
        }
    }

    /// <summary>미니게임 패널: 게임마다 게이지·글자가 다르다</summary>
    void UpdateActivity(ActivityGame ag)
    {
        // 3·2·1 은 준비 시간 동안, GO! 는 입력이 이미 열린 뒤 잠깐 (GO! 를 보고 눌러도 먹힌다)
        bool counting = ag.Countdown > 0;
        bool go = !counting && ag.Game != null && ag.Game.Time < 0.45f;
        countText.gameObject.SetActive(counting || go);
        if (counting) countText.text = Mathf.CeilToInt(ag.Countdown / (ActivityGame.COUNTDOWN / 3f)).ToString();
        else if (go) countText.text = "GO!";
        switch (ag.Game)
        {
            case PowerGame p:
                Gauge((float)(p.Holding ? p.Power : p.Shot?.Power ?? 0), (float)p.Center, (float)p.Width, (float)p.Center, (float)p.Width / 2, Palette.Social);
                statusText.text = $"슛 {p.Round} / {p.Rounds}   ·   점수 {p.Points}";
                break;
            case AwakeGame a:
                // 빨간 칸(0.6~1)에서 누르면 정신 차리기, 노란 칸(0.6~0.85)이면 PERFECT
                Gauge(a.Doze > 0 ? 1 : (float)a.Sleepy, (float)(AwakeGame.RED + 1) / 2, (float)(1 - AwakeGame.RED), (float)(AwakeGame.RED + 0.85) / 2, (float)(0.85 - AwakeGame.RED), Palette.Strength);
                statusText.text = $"공부 {Mathf.RoundToInt(Mathf.Clamp01((float)a.Pages) * 100)}%   ·   남은 시간 {Mathf.CeilToInt((float)a.Remaining)}초" + (a.Doze > 0 ? "   <color=#FF3B3B>꾸벅…</color>" : "");
                break;
            case RhythmGame r:
                track.gameObject.SetActive(false);
                int done = 0;
                foreach (var j in r.Judged) if (j != null) done++;
                statusText.text = $"<color=#3D7BFF>←</color>  <color=#B45CFF>↓</color>  <color=#FF6B1A>→</color>     {done} / {RhythmGame.NOTES}   ·   점수 {r.Points}";
                break;
            case CollectGame c:
                track.gameObject.SetActive(false);
                statusText.text = $"주운 쓰레기 {c.Count} / {CollectGame.COUNT}   ·   남은 시간 {Mathf.CeilToInt((float)c.Remaining)}초";
                break;
        }
    }

    void Gauge(float value, float zoneC, float zoneW, float perfC, float perfW, Color zoneColor)
    {
        const float w = 980;
        track.gameObject.SetActive(true);
        needle.anchoredPosition = new Vector2(Mathf.Clamp01(value) * w - w / 2, 0);
        zone.anchoredPosition = new Vector2(zoneC * w - w / 2, 0);
        zone.sizeDelta = new Vector2(zoneW * w, 56);
        zone.GetComponent<Image>().color = zoneColor;
        perfect.anchoredPosition = new Vector2(perfC * w - w / 2, 0);
        perfect.sizeDelta = new Vector2(perfW * w, 56);
    }

    void ShowJudge(Judge j)
    {
        judgeText.text = j switch { Judge.Perfect => "PERFECT", Judge.Good => "GOOD", _ => "MISS" };
        judgeText.color = j switch { Judge.Perfect => Palette.Hazard, Judge.Good => Palette.Social, _ => Palette.Strength };
        judgeT = 0.7f;
        judgeText.gameObject.SetActive(true);
    }

    void Banner(SeasonGrade g)
    {
        bannerText.text = g switch { SeasonGrade.Perfect => "PERFECT!", SeasonGrade.Great => "GREAT", SeasonGrade.Good => "GOOD", _ => "MISS" };
        bannerText.color = g switch { SeasonGrade.Perfect => Palette.Hazard, SeasonGrade.Great => Palette.Social, SeasonGrade.Good => Palette.Chalk, _ => Palette.Strength };
        bannerT = 1.1f;
        bannerText.gameObject.SetActive(true);
    }

    void Toast(string msg, Color c)
    {
        toastText.text = msg;
        toastText.color = c;
        toastT = 1.4f;
        toastText.gameObject.SetActive(true);
    }

    // ---------------- 만들기 ----------------
    void Build()
    {
        var canvasGo = new GameObject("HUD Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.matchWidthOrHeight = 0.5f;
        root = (RectTransform)canvasGo.transform;
        if (FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));

        // 선수 카드 (왼쪽 위)
        card = Panel(root, "PlayerCard", new Vector2(0, 1), new Vector2(36, -36), new Vector2(600, 300), true).gameObject;
        var ovrBox = Img(card.transform, "OVR", cut, Palette.Sodium, new Vector2(0, 1), new Vector2(20, -20), new Vector2(124, 124));
        ovrText = Label(ovrBox, "num", display, 66, Palette.Asphalt, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 12), new Vector2(124, 80));
        Label(ovrBox, "ovr", display, 22, Palette.Asphalt, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, -36), new Vector2(124, 30)).text = "OVR";
        nameText = Label(card.transform, "name", display, 44, Palette.Chalk, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(164, -22), new Vector2(420, 56));
        subText = Label(card.transform, "sub", body, 22, Palette.ChalkSoft, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(166, -80), new Vector2(420, 30));
        bestText = Label(card.transform, "best", display, 20, Palette.Hazard, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(166, -112), new Vector2(420, 26));
        string[] rows = { "지능", "체력", "감성", "사회성", "피로" };
        for (int r = 0; r < 5; r++)
        {
            float y = -160 - r * 26 - (r == 4 ? 8 : 0);
            Label(card.transform, "sn" + r, body, 20, r == 4 ? Palette.ChalkSoft : Palette.Chalk, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(22, y), new Vector2(80, 24)).text = rows[r];
            for (int i = 0; i < 12; i++)
            {
                var s = Img(card.transform, $"seg{r}_{i}", solid, Palette.Asphalt2, new Vector2(0, 1), new Vector2(106 + i * 34, y - 4), new Vector2(30, 16));
                s.localRotation = Quaternion.Euler(0, 0, 0);
                segs[r].Add(s.GetComponent<Image>());
            }
            statNums[r] = Label(card.transform, "num" + r, display, 22, Palette.Chalk, TextAnchor.MiddleRight, new Vector2(0, 1), new Vector2(520, y), new Vector2(60, 24));
        }

        // 날짜 배너 (가운데 위)
        var day = Panel(root, "Day", new Vector2(1, 1), new Vector2(-556, -36), new Vector2(520, 76), true);
        dayBox = day.gameObject;
        dayText = Label(day, "day", display, 40, Palette.Chalk, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(500, 70));
        dayText.supportRichText = true;
        Img(day, "stripe", solid, Palette.Sodium, new Vector2(0, 0), new Vector2(3, 8), new Vector2(514, 5));
        goalText = Label(root, "goal", body, 22, Palette.Chalk, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(40, -346), new Vector2(900, 34));
        goalText.supportRichText = true;
        Shadow(goalText);

        // 상호작용 안내 (아래 가운데)
        var p = Panel(root, "Prompt", new Vector2(0.5f, 0), new Vector2(-330, 60), new Vector2(660, 64), true);
        prompt = p.gameObject;
        promptText = Label(p, "t", display, 28, Palette.Chalk, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640, 60));
        promptText.supportRichText = true;

        // 미니게임 패널
        // 미니게임 패널 (화면 위쪽: 가운데의 행동 장면을 가리지 않게)
        var gp = Panel(root, "Activity", new Vector2(0.5f, 1), new Vector2(-560, -24), new Vector2(1120, 250), true);
        gamePanel = gp.gameObject;
        var tab = Img(gp, "tab", cut, Palette.Sodium, new Vector2(0, 1), new Vector2(0, 0), new Vector2(1120, 70));
        gameTitle = Label(tab, "title", display, 38, Palette.Asphalt, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(30, 0), new Vector2(700, 60));
        gameTab = Label(tab, "game", display, 28, Palette.Asphalt, TextAnchor.MiddleRight, new Vector2(1, 0.5f), new Vector2(-40, 0), new Vector2(300, 60));
        helpText = Label(gp, "hint", body, 24, Palette.ChalkSoft, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -96), new Vector2(1000, 34));
        statusText = Label(gp, "status", display, 30, Palette.Chalk, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -136), new Vector2(1000, 40));
        track = Img(gp, "track", solid, Palette.Hex(0x12161C), new Vector2(0.5f, 0), new Vector2(-490, 64), new Vector2(980, 56));
        zone = Img(track, "zone", solid, Palette.Social, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(100, 56));
        zone.pivot = new Vector2(0.5f, 0.5f);
        perfect = Img(track, "perfect", solid, Palette.Hazard, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30, 56));
        perfect.pivot = new Vector2(0.5f, 0.5f);
        needle = Img(track, "needle", solid, Palette.Chalk, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 84));
        needle.pivot = new Vector2(0.5f, 0.5f);
        Img(needle, "glow", solid, new Color(1, 0.42f, 0.1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22, 84)).pivot = new Vector2(0.5f, 0.5f);
        needle.GetChild(0).SetAsFirstSibling();
        gamePanel.SetActive(false);
        countText = Label(root, "count", display, 170, Palette.Hazard, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, -40), new Vector2(600, 220));
        countText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        countText.fontStyle = FontStyle.Italic;
        var co = countText.gameObject.AddComponent<Outline>();
        co.effectColor = Palette.Asphalt; co.effectDistance = new Vector2(6, -6);
        countText.gameObject.SetActive(false);
        judgeText = Label(root, "judge", display, 64, Palette.Hazard, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(700, 90));
        judgeText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        judgeText.fontStyle = FontStyle.Italic;
        var jo = judgeText.gameObject.AddComponent<Outline>();
        jo.effectColor = Palette.Asphalt; jo.effectDistance = new Vector2(4, -4);
        judgeText.gameObject.SetActive(false);

        // 결과 배너와 토스트
        bannerText = Label(root, "banner", display, 150, Palette.Hazard, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 220));
        bannerText.fontStyle = FontStyle.Italic;
        var o = bannerText.gameObject.AddComponent<Outline>();
        o.effectColor = Palette.Asphalt; o.effectDistance = new Vector2(6, -6);
        var sh = bannerText.gameObject.AddComponent<Shadow>();
        sh.effectColor = new Color(1, 0.42f, 0.1f, 0.9f); sh.effectDistance = new Vector2(-18, -4);
        bannerText.rectTransform.anchoredPosition = new Vector2(0, 0);
        bannerText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        bannerText.gameObject.SetActive(false);
        toastText = Label(root, "toast", display, 46, Palette.Hazard, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 120), new Vector2(900, 70));
        toastText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        Shadow(toastText);
        toastText.gameObject.SetActive(false);

        // 타이틀
        titleScreen = Full("Title", new Color(0.07f, 0.08f, 0.11f, 0.55f));
        var logo = Label(titleScreen.transform, "logo", display, 190, Palette.Chalk, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(140, 170), new Vector2(1400, 230));
        logo.text = "LIFE <color=#FF6B1A>RPG</color>";
        logo.supportRichText = true;
        logo.fontStyle = FontStyle.Italic;
        Shadow(logo);
        Img(titleScreen.transform, "underline", cut, Palette.Sodium, new Vector2(0, 0.5f), new Vector2(150, 40), new Vector2(760, 12));
        Label(titleScreen.transform, "sub", display, 52, Palette.Hazard, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(150, -20), new Vector2(1200, 70)).text = "NIGHT LEAGUE";
        Label(titleScreen.transform, "desc", body, 28, Palette.Chalk, TextAnchor.UpperLeft, new Vector2(0, 0.5f), new Vector2(150, -150), new Vector2(1100, 130)).text =
            "7일 안에 OVR 72 를 찍어 리그 스카우트의 눈에 들어라.\n농구 코트 · 도서관 · 그래피티 벽 · 광장에서 훈련하고, 지치면 집에서 쉰다.\nWASD 이동 · Shift 달리기 · E 상호작용 · Space 판정";
        Button(titleScreen.transform, "시작하기  ▶", new Vector2(0, 0.5f), new Vector2(150, -250 - 40));
        Button(titleScreen.transform, "◀  본편으로", new Vector2(0, 0.5f), new Vector2(550, -250 - 40), ToMain, Palette.Court);

        // 엔딩
        endScreen = Full("Ending", new Color(0.07f, 0.08f, 0.11f, 0.82f));
        var ec = Panel(endScreen.transform, "Card", new Vector2(0.5f, 0.5f), new Vector2(-480, 260), new Vector2(960, 520), true);
        Label(ec, "season", display, 30, Palette.ChalkSoft, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(50, -40), new Vector2(700, 40)).text = "SEASON RESULT";
        endTitle = Label(ec, "title", display, 64, Palette.Hazard, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(50, -110), new Vector2(880, 90));
        var eo = Img(ec, "ovr", cut, Palette.Sodium, new Vector2(0, 1), new Vector2(50, -190), new Vector2(200, 180));
        endOvr = Label(eo, "n", display, 110, Palette.Asphalt, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 14), new Vector2(200, 130));
        Label(eo, "l", display, 30, Palette.Asphalt, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(200, 40)).text = "OVR";
        endStats = Label(ec, "stats", body, 28, Palette.Chalk, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(290, -200), new Vector2(640, 140));
        Button(ec, "다시 하기  ↻", new Vector2(0, 1), new Vector2(50, -410));
        Button(ec, "◀  본편으로", new Vector2(0, 1), new Vector2(450, -410), ToMain, Palette.Court);
        endScreen.SetActive(false);

        // 경기 중 메뉴 (Esc): 계속하기 · 본편으로
        pauseMenu = Full("Pause", new Color(0.07f, 0.08f, 0.11f, 0.75f));
        var pc = Panel(pauseMenu.transform, "Card", new Vector2(0.5f, 0.5f), new Vector2(-260, 170), new Vector2(520, 340), true);
        Label(pc, "t", display, 48, Palette.Chalk, TextAnchor.MiddleCenter, new Vector2(0, 1), new Vector2(0, -50), new Vector2(520, 70)).text = "일시 정지";
        Button(pc, "계속하기  ▶", new Vector2(0, 1), new Vector2(70, -110), () => SetPause(false));
        Button(pc, "◀  본편으로", new Vector2(0, 1), new Vector2(70, -220), ToMain, Palette.Court);
        pauseMenu.SetActive(false);
    }

    GameObject Full(string name, Color c)
    {
        var rt = Img(root, name, solid, c, Vector2.zero, Vector2.zero, Vector2.zero);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        return rt.gameObject;
    }

    void Button(Transform parent, string label, Vector2 anchor, Vector2 pos, System.Action onClick = null, Color? color = null)
    {
        var rt = Img(parent, "Button " + label.Trim(), cut, color ?? Palette.Sodium, anchor, pos, new Vector2(380, 84));
        rt.GetComponent<Image>().raycastTarget = true;
        var b = rt.gameObject.AddComponent<Button>();
        if (onClick != null) b.onClick.AddListener(() => onClick());
        else b.onClick.AddListener(StartOrRestart);
        var cb = b.colors; cb.highlightedColor = new Color(1.1f, 1.1f, 1.1f); b.colors = cb;
        Label(rt, "t", display, 36, Palette.Asphalt, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(380, 84)).text = label;
    }

    RectTransform Panel(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, bool outline)
    {
        // 주황 테두리 = 바깥 셰브런, 안쪽 아스팔트 = 조금 작은 셰브런
        var o = Img(parent, name, cutLine, Palette.Sodium, anchor, pos, size);
        var inner = Img(o, "fill", cut, new Color(0.118f, 0.137f, 0.169f, 1f), Vector2.zero, Vector2.zero, Vector2.zero);
        inner.anchorMin = Vector2.zero; inner.anchorMax = Vector2.one; inner.offsetMin = new Vector2(3, 3); inner.offsetMax = new Vector2(-3, -3);
        if (!outline) o.GetComponent<Image>().color = Color.clear;
        return o;
    }

    RectTransform Img(Transform parent, string name, Sprite sprite, Color c, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.type = sprite == cut || sprite == cutLine ? Image.Type.Sliced : Image.Type.Simple;
        img.color = c;
        img.raycastTarget = false;
        return rt;
    }

    Text Label(Transform parent, string name, Font f, int size, Color c, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 box)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = box;
        var t = go.GetComponent<Text>();
        t.font = f;
        t.fontSize = size;
        t.color = c;
        t.alignment = align;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        t.supportRichText = true;
        return t;
    }

    static void Shadow(Text t)
    {
        var s = t.gameObject.AddComponent<Shadow>();
        s.effectColor = new Color(0, 0, 0, 0.7f);
        s.effectDistance = new Vector2(3, -3);
    }

    /// <summary>오른쪽 위·왼쪽 아래 모서리를 깎은 9-slice 스프라이트</summary>
    static Sprite MakeCut(bool line)
    {
        const int n = 64, c = 18;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                bool tr = x + y > 2 * n - 2 - c;     // 오른쪽 위 삼각형 잘라내기
                bool bl = x + y < c;                 // 왼쪽 아래
                float edge = Mathf.Min(Mathf.Abs(x + y - (2 * n - 2 - c)), Mathf.Abs(x + y - c)) / 1.41f;
                byte a = (byte)(tr || bl ? 0 : 255);
                if (!(tr || bl) && edge < 1f) a = (byte)(255 * edge);
                px[y * n + x] = new Color32(255, 255, 255, a);
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(c + 2, c + 2, c + 2, c + 2));
    }
}
