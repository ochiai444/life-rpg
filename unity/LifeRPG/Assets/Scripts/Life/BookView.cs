// 본편 도서관 책 읽기 화면: 주인공이 도서관 책상 의자에 앉아 책을 펴고, 화면 가까이 큰 책이 펼쳐진다.
// 규칙(쪽 이동 · 질문 · 등급)은 Core 의 BookGame. 여기서는 책장을 넘기는 모양 · 소리와 앉은 자세를 맡는다.
//   → 를 누르는 만큼 책장이 휘며 넘어가고(짧게 누르면 한 장, 반을 넘기기 전에 떼면 되돌아감), ← 는 앞 장.
//   마우스로 오른쪽(왼쪽) 책장 끝을 잡아 끌어도 된다. 다 읽으면 질문 2개, 앞 장으로 돌아가 찾아봐도 된다. 시간 제한 없음.
//   1920x1080 에서 밝은 종이 · 어두운 글자로 편하게 읽히게: 본문 42~52px, 줄 간격 1.45.
using System;
using System.Collections.Generic;
using System.Linq;
using LifeRpg.Core;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DefaultExecutionOrder(50)]
public class BookView : MonoBehaviour
{
    public bool Open { get; private set; }
    public BookGame Game { get; private set; }

    const float W = 790, H = 880, Intro = 1.6f;
    const float KeySpeed = 1.9f, AutoSpeed = 3.6f, TapSeconds = 0.22f;
    static readonly Color Paper = new(0.97f, 0.945f, 0.89f), Ink = new(0.17f, 0.145f, 0.125f), SoftInk = new(0.42f, 0.37f, 0.33f),
        Accent = new(0.78f, 0.33f, 0.09f), Right = new(0.18f, 0.6f, 0.35f), Wrong = new(0.83f, 0.27f, 0.27f), ChoiceFill = new(0.92f, 0.885f, 0.81f);

    // UI
    RectTransform root, book, leftPage, rightPage, frontHold, backHold;
    CanvasGroup group;
    PageLeaf leaf;
    Text title, hint, counter, big;
    Action<Grade> onDone;
    float intro, endWait = -1;

    // 넘기기: dir +1 앞으로, -1 뒤로. t 0 → 1
    int dir;
    float t, holdTime;
    enum Drive { None, Key, Drag, Finish, Revert }
    Drive drive;
    int turnFrom;

    // 앉기
    PlayerController pc;
    HeroRig rig;
    Transform thighL, thighR, shinL, shinR, footL, footR, armL, armR, foreL, foreR;
    Vector3 hipsRest, returnPos, fwd, side, deskEdge, bookCenter;
    Quaternion returnRot;
    float deskTop;
    readonly List<GameObject> props = new();
    Transform chair, bookLeftHalf;
    bool chairPlaced;
    CinemachineCamera vcam;
    AudioSource audioSrc;
    AudioClip flipClip, rustleClip;

