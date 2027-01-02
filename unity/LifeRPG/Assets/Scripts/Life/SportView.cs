// 본편 운동 미니게임 화면의 공통 부분: 몸(뼈 · 팔 IK · 다리) · 공 · 카메라 · 위쪽 글자와 작은 칸 · 시작과 끝.
// 종목마다 FreeKickView(축구) · BattingView(야구) · RallyView(테니스)가 이어받는다. 규칙과 공의 길은 Core 가 정하고 여기서는 그대로 보여 준다.
// 자유투(FreeThrowView)와 같은 느낌: 연습 한 번 뒤에 다섯 번, 끝나면 등급. 정답 칸은 없다.
using System;
using System.Collections.Generic;
using LifeRpg.Core;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

[DefaultExecutionOrder(50)]
public abstract class SportView : MonoBehaviour
{
    public bool Open { get; private set; }
    public SportGame Game { get; private set; }
    /// <summary>데모 · 확인용: 사람 대신 한다 (AutoError = 잘하는 것에서 얼마나 벗어나게, 종목마다 단위가 다르다)</summary>
    public bool Auto;
    public float AutoError;

    /// <summary>움직이는 몸 하나 (나 · 골키퍼 · 투수 · 상대)</summary>
    protected sealed class Body
    {
        public Transform root, thighL, thighR, shinL, shinR, footL, footR, armL, armR, foreL, foreR;
        public HeroRig rig;
        public bool me;
        public Vector3 hips;
        public float walk;
        public float Size => rig ? rig.transform.lossyScale.y : 1;
        public Vector3 Fwd => root.forward;
        public Vector3 Side => root.right;
        public Vector3 Shoulders => rig ? (armL.position + armR.position) * 0.5f : root.position + Vector3.up * 1.2f;
    }

    protected PlayerController pc;
    protected Body me, rival;
    /// <summary>경기 좌표의 원점과 방향: W(x, y, z) = 오른쪽 · 위 · 앞</summary>
    protected Vector3 origin, fwd, side;
    protected Transform ball, set;
    protected RectTransform root;
    protected PowerGauge gauge;
    protected Text result, score;
    protected CinemachineCamera vcam;
    /// <summary>끝나고 등급을 보여 주는 중</summary>
    protected bool Ending => endTimer >= 0;
    /// <summary>끝난 뒤 지난 시간</summary>
    protected float EndTime => Ending ? EndSeconds - endTimer : 0;
    protected bool Counting => countdown > 0;

    const float Countdown = 1.6f, EndSeconds = 1.8f;
    readonly List<UnityEngine.Object> made = new();
    readonly List<GameObject> hidden = new();
    readonly List<(Transform t, Vector3 v, float life, float size)> pops = new();
    Action<Grade> onDone;
    Vector3 returnPos;
    Quaternion returnRot;
    float countdown, endTimer = -1, resultT;
    int seenMarks;
    Text title, help, big, practiceTag;
    Image[] pips;
    Image helpPlate;
    AudioSource charge;
    static AudioClip chargeClip;
    static readonly Color Empty = new(1, 1, 1, 0.18f);

