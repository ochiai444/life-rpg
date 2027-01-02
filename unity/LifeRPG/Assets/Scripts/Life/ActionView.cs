// 본편 행동의 실제 동작 미니게임: 고등학생의 야간 자율학습(도서관 책상) · 댄스 실기(문화 거리) · 봉사활동(농구장 청소), 초등학생의 피아노(문화 거리 예술 마당).
// 예전 시즌 모드(season-final 태그)에 있던 장면을 피규어 주인공의 뼈로 옮겼다. 규칙 · 판정은 Core 의 AwakeGame · RhythmGame(3줄) · CollectGame 그대로라 등급과 성장은 바뀌지 않는다.
//   야간 자율학습: 졸음이 차면 고개가 떨어지고, 빨간 칸에서 Space 로 볼을 톡 치며 깬다
//   댄스: 왼쪽 판에서 내려오는 화살표에 맞춰 ← ↓ →, 맞출 때마다 그 방향 동작
//   피아노: 피아노 앞에 앉아, 음표가 건반에 닿을 때 ← ↓ → 로 손을 내려 건반을 친다 (댄스와 규칙은 같아도 장면은 행동 Id 로 나눈다)
//   봉사: WASD 로 걸어 다니며 집게로 쓰레기를 집어 봉투에 넣는다
using System;
using System.Collections.Generic;
using System.Linq;
using LifeRpg.Core;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DefaultExecutionOrder(50)]
public class ActionView : MonoBehaviour
{
    public bool Open { get; private set; }
    public Minigame Game { get; private set; }
    /// <summary>테스트 · 데모: 사람 대신 스스로 한다</summary>
    public bool Auto;

    /// <summary>이 행동은 여기서 몸으로 한다. 게임 모양이 아니라 행동 종류로 고른다</summary>
    public static bool Can(string id) => Activities.SceneOf(id) is ActScene.Study or ActScene.Dance or ActScene.Piano or ActScene.Clean;
    public ActScene Scene { get; private set; }

    const float Intro = 2.0f, TongLength = 0.42f;
    static readonly Vector3 DanceAt = new(27.6f, 0, -17f), CleanAt = new(-36f, 0, 8f);

    PlayerController pc;
    HeroRig rig;
    Transform thighL, thighR, shinL, shinR, footL, footR, armL, armR, foreL, foreR;
    Vector3 hipsRest, returnPos, fwd, side, at;
    Quaternion returnRot;
    Transform set;
    readonly List<Material> mats = new();
    readonly List<GameObject> hiddenMarks = new();
    readonly List<(Transform t, Vector3 v, float life)> pops = new();
    CinemachineCamera vcam;
    Action<Grade> onDone;
    float intro, endTimer = -1, judgeT;
    int seen;

    // 공부
    Transform pageR, zzz, chair;
    Material wood;
    Vector3 bookAt;
    bool chairPlaced;
    float slap, turn = 1, sleepShown;
    int page, wakes;
    // 춤
    readonly float[] move = new float[3];
    Material floorMat;
    int danced;
    // 피아노
    readonly Transform[] keys = new Transform[3];
    readonly Material[] keyMats = new Material[3];
    Transform stool;
    Vector3 keyAt;      // 건반 가운데 윗면
    bool stoolPlaced;
    int played;
    const float KeyGap = 0.2f;
    /// <summary>화음이 한 마디씩 바뀐다 (도 · 솔 · 라 · 파): 왼쪽 낮은 음, 오른쪽 높은 음</summary>
    static readonly int[][] Chords = { new[] { 60, 64, 67 }, new[] { 59, 62, 67 }, new[] { 60, 64, 69 }, new[] { 60, 65, 69 } };
    // 봉사
    readonly Transform[] trash = new Transform[CollectGame.COUNT];
    readonly bool[] got = new bool[CollectGame.COUNT];
    Transform bag, tongs;
    int pick = -1;
    float pickT, walking;
    Vector3 last;

    // UI
    RectTransform root, sleepUi, laneUi;
    Text title, help, status, judge, big;
    Image sleepFill;
    readonly List<(RectTransform rt, Text t)> arrows = new();
    readonly Image[] rings = new Image[3], ringIns = new Image[3];
    readonly Text[] ringTexts = new Text[3];
    static readonly Color[] LaneColor = { Palette.Court, Palette.Sense, Palette.Sodium };
    static readonly string[] LaneArrow = { "←", "↓", "→" };
    const float SleepW = 620, LaneTop = 250, LaneHit = -215;

    // ---------------- 화면 ----------------
    public void Build(Transform canvas)
    {
        root = UiKit.Stretch(canvas, "Action Play");
        var top = new Vector2(0.5f, 1);
        Text Shade(Text t, float d) { t.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(d, -d); return t; }
        title = Shade(UiKit.Label(root, "Title", "", 48, Palette.Sodium, TextAnchor.MiddleCenter, top, new Vector2(0, -52), new Vector2(1200, 64), true), 3);
        help = Shade(UiKit.Label(root, "Help", "", 28, UiKit.Ink, TextAnchor.MiddleCenter, top, new Vector2(0, -108), new Vector2(1400, 42)), 2);
        judge = Shade(UiKit.Label(root, "Judge", "", 64, Palette.Hazard, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 290), new Vector2(800, 90), true), 4);
        big = Shade(UiKit.Label(root, "Big", "", 150, Palette.Sodium, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(1400, 200), true), 5);
        UiKit.Img(root, "Status Plate", new Color(UiKit.Fill.r, UiKit.Fill.g, UiKit.Fill.b, 0.88f), new Vector2(0.5f, 0), new Vector2(0, 34), new Vector2(760, 60), UiKit.Cut);
        status = UiKit.Label(root, "Status", "", 30, UiKit.Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(740, 48), true);

