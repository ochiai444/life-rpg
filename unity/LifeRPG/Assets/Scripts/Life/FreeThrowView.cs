// 본편 농구 미니게임 화면: 농구장 골대 앞에서 피규어 주인공이 직접 자유투를 던진다.
// 나이트 리그(LeagueMatch)에서는 상대 몸과 번갈아 던지고, 위쪽에 두 사람의 점수판이 나온다.
// 규칙 · 궤적 · 판정은 Core 의 FreeThrowGame / FreeThrowSim (같은 입력이면 같은 결과). 여기서는 그 궤적을 그대로 보여 준다.
//   Space 를 누르면 무릎을 굽히며 공을 이마 위로 올리고(힘이 찰수록 더 깊이, 소리가 높아짐), 떼면 다리를 펴며 던진다.
//   화면 아래 힘 게이지(PowerGauge)는 차오르기만 하고 정답 칸 · 성공 구간은 없다. 바로 전에 던진 힘만 선으로 남긴다. 카메라는 던지는 사람 옆 뒤에서 골대와 공을 함께 본다.
using System;
using LifeRpg.Core;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DefaultExecutionOrder(50)]
public class FreeThrowView : MonoBehaviour
{
    public bool Open { get; private set; }
    public FreeThrowGame Game { get; private set; }
    /// <summary>데모 · 확인용: 사람 대신 던진다 (AutoError = 이상적인 힘에서 얼마나 벗어나게)</summary>
    public bool Auto;
    public float AutoError;

    const float Countdown = 1.6f, BallR = 0.12f;
    PlayerController pc;
    HeroRig rig;
    LifeHoop hoop;
    /// <summary>던지는 몸 하나 (나 · 상대). 지금 던지는 쪽의 뼈를 아래 rig · thighL … 에 꺼내 쓴다</summary>
    sealed class Body { public Transform root; public HeroRig rig; public bool me; public Vector3 wait, hips; public Transform[] bones; }
    Body mine, rival, act, leaving;
    Vector3 leaveFrom;
    /// <summary>나이트 리그: 결과가 보인 순간 (상대가 던졌는지, 공). 관중이 반응한다</summary>
    public Action<bool, ShotPath> Landed;
    /// <summary>경기가 막 끝난 순간 (결과 글자가 나오기 전). 여기서 저장하면 글자를 보다가 꺼도 결과가 남는다</summary>
    public Action Finished;
    /// <summary>경기 도중 그만뒀다 (Esc 두 번). done 은 불리지 않고 아무것도 기록되지 않는다</summary>
    public Action Quitted;
    float quitT;
    LeagueMatch Match => Game as LeagueMatch;

    Transform ball, thighL, thighR, shinL, shinR, footL, footR, armL, armR, foreL, foreR;
    Vector3 hipsRest;
    CinemachineCamera vcam;
    AudioSource charge;
    Action<Grade> onDone;
    Vector3 hoopFlat, fwd, side, returnPos, standFrom, standTo, shotOrigin, heldAtRelease, lastBall;
    Quaternion returnRot;
    float countdown, endTimer = -1, resultT, walkPhase, spin;
    int seenResults, contactIdx, phaseShot = -1;
    bool resultShown;
    FreeThrowGame.Phases lastPhase;
    Material ballMat;
    Texture2D ballTex;

    // UI
    RectTransform root;
    Text title, help, result, big, quitText;
    PowerGauge gauge;
    Image[] pips;
    Text practiceTag;
    Image pipsPlate, helpPlate;
    RectTransform board;
    Text boardMe, boardRival, boardScore, helpList;
    Image[] pipsMe, pipsRival;

    static readonly Color Clean = Palette.Hazard, RimIn = Palette.Social, RimOut = Palette.Sodium, Miss = Palette.Strength, Empty = new(1, 1, 1, 0.18f);