    protected Vector3 W(double x, double y, double z) => origin + side * (float)x + Vector3.up * (float)y + fwd * (float)z;
    protected static float Smooth(float a, float b, float t) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));

    // ---------------- 종목이 채우는 것 ----------------
    protected abstract string CountText { get; }
    /// <summary>자리와 물건을 놓는다 (origin · fwd 를 정한다)</summary>
    protected abstract void Setup();
    /// <summary>사람 대신 누르기</summary>
    protected abstract void AutoPlay();
    /// <summary>규칙이 한 번 나아간 뒤: 소리 · 결과 글자</summary>
    protected abstract void Track(float dt);
    /// <summary>몸과 공의 자세 (Animator 다음)</summary>
    protected abstract void Pose(float dt);
    protected abstract (Vector3 pos, Vector3 look, float fov) Camera();
    /// <summary>화면 아래 힘 게이지를 쓰는지</summary>
    protected virtual bool UsesGauge => false;
    protected virtual void Cleanup() { }

    // ---------------- 화면 만들기 ----------------
    public void Build(Transform canvas)
    {
        root = UiKit.Stretch(canvas, GetType().Name);
        var top = new Vector2(0.5f, 1);
        title = UiKit.Label(root, "Title", "", 48, Palette.Sodium, TextAnchor.MiddleCenter, top, new Vector2(0, -52), new Vector2(1200, 64), true);
        helpPlate = UiKit.Img(root, "Help Plate", new Color(UiKit.Fill.r, UiKit.Fill.g, UiKit.Fill.b, 0.85f), top, new Vector2(0, -104), new Vector2(1000, 44), UiKit.Cut);
        help = UiKit.Label(root, "Help", "", 26, UiKit.Ink, TextAnchor.MiddleCenter, top, new Vector2(0, -104), new Vector2(1400, 40));
        UiKit.Img(root, "Pips Plate", new Color(UiKit.Fill.r, UiKit.Fill.g, UiKit.Fill.b, 0.85f), top, new Vector2(-38, -152), new Vector2(470, 54), UiKit.Cut);
        practiceTag = UiKit.Label(root, "Practice", "연습", 24, UiKit.Ink, TextAnchor.MiddleCenter, top, new Vector2(-210, -152), new Vector2(80, 36));
        pips = new Image[6];
        for (int i = 0; i < 6; i++)
            pips[i] = UiKit.Img(root, "Pip" + i, Empty, top, new Vector2(i == 0 ? -150 : -90 + i * 50, -152), i == 0 ? new Vector2(26, 26) : new Vector2(34, 34), UiKit.Cut);
        score = UiKit.Label(root, "Score", "", 40, Palette.Hazard, TextAnchor.MiddleLeft, top, new Vector2(320, -152), new Vector2(220, 54), true);
        gauge = PowerGauge.Create(root);
        var mid = new Vector2(0.5f, 0.5f);
        result = UiKit.Label(root, "Result", "", 56, Palette.Hazard, TextAnchor.MiddleCenter, top, new Vector2(0, -214), new Vector2(1400, 80), true);
        big = UiKit.Label(root, "Big", "", 140, Palette.Sodium, TextAnchor.MiddleCenter, mid, new Vector2(0, 40), new Vector2(1400, 200), true);
        foreach (var (t, d) in new[] { (title, 3f), (help, 2f), (score, 3f), (result, 4f), (big, 5f) }) t.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(d, -d);
        root.gameObject.SetActive(false);
    }

    // ---------------- 시작과 끝 ----------------
    public void Begin(SportGame game, PlayerController player, string titleText, string helpText, Action<Grade> done)
    {
        Game = game;
        onDone = done;
        pc = player;
        Open = true;
        countdown = Countdown;
        endTimer = -1;
        resultT = 0;
        seenMarks = 0;
        space.Clear();
        spaceDown = Keyboard.current != null && Keyboard.current.spaceKey.isPressed;
        InputSystem.onEvent -= OnKey;
        InputSystem.onEvent += OnKey;
        keyL = keyR = false;   // 지난 경기에서 누르고 있던 키를 잊는다
        returnPos = player.transform.position;
        returnRot = player.transform.rotation;
        set = new GameObject("Sport Set").transform;
        me = MakeBody(player.transform, player.hero && player.hero.isActiveAndEnabled ? player.hero : null, true);
        rival = null;
        charge = gameObject.AddComponent<AudioSource>();
        charge.clip = chargeClip ? chargeClip : chargeClip = FreeThrowView.ChargeClip();
        charge.loop = true;
        charge.playOnAwake = false;
        charge.volume = 0;
        Setup();
        vcam = new GameObject("Sport Camera").AddComponent<CinemachineCamera>();
        vcam.Priority = 100;
        PlaceCamera(1);

        IconText.Set(title, titleText);
        IconText.Set(help, helpText);
        help.gameObject.SetActive(true);
        helpPlate.gameObject.SetActive(true);
        helpPlate.rectTransform.sizeDelta = new Vector2(help.preferredWidth + 48, 44);
        result.text = score.text = "";
        foreach (var p in pips) p.color = Empty;
        gauge.Clear();
        gauge.Show(UsesGauge);
        root.gameObject.SetActive(true);
        root.SetAsLastSibling();
        Sfx.I?.Play("open");
    }

    void Close()
    {
        Open = false;
        InputSystem.onEvent -= OnKey;
        Cleanup();
        foreach (var b in new[] { me, rival }) if (b != null && b.rig) b.rig.hips.localPosition = b.hips;
        if (charge) Destroy(charge);
        if (vcam) Destroy(vcam.gameObject);
        if (rival != null) Destroy(rival.root.gameObject);
        if (set) Destroy(set.gameObject);
        foreach (var o in made) if (o) Destroy(o);
        made.Clear();
        pops.Clear();
        foreach (var h in hidden) if (h) h.SetActive(true);
        hidden.Clear();
        pc.Teleport(returnPos);
        pc.transform.rotation = returnRot;
        me = rival = null;
        root.gameObject.SetActive(false);
        Game = null;
    }

    void OnDestroy() { InputSystem.onEvent -= OnKey; foreach (var o in made) if (o) Destroy(o); }

    /// <summary>경기 동안 감춘다 (끝나면 다시 켠다)</summary>
    protected void Hide(GameObject g) { if (g && g.activeSelf) { g.SetActive(false); hidden.Add(g); } }

    /// <summary>상대 몸을 데려온다: 동네에 서 있던 그 사람은 경기 동안 감춘다</summary>
    protected void CallRival(string npc)
    {
        var (prefab, at, size) = LifeGame.I ? LifeGame.I.SportFigure(npc) : default;
        if (at) Hide(at.gameObject);
        if (!prefab) return;
        var go = Instantiate(prefab);
        go.transform.localScale = Vector3.one * size;
        rival = MakeBody(go.transform, go.GetComponentInChildren<HeroRig>(), false);
    }

    static Body MakeBody(Transform root, HeroRig rig, bool mine)
    {
        var b = new Body { root = root, rig = rig, me = mine };
        if (!rig) return b;
        Transform F(string n) => Deep(rig.transform, n);
        b.hips = rig.hips.localPosition;
        (b.thighL, b.thighR, b.shinL, b.shinR, b.footL, b.footR) = (F("Thigh.L"), F("Thigh.R"), F("Shin.L"), F("Shin.R"), F("Foot.L"), F("Foot.R"));
        (b.armL, b.armR, b.foreL, b.foreR) = (F("UpperArm.L"), F("UpperArm.R"), F("Forearm.L"), F("Forearm.R"));
        return b;
    }

    static Transform Deep(Transform t, string n)
    {
        if (t.name == n) return t;
        foreach (Transform c in t) { var r = Deep(c, n); if (r) return r; }
        return null;
    }

    // ---------------- 매 프레임 ----------------
    void Update()
    {
        if (!Open || Game == null) return;
        float dt = Mathf.Min(Time.deltaTime, 0.1f);
        if (countdown > 0)
        {
            countdown -= dt;
            space.Clear();   // 시작하기 전에 누른 것은 세지 않는다
            big.text = countdown > 0.45f ? "연습 한 번" : countdown > 0 ? "GO!" : "";
            big.color = countdown > 0.45f ? UiKit.Ink : Palette.Sodium;
        }
        else if (!Ending)
        {
            if (Auto) { AutoPlay(); Advance(dt); } else ReadInput(dt);
            if (Game.Done)
            {
                endTimer = EndSeconds;
                var g = Game.Grade;
                big.text = Rules.Id(g) + (g == Grade.Perfect ? "!" : "");
                big.color = g switch { Grade.Perfect => Palette.Hazard, Grade.Great => Palette.Social, Grade.Good => Palette.Chalk, _ => Palette.Strength };
                result.text = "";
                Sfx.I?.Play(g switch { Grade.Perfect => "perfect", Grade.Great => "great", Grade.Good => "good", _ => "miss" });
            }
        }
        else if ((endTimer -= dt) <= 0)
        {
            var g = Game.Grade;
            big.text = "";
            Close();
            onDone?.Invoke(g);
            return;
        }
        Track(dt);
        while (seenMarks < Game.Marks.Count)
        {
            if (seenMarks < pips.Length) pips[seenMarks].color = Tint(Game.Marks[seenMarks]);
            seenMarks++;
            help.gameObject.SetActive(false);
            helpPlate.gameObject.SetActive(false);   // 연습이 끝나면 설명은 숨긴다
        }
        if (UsesGauge) gauge.SetCaption(CountText);
        practiceTag.color = Game.IsPractice ? Palette.Sodium : UiKit.Ink;
        PlaceCamera(1 - Mathf.Exp(-5f * dt));
        Pops(dt);
        if (resultT > 0) { resultT -= dt; if (resultT <= 0) result.text = ""; }
    }

    void LateUpdate() { if (Open && Game != null) Pose(Mathf.Min(Time.deltaTime, 0.1f)); }

    /// <summary>잘게 나아간다 (느린 컴퓨터에서도 같은 결과가 나오게)</summary>
    void Advance(float dt)
    {
        int n = Mathf.CeilToInt(dt / (1 / 90f));
        for (int i = 0; i < n && !Game.Done; i++) Game.Update(dt / n);
    }

    /// <summary>지난 프레임 동안 Space 를 누르거나 뗀 바로 그때까지 나아간 다음 알려 주고, 남은 만큼 더 나아간다 (프레임이 느려도 판정이 밀리지 않게)</summary>
    void ReadInput(float dt)
    {
        var kb = Keyboard.current;
        if (kb == null) { Advance(dt); return; }
        void Hold(bool on, ref bool was, string key) { if (on == was) return; was = on; if (on) Game.Press(key); else Game.Release(key); }
        Hold(kb.leftArrowKey.isPressed || kb.aKey.isPressed, ref keyL, "left");
        Hold(kb.rightArrowKey.isPressed || kb.dKey.isPressed, ref keyR, "right");
        double now = InputState.currentTime;
        float gone = 0;
        foreach (var (time, down) in space)
        {
            float at = Mathf.Clamp(dt - (float)(now - time), gone, dt);
            Advance(at - gone);
            gone = at;
            if (down) Game.Press("space"); else Game.Release("space");
        }
        space.Clear();
        Advance(dt - gone);
    }
    bool keyL, keyR, spaceDown;
    /// <summary>지난 프레임 동안 Space 를 누르고 뗀 때 (차례대로)</summary>
    readonly List<(double time, bool down)> space = new();
    void OnKey(InputEventPtr e, InputDevice device)
    {
        if (device is not Keyboard kb || !kb.spaceKey.ReadValueFromEvent(e, out float v)) return;
        bool down = v > 0.5f;
        if (down == spaceDown) return;
        spaceDown = down;
        space.Add((e.time, down));
    }

    protected static Color Tint(SportMark m) => m switch { SportMark.Best => Palette.Hazard, SportMark.Good => Palette.Social, SportMark.Half => Palette.Sodium, _ => Palette.Strength };

    protected void Say(string text, SportMark m, float seconds = 1.6f)
    {
        result.text = (Game.IsPractice ? "연습 · " : "") + text;
        result.color = Tint(m);
        resultT = seconds;
    }

    /// <summary>힘을 모으는 소리 (힘이 찰수록 높아진다)</summary>
    protected void ChargeSound(bool on, float p)
    {
        if (on && !charge.isPlaying) charge.Play();
        if (!on && charge.isPlaying) charge.Stop();
        if (!on) return;
        charge.pitch = 0.55f + 1.25f * p + (p >= 1 ? 0.04f * PowerGauge.Shake(Time.time) : 0);
        charge.volume = (0.05f + 0.22f * p) * (Sfx.I ? Sfx.I.sfxVolume : 0.7f);
    }

    void PlaceCamera(float k)
    {
        var (pos, look, fov) = Camera();
        var t = vcam.transform;
        t.position = Vector3.Lerp(t.position, pos, k);
        t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(look - pos), k);
        var lens = vcam.Lens; lens.FieldOfView = Mathf.Lerp(k >= 1 ? fov : lens.FieldOfView, fov, k); vcam.Lens = lens;
    }

    // ---------------- 몸 ----------------
    protected void Place(Body b, Vector3 p, Vector3 face)
    {
        face.y = 0;
        if (b.me) pc.Teleport(new Vector3(p.x, returnPos.y, p.z)); else b.root.position = p;
        if (face.sqrMagnitude > 1e-6f) b.root.rotation = Quaternion.LookRotation(face);
    }

    /// <summary>서 있는 자세: 무릎 bend(0~1) · 뒤꿈치 heel · 걷는 발 stride(0~1, b.walk 로 나아간다) · 앞으로 숙임 lean · 허리 돌림 twist(도) · 고개 headX</summary>
    protected static void Stand(Body b, float bend, float heel = 0, float stride = 0, float lean = 4, float twist = 0, float headX = -8, float wide = 7)
    {
        if (!b.rig || !b.thighL) return;
        float th = 42 * bend, kn = 80 * bend, sw = 30 * stride * Mathf.Sin(b.walk);
        void Leg(Transform thigh, Transform shin, Transform foot, float outZ, float s)
        {
            float lift = 32 * stride * Mathf.Max(0, Mathf.Cos(b.walk) * (outZ < 0 ? 1 : -1));
            thigh.localRotation = Quaternion.Euler(-th - s - lift * 0.4f, 0, outZ);
            shin.localRotation = Quaternion.Euler(kn + lift, 0, 0);
            foot.localRotation = Quaternion.Euler(-(kn - th) - lift * 0.6f + s + 25 * heel, 0, -outZ);
        }
        Leg(b.thighL, b.shinL, b.footL, -wide, sw);
        Leg(b.thighR, b.shinR, b.footR, wide, -sw);
        float a = (b.shinL.position - b.thighL.position).magnitude, c = (b.footL.position - b.shinL.position).magnitude;
        float drop = a * (1 - Mathf.Cos(th * Mathf.Deg2Rad)) + c * (1 - Mathf.Cos((kn - th) * Mathf.Deg2Rad)) + (a + c) * (1 - Mathf.Cos(wide * Mathf.Deg2Rad));
        float ps = b.rig.hips.parent ? b.rig.hips.parent.lossyScale.y : 1;
        b.rig.hips.localPosition = b.hips + Vector3.up * ((heel * 0.04f * b.Size - drop) / ps);
        if (b.rig.spine) b.rig.spine.localRotation = Quaternion.Euler(lean, twist, 0);
        if (b.rig.head) b.rig.head.localRotation = Quaternion.Euler(headX, -twist * 0.8f, 0);
    }

    /// <summary>두 마디 팔 IK: 손을 target 으로. 팔꿈치는 옆 아래로</summary>
    protected static void Arm(Body b, bool left, Vector3 target, float w = 1, Vector3? elbowTo = null)
    {
        Transform upper = left ? b.armL : b.armR, fore = left ? b.foreL : b.foreR, hand = b.rig ? (left ? b.rig.handL : b.rig.handR) : null;
        if (!upper || !fore || !hand || w <= 0.001f) return;
        Quaternion u0 = upper.rotation, f0 = fore.rotation;
        Vector3 S = upper.position, E = fore.position, H = hand.TransformPoint(b.rig.handOffset), toT = target - S;
        if (toT.sqrMagnitude < 1e-6f) return;
        float a = (E - S).magnitude, c = (H - E).magnitude, d = Mathf.Clamp(toT.magnitude, Mathf.Abs(a - c) + 1e-3f, (a + c) * 0.999f);
        var dir = toT.normalized;
        var pole = elbowTo ?? b.root.right * (left ? -0.8f : 0.8f) - b.root.up * 0.6f - b.root.forward * 0.2f;
        var perp = pole - dir * Vector3.Dot(pole, dir);
        if (perp.sqrMagnitude < 1e-5f) perp = Vector3.Cross(dir, b.root.forward);
        float cosA = Mathf.Clamp((a * a + d * d - c * c) / (2 * a * d), -1, 1);
        var elbow = S + dir * (a * cosA) + perp.normalized * (a * Mathf.Sqrt(1 - cosA * cosA));
        upper.rotation = Quaternion.FromToRotation(E - S, elbow - S) * upper.rotation;
        H = hand.TransformPoint(b.rig.handOffset);
        fore.rotation = Quaternion.FromToRotation(H - fore.position, S + dir * d - fore.position) * fore.rotation;
        if (w >= 1) return;
        upper.rotation = Quaternion.Slerp(u0, upper.rotation, w);
        fore.rotation = Quaternion.Slerp(f0, fore.rotation, w);
    }

    /// <summary>어깨에서 본 자리 (몸 기준 오른쪽 · 위 · 앞, 몸 크기 배)</summary>
    protected static Vector3 Near(Body b, float right, float up, float front) => b.Shoulders + (b.root.right * right + b.root.up * up + b.root.forward * front) * b.Size;

    /// <summary>두 팔을 번쩍 (기쁠 때) · 축 처지게 (아쉬울 때)</summary>
    protected static void Cheer(Body b, float w)
    {
        Arm(b, true, Near(b, -0.34f, 0.46f, 0.1f), w);
        Arm(b, false, Near(b, 0.34f, 0.46f, 0.1f), w);
    }

    // ---------------- 물건 ----------------
    protected Material Mat(Color c, float glow = 0, float smooth = 0.3f, Texture tex = null)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smooth);
        if (tex) m.SetTexture("_BaseMap", tex);
        if (glow > 0) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * glow); }
        made.Add(m);
        return m;
    }

    protected Transform Shape(PrimitiveType type, Transform parent, Vector3 pos, Vector3 size, Material m, bool shadow = true)
    {
        var go = GameObject.CreatePrimitive(type);
        go.GetComponent<Collider>().enabled = false;
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent ? parent : set, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = m;
        if (!shadow) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    protected void MakeBall(float radius, Func<Vector3, Color> paint)
    {
        const int Wd = 256, Ht = 128;
        var tex = new Texture2D(Wd, Ht, TextureFormat.RGBA32, true) { name = "Sport Ball" };
        var px = new Color[Wd * Ht];
        for (int y = 0; y < Ht; y++)
            for (int x = 0; x < Wd; x++)
            {
                float lon = x / (float)Wd * Mathf.PI * 2, lat = (y / (float)Ht - 0.5f) * Mathf.PI;
                px[y * Wd + x] = paint(new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon)));
            }
        tex.SetPixels(px);
        tex.Apply(true);
        made.Add(tex);
        ball = Shape(PrimitiveType.Sphere, set, Vector3.zero, Vector3.one * radius * 2, Mat(Color.white, 0, 0.3f, tex));
        ball.name = "Ball";
        lastBall = Vector3.zero;
    }

    Vector3 lastBall;
    /// <summary>공을 옮기고 움직인 만큼 굴린다</summary>
    protected void MoveBall(Vector3 p, float radius)
    {
        var d = p - lastBall;
        if (d.sqrMagnitude > 1e-9f && d.sqrMagnitude < 9) ball.Rotate(Vector3.Cross(Vector3.up, d.normalized), d.magnitude / radius * Mathf.Rad2Deg * 0.5f, Space.World);
        ball.position = lastBall = p;
    }

    /// <summary>튀어 오르는 작은 조각 (잘했을 때)</summary>
    protected void Pop(Vector3 pos, Color c, int count, float size = 0.08f)
    {
        var m = Mat(c, 1.5f);
        for (int i = 0; i < count; i++)
            pops.Add((Shape(PrimitiveType.Cube, set, pos, Vector3.one * size, m, false), new Vector3(UnityEngine.Random.Range(-1.6f, 1.6f), UnityEngine.Random.Range(1.4f, 3.4f), UnityEngine.Random.Range(-1.6f, 1.6f)), 0.9f, size));
    }

    void Pops(float dt)
    {
        for (int i = pops.Count - 1; i >= 0; i--)
        {
            var (t, v, life, size) = pops[i];
            life -= dt;
            if (life <= 0 || !t) { if (t) Destroy(t.gameObject); pops.RemoveAt(i); continue; }
            v.y -= 6 * dt;
            t.position += v * dt;
            t.localScale = Vector3.one * size * Mathf.Clamp01(life * 1.8f);
            t.Rotate(300 * dt, 200 * dt, 0);
            pops[i] = (t, v, life, size);
        }
    }
}