        sleepUi = UiKit.Rect(root, "Sleepy", new Vector2(0.5f, 0), new Vector2(0, 108), new Vector2(760, 92));
        var mid = new Vector2(0.5f, 0.5f);
        UiKit.Img(sleepUi, "Plate", new Color(UiKit.Fill.r, UiKit.Fill.g, UiKit.Fill.b, 0.88f), mid, Vector2.zero, new Vector2(760, 92), UiKit.Cut);
        UiKit.Label(sleepUi, "T", "졸음", 30, UiKit.Ink, TextAnchor.MiddleCenter, mid, new Vector2(-330, 0), new Vector2(90, 50), true);
        UiKit.Img(sleepUi, "Bar", new Color(1, 1, 1, 0.14f), mid, new Vector2(40, 0), new Vector2(SleepW, 34));
        UiKit.Img(sleepUi, "Red", new Color(0.95f, 0.2f, 0.2f, 0.75f), mid, new Vector2(40 + SleepW * ((float)AwakeGame.RED - 0.5f) + SleepW * (1 - (float)AwakeGame.RED) * 0.5f, 0), new Vector2(SleepW * (1 - (float)AwakeGame.RED), 34));
        sleepFill = UiKit.Img(sleepUi, "Needle", Color.white, mid, Vector2.zero, new Vector2(10, 58));