    // ---------------- 화면 만들기 ----------------
    public void Build(Transform canvas)
    {
        root = UiKit.Stretch(canvas, "FreeThrow");
        var top = new Vector2(0.5f, 1);
        title = UiKit.Label(root, "Title", "", 48, Palette.Sodium, TextAnchor.MiddleCenter, top, new Vector2(0, -52), new Vector2(1200, 64), true);
        title.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(3, -3);
        help = UiKit.Label(root, "Help", "", 26, UiKit.Ink, TextAnchor.MiddleCenter, top, new Vector2(0, -104), new Vector2(1400, 40));
        help.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2, -2);
        // 연습 · 결과 표시 뒤 어두운 판 (낮 하늘에 묻히지 않게)
        pipsPlate = UiKit.Img(root, "Pips Plate", new Color(UiKit.Fill.r, UiKit.Fill.g, UiKit.Fill.b, 0.85f), top, new Vector2(-38, -152), new Vector2(470, 54), UiKit.Cut);
        practiceTag = UiKit.Label(root, "Practice", "연습", 24, UiKit.Ink, TextAnchor.MiddleCenter, top, new Vector2(-210, -152), new Vector2(80, 36));
        pips = new Image[6];
        for (int i = 0; i < 6; i++)
            pips[i] = UiKit.Img(root, "Pip" + i, Empty, top, new Vector2(i == 0 ? -150 : -90 + i * 50, -152), i == 0 ? new Vector2(26, 26) : new Vector2(34, 34), UiKit.Cut);
        // 나이트 리그 점수판: 나 ●●●●● 7 : 5 ●●●●● 상대
        board = UiKit.Rect(root, "League Board", top, new Vector2(0, -178), new Vector2(980, 78));
        UiKit.Img(board, "Plate", new Color(UiKit.Fill.r, UiKit.Fill.g, UiKit.Fill.b, 0.9f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(980, 78), UiKit.Cut);
        var mid = new Vector2(0.5f, 0.5f);
        boardMe = UiKit.Label(board, "Me", "", 32, Palette.Sodium, TextAnchor.MiddleRight, mid, new Vector2(-400, 0), new Vector2(150, 50), true);
        boardRival = UiKit.Label(board, "Rival", "", 32, Palette.Social, TextAnchor.MiddleLeft, mid, new Vector2(400, 0), new Vector2(150, 50), true);
        boardScore = UiKit.Label(board, "Score", "0 : 0", 54, UiKit.Ink, TextAnchor.MiddleCenter, mid, Vector2.zero, new Vector2(200, 70), true);
        pipsMe = new Image[5]; pipsRival = new Image[5];
        for (int i = 0; i < 5; i++)
        {
            pipsMe[i] = UiKit.Img(board, "Me" + i, Empty, mid, new Vector2(-295 + i * 42, 0), new Vector2(30, 30), UiKit.Cut);
            pipsRival[i] = UiKit.Img(board, "Rival" + i, Empty, mid, new Vector2(127 + i * 42, 0), new Vector2(30, 30), UiKit.Cut);
        }
        helpList = UiKit.Label(root, "League Help", "", 26, UiKit.Ink, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(56, 60), new Vector2(600, 240), false, true);
        helpPlate = UiKit.Img(root, "League Help Plate", new Color(UiKit.Fill.r, UiKit.Fill.g, UiKit.Fill.b, 0.85f), new Vector2(0, 0.5f), new Vector2(28, 60), new Vector2(620, 260), UiKit.Cut);
        helpPlate.transform.SetSiblingIndex(helpList.transform.GetSiblingIndex());
        helpList.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2, -2);
        gauge = PowerGauge.Create(root);
        result = UiKit.Label(root, "Result", "", 64, Palette.Hazard, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 225), new Vector2(1000, 90), true);
        quitText = UiKit.Label(root, "Quit", "", 28, UiKit.Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, -150), new Vector2(900, 50), true);
        quitText.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2, -2);
        result.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(4, -4);
        big = UiKit.Label(root, "Big", "", 140, Palette.Sodium, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(1400, 200), true);
        big.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(5, -5);
        root.gameObject.SetActive(false);
    }

    // ---------------- 시작과 끝 ----------------
    /// <param name="other">나이트 리그의 상대 몸 (혼자 던지면 null)</param>
    public void Begin(FreeThrowGame game, PlayerController player, string titleText, string helpText, Action<Grade> done, HeroRig other = null)
    {
        Game = game;
        onDone = done;
        pc = player;
        Open = true;
        countdown = game is LeagueMatch ? Countdown * 2 : Countdown;
        endTimer = -1;
        leaving = null;
        seenResults = 0;
        contactIdx = 0;
        phaseShot = -1;
        resultShown = true;
        lastPhase = game.Phase;

        hoop = PickHoop(player.transform.position);
        var hp = hoop.transform.position;
        hoopFlat = new Vector3(hp.x, 0, hp.z);
        fwd = -hoop.transform.forward; fwd.y = 0; fwd.Normalize();   // 던지는 방향 = 백보드 쪽
        side = Vector3.Cross(Vector3.up, fwd);
        returnPos = player.transform.position;
        returnRot = player.transform.rotation;
        float y0 = player.transform.position.y;
        hoopFlat.y = y0;

        mine = MakeBody(player.transform, player.hero && player.hero.isActiveAndEnabled ? player.hero : null, true);
        rival = other && game is LeagueMatch ? MakeBody(other.transform, other, false) : null;
        mine.wait = hoopFlat - fwd * 7.0f - side * 1.5f;
        if (rival != null)
        {
            rival.wait = hoopFlat - fwd * 7.0f - side * 2.5f;
            Move(rival, rival.wait);
            rival.root.rotation = Quaternion.LookRotation(fwd);
        }
        Use(mine);
        StandAt(Spot(game.Distance));

        ball = MakeBall();
        ball.position = ChestPoint();
        lastBall = ball.position;

        vcam = new GameObject("FreeThrow Camera").AddComponent<CinemachineCamera>();
        vcam.Priority = 100;
        var lens = vcam.Lens; lens.FieldOfView = 50; vcam.Lens = lens;
        PlaceCamera(1);

        charge = gameObject.AddComponent<AudioSource>();
        charge.clip = chargeClip ? chargeClip : chargeClip = ChargeClip();
        charge.loop = true;
        charge.playOnAwake = false;
        charge.volume = 0;

        IconText.Set(title, titleText);
        IconText.Set(help, helpText);
        result.text = "";
        foreach (var p in pips) p.color = Empty;
        bool league = Match != null;
        foreach (var p in pips) p.gameObject.SetActive(!league);
        pipsPlate.gameObject.SetActive(!league);
        practiceTag.gameObject.SetActive(!league);
        board.gameObject.SetActive(league);
        helpList.gameObject.SetActive(league);
        helpPlate.gameObject.SetActive(league);
        if (league)
        {
            boardMe.text = "나"; boardRival.text = Match.Round.Rival;
            helpList.text = HelpLines(Match);
            ShowBoard();
        }
        help.gameObject.SetActive(true);
        gauge.Clear();
        root.gameObject.SetActive(true);
        root.SetAsLastSibling();
        Sfx.I?.Play("open");
        UpdateInfo();
    }

    /// <summary>경기 그만두기: 결과 없이 닫는다</summary>
    public void Quit()
    {
        if (!Open || Match == null || endTimer >= 0) return;
        var then = Quitted;
        big.text = "";
        Close();
        then?.Invoke();
    }

    void Close()
    {
        Open = false;
        if (charge) Destroy(charge);
        if (vcam) Destroy(vcam.gameObject);
        if (ball) Destroy(ball.gameObject);
        if (ballMat) Destroy(ballMat);
        if (ballTex) Destroy(ballTex);
        hoop.SetBall(null, BallR);
        pc.Teleport(returnPos);
        pc.transform.rotation = returnRot;
        foreach (var b in new[] { mine, rival }) if (b != null && b.rig) b.rig.hips.localPosition = b.hips;
        mine = rival = act = leaving = null;
        Landed = null;
        Finished = null;
        Quitted = null;
        quitT = 0;
        quitText.text = "";
        root.gameObject.SetActive(false);
        Game = null;
    }

    static LifeHoop PickHoop(Vector3 near)
    {
        LifeHoop best = null;
        float bd = float.MaxValue;
        foreach (var h in FindObjectsByType<LifeHoop>(FindObjectsSortMode.None))
        {
            // 남쪽 문에서 가까운 오른쪽(동쪽) 골대를 먼저: 둘 다 같은 거리면 이름 순
            float d = Vector3.Distance(h.transform.position, near) + (h.name.Contains("East") ? -0.5f : 0);
            if (d < bd) { bd = d; best = h; }
        }
        return best;
    }

    static Transform Deep(Transform t, string n)
    {
        if (t.name == n) return t;
        foreach (Transform c in t) { var r = Deep(c, n); if (r) return r; }
        return null;
    }

    Vector3 Spot(double distance) => hoopFlat - fwd * (float)distance;

    void StandAt(Vector3 p)
    {
        Move(act, p);
        act.root.rotation = Quaternion.LookRotation(fwd);
        shotOrigin = p;
    }

    static Body MakeBody(Transform root, HeroRig rig, bool me)
    {
        var b = new Body { root = root, rig = rig, me = me };
        if (!rig) return b;
        b.hips = rig.hips.localPosition;
        b.bones = Array.ConvertAll(new[] { "Thigh.L", "Thigh.R", "Shin.L", "Shin.R", "Foot.L", "Foot.R", "UpperArm.L", "UpperArm.R", "Forearm.L", "Forearm.R" }, n => Deep(rig.transform, n));
        return b;
    }

    /// <summary>이 몸의 뼈를 꺼내 쓴다</summary>
    void Use(Body b)
    {
        act = b;
        rig = b.rig;
        if (!rig) return;
        var n = b.bones;
        (thighL, thighR, shinL, shinR, footL, footR, armL, armR, foreL, foreR) = (n[0], n[1], n[2], n[3], n[4], n[5], n[6], n[7], n[8], n[9]);
        hipsRest = b.hips;
    }

    void Move(Body b, Vector3 p)
    {
        if (b.me) pc.Teleport(p);
        else b.root.position = new Vector3(p.x, b.root.position.y, p.z);
    }

    Body BodyOf(int shot) => rival != null && LeagueMatch.IsRival(shot) ? rival : mine;

    /// <summary>키운 능력치가 어떻게 돕는지 (연습 공 동안만)</summary>
    static string HelpLines(LeagueMatch m)
    {
        string P(double v) => $"{Mathf.RoundToInt((float)(v * 100))}%";
        return "<b>키운 힘이 조금씩 도와요</b>\n"
            + $"체력 · 힘이 {P(m.Data.HelpCharge * m.Help4.Strength)} 천천히 차요\n"
            + $"지능 · 거리가 {P(m.Data.HelpStep * m.Help4.Intel)} 덜 바뀌어요\n"
            + $"감성 · 어긋난 힘이 {P(m.Data.HelpError * m.Help4.Sense)} 줄어요\n"
            + $"사회성 · 응원 소리에 상대가 {P(m.Data.HelpCheer * m.Help4.Social)} 흔들려요";
    }

    void ShowBoard()
    {
        var m = Match;
        boardScore.text = $"{m.My} : {m.Theirs}";
        void Row(Image[] row, System.Collections.Generic.List<int> pts)
        {
            int from = Mathf.Max(0, pts.Count - row.Length);   // 연장이면 마지막 다섯 개
            for (int i = 0; i < row.Length; i++) row[i].color = from + i >= pts.Count ? Empty : pts[from + i] switch { 0 => Miss, 3 => Clean, _ => RimIn };
        }
        Row(pipsMe, m.MyPoints);
        Row(pipsRival, m.TheirPoints);
    }

    // ---------------- 매 프레임 ----------------
    void Update()
    {
        if (!Open || Game == null) return;
        float dt = Mathf.Min(Time.deltaTime, 0.1f);
        if (quitT > 0) { quitT -= dt; if (quitT <= 0 || endTimer >= 0) { quitT = 0; quitText.text = ""; } }
        if (Match != null && endTimer < 0 && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (quitT > 0) { Quit(); return; }
            quitT = 3;
            quitText.text = "Esc를 한 번 더 누르면 그만둬요 (오늘 다시 할 수 있어요)";
        }
        if (countdown > 0)
        {
            countdown -= dt;
            big.text = countdown > 0.45f ? "연습 공" : "GO!";
            big.color = countdown > 0.45f ? UiKit.Ink : Palette.Sodium;
            if (countdown <= 0) big.text = "";
        }
        else if (endTimer < 0)
        {
            ReadInput();
            Game.Update(dt);
            if (Game.Done)
            {
                endTimer = 1.6f;
                Finished?.Invoke();
                var g = Game.Grade;
                big.text = Match != null ? (Match.Won ? "이겼다!" : "졌다…") : Rules.Id(g) + (g == Grade.Perfect ? "!" : "");
                if (Match != null) endTimer = 2.4f;
                big.color = g switch { Grade.Perfect => Palette.Hazard, Grade.Great => Palette.Social, Grade.Good => Palette.Chalk, _ => Palette.Strength };
                Sfx.I?.Play(g switch { Grade.Perfect => "perfect", Grade.Great => "great", Grade.Good => "good", _ => "miss" });
            }
        }
        else
        {
            endTimer -= dt;
            if (endTimer <= 0)
            {
                var g = Game.Grade;
                big.text = "";
                Close();
                onDone?.Invoke(g);
                return;
            }
        }
        Track(dt);
        gauge.SetPower((float)Game.Power, Game.Holding && endTimer < 0);
        Sound();
        PlaceCamera(1 - Mathf.Exp(-4f * dt));
        if (resultT > 0) { resultT -= dt; if (resultT <= 0) result.text = ""; }
    }

    void ReadInput()
    {
        if (Auto)
        {
            if (Game.Phase == FreeThrowGame.Phases.Ready && Game.PhaseTime > 0.5f) Game.Press("space");
            else if (Game.Phase == FreeThrowGame.Phases.Charging && Game.Power >= FreeThrowSim.IdealPower(Game.Config, Game.Distance) + AutoError) Game.Release("space");
            return;
        }
        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb.spaceKey.wasPressedThisFrame) Game.Press("space");
        if (kb.spaceKey.wasReleasedThisFrame) Game.Release("space");
    }

    /// <summary>던진 공 · 소리 · 결과 글자 · 다음 자리</summary>
    void Track(float dt)
    {
        if (Game.Results.Count != seenResults)
        {
            seenResults = Game.Results.Count;
            contactIdx = 0;
            resultShown = false;
            heldAtRelease = ball.position;
            spin = 720;
            Sfx.I?.Play("swish", 0.35f);
            if (Match == null) help.gameObject.SetActive(false);   // 연습 공을 던지면 설명은 숨긴다
            helpList.gameObject.SetActive(false);
            helpPlate.gameObject.SetActive(false);
        }
        var phase = Game.Phase;
        if (phase != lastPhase)
        {
            if (phase == FreeThrowGame.Phases.Reset)
            {
                var next = BodyOf(Game.Shot + 1);
                leaving = next != act ? act : null;
                if (leaving != null) { leaveFrom = leaving.root.position; Use(next); }
                standFrom = act.root.position;
                standTo = Spot(Game.Distances[Game.Shot + 1]);
                standTo.y = standFrom.y;
            }
            if (phase == FreeThrowGame.Phases.Ready)
            {
                if (leaving != null) { if (leaving.rig) leaving.rig.hips.localPosition = leaving.hips; leaving.root.rotation = Quaternion.LookRotation(fwd); leaving = null; }
                StandAt(standTo);
                UpdateInfo();
            }
            lastPhase = phase;
        }
        var cur = Game.Current;
        if (phase == FreeThrowGame.Phases.Flight && cur != null)
        {
            double t = Game.PhaseTime;
            while (contactIdx < cur.Contacts.Count && cur.Contacts[contactIdx].Time <= t)
            {
                var c = cur.Contacts[contactIdx++];
                float s = Mathf.Clamp01((float)c.Speed / 6f);
                switch (c.Kind)
                {
                    case ContactKind.Rim: Sfx.I?.Play("rim", 0.35f + 0.65f * s); hoop.RimHit(fwd, s); spin *= -0.4f; break;
                    case ContactKind.Board: Sfx.I?.Play("board", 0.4f + 0.6f * s); spin *= -0.5f; break;
                    case ContactKind.Net: Sfx.I?.Play("net", 0.9f); hoop.Swish(fwd, 1f); break;
                    case ContactKind.Floor: Sfx.I?.Play("bounce", 0.25f + 0.75f * s); break;
                }
            }
            if (!resultShown && t >= cur.ResultTime)
            {
                resultShown = true;
                ShowResult(cur);
            }
        }
        if (phase == FreeThrowGame.Phases.Reset)
        {
            // 공이 굴러 돌아오는 동안 다음 자리로 걸어간다
            float u = Mathf.Clamp01((float)Game.PhaseTime / ((float)Game.Config.ResetSeconds * 0.7f));
            var p = Vector3.Lerp(standFrom, standTo, Mathf.SmoothStep(0, 1, u));
            if ((p - act.root.position).sqrMagnitude > 1e-8) walkPhase += dt * 9;
            Move(act, p);
            act.root.rotation = Quaternion.LookRotation(fwd);
            if (leaving != null)
            {
                Move(leaving, Vector3.Lerp(leaveFrom, leaving.wait, Mathf.SmoothStep(0, 1, u)));
                var away = leaving.wait - leaveFrom; away.y = 0;
                leaving.root.rotation = Quaternion.LookRotation(Vector3.Slerp(u < 0.7f ? away.normalized : fwd, fwd, Mathf.InverseLerp(0.7f, 1, u)));
            }
        }
    }

    void ShowResult(ShotPath s)
    {
        var m = Match;
        int pts = m == null || m.IsPractice ? 0 : m.RivalTurn ? m.TheirPoints[^1] : m.MyPoints[^1];
        result.text = (Game.IsPractice ? "연습 · " : "") + FreeThrowGame.Label(s.Outcome) + (pts > 0 ? $"  +{pts}" : "");
        result.color = Tint(s.Outcome);
        resultT = 1.6f;
        if (m != null) { ShowBoard(); if (!m.IsPractice) Landed?.Invoke(m.RivalTurn, s); }
        int i = Game.Results.Count - 1;
        if (i < pips.Length) pips[i].color = Tint(s.Outcome);
        var feel = FreeThrowSim.Feel(Game.Config, s);
        gauge.Mark((float)s.Power, FreeThrowSim.Label(feel), feel == ShotFeel.In ? Palette.Social : UiKit.Ink);
        if (!Game.IsPractice && s.Made) Sfx.I?.Play(s.Outcome == ShotOutcome.Clean ? "great" : "good", 0.6f);
    }

    static Color Tint(ShotOutcome o) => o switch
    {
        ShotOutcome.Clean => Clean,
        ShotOutcome.RimIn => RimIn,
        ShotOutcome.RimOut => RimOut,
        _ => Miss,
    };

    void UpdateInfo()
    {
        if (Match is { } m)
        {
            gauge.SetCaption(m.IsPractice ? "연습" : m.Extra ? "연장" : $"{m.Pair} / {m.Data.Shots}");
            IconText.Set(help, m.IsPractice ? m.Help : m.RivalTurn ? $"{m.Round.Rival} 차례 · 던지는 힘을 잘 봐 두세요" : "내 차례! Space를 누르고 있다가 떼요");
            help.color = m.IsPractice || m.RivalTurn ? UiKit.Ink : Palette.Sodium;
            gauge.SetValue($"{Game.Distance:0.0}m");
            return;
        }
        help.color = UiKit.Ink;
        gauge.SetCaption(Game.IsPractice ? "연습" : $"{Game.Shot} / {Game.Config.Shots}");
        gauge.SetValue($"{Game.Distance:0.0}m");
    }

    /// <summary>힘이 찰수록 높아지는 소리 (끝까지 차면 떨린다)</summary>
    void Sound()
    {
        bool on = Game != null && Game.Holding && endTimer < 0;
        if (on && !charge.isPlaying) charge.Play();
        if (!on && charge.isPlaying) charge.Stop();
        if (!on) return;
        float p = (float)Game.Power;
        charge.pitch = 0.55f + 1.25f * p + (p >= 1 ? 0.04f * PowerGauge.Shake(Time.time) : 0);
        charge.volume = (0.05f + 0.22f * p) * (Sfx.I ? Sfx.I.sfxVolume : 0.7f);
    }

    void PlaceCamera(float k)
    {
        var spot = shotOrigin;
        float d = Vector3.Distance(new Vector3(spot.x, 0, spot.z), new Vector3(hoopFlat.x, 0, hoopFlat.z));
        // 옆 조금 뒤에서: 던지는 사람(무릎까지)과 골대, 그 사이 공의 길이 한 화면에
        var pos = spot + fwd * 0.3f + side * 6.0f + Vector3.up * 1.7f;
        var look = spot + fwd * (d * 0.46f) + Vector3.up * 2.0f;
        if (ball && Game != null && Game.Phase == FreeThrowGame.Phases.Flight) look = Vector3.Lerp(look, ball.position, 0.15f);
        var t = vcam.transform;
        t.position = Vector3.Lerp(t.position, pos, k);
        var rot = Quaternion.LookRotation(look - pos);
        t.rotation = Quaternion.Slerp(t.rotation, rot, k);
    }

    // ---------------- 몸 · 공 (Animator 다음에) ----------------
    void LateUpdate()
    {
        if (!Open || Game == null || !ball) return;
        float s = rig ? rig.transform.lossyScale.y : 1;
        var phase = endTimer >= 0 ? FreeThrowGame.Phases.Ready : Game.Phase;
        float t = (float)Game.PhaseTime;
        var cur = Game.Current;

        // 무릎 굽힘 k (0~1) · 발뒤꿈치 들기
        float k = 0, heel = 0, armW = 1;
        Vector3 ballPos;
        if (phase == FreeThrowGame.Phases.Charging) k = Mathf.SmoothStep(0, 1, (float)Game.Power) * 0.85f + (Game.Power >= 1 ? 0.15f : 0.15f * (float)Game.Power);
        else if (phase == FreeThrowGame.Phases.Flight) { k = Mathf.Lerp(1, 0, t / 0.12f) * (float)Game.Current.Power; heel = Mathf.Clamp01(t / 0.1f) * (1 - Mathf.Clamp01((t - 0.5f) / 0.3f)); }
        if (leaving != null && phase == FreeThrowGame.Phases.Reset) { var to = act; Use(leaving); Legs(0, 0, walkPhase); Use(to); }
        Legs(k, heel, phase == FreeThrowGame.Phases.Reset ? walkPhase : -1);

        Vector3 chest = ChestPoint(), set = SetPoint();
        Vector3 shoulderMid = rig ? (armL.position + armR.position) * 0.5f : act.root.position + Vector3.up * 1.4f;
        Vector3? armTarget = null;    // 손이 공에 닿을 수 없을 때 팔을 뻗는 곳
        switch (phase)
        {
            case FreeThrowGame.Phases.Charging:
            {
                float lift = Mathf.SmoothStep(0, 1, Mathf.Clamp01((float)Game.HoldTime / 0.28f));
                ballPos = Vector3.Lerp(chest, set, lift);
                if (Game.Power >= 1) ballPos += side * (0.004f * PowerGauge.Shake(Time.time));   // 너무 오래 쥐면 떨린다
                break;
            }
            case FreeThrowGame.Phases.Flight when cur != null:
            {
                var (x, y) = cur.At(t);
                var sim = shotOrigin + fwd * (float)x + Vector3.up * (float)y;
                ballPos = Vector3.Lerp(heldAtRelease, sim, Mathf.SmoothStep(0, 1, t / 0.1f));
                // 손은 공을 따라가다 팔이 다 뻗으면 그대로 (팔로 스루), 결과가 나오고 조금 뒤에 내린다
                var reach = shoulderMid + (fwd * 0.57f + Vector3.up * 0.82f) * 0.6f * s;
                armTarget = t < 0.12f ? ballPos : reach;
                armW = 1 - Mathf.Clamp01((t - (float)cur.ResultTime - 0.25f) / 0.45f);
                break;
            }
            case FreeThrowGame.Phases.Reset when cur != null:
            {
                // 굴러 온 공을 가슴으로 받는다
                var (x, y) = cur.At(cur.Duration);
                var from = shotOrigin + fwd * (float)x + Vector3.up * (float)y;
                float u = Mathf.Clamp01((t - 0.1f) / ((float)Game.Config.ResetSeconds * 0.75f));
                ballPos = Vector3.Lerp(from, chest, Mathf.SmoothStep(0, 1, u)) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 0.9f;
                armW = Mathf.Clamp01((u - 0.6f) / 0.4f);
                break;
            }
            default:
                ballPos = chest + Vector3.up * (0.01f * Mathf.Sin(Time.time * 2.2f));
                break;
        }
        // 공 굴림 (날아갈 때 백스핀)
        var vel = (ballPos - lastBall) / Mathf.Max(Time.deltaTime, 1e-4f);
        if (phase == FreeThrowGame.Phases.Flight || phase == FreeThrowGame.Phases.Reset)
        {
            float roll = phase == FreeThrowGame.Phases.Flight ? spin : -Vector3.Dot(vel, fwd) / BallR * Mathf.Rad2Deg;
            ball.Rotate(side, -roll * Time.deltaTime, Space.World);
        }
        ball.position = ballPos;
        lastBall = ballPos;
        hoop.SetBall(ballPos, BallR);

        if (!rig) return;
        // 두 손으로 공 양옆을 잡는다 (오른손은 조금 뒤에서 받친다)
        if (armW > 0.001f)
        {
            var tgt = armTarget ?? ballPos;
            bool holding = armTarget == null || (phase == FreeThrowGame.Phases.Flight && t < 0.12f);
            var l = holding ? tgt - side * (BallR + 0.02f) * 1f - fwd * 0.02f : tgt - side * 0.1f * s;
            var r = holding ? tgt + side * (BallR + 0.02f) * 0.85f - fwd * 0.07f : tgt + side * 0.1f * s;
            Arm(armL, foreL, rig.handL, l, armW, -1);
            Arm(armR, foreR, rig.handR, r, armW, 1);
        }
    }

    Vector3 ChestPoint()
    {
        if (!rig) return act.root.position + Vector3.up * 1.15f + fwd * 0.3f;
        float s = rig.transform.lossyScale.y;
        return rig.neck.position - Vector3.up * 0.22f * s + fwd * 0.28f * s;
    }

    /// <summary>던지기 직전 공 자리: 얼굴 앞 위 (머리가 큰 피규어라 이마 위가 아니라 팔이 닿는 앞쪽)</summary>
    Vector3 SetPoint()
    {
        if (!rig) return act.root.position + Vector3.up * 1.9f + fwd * 0.2f;
        float s = rig.transform.lossyScale.y;
        var shoulders = (armL.position + armR.position) * 0.5f;
        return shoulders + (fwd * 0.62f + Vector3.up * 0.78f).normalized * (rig.armLength * 0.93f * s) + fwd * (BallR * 0.8f);
    }

    /// <summary>다리: 무릎을 k 만큼 굽히고(발은 바닥에), heel 만큼 발뒤꿈치를 든다. walk ≥ 0 이면 걷는 발</summary>
    void Legs(float k, float heel, float walk)
    {
        if (!rig || !thighL) return;
        float th = 42 * k, kn = 80 * k;
        float swing = walk >= 0 ? 22 * Mathf.Sin(walk) : 0;
        void Leg(Transform thigh, Transform shin, Transform foot, float outZ, float sw)
        {
            float bend = walk >= 0 ? 25 * Mathf.Max(0, -Mathf.Sin(walk * (outZ < 0 ? 1 : -1))) : 0;
            thigh.localRotation = Quaternion.Euler(-th - sw - bend * 0.4f, 0, outZ);
            shin.localRotation = Quaternion.Euler(kn + bend, 0, 0);
            foot.localRotation = Quaternion.Euler(-(kn - th) - bend * 0.6f + sw + 25 * heel, 0, -outZ);
        }
        Leg(thighL, shinL, footL, -7, swing);
        Leg(thighR, shinR, footR, 7, -swing);
        // 무릎을 굽힌 만큼 골반을 내린다 (발이 바닥에 붙게)
        float a = (shinL.position - thighL.position).magnitude, b = (footL.position - shinL.position).magnitude;
        float drop = a * (1 - Mathf.Cos(th * Mathf.Deg2Rad)) + b * (1 - Mathf.Cos((kn - th) * Mathf.Deg2Rad));
        float rise = heel * 0.04f * rig.transform.lossyScale.y;
        var parent = rig.hips.parent;
        float ps = parent ? parent.lossyScale.y : 1;
        rig.hips.localPosition = hipsRest + Vector3.up * ((rise - drop) / ps);
        if (rig.spine) rig.spine.localRotation = Quaternion.Euler(4 + 10 * k, 0, 0);
        if (rig.head) rig.head.localRotation = Quaternion.Euler(-14 - 6 * k, 0, 0);
    }

    /// <summary>두 마디 팔 IK: 팔꿈치는 옆 아래로. w 로 애니메이션 자세와 섞는다</summary>
    void Arm(Transform upper, Transform fore, Transform hand, Vector3 target, float w, float sideSign)
    {
        if (!upper || !fore || !hand) return;
        Quaternion u0 = upper.rotation, f0 = fore.rotation;
        Vector3 S = upper.position, E = fore.position, Hp = hand.TransformPoint(rig.handOffset);
        float a = (E - S).magnitude, b = (Hp - E).magnitude;
        var toT = target - S;
        float d = Mathf.Clamp(toT.magnitude, Mathf.Abs(a - b) + 1e-3f, (a + b) * 0.999f);
        var dir = toT.normalized;
        var pole = side * sideSign * 0.8f - Vector3.up * 0.6f - fwd * 0.2f;
        var perp = (pole - dir * Vector3.Dot(pole, dir)).normalized;
        float cosA = Mathf.Clamp((a * a + d * d - b * b) / (2 * a * d), -1, 1);
        var elbow = S + dir * (a * cosA) + perp * (a * Mathf.Sqrt(1 - cosA * cosA));
        upper.rotation = Quaternion.FromToRotation(E - S, elbow - S) * upper.rotation;
        Hp = hand.TransformPoint(rig.handOffset);
        fore.rotation = Quaternion.FromToRotation(Hp - fore.position, S + dir * d - fore.position) * fore.rotation;
        if (w < 1)
        {
            upper.rotation = Quaternion.Slerp(u0, upper.rotation, w);
            fore.rotation = Quaternion.Slerp(f0, fore.rotation, w);
        }
    }

    // ---------------- 공 · 소리 만들기 ----------------
    Transform MakeBall()
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Free Throw Ball";
        Destroy(go.GetComponent<Collider>());
        go.transform.localScale = Vector3.one * BallR * 2;
        var r = go.GetComponent<Renderer>();
        ballMat = new Material(hoop.rimMat ? hoop.rimMat.shader : Shader.Find("Universal Render Pipeline/Lit"));
        ballTex = BallTexture();
        ballMat.SetTexture("_BaseMap", ballTex);
        ballMat.SetColor("_BaseColor", UnityEngine.Color.white);
        ballMat.SetFloat("_Smoothness", 0.22f);
        ballMat.DisableKeyword("_EMISSION");
        r.sharedMaterial = ballMat;
        return go.transform;
    }

    /// <summary>주황 가죽 + 검은 줄 (구 UV: 가로 = 경도, 세로 = 위도)</summary>
    static Texture2D BallTexture()
    {
        const int W = 256, H = 128;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "Ball", wrapMode = TextureWrapMode.Repeat };
        var px = new Color32[W * H];
        var rnd = new System.Random(5);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float lon = x / (float)W * Mathf.PI * 2, lat = (y / (float)H - 0.5f) * Mathf.PI;
                var p = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
                // 줄: 적도 하나 + 경선 하나 + 양옆 곡선 둘
                float l1 = Mathf.Abs(p.y), l2 = Mathf.Abs(p.x), l3 = Mathf.Abs(Mathf.Abs(p.z) - 0.72f - 0.2f * p.y * p.y);
                bool line = l1 < 0.025f || l2 < 0.025f || l3 < 0.025f;
                float n = (float)rnd.NextDouble() * 0.08f;
                var c = line ? new Color(0.08f, 0.05f, 0.04f) : new Color(0.86f - n, 0.38f - n * 0.5f, 0.12f);
                px[y * W + x] = c;
            }
        tex.SetPixels32(px);
        tex.Apply(true);
        return tex;
    }

    static AudioClip chargeClip;   // 한 번 만들어 계속 쓴다

    internal static AudioClip ChargeClip()
    {
        const int Rate = 44100;
        var data = new float[Rate];
        for (int i = 0; i < Rate; i++)
        {
            float t = i / (float)Rate;
            data[i] = (Mathf.Sin(2 * Mathf.PI * 220 * t) * 0.6f + Mathf.Sin(2 * Mathf.PI * 330 * t) * 0.25f + Mathf.Sin(2 * Mathf.PI * 441 * t) * 0.12f) * 0.5f;
        }
        var c = AudioClip.Create("charge", Rate, 1, Rate, false);
        c.SetData(data, 0);
        return c;
    }
}