    // ---------------- 화면 만들기 ----------------
    public void Build(Transform canvas)
    {
        root = UiKit.Stretch(canvas, "Book Reading");
        var dim = UiKit.Img(root, "Dim", new Color(0.03f, 0.04f, 0.07f, 0.45f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        dim.rectTransform.anchorMin = Vector2.zero; dim.rectTransform.anchorMax = Vector2.one;
        dim.raycastTarget = true;
        group = root.gameObject.AddComponent<CanvasGroup>();

        title = UiKit.Label(root, "Title", "", 40, Palette.Sodium, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -38), new Vector2(1400, 56), true);
        title.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(3, -3);

        book = UiKit.Rect(root, "Book", new Vector2(0.5f, 0.5f), new Vector2(0, -6), new Vector2(W * 2, H));
        // 책 표지: 모서리 깎은 남색 판에 주황 테두리 (나이트 리그)
        var cover = UiKit.Panel(book, "Cover", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(W * 2 + 44, H + 40));
        cover.GetComponent<Image>().raycastTarget = false;
        cover.Find("fill").GetComponent<Image>().color = new Color(0.11f, 0.13f, 0.2f);
        cover.SetAsFirstSibling();
        leftPage = PageBg("Left", -1);
        rightPage = PageBg("Right", 1);
        // 책등 그늘
        var spine = UiKit.Img(book, "Spine", Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120, H), Sprite.Create(SpineTexture(), new Rect(0, 0, 64, 4), new Vector2(0.5f, 0.5f)));
        spine.raycastTarget = false;

        var leafRt = UiKit.Rect(book, "Leaf", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(W * 2, H));
        leafRt.gameObject.AddComponent<CanvasRenderer>();
        leaf = leafRt.gameObject.AddComponent<PageLeaf>();
        leaf.pageWidth = W; leaf.pageHeight = H; leaf.paper = Paper; leaf.raycastTarget = false;
        frontHold = Holder("Leaf Front", new Vector2(0, 0.5f));
        backHold = Holder("Leaf Back", new Vector2(1, 0.5f));
        leaf.gameObject.SetActive(false);

        hint = UiKit.Label(root, "Hint", "", 28, UiKit.Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(1500, 44));
        hint.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2, -2);
        counter = UiKit.Label(root, "Counter", "", 30, UiKit.Ink, TextAnchor.MiddleRight, new Vector2(1, 0), new Vector2(-60, 30), new Vector2(300, 44), true);
        big = UiKit.Label(root, "Big", "", 76, Palette.Sodium, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -34), new Vector2(1400, 90), true);
        big.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(5, -5);
        root.gameObject.SetActive(false);
    }

    RectTransform PageBg(string name, int sideSign)
    {
        var img = UiKit.Img(book, name, Paper, new Vector2(0.5f, 0.5f), new Vector2(sideSign * W * 0.5f, 0), new Vector2(W, H));
        img.raycastTarget = false;
        return img.rectTransform;
    }

    RectTransform Holder(string name, Vector2 pivot)
    {
        var rt = UiKit.Rect(leaf.transform, name, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(W, H));
        rt.pivot = pivot;
        rt.anchoredPosition = Vector2.zero;
        rt.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
        return rt;
    }

    // ---------------- 시작과 끝 ----------------
    public void Begin(BookGame game, PlayerController player, string titleText, Action<Grade> done)
    {
        Game = game;
        onDone = done;
        pc = player;
        Open = true;
        intro = Intro;
        endWait = -1;
        dir = 0; t = 0; drive = Drive.None;

        IconText.Set(title, $"{titleText} · 「{game.Book.Title}」");
        big.text = "";
        root.gameObject.SetActive(true);
        root.SetAsLastSibling();
        group.alpha = 0;
        book.localScale = Vector3.one * 0.92f;
        ShowSpread();

        SitDown();
        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.playOnAwake = false;
        flipClip ??= PaperClip("page flip", 0.34f, 3, true);
        rustleClip ??= PaperClip("page rustle", 0.16f, 9, false);
        Sfx.I?.Play("open");
    }

    void Close()
    {
        Open = false;
        root.gameObject.SetActive(false);
        foreach (var p in props) if (p) Destroy(p);
        props.Clear();
        chair = null; bookLeftHalf = null;
        if (vcam) Destroy(vcam.gameObject);
        if (audioSrc) Destroy(audioSrc);
        if (rig)
        {
            rig.hips.localPosition = hipsRest;
        }
        pc.Teleport(returnPos);
        pc.transform.rotation = returnRot;
        Game = null;
    }

    // ---------------- 매 프레임 ----------------
    void Update()
    {
        if (!Open || Game == null) return;
        float dt = Mathf.Min(Time.deltaTime, 0.1f);
        Game.Update(dt);
        if (intro > 0)
        {
            intro -= dt;
            float u = Mathf.SmoothStep(0, 1, 1 - Mathf.Clamp01(intro / 0.45f));
            group.alpha = u;
            book.localScale = Vector3.one * Mathf.Lerp(0.92f, 1, u);
        }
        else if (endWait >= 0)
        {
            endWait += dt;
            var kb = Keyboard.current;
            bool go = (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                      || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
            if (endWait > 0.6f && go)
            {
                var g = Game.Grade;
                Close();
                onDone?.Invoke(g);
                return;
            }
        }
        else ReadInput(dt);
        Animate(dt);
        UpdateHint();
    }

    void ReadInput(float dt)
    {
        var kb = Keyboard.current;
        if (kb != null)
        {
            bool fwdKey = kb.rightArrowKey.isPressed || kb.dKey.isPressed, backKey = kb.leftArrowKey.isPressed || kb.aKey.isPressed;
            if (drive == Drive.None)
            {
                if (fwdKey && Game.CanNext) StartTurn(1, Drive.Key);
                else if (backKey && Game.CanBack) StartTurn(-1, Drive.Key);
            }
            else if (drive == Drive.Key)
            {
                bool held = dir > 0 ? fwdKey : backKey;
                holdTime += dt;
                if (held) t = Mathf.Min(1, t + KeySpeed * dt);
                else drive = t >= 0.5f || holdTime < TapSeconds ? Drive.Finish : Drive.Revert;
                if (t >= 1) drive = Drive.Finish;
            }
            // 질문: 1 · 2 · 3
            if (drive == Drive.None && Game.Spread == Game.QuestionSpread)
            {
                for (int i = 0; i < 3; i++)
                    if (kb[Key.Digit1 + i].wasPressedThisFrame || kb[Key.Numpad1 + i].wasPressedThisFrame) Choose(Game.ActiveQuestion, i);
            }
        }
        // 마우스로 책장 끌기
        var mouse = Mouse.current;
        if (mouse != null)
        {
            Vector2 local = Local(mouse.position.ReadValue());
            if (drive == Drive.None && mouse.leftButton.wasPressedThisFrame && !OverButton())
            {
                bool inY = Mathf.Abs(local.y) < H * 0.5f;
                if (inY && local.x > W * 0.45f && local.x < W && Game.CanNext) StartTurn(1, Drive.Drag);
                else if (inY && local.x < -W * 0.45f && local.x > -W && Game.CanBack) StartTurn(-1, Drive.Drag);
            }
            if (drive == Drive.Drag)
            {
                float a = Mathf.Acos(Mathf.Clamp(local.x / W, -1, 1));   // 끝을 손가락 아래에
                t = dir > 0 ? a / Mathf.PI : 1 - a / Mathf.PI;
                if (!mouse.leftButton.isPressed) drive = t >= 0.5f ? Drive.Finish : Drive.Revert;
            }
        }
    }

    Vector2 Local(Vector2 screen)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(book, screen, null, out var p);
        return p;
    }

    readonly List<RaycastResult> hits = new();
    bool OverButton()
    {
        if (EventSystem.current == null || Mouse.current == null) return false;
        hits.Clear();
        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = Mouse.current.position.ReadValue() }, hits);
        return hits.Any(h => h.gameObject.GetComponentInParent<Button>());
    }

    void StartTurn(int d, Drive how)
    {
        dir = d; t = 0; holdTime = 0; drive = how;
        turnFrom = Game.Spread;
        audioSrc.PlayOneShot(rustleClip, 0.5f * Vol());
        // 바닥에 남는 쪽: 앞으로면 왼쪽은 지금 면 · 오른쪽은 다음 면, 뒤로면 왼쪽은 앞 면 · 오른쪽은 지금 면
        int next = turnFrom + d;
        Fill(leftPage, d > 0 ? turnFrom : next, 0, false);
        Fill(rightPage, d > 0 ? next : turnFrom, 1, false);
        // 넘어가는 장: 앞면(오른쪽에 있을 때) · 뒷면(왼쪽에 있을 때)
        Fill(Content(frontHold), d > 0 ? turnFrom : next, 1, false);
        Fill(Content(backHold), d > 0 ? next : turnFrom, 0, false);
        leaf.gameObject.SetActive(true);
    }

    void Animate(float dt)
    {
        if (drive == Drive.Finish) t = Mathf.Min(1, t + AutoSpeed * dt);
        if (drive == Drive.Revert) t = Mathf.Max(0, t - AutoSpeed * dt);
        if (dir != 0)
        {
            // 각도: 앞으로는 0 → π, 뒤로는 π → 0. 끝 쪽이 먼저 앞서며 휜다
            float a = dir > 0 ? t * Mathf.PI : (1 - t) * Mathf.PI;
            float b = dir * 0.85f * Mathf.Sin(t * Mathf.PI);
            leaf.Set(a, b);
            float mid = leaf.AngleAt(0.5f);
            float c = Mathf.Cos(mid);
            frontHold.localScale = new Vector3(Mathf.Max(0, c), 1 + Mathf.Sin(mid) * 0.04f, 1);
            backHold.localScale = new Vector3(Mathf.Max(0, -c), 1 + Mathf.Sin(mid) * 0.04f, 1);
            frontHold.GetComponent<CanvasGroup>().alpha = Mathf.Clamp01(c * 2.2f);
            backHold.GetComponent<CanvasGroup>().alpha = Mathf.Clamp01(-c * 2.2f);
        }
        if (drive == Drive.Finish && t >= 1) EndTurn(true);
        else if (drive == Drive.Revert && t <= 0) EndTurn(false);
    }

    void EndTurn(bool done)
    {
        if (done)
        {
            if (dir > 0) Game.Next(); else Game.Back();
            audioSrc.PlayOneShot(flipClip, 0.9f * Vol());
        }
        dir = 0; t = 0; drive = Drive.None;
        leaf.gameObject.SetActive(false);
        ShowSpread();
        // 계속 누르고 있으면 다음 장도 이어서 넘긴다
    }

    void Choose(int q, int choice)
    {
        if (q < 0 || !Game.Answer(q, choice)) return;
        Sfx.I?.Play("click");
        ShowSpread();
        if (Game.Done)
        {
            var g = Game.Grade;
            big.text = Rules.Id(g) + (g == Grade.Perfect ? "!" : "");
            big.color = g switch { Grade.Perfect => Palette.Hazard, Grade.Good => Palette.Chalk, _ => Palette.Strength };
            Sfx.I?.Play(g switch { Grade.Perfect => "perfect", Grade.Good => "good", _ => "miss" });
            endWait = 0;
            title.text = "";   // 제목 자리에 등급
        }
    }

    static float Vol() => Sfx.I ? Sfx.I.sfxVolume : 0.7f;

    void ShowSpread()
    {
        Fill(leftPage, Game.Spread, 0, true);
        Fill(rightPage, Game.Spread, 1, true);
    }

    void UpdateHint()
    {
        if (Game == null) return;
        string h;
        if (endWait >= 0) h = $"{Game.Correct}개 맞혔어요 · Space를 누르면 마쳐요";
        else if (Game.Spread == Game.QuestionSpread) h = "1 · 2 · 3 으로 답해요 (눌러도 돼요) · ← 로 앞 장에 가서 찾아봐도 돼요";
        else h = "→ 넘기기 · ← 앞 장 · 책장 끝을 마우스로 끌어도 돼요";
        hint.text = h;
        counter.text = Game.Spread == Game.QuestionSpread ? "질문" : $"{Game.Spread + 1} / {Game.QuestionSpread}";
    }

    // ---------------- 쪽 그리기 ----------------
    static RectTransform Content(RectTransform holder)
    {
        if (holder.childCount == 0)
        {
            var c = UiKit.Stretch(holder, "Content");
            return c;
        }
        return (RectTransform)holder.GetChild(0);
    }

    int BodySize => Game.Book.Stage switch
    {
        StageKey.Baby or StageKey.Kinder => 52,
        StageKey.Elementary => 46,
        _ => 42,
    };

    Text Txt(RectTransform host, string name, string s, int size, Color c, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 box, bool display = false)
    {
        var t = UiKit.Label(host, name, s, size, c, align, anchor, pos, box, display, true);
        t.lineSpacing = 1.45f;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    void Fill(RectTransform host, int spread, int sideIdx, bool live)
    {
        UiKit.Clear(host);
        if (spread < 0 || spread >= Game.SpreadCount) return;
        var (kind, idx) = Game.PageAt(spread, sideIdx);
        var b = Game.Book;
        var top = new Vector2(0.5f, 1);
        switch (kind)
        {
            case BookGame.PageKind.Cover:
                Txt(host, "Title", b.Title, 60, Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 150), new Vector2(W - 160, 240), true);
                UiKit.Img(host, "Rule", Accent, new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(200, 5));
                Txt(host, "Hook", b.Hook, 36, SoftInk, TextAnchor.UpperCenter, new Vector2(0.5f, 0.5f), new Vector2(0, -90), new Vector2(W - 180, 180));
                Txt(host, "Who", "도서관 책 · " + Rules.StageOf(b.Stage).Name, 26, SoftInk, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(W - 160, 40));
                break;
            case BookGame.PageKind.Text:
                Txt(host, "Body", b.Pages[idx], BodySize, Ink, TextAnchor.UpperLeft, top, new Vector2(0, -120), new Vector2(W - 170, H - 240));
                Txt(host, "No", (idx + 1).ToString(), 26, SoftInk, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 52), new Vector2(120, 40));
                break;
            case BookGame.PageKind.Blank:
                Txt(host, "End", "— 끝 —", 38, SoftInk, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(W - 160, 80));
                break;
            case BookGame.PageKind.Question:
                QuestionPage(host, idx, live);
                break;
        }
    }

    void QuestionPage(RectTransform host, int qi, bool live)
    {
        var b = Game.Book;
        if (qi >= b.Questions.Count) return;
        var q = b.Questions[qi];
        var top = new Vector2(0.5f, 1);
        bool done = Game.Done;
        bool active = !done && Game.ActiveQuestion == qi;
        Txt(host, "Head", $"질문 {qi + 1}", 40, active ? Accent : SoftInk, TextAnchor.UpperLeft, top, new Vector2(0, -78), new Vector2(W - 170, 56), true);
        Txt(host, "Q", q.Q, 40, Ink, TextAnchor.UpperLeft, top, new Vector2(0, -150), new Vector2(W - 170, 150));
        int? chosen = Game.Answers[qi];
        for (int i = 0; i < q.Choices.Length; i++)
        {
            int k = i;
            bool isChosen = chosen == i, isRight = q.Answer == i;
            Color fill = ChoiceFill;
            if (done && isRight) fill = new Color(0.8f, 0.92f, 0.82f);
            else if (done && isChosen) fill = new Color(0.97f, 0.82f, 0.8f);
            else if (isChosen) fill = new Color(1f, 0.86f, 0.74f);
            var row = UiKit.Img(host, "Choice" + i, fill, top, new Vector2(0, -330 - i * 110), new Vector2(W - 150, 92), UiKit.Cut);
            if (active || (isChosen && !done))
            {
                var edge = UiKit.Img(row.rectTransform, "Edge", isChosen ? Accent : new Color(Accent.r, Accent.g, Accent.b, 0.45f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(W - 150, 92), UiKit.CutLine);
                edge.raycastTarget = false;
            }
            string mark = done ? (isRight ? "  ○ 정답" : isChosen ? "  × 내 답" : "") : isChosen ? "  ✔" : "";
            Txt(row.rectTransform, "Text", $"<b>{i + 1}</b>    {q.Choices[i]}<color=#{ColorUtility.ToHtmlStringRGB(done && isRight ? Right : done && isChosen ? Wrong : Accent)}>{mark}</color>", 36, Ink, TextAnchor.MiddleLeft,
                new Vector2(0, 0.5f), new Vector2(34, 0), new Vector2(W - 210, 80));
            if (live && !done && chosen == null)
            {
                row.raycastTarget = true;
                var btn = row.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => Choose(qi, k));
            }
        }
        if (done && q.Why != "")
            Txt(host, "Why", "도움말  " + q.Why, 30, SoftInk, TextAnchor.UpperLeft, top, new Vector2(0, -330 - q.Choices.Length * 110 - 20), new Vector2(W - 170, 120));
    }

    // ---------------- 앉기 · 책상 · 카메라 ----------------
    void SitDown()
    {
        returnPos = pc.transform.position;
        returnRot = pc.transform.rotation;
        var spot = FindObjectsByType<LifeSpot>(FindObjectsSortMode.None).FirstOrDefault(s => s.variant == "memory");
        Vector3 spotPos = spot ? spot.transform.position : returnPos;
        // 도서관 책상: 자리에서 북쪽(+z) 3.1 m (BuildLife: 책상 웹 z 17.5, 자리 20.6)
        var guess = new Vector3(spotPos.x, 2.2f, spotPos.z + 3.1f);
        deskTop = 0.74f;
        float minZ = guess.z - 0.6f;
        if (Physics.Raycast(guess, Vector3.down, out var hit, 3f))
        {
            deskTop = hit.point.y;
            minZ = hit.collider.bounds.min.z;
        }
        fwd = Vector3.forward;
        side = Vector3.Cross(Vector3.up, fwd);
        float y0 = returnPos.y;
        deskEdge = new Vector3(spotPos.x, y0, minZ);

        rig = pc.hero && pc.hero.isActiveAndEnabled ? pc.hero : null;
        float s = rig ? rig.transform.lossyScale.y : 1;
        if (rig)
        {
            Transform F(string n) => Deep(rig.transform, n);
            thighL = F("Thigh.L"); thighR = F("Thigh.R"); shinL = F("Shin.L"); shinR = F("Shin.R");
            footL = F("Foot.L"); footR = F("Foot.R"); armL = F("UpperArm.L"); armR = F("UpperArm.R");
            foreL = F("Forearm.L"); foreR = F("Forearm.R");
            hipsRest = rig.hips.localPosition;
        }
        // 무릎이 책상 밑으로 들어가게 책상 앞에서 조금 떨어져 앉는다
        var seat = deskEdge - fwd * (0.2f * s + 0.08f);
        pc.Teleport(seat);
        pc.transform.rotation = Quaternion.LookRotation(fwd);

        var wood = MakeMat(new Color(0.55f, 0.37f, 0.24f), 0.35f);
        chair = new GameObject("Library Chair").transform;
        props.Add(chair.gameObject);
        chairPlaced = false;
        // 펼친 책 (책상 위): 왼쪽 반은 덮였다가 펴진다
        bookCenter = new Vector3(seat.x, deskTop, minZ + 0.2f + 0.04f * s);
        var bookRoot = new GameObject("Library Book").transform;
        props.Add(bookRoot.gameObject);
        bookRoot.position = bookCenter;
        var coverMat = MakeMat(new Color(0.16f, 0.2f, 0.32f), 0.3f);
        var paperMat = MakeMat(new Color(0.96f, 0.93f, 0.86f), 0.1f);
        Box(bookRoot, "Back Cover R", new Vector3(0.095f, 0.004f, 0), new Vector3(0.19f, 0.008f, 0.26f), coverMat);
        Box(bookRoot, "Pages R", new Vector3(0.09f, 0.016f, 0), new Vector3(0.175f, 0.016f, 0.245f), paperMat);
        bookLeftHalf = new GameObject("Left Half").transform;
        bookLeftHalf.SetParent(bookRoot, false);
        Box(bookLeftHalf, "Back Cover L", new Vector3(-0.095f, 0.004f, 0), new Vector3(0.19f, 0.008f, 0.26f), coverMat);
        Box(bookLeftHalf, "Pages L", new Vector3(-0.09f, 0.016f, 0), new Vector3(0.175f, 0.016f, 0.245f), paperMat);
        bookLeftHalf.localRotation = Quaternion.Euler(0, 0, -178);
        props.Add(BuildChairParts(wood));

        vcam = new GameObject("Book Camera").AddComponent<CinemachineCamera>();
        vcam.Priority = 100;
        var lens = vcam.Lens; lens.FieldOfView = 46; vcam.Lens = lens;
        // 책상 건너편 비스듬히: 앉은 주인공 얼굴과 펼친 책이 함께 (큰 머리에 가리지 않게)
        var camPos = new Vector3(seat.x, deskTop + 0.55f + 0.35f * s, seat.z) + fwd * 1.5f + side * 1.6f;
        var look = Vector3.Lerp(new Vector3(seat.x, deskTop + 0.3f * s + 0.15f, seat.z), bookCenter, 0.4f);
        vcam.transform.SetPositionAndRotation(camPos, Quaternion.LookRotation(look - camPos));
    }

    GameObject chairParts;
    Material chairWood;
    GameObject BuildChairParts(Material wood)
    {
        chairParts = new GameObject("Chair Parts");
        chairParts.transform.SetParent(chair, false);
        chairWood = wood;
        return chairParts;
    }

    /// <summary>의자를 지금 엉덩이 높이에 맞춰 만든다 (피규어마다 다리 길이가 달라서)</summary>
    void PlaceChair(float seatY, float s)
    {
        foreach (Transform c in chairParts.transform) Destroy(c.gameObject);
        var wood = chairWood;
        var at = pc.transform.position;
        float floor = at.y, h = Mathf.Max(0.12f, seatY - floor), w = 0.46f * Mathf.Max(0.7f, s), d = 0.42f * Mathf.Max(0.7f, s);
        var c0 = at - fwd * (d * 0.18f);
        chair.position = new Vector3(c0.x, floor, c0.z);
        chair.rotation = Quaternion.LookRotation(fwd);
        Box(chairParts.transform, "Seat", new Vector3(0, h - 0.025f, 0), new Vector3(w, 0.05f, d), wood);
        foreach (var (x, z) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
            Box(chairParts.transform, "Leg", new Vector3(x * (w * 0.5f - 0.03f), (h - 0.05f) * 0.5f, z * (d * 0.5f - 0.03f)), new Vector3(0.04f, h - 0.05f, 0.04f), wood);
        float back = 0.5f * Mathf.Max(0.7f, s);
        Box(chairParts.transform, "Back", new Vector3(0, h + back * 0.5f, -d * 0.5f + 0.02f), new Vector3(w, back, 0.04f), wood);
    }

    void LateUpdate()
    {
        if (!Open || Game == null || !rig) return;
        float s = rig.transform.lossyScale.y;
        // 앉기: 허벅지 앞으로 90°, 무릎 90°, 발은 바닥에
        const float th = 88, kn = 88;
        void Leg(Transform thigh, Transform shin, Transform foot, float outZ)
        {
            thigh.localRotation = Quaternion.Euler(-th, 0, outZ);
            shin.localRotation = Quaternion.Euler(kn, 0, 0);
            foot.localRotation = Quaternion.Euler(-(kn - th), 0, -outZ);
        }
        if (thighL)
        {
            Leg(thighL, shinL, footL, -6);
            Leg(thighR, shinR, footR, 6);
            float a = (shinL.position - thighL.position).magnitude, b = (footL.position - shinL.position).magnitude;
            float drop = a * (1 - Mathf.Cos(th * Mathf.Deg2Rad)) + b * (1 - Mathf.Cos((kn - th) * Mathf.Deg2Rad));
            var parent = rig.hips.parent;
            float ps = parent ? parent.lossyScale.y : 1;
            rig.hips.localPosition = hipsRest + Vector3.up * (-drop / ps);
            // 작은 아이는 높은 의자에 (발은 대롱대롱): 어깨가 책상보다 조금 위에 오게
            if (armL)
            {
                float shoulder = (armL.position.y + armR.position.y) * 0.5f;
                float raise = Mathf.Max(0, deskTop + 0.16f - shoulder);
                if (raise > 0) rig.hips.localPosition += Vector3.up * (raise / ps);
            }
        }
        if (rig.spine) rig.spine.localRotation = Quaternion.Euler(8, 0, 0);
        if (rig.head) rig.head.localRotation = Quaternion.Euler(4 + 2 * Mathf.Sin(Time.time * 0.9f), 0, 0);
        if (!chairPlaced)
        {
            chairPlaced = true;
            PlaceChair(rig.hips.position.y - 0.04f * s, s);
        }
        // 책 펴기 (처음 0.6초)
        if (bookLeftHalf)
        {
            float u = Mathf.SmoothStep(0, 1, Mathf.Clamp01((Intro - intro) / 0.6f));
            bookLeftHalf.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(-178, -6, u));
        }
        // 두 손으로 책 아래 모서리를 잡는다
        var l = bookCenter - side * 0.16f - fwd * 0.08f + Vector3.up * 0.03f;
        var r = bookCenter + side * 0.16f - fwd * 0.08f + Vector3.up * 0.03f;
        Arm(armL, foreL, rig.handL, l, -1);
        Arm(armR, foreR, rig.handR, r, 1);
    }

    /// <summary>두 마디 팔 IK: 팔꿈치는 옆 아래로</summary>
    void Arm(Transform upper, Transform fore, Transform hand, Vector3 target, float sideSign)
    {
        if (!upper || !fore || !hand) return;
        Vector3 S = upper.position, E = fore.position, Hp = hand.TransformPoint(rig.handOffset);
        float a = (E - S).magnitude, b = (Hp - E).magnitude;
        var toT = target - S;
        float d = Mathf.Clamp(toT.magnitude, Mathf.Abs(a - b) + 1e-3f, (a + b) * 0.999f);
        var dir = toT.normalized;
        var pole = side * sideSign * 0.8f - Vector3.up * 0.7f;
        var perp = (pole - dir * Vector3.Dot(pole, dir)).normalized;
        float cosA = Mathf.Clamp((a * a + d * d - b * b) / (2 * a * d), -1, 1);
        var elbow = S + dir * (a * cosA) + perp * (a * Mathf.Sqrt(1 - cosA * cosA));
        upper.rotation = Quaternion.FromToRotation(E - S, elbow - S) * upper.rotation;
        Hp = hand.TransformPoint(rig.handOffset);
        fore.rotation = Quaternion.FromToRotation(Hp - fore.position, S + dir * d - fore.position) * fore.rotation;
    }

    static Transform Deep(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t) { var r = Deep(c, name); if (r) return r; }
        return null;
    }

    Material MakeMat(Color c, float smooth)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smooth);
        return m;
    }

    static void Box(Transform parent, string name, Vector3 local, Vector3 size, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = m;
    }

    // ---------------- 만든 그림 · 소리 ----------------
    static Texture2D SpineTexture()
    {
        var tex = new Texture2D(64, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int x = 0; x < 64; x++)
        {
            float u = Mathf.Abs(x - 31.5f) / 32f;
            float a = 0.28f * Mathf.Pow(1 - u, 2.2f);
            for (int y = 0; y < 4; y++) tex.SetPixel(x, y, new Color(0.25f, 0.18f, 0.1f, a));
        }
        tex.Apply();
        return tex;
    }

    /// <summary>종이 소리: 사락 하는 띠 잡음 (넘길 때는 끝에 툭)</summary>
    static AudioClip PaperClip(string name, float len, int seed, bool flip)
    {
        const int Rate = 44100;
        int n = (int)(Rate * len);
        var data = new float[n];
        var rnd = new System.Random(seed);
        float lp = 0, lp2 = 0, crack = 0;
        for (int i = 0; i < n; i++)
        {
            float u = i / (float)n, tt = i / (float)Rate;
            float noise = (float)rnd.NextDouble() * 2 - 1;
            lp += (noise - lp) * 0.45f;
            lp2 += (lp - lp2) * 0.2f;
            float band = lp - lp2;                         // 사각사각 (가운데 높이)
            float env = flip ? Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.6f)), 2) : Mathf.Sin(Mathf.PI * u) * 0.8f;
            if (rnd.NextDouble() < (flip ? 0.0025 : 0.004)) crack = ((float)rnd.NextDouble() * 2 - 1) * 0.5f;
            crack *= 0.93f;
            float thump = flip && u > 0.8f ? Mathf.Sin(2 * Mathf.PI * 95 * tt) * Mathf.Exp(-(u - 0.8f) * 30) * 0.35f : 0;
            data[i] = (band * 1.6f + lp * 0.25f) * env * 0.6f + crack * env + thump;
        }
        var clip = AudioClip.Create(name, n, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