        laneUi = UiKit.Rect(root, "Lanes", new Vector2(0, 0.5f), new Vector2(90, 0), new Vector2(400, 620));
        UiKit.Img(laneUi, "Plate", new Color(UiKit.Fill.r, UiKit.Fill.g, UiKit.Fill.b, 0.82f), mid, Vector2.zero, new Vector2(400, 620), UiKit.Cut);
        for (int i = 0; i < 3; i++)
        {
            float x = (i - 1) * 122;
            UiKit.Img(laneUi, "Lane", new Color(1, 1, 1, 0.06f), mid, new Vector2(x, 20), new Vector2(104, 560));
            rings[i] = UiKit.Img(laneUi, "Hit", LaneColor[i], mid, new Vector2(x, LaneHit), new Vector2(104, 104), UiKit.Cut);
            ringIns[i] = UiKit.Img(rings[i].transform, "In", UiKit.Fill, mid, Vector2.zero, new Vector2(88, 88), UiKit.Cut);
            ringTexts[i] = UiKit.Label(rings[i].transform, "A", LaneArrow[i], 60, new Color(1, 1, 1, 0.45f), TextAnchor.MiddleCenter, mid, Vector2.zero, new Vector2(100, 100), true);
        }
        for (int i = 0; i < RhythmGame.NOTES; i++)
        {
            var img = UiKit.Img(laneUi, "Note", Color.white, mid, Vector2.zero, new Vector2(88, 88), UiKit.Cut);
            arrows.Add((img.rectTransform, UiKit.Label(img.transform, "A", "", 60, Color.white, TextAnchor.MiddleCenter, mid, Vector2.zero, new Vector2(100, 100), true)));
        }
        root.gameObject.SetActive(false);
    }

    // ---------------- 시작과 끝 ----------------
    public void Begin(string id, Minigame game, PlayerController player, string titleText, string helpText, Action<Grade> done)
    {
        if (game is CollectGame) helpText = helpText.Replace("공원을", "농구장을");   // 설명은 웹판과 함께 쓰고, 여기 무대는 농구장이다
        Game = game;
        Scene = Activities.SceneOf(id);
        pc = player;
        onDone = done;
        Open = true;
        intro = Intro;
        endTimer = -1;
        judgeT = 0;
        seen = 0;
        returnPos = pc.transform.position;
        returnRot = pc.transform.rotation;
        set = new GameObject("Action Set").transform;
        rig = pc.hero && pc.hero.isActiveAndEnabled ? pc.hero : null;
        if (rig)
        {
            Transform F(string n) => Deep(rig.transform, n);
            thighL = F("Thigh.L"); thighR = F("Thigh.R"); shinL = F("Shin.L"); shinR = F("Shin.R");
            footL = F("Foot.L"); footR = F("Foot.R"); armL = F("UpperArm.L"); armR = F("UpperArm.R");
            foreL = F("Forearm.L"); foreR = F("Forearm.R");
            hipsRest = rig.hips.localPosition;
        }
        foreach (var s in LifeSpot.All) if (s && s.marker && s.marker.gameObject.activeSelf) { s.marker.gameObject.SetActive(false); hiddenMarks.Add(s.marker.gameObject); }
        vcam = new GameObject("Action Camera").AddComponent<CinemachineCamera>();
        vcam.Priority = 100;
        switch (Scene)
        {
            case ActScene.Study: SetStudy(); break;
            case ActScene.Clean: SetClean((CollectGame)game); break;
            case ActScene.Piano: SetPiano(); break;
            case ActScene.Dance: SetDance(); break;
            default: throw new ArgumentException($"몸으로 하는 장면이 아니에요: {id}");
        }
        for (int i = 0; i < 3; i++)
        {
            bool piano = Scene == ActScene.Piano;   // 피아노는 판정 칸도 흰 건반
            ringIns[i].color = piano ? Palette.Hex(0xF7F4EA) : UiKit.Fill;
            ringTexts[i].color = piano ? new Color(0.1f, 0.1f, 0.14f, 0.8f) : new Color(1, 1, 1, 0.45f);
        }
        IconText.Set(title, titleText);
        IconText.Set(help, helpText);
        judge.text = status.text = "";
        big.color = Palette.Sodium;
        sleepUi.gameObject.SetActive(game is AwakeGame);
        laneUi.gameObject.SetActive(game is RhythmGame);
        root.gameObject.SetActive(true);
        root.SetAsLastSibling();
        Sfx.I?.Play("open");
        Draw(0);
    }

    void Close()
    {
        Open = false;
        Game = null;
        root.gameObject.SetActive(false);
        foreach (var (t, _, _) in pops) if (t) Destroy(t.gameObject);
        pops.Clear();
        if (set) Destroy(set.gameObject);
        foreach (var m in mats) Destroy(m);
        mats.Clear();
        if (vcam) Destroy(vcam.gameObject);
        foreach (var m in hiddenMarks) if (m) m.SetActive(true);
        hiddenMarks.Clear();
        if (rig) { rig.hips.localPosition = hipsRest; rig.animator.SetFloat(HeroRig.Speed, 0); }
        pc.Teleport(returnPos);
        pc.transform.rotation = returnRot;
    }

    void Update()
    {
        if (!Open || Game == null) return;
        float dt = Mathf.Min(Time.deltaTime, 0.1f);
        if (intro > 0)
        {
            intro -= dt;
            big.text = intro > 0.5f ? "준비" : intro > 0 ? "GO!" : "";
            if (!Auto && Game is CollectGame) Keys();   // 방향키는 미리 눌러 둘 수 있다
        }
        else if (endTimer < 0)
        {
            if (Auto) AutoPlay(); else Keys();
            Game.Update(dt);
            Judges();
            if (Game.Done)
            {
                endTimer = 1.5f;
                var g = Game.Grade;
                big.text = Rules.Id(g) + (g == Grade.Perfect ? "!" : "");
                big.color = g switch { Grade.Perfect => Palette.Hazard, Grade.Great => Palette.Social, Grade.Good => Palette.Chalk, _ => Palette.Strength };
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
        if (judgeT > 0 && (judgeT -= dt) <= 0) judge.text = "";
        switch (Scene)
        {
            case ActScene.Study: TickStudy((AwakeGame)Game, dt); break;
            case ActScene.Clean: TickClean((CollectGame)Game, dt); break;
            case ActScene.Dance: TickDance((RhythmGame)Game, dt); break;
            case ActScene.Piano: TickPiano((RhythmGame)Game, dt); break;
        }
        Draw(dt);
        Pops(dt);
    }

    static readonly (Key key, string name)[] KeyMap =
    {
        (Key.Space, "space"), (Key.LeftArrow, "left"), (Key.RightArrow, "right"), (Key.UpArrow, "up"), (Key.DownArrow, "down"),
        (Key.A, "left"), (Key.D, "right"), (Key.W, "up"), (Key.S, "down"), (Key.Digit1, "1"), (Key.Digit2, "2"), (Key.Digit3, "3"),
    };

    void Keys()
    {
        var kb = Keyboard.current;
        if (kb == null) return;
        foreach (var (key, name) in KeyMap)
        {
            if (kb[key].wasPressedThisFrame) Game.Press(name);
            if (kb[key].wasReleasedThisFrame) Game.Release(name);
        }
    }

    void AutoPlay()
    {
        switch (Game)
        {
            case AwakeGame a: if (a.Sleepy >= 0.65) Game.Press("space"); break;
            case RhythmGame r:
                for (int i = 0; i < r.Notes.Count; i++) if (r.Judged[i] == null && Math.Abs(r.Notes[i] - r.Time) < 0.03) Game.Press(RhythmGame.LaneKeys[3][r.Lanes[i]][0]);
                break;
            case CollectGame c:
                var best = c.Items.Where(i => !i.Got).OrderBy(i => Math.Abs(i.X - c.X) + Math.Abs(i.Z - c.Z)).FirstOrDefault();
                foreach (var k in new[] { "left", "right", "up", "down" }) Game.Release(k);
                if (best == null) break;
                if (Math.Abs(best.X - c.X) > 0.2) Game.Press(best.X > c.X ? "right" : "left");
                if (Math.Abs(best.Z - c.Z) > 0.2) Game.Press(best.Z > c.Z ? "down" : "up");
                break;
        }
    }

    void Judges()
    {
        int n = Game switch { RhythmGame r => r.Judged.Count(j => j != null), AwakeGame a => a.Wakes + a.Fidgets + a.Dozes, CollectGame c => c.Count, _ => 0 };
        if (n == seen) return;
        seen = n;
        if (Game is CollectGame) { Sfx.I?.Play("hit"); Judged("+1", Palette.Social); return; }
        var last = Game is RhythmGame rg ? rg.Last : ((AwakeGame)Game).Last;
        if (last is not { } j) return;
        Judged(Minigames.Id(j), j == Judge.Perfect ? Palette.Hazard : j == Judge.Good ? Palette.Social : Palette.Strength);
        if (Scene == ActScene.Piano && j != Judge.Miss) return;   // 피아노 소리가 대신 난다 (TickPiano)
        Sfx.I?.Play(j switch { Judge.Perfect => "hit", Judge.Good => "click", _ => "bump" });
    }

    void Judged(string s, Color c) { judge.text = s; judge.color = c; judgeT = 0.7f; }

    void Draw(float dt)
    {
        switch (Game)
        {
            case AwakeGame a:
                sleepShown = a.Doze > 0 ? 1 : (float)a.Sleepy;
                sleepFill.rectTransform.anchoredPosition = new Vector2(40 + SleepW * (Mathf.Clamp01(sleepShown) - 0.5f), 0);
                sleepFill.color = sleepShown >= AwakeGame.RED ? Palette.Hazard : Color.white;
                status.text = $"공부한 쪽 {Mathf.Min(100, Mathf.RoundToInt((float)(a.Pages / AwakeGame.GOAL * 100)))}%   ·   남은 시간 {Mathf.CeilToInt((float)a.Remaining)}초";
                break;
            case CollectGame c: status.text = $"주운 쓰레기 {c.Count} / {CollectGame.COUNT}   ·   남은 시간 {Mathf.CeilToInt((float)c.Remaining)}초"; break;
            case RhythmGame r:
                status.text = $"{(Scene == ActScene.Piano ? "맞게 친 음" : "맞춘 동작")} {r.Judged.Count(j => j is Judge.Perfect or Judge.Good)} / {RhythmGame.NOTES}";
                for (int i = 0; i < arrows.Count; i++)
                {
                    float left = (float)(r.Notes[i] - r.Time);
                    bool show = r.Judged[i] == null && left < RhythmGame.LEAD && left > -0.25f;
                    arrows[i].rt.gameObject.SetActive(show);
                    if (!show) continue;
                    arrows[i].rt.anchoredPosition = new Vector2((r.Lanes[i] - 1) * 122, Mathf.LerpUnclamped(LaneHit, LaneTop, left / (float)RhythmGame.LEAD));
                    arrows[i].rt.GetComponent<Image>().color = LaneColor[r.Lanes[i]];
                    arrows[i].t.text = LaneArrow[r.Lanes[i]];
                }
                for (int i = 0; i < 3; i++) rings[i].rectTransform.localScale = Vector3.one * (1 + move[i] * 0.16f);
                break;
        }
    }

    void Look(Vector3 pos, Vector3 look, float fov)
    {
        var lens = vcam.Lens; lens.FieldOfView = fov; vcam.Lens = lens;
        vcam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos));
    }

    // ---------------- 야간 자율학습 ----------------
    void SetStudy()
    {
        // 책 읽기(BookView)와 같은 도서관 책상
        var spot = LifeSpot.All.FirstOrDefault(s => s.variant == "memory");
        Vector3 sp = spot ? spot.transform.position : returnPos;
        float deskTop = 0.74f, minZ = sp.z + 2.5f;
        if (Physics.Raycast(new Vector3(sp.x, 2.2f, sp.z + 3.1f), Vector3.down, out var hit, 3f)) { deskTop = hit.point.y; minZ = hit.collider.bounds.min.z; }
        fwd = Vector3.forward; side = Vector3.right;
        float s = rig ? rig.transform.lossyScale.y : 1;
        at = new Vector3(sp.x, returnPos.y, minZ - 0.2f * s - 0.08f);
        pc.Teleport(at);
        pc.transform.rotation = Quaternion.LookRotation(fwd);
        wood = Mat(Palette.Hex(0x8C5E3C));
        chair = Group("Chair", Vector3.zero);
        chairPlaced = false;
        bookAt = new Vector3(at.x, deskTop, minZ + 0.24f);
        Color cover = Palette.Hex(0x2B7FD6), paper = Palette.Hex(0xF7F0DE);
        Box(set, bookAt + Vector3.up * 0.006f, new Vector3(0.42f, 0.012f, 0.28f), cover);
        Box(set, bookAt + new Vector3(-0.1f, 0.02f, 0), new Vector3(0.19f, 0.018f, 0.25f), paper);
        Box(set, bookAt + new Vector3(0.1f, 0.02f, 0), new Vector3(0.19f, 0.018f, 0.25f), paper);
        pageR = Group("Page", bookAt + Vector3.up * 0.032f);
        Box(pageR, new Vector3(0.095f, 0, 0), new Vector3(0.18f, 0.004f, 0.24f), Palette.Hex(0xFFFAF0));
        // 스탠드
        var lamp = Group("Lamp", new Vector3(at.x - 0.52f, deskTop, minZ + 0.42f));
        Color metal = Palette.Hex(0x2A2F37);
        Round(PrimitiveType.Cylinder, lamp, new Vector3(0, 0.012f, 0), new Vector3(0.16f, 0.012f, 0.16f), metal);
        Round(PrimitiveType.Cylinder, lamp, new Vector3(0, 0.2f, 0), new Vector3(0.025f, 0.19f, 0.025f), metal);
        Round(PrimitiveType.Cylinder, lamp, new Vector3(0.05f, 0.4f, -0.03f), new Vector3(0.18f, 0.05f, 0.18f), Palette.Hazard, 0.5f);
        LightAt(new Vector3(at.x - 0.42f, deskTop + 0.5f, minZ + 0.5f), 0xFFD8A0, 0.55f, 2.4f);
        // 쌓인 문제집
        foreach (var (y, c, r) in new[] { (0.02f, 0xD9443A, 6f), (0.06f, 0x1F8A7D, -9f), (0.1f, 0xE0B030, 3f) })
            Box(set, new Vector3(at.x + 0.52f, deskTop + y, minZ + 0.4f), new Vector3(0.26f, 0.038f, 0.2f), Palette.Hex(c)).localRotation = Quaternion.Euler(0, r, 0);
        zzz = Group("Zzz", Vector3.zero);
        var tm = zzz.gameObject.AddComponent<TextMesh>();
        tm.text = "Z z z"; tm.font = Resources.Load<Font>("Fonts/BlackHanSans");
        if (tm.font) zzz.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
        tm.characterSize = 0.05f; tm.fontSize = 64; tm.color = Palette.Chalk; tm.anchor = TextAnchor.MiddleCenter;
        zzz.gameObject.SetActive(false);
        slap = 0; turn = 1; page = 0; wakes = 0;
        var cam = new Vector3(at.x, deskTop + 0.55f + 0.35f * s, at.z) + fwd * 2.15f + side * 1.75f;
        Look(cam, new Vector3(at.x, deskTop + 0.05f + 0.2f * s, at.z + 0.15f), 44);
    }

    void TickStudy(AwakeGame g, float dt)
    {
        if (g.Wakes != wakes) { wakes = g.Wakes; slap = 1; if (rig) Pop(rig.head.position + Vector3.up * 0.75f, Palette.Hazard, 5); }
        slap = Mathf.Max(0, slap - dt * 2.2f);
        int p = Mathf.FloorToInt((float)g.Pages * 7);
        if (p != page && g.Doze <= 0) { page = p; turn = 0; }
        if (turn < 1) turn = Mathf.Min(1, turn + dt * 1.8f);
        pageR.localRotation = Quaternion.Euler(0, 0, turn < 1 ? 178 * Mathf.SmoothStep(0, 1, turn) : 0);
        bool doze = g.Doze > 0;
        zzz.gameObject.SetActive(doze);
        if (!doze || !rig) return;
        zzz.position = rig.head.position + new Vector3(0.1f, 0.85f + Mathf.Sin(Time.time * 3) * 0.05f, 0);
        zzz.rotation = vcam.transform.rotation;
    }

    void LateStudy(AwakeGame g)
    {
        float s = rig.transform.lossyScale.y;
        const float th = 88, kn = 88;
        void Leg(Transform thigh, Transform shin, Transform foot, float z)
        {
            thigh.localRotation = Quaternion.Euler(-th, 0, z);
            shin.localRotation = Quaternion.Euler(kn, 0, 0);
            foot.localRotation = Quaternion.Euler(0, 0, -z);
        }
        Leg(thighL, shinL, footL, -6);
        Leg(thighR, shinR, footR, 6);
        float ps = rig.hips.parent ? rig.hips.parent.lossyScale.y : 1;
        rig.hips.localPosition = hipsRest + Vector3.down * ((shinL.position - thighL.position).magnitude * (1 - Mathf.Cos(th * Mathf.Deg2Rad)) / ps);
        float raise = Mathf.Max(0, bookAt.y + 0.16f - (armL.position.y + armR.position.y) * 0.5f);
        rig.hips.localPosition += Vector3.up * (raise / ps);
        // 졸릴수록 고개가 깊이, 중간중간 까딱
        float z = sleepShown, nod = g.Doze > 0 ? 1 : z * z * (0.8f + 0.2f * Mathf.Sin(Time.time * 5)) * (1 - slap);
        if (rig.spine) rig.spine.localRotation = Quaternion.Euler(8 + 12 * nod, 0, 0);
        if (rig.head) rig.head.localRotation = Quaternion.Euler(4 + 34 * nod - 10 * slap, 0, g.Doze > 0 ? 7 : 0);
        if (!chairPlaced)
        {
            chairPlaced = true;
            float floor = at.y, h = Mathf.Max(0.12f, rig.hips.position.y - 0.04f * s - floor), w = 0.46f * s, d = 0.42f * s;
            chair.position = new Vector3(at.x, floor, at.z - d * 0.18f);
            void Part(Vector3 p, Vector3 size) => Box(chair, p, size, Color.white).GetComponent<Renderer>().sharedMaterial = wood;
            Part(new Vector3(0, h - 0.025f, 0), new Vector3(w, 0.05f, d));
            foreach (var (x, zz) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) }) Part(new Vector3(x * (w * 0.5f - 0.03f), (h - 0.05f) * 0.5f, zz * (d * 0.5f - 0.03f)), new Vector3(0.04f, h - 0.05f, 0.04f));
            Part(new Vector3(0, h + 0.25f * s, -d * 0.5f + 0.02f), new Vector3(w, 0.5f * s, 0.04f));
        }
        var left = bookAt + new Vector3(-0.15f, 0.05f, -0.07f);
        float arc = Mathf.Sin(turn * Mathf.PI);
        var right = bookAt + new Vector3(Mathf.Lerp(0.16f, -0.06f, turn < 1 ? arc : 0), 0.05f + 0.1f * arc * (turn < 1 ? 1 : 0), -0.07f);
        if (slap > 0) right = Vector3.Lerp(right, rig.head.position + side * 0.3f * s + fwd * 0.12f * s + Vector3.up * 0.14f * s, Mathf.Min(1, Mathf.Sin(slap * Mathf.PI) * 1.7f));
        Arm(armL, foreL, rig.handL, left, -1);
        Arm(armR, foreR, rig.handR, right, 1);
    }

    // ---------------- 댄스 ----------------
    void SetDance()
    {
        fwd = Vector3.left;                          // 서쪽의 카메라를 본다. 뒤로는 도서관과 꼬마전구
        side = Vector3.Cross(Vector3.up, fwd);       // 주인공의 오른쪽 = 화면 왼쪽
        at = new Vector3(DanceAt.x, returnPos.y, DanceAt.z);
        pc.Teleport(at);
        pc.transform.rotation = Quaternion.LookRotation(fwd);
        for (int i = 0; i < 3; i++) move[i] = 0;
        danced = 0;
        float y = Ground(at);
        var disc = Round(PrimitiveType.Cylinder, set, new Vector3(at.x, y + 0.012f, at.z), new Vector3(2.6f, 0.01f, 2.6f), Palette.Sense, 0.5f);
        floorMat = disc.GetComponent<Renderer>().sharedMaterial;
        Round(PrimitiveType.Cylinder, set, new Vector3(at.x, y + 0.02f, at.z), new Vector3(2.2f, 0.01f, 2.2f), Palette.Hex(0x232838));
        // 바닥의 카세트 (음악이 나오는 곳)
        var radio = Group("Radio", new Vector3(at.x + 0.9f, y, at.z + 1.35f));
        radio.rotation = Quaternion.LookRotation(Vector3.right);
        Box(radio, new Vector3(0, 0.16f, 0), new Vector3(0.6f, 0.32f, 0.18f), Palette.Hex(0xD9443A));
        foreach (float x in new[] { -0.17f, 0.17f }) Round(PrimitiveType.Cylinder, radio, new Vector3(x, 0.15f, -0.095f), new Vector3(0.18f, 0.01f, 0.18f), Palette.Hex(0x16181D)).localRotation = Quaternion.Euler(90, 0, 0);
        Box(radio, new Vector3(0, 0.37f, 0), new Vector3(0.44f, 0.03f, 0.03f), Palette.Hex(0x16181D));
        LightAt(at + fwd * 1.8f + Vector3.up * 2.6f, 0xFFD8F0, 3f, 6f);
        Look(at + fwd * 4.3f + Vector3.up * 1.45f - side * -0.55f, at + Vector3.up * 0.9f + side * 0.55f, 44);
    }

    void TickDance(RhythmGame g, float dt)
    {
        int n = g.Judged.Count(j => j != null);
        if (n != danced)
        {
            danced = n;
            if (g.Last != Judge.Miss)
            {
                for (int i = 0; i < 3; i++) move[i] *= 0.3f;
                move[g.LastLane] = 1;
                Pop(at + Vector3.up * 1.5f + side * (1 - g.LastLane) * 0.7f, LaneColor[g.LastLane], g.Last == Judge.Perfect ? 7 : 3);
            }
        }
        for (int i = 0; i < 3; i++) move[i] = Mathf.Max(0, move[i] - dt * 1.9f);
        floorMat.SetColor("_EmissionColor", Palette.Sense * (0.4f + Mathf.Max(move[0], Mathf.Max(move[1], move[2])) * 2f));
    }

    void LateDance(RhythmGame g)
    {
        float s = rig.transform.lossyScale.y, L = rig.armLength * s;
        float E(float x) => Mathf.SmoothStep(0, 1, Mathf.Min(1, x * 1.6f));
        float a = E(move[0]), b = E(move[1]), c = E(move[2]);          // a: 화면 왼쪽(주인공 오른쪽) · b: 아래 · c: 화면 오른쪽
        float beat = Mathf.Abs(Mathf.Sin(Time.time * 5.2f)), sway = Mathf.Sin(Time.time * 5.2f);
        float crouch = Mathf.Clamp01(0.22f + 0.16f * beat + 0.75f * b + 0.12f * (a + c));
        float th = 46 * crouch, kn = 86 * crouch;
        void Leg(Transform thigh, Transform shin, Transform foot, float z, float kick)
        {
            thigh.localRotation = Quaternion.Euler(-th, 0, z + kick);
            shin.localRotation = Quaternion.Euler(kn * (1 - Mathf.Abs(kick) / 60), 0, 0);
            foot.localRotation = Quaternion.Euler(-(kn - th), 0, -z - kick * 0.5f);
        }
        Leg(thighL, shinL, footL, -9, -20 * c);
        Leg(thighR, shinR, footR, 9, 20 * a);
        float A = (shinL.position - thighL.position).magnitude, B = (footL.position - shinL.position).magnitude, ps = rig.hips.parent ? rig.hips.parent.lossyScale.y : 1;
        float drop = A * (1 - Mathf.Cos(th * Mathf.Deg2Rad)) + B * (1 - Mathf.Cos((kn - th) * Mathf.Deg2Rad));
        rig.hips.localPosition = hipsRest + (Vector3.down * drop + Vector3.right * s * (0.03f * sway - 0.1f * a + 0.1f * c)) / ps;
        if (rig.spine) rig.spine.localRotation = Quaternion.Euler(4 + 16 * b, 0, 9 * a - 9 * c + 3 * sway);
        if (rig.head) rig.head.localRotation = Quaternion.Euler(-4 + 8 * beat - 6 * (a + c), 22 * a - 22 * c, 0);
        Vector3 Hand(Transform arm, float sg, float up, float other)
        {
            var S = arm.position; var outw = side * sg;
            var idle = S + (Vector3.down * (0.45f + 0.1f * sway * sg) + fwd * (0.55f + 0.15f * sway * sg) + outw * 0.25f) * L;
            var high = S + (outw * 0.62f + Vector3.up * 0.74f + fwd * 0.12f) * L;
            var hip = S + (outw * 0.18f + Vector3.down * 0.72f + fwd * 0.2f) * L;
            var low = S + (outw * 0.5f + Vector3.down * 0.35f + fwd * 0.75f) * L;
            return Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(idle, low, b), hip, other), high, up);
        }
        Arm(armR, foreR, rig.handR, Hand(armR, 1, a, c), 1);
        Arm(armL, foreL, rig.handL, Hand(armL, -1, c, a), -1);
    }

    // ---------------- 피아노 ----------------
    /// <summary>예술 마당 피아노의 건반 가운데 (BuildLife 의 CultureArea 와 같은 자리). 건반은 남쪽을 본다</summary>
    static readonly Vector3 PianoKeys = new(22, 0.7f, -18.98f);

    void SetPiano()
    {
        fwd = Vector3.forward; side = Vector3.right;
        keyAt = PianoKeys;
        float s = rig ? rig.transform.lossyScale.y : 1;
        at = new Vector3(keyAt.x, returnPos.y, keyAt.z - 0.17f - 0.3f * s);
        pc.Teleport(at);
        pc.transform.rotation = Quaternion.LookRotation(fwd);
        for (int i = 0; i < 3; i++)
        {
            move[i] = 0;
            keys[i] = Group("Key", keyAt + side * ((i - 1) * KeyGap));
            var top = Box(keys[i], Vector3.zero, new Vector3(KeyGap - 0.02f, 0.03f, 0.3f), Palette.Hex(0xFBF8EE));
            var tint = Box(keys[i], new Vector3(0, 0.016f, -0.1f), new Vector3(KeyGap - 0.05f, 0.004f, 0.07f), LaneColor[i], 0.4f);
            keyMats[i] = tint.GetComponent<Renderer>().sharedMaterial;
        }
        // 보면대의 악보
        var sheet = Group("Sheet", keyAt + new Vector3(0, 0.3f, 0.2f));
        sheet.localRotation = Quaternion.Euler(14, 0, 0);
        foreach (float x in new[] { -0.16f, 0.16f })
        {
            Box(sheet, new Vector3(x, 0, 0), new Vector3(0.3f, 0.36f, 0.01f), Palette.Hex(0xFFFAF0));
            for (int k = 0; k < 4; k++) Box(sheet, new Vector3(x, 0.12f - k * 0.08f, -0.007f), new Vector3(0.24f, 0.008f, 0.002f), Palette.Hex(0x6A6E7A));
            for (int k = 0; k < 6; k++) Round(PrimitiveType.Sphere, sheet, new Vector3(x - 0.1f + k * 0.04f, 0.13f - k % 4 * 0.08f, -0.009f), new Vector3(0.022f, 0.018f, 0.004f), Palette.Hex(0x1A1C22));
        }
        stool = Group("Stool", Vector3.zero);
        stoolPlaced = false;
        wood = Mat(Palette.Hex(0x3A2A24));
        played = 0;
        LightAt(keyAt + new Vector3(0.5f, 1.1f, -0.9f), 0xFFE2B8, 0.7f, 2.6f);
        // 옆에서 조금 위: 얼굴 옆모습 · 두 손 · 건반이 함께 보인다
        Look(keyAt + side * 1.95f - fwd * 0.3f + Vector3.up * 0.92f, keyAt + side * -0.1f - fwd * 0.2f + Vector3.up * 0.16f, 46);
    }

    void TickPiano(RhythmGame g, float dt)
    {
        int n = g.Judged.Count(j => j != null);
        if (n != played)
        {
            if (g.Last != Judge.Miss)
            {
                move[g.LastLane] = 1;
                Sfx.I?.Play("piano-" + Chords[played / 2 % Chords.Length][g.LastLane], g.Last == Judge.Perfect ? 1 : 0.7f);
                Pop(keys[g.LastLane].position + Vector3.up * 0.12f, LaneColor[g.LastLane], g.Last == Judge.Perfect ? 5 : 2);
            }
            played = n;
        }
        for (int i = 0; i < 3; i++)
        {
            move[i] = Mathf.Max(0, move[i] - dt * 3.2f);
            keys[i].position = keyAt + side * ((i - 1) * KeyGap) + Vector3.up * (0.012f - 0.03f * Mathf.Clamp01(move[i] * 1.5f));
            keyMats[i].SetColor("_EmissionColor", LaneColor[i] * (0.4f + 2.2f * move[i]));
        }
    }

    void LatePiano()
    {
        float s = rig.transform.lossyScale.y, ps = rig.hips.parent ? rig.hips.parent.lossyScale.y : 1;
        const float th = 82, kn = 84;
        void Leg(Transform thigh, Transform shin, Transform foot, float z)
        {
            thigh.localRotation = Quaternion.Euler(-th, 0, z);
            shin.localRotation = Quaternion.Euler(kn, 0, 0);
            foot.localRotation = Quaternion.Euler(0, 0, -z);
        }
        Leg(thighL, shinL, footL, -7);
        Leg(thighR, shinR, footR, 7);
        // 어깨가 건반보다 조금 높게 의자를 올린다 (작은 아이는 발이 조금 뜬다)
        rig.hips.localPosition = hipsRest;
        rig.hips.localPosition += Vector3.up * ((keyAt.y + 0.19f - (armL.position.y + armR.position.y) * 0.5f) / ps);
        float press = Mathf.Max(move[0], Mathf.Max(move[1], move[2])), sway = Mathf.Sin(Time.time * 2.6f);
        if (rig.spine) rig.spine.localRotation = Quaternion.Euler(8 + 4 * press, 0, 2.5f * sway + 4 * (move[0] - move[2]));
        if (rig.head) rig.head.localRotation = Quaternion.Euler(12 + 5 * press, 9 * (move[2] - move[0]), 2 * sway);
        if (!stoolPlaced)
        {
            stoolPlaced = true;
            float h = Mathf.Max(0.14f, rig.hips.position.y - 0.05f * s - at.y);
            stool.position = new Vector3(at.x, at.y, at.z - 0.05f * s);
            void Part(Vector3 p, Vector3 size, Material m) => Box(stool, p, size, Color.white).GetComponent<Renderer>().sharedMaterial = m;
            Part(new Vector3(0, h - 0.04f, 0), new Vector3(0.5f, 0.08f, 0.32f), Mat(Palette.Hex(0xB8433A)));
            foreach (var (x, z) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) }) Part(new Vector3(x * 0.2f, (h - 0.08f) * 0.5f, z * 0.12f), new Vector3(0.045f, h - 0.08f, 0.045f), wood);
        }
        // 왼손은 왼쪽 건반, 오른손은 가운데와 오른쪽. 치기 전에는 살짝 들고, 치는 순간 내린다
        Vector3 Hand(float lane, float hit) => keyAt + side * ((lane - 1) * KeyGap) - fwd * 0.07f + Vector3.up * (0.075f + 0.06f * (1 - Mathf.Clamp01(hit * 1.6f)));
        float right = Mathf.Lerp(1.55f, move[1] > move[2] ? 1 : 2, Mathf.Clamp01(Mathf.Max(move[1], move[2]) * 3));
        Arm(armL, foreL, rig.handL, Hand(0, move[0]), -1);
        Arm(armR, foreR, rig.handR, Hand(right, Mathf.Max(move[1], move[2])), 1);
    }

    // ---------------- 봉사활동 ----------------
    void SetClean(CollectGame g)
    {
        fwd = Vector3.forward; side = Vector3.right;
        at = new Vector3(CleanAt.x, returnPos.y, CleanAt.z);
        float y = 0.06f;   // 코트 바닥 그림은 충돌체보다 조금 위에 있다
        pc.Teleport(at);
        pc.transform.rotation = Quaternion.identity;
        last = at;
        pick = -1; walking = 0;
        for (int i = 0; i < CollectGame.COUNT; i++)
        {
            got[i] = false;
            // Core 좌표는 웹처럼 up = -z
            var t = trash[i] = Group("Trash", new Vector3(at.x + (float)g.Items[i].X, y, at.z - (float)g.Items[i].Z), i * 47);
            t.localScale = Vector3.one * 1.5f;
            switch (i % 4)
            {
                case 0: Round(PrimitiveType.Cylinder, t, new Vector3(0, 0.07f, 0), new Vector3(0.12f, 0.1f, 0.12f), Palette.Strength).localRotation = Quaternion.Euler(0, 0, 90); break;
                case 1: Box(t, new Vector3(0, 0.08f, 0), new Vector3(0.2f, 0.16f, 0.14f), Palette.Chalk); Box(t, new Vector3(0, 0.08f, 0), new Vector3(0.205f, 0.05f, 0.145f), Palette.Court); break;
                case 2: Round(PrimitiveType.Sphere, t, new Vector3(0, 0.09f, 0), new Vector3(0.19f, 0.16f, 0.18f), Palette.Hex(0xE9E4D6)); break;
                default: Round(PrimitiveType.Cylinder, t, new Vector3(0, 0.06f, 0), new Vector3(0.1f, 0.14f, 0.1f), Palette.Hex(0x8FD0EA)).localRotation = Quaternion.Euler(0, 30, 90); break;
            }
            Round(PrimitiveType.Cylinder, t, new Vector3(0, 0.014f, 0), new Vector3(0.5f, 0.004f, 0.5f), Palette.Hazard, 0.9f).name = "Ring";
        }
        bag = Group("Bag", at);
        Round(PrimitiveType.Sphere, bag, new Vector3(0, -0.2f, 0), new Vector3(0.28f, 0.34f, 0.24f), Palette.Social, 0.1f);
        Box(bag, new Vector3(0, -0.03f, 0), new Vector3(0.1f, 0.08f, 0.06f), Palette.Social);
        tongs = Group("Tongs", at);
        foreach (float x in new[] { -0.018f, 0.018f }) Box(tongs, new Vector3(x, -TongLength * 0.5f, 0), new Vector3(0.016f, TongLength, 0.022f), Palette.Hex(0x9AA2AE));
        CleanCamera(1);
    }

    void CleanCamera(float k)
    {
        // 위 앞쪽에서 쓰레기가 모두 보이게, 주인공을 조금만 따라간다
        var p = Vector3.Lerp(at, pc.transform.position, 0.35f);
        var pos = p + new Vector3(0, 5.6f, -6.6f);
        var rot = Quaternion.LookRotation(p + Vector3.up * 0.3f - pos);
        var lens = vcam.Lens; lens.FieldOfView = 50; vcam.Lens = lens;
        vcam.transform.SetPositionAndRotation(Vector3.Lerp(vcam.transform.position, pos, k), k >= 1 ? rot : Quaternion.Slerp(vcam.transform.rotation, rot, k));
    }

    void TickClean(CollectGame g, float dt)
    {
        var to = new Vector3(at.x + (float)g.X, at.y, at.z - (float)g.Z);
        var d = to - last; d.y = 0;
        bool moving = d.sqrMagnitude > 1e-6f;
        if (moving) pc.transform.rotation = Quaternion.Slerp(pc.transform.rotation, Quaternion.LookRotation(d), 1 - Mathf.Exp(-14 * dt));
        last = to;
        pc.Teleport(to);
        walking = Mathf.MoveTowards(walking, moving ? (float)CollectGame.SPEED : 0, dt * 20);
        if (rig) rig.animator.SetFloat(HeroRig.Speed, walking);
        for (int i = 0; i < CollectGame.COUNT; i++)
        {
            if (!g.Items[i].Got || got[i]) continue;
            got[i] = true;
            if (pick >= 0) trash[pick].gameObject.SetActive(false);   // 앞의 것은 바로 봉투로
            pick = i; pickT = 0;
            trash[i].Find("Ring").gameObject.SetActive(false);
        }
        if (pick >= 0 && (pickT += dt / 0.5f) >= 1)
        {
            Pop(bag.position + Vector3.up * 0.1f, Palette.Social, 5);
            trash[pick].gameObject.SetActive(false);
            pick = -1;
        }
        CleanCamera(1 - Mathf.Exp(-4 * dt));
    }

    void LateClean()
    {
        float s = rig.transform.lossyScale.y, L = rig.armLength * s;
        Vector3 f = pc.transform.forward, r = pc.transform.right;
        side = r;
        float down = pick >= 0 ? Mathf.Sin(Mathf.Clamp01(pickT) * Mathf.PI) : 0;
        if (rig.spine && down > 0) rig.spine.localRotation *= Quaternion.Euler(38 * down, 0, 0);
        // 왼손에는 봉투, 오른손에는 집게
        var hl = armL.position + (Vector3.down * 0.62f + f * 0.45f - r * 0.3f) * L;
        Arm(armL, foreL, rig.handL, hl, -1);
        var tip = armR.position + (Vector3.down * 0.6f + f * 0.6f + r * 0.2f) * L;
        var aim = (Vector3.down + f * 0.55f).normalized;
        if (pick >= 0)
        {
            bool grab = pickT < 0.5f;
            var goal = grab ? trash[pick].position + Vector3.up * 0.1f : rig.handL.TransformPoint(rig.handOffset) + Vector3.up * 0.12f;
            var hold = armR.position + Vector3.ClampMagnitude(goal + Vector3.up * TongLength * 0.8f - armR.position, L * 0.95f);
            tip = Vector3.Lerp(tip, hold, Mathf.Clamp01(pickT * 5) * Mathf.Clamp01((1 - pickT) * 5));
            aim = (goal - tip).normalized;
        }
        Arm(armR, foreR, rig.handR, tip, 1);
        var hand = rig.handR.TransformPoint(rig.handOffset);
        tongs.SetPositionAndRotation(hand, Quaternion.FromToRotation(Vector3.down, aim));
        bag.SetPositionAndRotation(rig.handL.TransformPoint(rig.handOffset), Quaternion.Euler(0, pc.transform.eulerAngles.y, 4 * Mathf.Sin(Time.time * 7) * Mathf.Min(1, walking)));
        if (pick >= 0 && pickT >= 0.42f) trash[pick].position = hand + aim * TongLength - Vector3.up * 0.06f;
    }

    void LateUpdate()
    {
        if (!Open || Game == null || !rig || !thighL) return;
        switch (Scene)
        {
            case ActScene.Study: LateStudy((AwakeGame)Game); break;
            case ActScene.Clean: LateClean(); break;
            case ActScene.Dance: LateDance((RhythmGame)Game); break;
            case ActScene.Piano: LatePiano(); break;
        }
    }

    // ---------------- 도구 ----------------
    static float Ground(Vector3 p) => Physics.Raycast(p + Vector3.up * 0.6f, Vector3.down, out var h, 2, LifeCamera.Solid, QueryTriggerInteraction.Ignore) && h.point.y < 0.3f ? h.point.y : 0.04f;

    /// <summary>두 마디 팔 IK: 팔꿈치는 옆 아래로</summary>
    void Arm(Transform upper, Transform fore, Transform hand, Vector3 target, float sideSign)
    {
        if (!upper || !fore || !hand) return;
        Vector3 S = upper.position, E = fore.position, H = hand.TransformPoint(rig.handOffset);
        float a = (E - S).magnitude, b = (H - E).magnitude;
        var toT = target - S;
        float d = Mathf.Clamp(toT.magnitude, Mathf.Abs(a - b) + 1e-3f, (a + b) * 0.999f);
        var dir = toT.normalized;
        var pole = side * sideSign * 0.8f - Vector3.up * 0.7f;
        var perp = (pole - dir * Vector3.Dot(pole, dir)).normalized;
        float cos = Mathf.Clamp((a * a + d * d - b * b) / (2 * a * d), -1, 1);
        var elbow = S + dir * (a * cos) + perp * (a * Mathf.Sqrt(1 - cos * cos));
        upper.rotation = Quaternion.FromToRotation(E - S, elbow - S) * upper.rotation;
        H = hand.TransformPoint(rig.handOffset);
        fore.rotation = Quaternion.FromToRotation(H - fore.position, S + dir * d - fore.position) * fore.rotation;
    }

    static Transform Deep(Transform t, string n)
    {
        foreach (var x in t.GetComponentsInChildren<Transform>(true)) if (x.name == n) return x;
        return null;
    }

    Material Mat(Color c, float glow = 0)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", 0.3f);
        if (glow > 0) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * glow); }
        mats.Add(m);
        return m;
    }

    Transform Group(string name, Vector3 pos, float yaw = 0)
    {
        var t = new GameObject(name).transform;
        t.SetParent(set, false);
        t.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        return t;
    }

    Transform Box(Transform parent, Vector3 pos, Vector3 size, Color c, float glow = 0) => Round(PrimitiveType.Cube, parent, pos, size, c, glow);
    Transform Round(PrimitiveType type, Transform parent, Vector3 pos, Vector3 size, Color c, float glow = 0)
    {
        var go = GameObject.CreatePrimitive(type);
        go.GetComponent<Collider>().enabled = false;
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = Mat(c, glow);
        return go.transform;
    }

    void LightAt(Vector3 pos, int hex, float power, float range)
    {
        var l = new GameObject("Action Light").AddComponent<Light>();
        l.transform.SetParent(set, false);
        l.transform.position = pos;
        l.type = LightType.Point; l.color = Palette.Hex(hex); l.intensity = power; l.range = range;
    }

    /// <summary>튀어 오르는 작은 빛 조각 (잘했을 때)</summary>
    void Pop(Vector3 pos, Color c, int count)
    {
        for (int i = 0; i < count; i++)
        {
            var t = Box(set, pos, Vector3.one * 0.08f, c, 2.5f);
            pops.Add((t, new Vector3(UnityEngine.Random.Range(-1.3f, 1.3f), UnityEngine.Random.Range(1.4f, 2.8f), UnityEngine.Random.Range(-1.3f, 1.3f)), 0.8f));
        }
    }

    void Pops(float dt)
    {
        for (int i = pops.Count - 1; i >= 0; i--)
        {
            var (t, v, life) = pops[i];
            life -= dt;
            if (life <= 0 || !t) { if (t) Destroy(t.gameObject); pops.RemoveAt(i); continue; }
            v.y -= 6 * dt;
            t.position += v * dt;
            t.localScale = Vector3.one * 0.08f * Mathf.Clamp01(life * 1.8f);
            t.Rotate(300 * dt, 200 * dt, 0);
            pops[i] = (t, v, life);
        }
    }
}
