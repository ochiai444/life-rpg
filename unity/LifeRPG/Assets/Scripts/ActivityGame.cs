// 훈련 스팟의 미니게임: 그 자리에 소품을 세우고 주인공이 "진짜로" 행동한다 (웹판 world/activity.ts 와 같은 장면).
//   체력 = 농구 슛 (Space 꾹 → 떼기, 힘 조절)       · 지능 = 야간 자율학습 (졸음 참기)
//   감성 = 스트리트 댄스 (← ↓ → 리듬)               · 사회성 = 봉사활동 (방향키로 쓰레기 줍기)
// 규칙은 Core(LifeRpg.Core, 웹판과 같은 규칙). 판정이 끝나면 GameLoop.Train 으로 스탯이 오른다.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using LifeRpg.Core;

/// <summary>미니게임이 정하는 몸 자세 (라디안, 웹판 Pose 와 같은 뜻)</summary>
public struct ActPose
{
    public float legL, legR, armL, armR, armLz, armRz, headX, headY, lean, bodyY, chair;
}

public class ActivityGame : MonoBehaviour
{
    public static ActivityGame I { get; private set; }
    public const float COUNTDOWN = 1.5f;

    public bool Open { get; private set; }
    public Station Current { get; private set; }
    public Minigame Game { get; private set; }
    public float Countdown { get; private set; }
    public string Help { get; private set; } = "";
    /// <summary>데모 녹화: 사람 대신 스스로 플레이</summary>
    public bool Auto;

    public event Action Opened;
    /// <summary>한 번 판정 (공 하나, 음표 하나…). HUD 판정 글자와 효과음</summary>
    public event Action<Judge> Judged;
    public event Action<SeasonGrade> Resolved;
    public event Action Closed;

    PlayerController player;
    CameraRig rig;
    Transform set;
    IScene scene;
    Material template;
    InputAction space, interact, click, move;
    readonly HashSet<string> held = new();
    Vector3 returnPos;
    Quaternion returnRot;
    float endTimer = -1;
    readonly System.Random rng = new();
    readonly List<(Transform t, Vector3 v, float life)> pops = new();
    readonly List<Material> mats = new();

    void Awake() => I = this;
    void OnDestroy() { if (I == this) I = null; }

    void OnEnable()
    {
        space = InputSystem.actions.FindAction("Player/Jump");
        interact = InputSystem.actions.FindAction("Player/Interact");
        click = InputSystem.actions.FindAction("Player/Attack");
        move = InputSystem.actions.FindAction("Player/Move");
        foreach (var a in new[] { space, interact, click })
        {
            a.started += OnDown;
            a.canceled += OnUp;
        }
    }

    void OnDisable()
    {
        foreach (var a in new[] { space, interact, click })
        {
            if (a == null) continue;
            a.started -= OnDown;
            a.canceled -= OnUp;
        }
    }

    void OnDown(InputAction.CallbackContext _) { if (!Auto) Press("space"); }
    void OnUp(InputAction.CallbackContext _) { if (!Auto) Release("space"); }

    // ---------------- 시작과 끝 ----------------
    public void Begin(Station s)
    {
        if (Open || s.stat == SeasonStat.Rest) return;
        player = FindFirstObjectByType<PlayerController>();
        rig = FindFirstObjectByType<CameraRig>();
        template = player.GetComponentInChildren<Renderer>().sharedMaterial;
        Current = s;
        Open = true;
        Countdown = COUNTDOWN;
        endTimer = -1;
        judgedCount = 0;
        held.Clear();
        returnPos = player.transform.position;
        returnRot = player.transform.rotation;
        set = new GameObject("Activity Set").transform;
        set.position = s.transform.position;
        (Game, scene, Help) = s.stat switch
        {
            SeasonStat.Strength => Make(new PowerGame(JsRandom.FromSystem(rng), 4, 0.16), g => new Basketball(this, (PowerGame)g), "Space를 꾹 눌러 힘을 모으고, 초록 칸에서 떼면 슛!"),
            SeasonStat.Intel => Make(new AwakeGame(JsRandom.FromSystem(rng)), g => new NightStudy(this, (AwakeGame)g), "졸음 게이지가 빨간 칸에 오면 Space로 정신 차리기! 너무 일찍 누르면 딴짓"),
            SeasonStat.Sense => Make(new RhythmGame(JsRandom.FromSystem(rng), 3), g => new Dance(this, (RhythmGame)g), "화살표가 판정선에 닿을 때 ← ↓ → 로 춤 동작!"),
            _ => Make(new CollectGame(JsRandom.FromSystem(rng)), g => new Volunteer(this, (CollectGame)g), "방향키(WASD)로 움직여 쓰레기를 모두 주우세요!"),
        };
        rig.SetCine(scene.CamPos, scene.CamLook);
        Sfx.I?.Play("open");
        Opened?.Invoke();
    }

    (Minigame, IScene, string) Make(Minigame g, Func<Minigame, IScene> build, string help) => (g, build(g), help);

    void Finish()
    {
        var stat = Current.stat;
        var grade = ToSeason(Game.Grade);
        Open = false;
        player.ClearPose();
        player.Teleport(returnPos);
        player.transform.rotation = returnRot;
        rig.ClearCine();
        foreach (var p in pops) if (p.t) Destroy(p.t.gameObject);
        pops.Clear();
        foreach (var p in props) if (p) Destroy(p.gameObject);
        props.Clear();
        Destroy(set.gameObject);
        foreach (var m in mats) Destroy(m);
        mats.Clear();
        scene = null;
        Closed?.Invoke();
        GameLoop.I.Train(stat, grade);
    }

    // ---------------- 입력 ----------------
    public void Press(string key)
    {
        if (!Open || Game == null || Game.Done || endTimer >= 0) return;
        if (Countdown > 0)
        {
            if (Game is CollectGame) Game.Press(key); // 방향키는 미리 눌러 둘 수 있다
            return;
        }
        if (Game is PowerGame pg && key == "space" && !pg.Holding && pg.Pause <= 0) Sfx.I?.Play("click");
        Game.Press(key);
    }

    public void Release(string key)
    {
        if (!Open || Game == null) return;
        Game.Release(key);
    }

    /// <summary>방향 입력(키보드·패드·화면 스틱)을 눌림/뗌으로 바꾼다</summary>
    void PollMove()
    {
        if (Auto || move == null) return;
        Vector2 m = move.ReadValue<Vector2>();
        Dir("left", m.x < -0.5f);
        Dir("right", m.x > 0.5f);
        Dir("up", m.y > 0.5f);
        Dir("down", m.y < -0.5f);
    }

    void Dir(string key, bool on)
    {
        if (on && held.Add(key)) Press(key);
        else if (!on && held.Remove(key)) Release(key);
    }

    // ---------------- 매 프레임 ----------------
    int judgedCount;
    /// <summary>손에 쥐여 준 소품 (세트 밖, 팔에 붙어 있다): 끝나면 지운다</summary>
    readonly List<Transform> props = new();

    /// <summary>자세가 적용된 뒤: 손에 든 물건을 손 위치에 맞춘다</summary>
    void LateUpdate()
    {
        if (Open && scene is ILate l) l.Late();
    }

    /// <summary>소품을 손(팔 끝)에 쥐여 준다</summary>
    Transform HoldInHand(bool left, Transform t)
    {
        var arm = left ? player.armL : player.armR;
        t.SetParent(arm, false);
        t.localPosition = new Vector3(0, -player.armLength * 0.92f, 0.03f);
        t.localRotation = Quaternion.identity;
        props.Add(t);
        return t;
    }

    void Update()
    {
        UpdatePops(Time.deltaTime);
        if (!Open) return;
        float dt = Time.deltaTime;
        PollMove();
        if (Countdown > 0)
        {
            Countdown -= dt;
            scene.Tick(0);
        }
        else if (endTimer < 0)
        {
            if (Auto) AutoPlay();
            Game.Update(dt);
            scene.Tick(dt);
            ReportJudges();
            if (Game.Done)
            {
                endTimer = 1.3f;
                Resolved?.Invoke(ToSeason(Game.Grade));
            }
        }
        else
        {
            scene.Tick(dt);
            endTimer -= dt;
            if (endTimer <= 0) { Finish(); return; }
        }
        rig.SetCine(scene.CamPos, scene.CamLook);
    }

    /// <summary>판정이 새로 나왔으면 알린다 (게임마다 세는 방법이 다르다)</summary>
    void ReportJudges()
    {
        int n = Game switch
        {
            PowerGame p => p.Round,
            RhythmGame r => Count(r.Judged),
            AwakeGame a => a.Wakes + a.Fidgets + a.Dozes,
            CollectGame c => c.Count,
            _ => 0,
        };
        if (n == judgedCount) return;
        judgedCount = n;
        Judge j = Game switch
        {
            PowerGame p => p.Last ?? Judge.Miss,
            RhythmGame r => r.Last ?? Judge.Miss,
            AwakeGame a => a.Last ?? Judge.Miss,
            _ => Judge.Good,
        };
        Judged?.Invoke(j);
    }

    /// <summary>Core 등급 → 시즌 모드 등급 (BAD 는 Miss)</summary>
    public static SeasonGrade ToSeason(Grade g) => g switch
    {
        Grade.Perfect => SeasonGrade.Perfect,
        Grade.Great => SeasonGrade.Great,
        Grade.Good => SeasonGrade.Good,
        _ => SeasonGrade.Miss,
    };

    static int Count(Judge?[] js)
    {
        int n = 0;
        foreach (var j in js) if (j != null) n++;
        return n;
    }

    // ---------------- 자동 플레이 (데모) ----------------
    void AutoPlay()
    {
        switch (Game)
        {
            case PowerGame p:
                if (p.Pause > 0) break;
                if (!p.Holding) Game.Press("space");
                else if (p.Power >= p.Center - 0.01f) Game.Release("space");
                break;
            case AwakeGame a:
                if (a.Sleepy >= 0.66f) Game.Press("space");
                break;
            case RhythmGame r:
                for (int i = 0; i < RhythmGame.NOTES; i++)
                    if (r.Judged[i] == null && Math.Abs(r.Notes[i] - r.Time) < 0.03) Game.Press(new[] { "left", "down", "right" }[r.Lanes[i]]);
                break;
            case CollectGame c:
                int best = -1;
                float bd = 1e9f;
                for (int i = 0; i < CollectGame.COUNT; i++)
                {
                    if (c.Items[i].Got) continue;
                    float d = (float)(Math.Abs(c.Items[i].X - c.X) + Math.Abs(c.Items[i].Z - c.Z));
                    if (d < bd) { bd = d; best = i; }
                }
                foreach (var k in new[] { "left", "right", "up", "down" }) Game.Release(k);
                if (best < 0) break;
                float dx = (float)(c.Items[best].X - c.X), dz = (float)(c.Items[best].Z - c.Z);
                if (Mathf.Abs(dx) > 0.2f) Game.Press(dx > 0 ? "right" : "left");
                if (Mathf.Abs(dz) > 0.2f) Game.Press(dz > 0 ? "down" : "up"); // Core 는 웹처럼 up = -z
                break;
        }
    }

    // ---------------- 소품 만들기 ----------------
    Material Mat(Color c, float emission = 0)
    {
        var m = new Material(template);
        m.SetColor("_BaseColor", c);
        mats.Add(m);
        if (emission > 0)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * emission);
        }
        else m.DisableKeyword("_EMISSION");
        return m;
    }

    Transform Prim(PrimitiveType type, string name, Vector3 local, Vector3 size, Color c, float emission = 0, Transform parent = null)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Destroy(go.GetComponent<Collider>());
        var t = go.transform;
        t.SetParent(parent ? parent : set, false);
        t.localPosition = local;
        t.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = Mat(c, emission);
        return t;
    }
    Transform Box(string n, Vector3 p, Vector3 s, Color c, float e = 0, Transform parent = null) => Prim(PrimitiveType.Cube, n, p, s, c, e, parent);
    Transform Cyl(string n, Vector3 p, Vector3 s, Color c, float e = 0, Transform parent = null) => Prim(PrimitiveType.Cylinder, n, p, s, c, e, parent);
    Transform Ball(string n, Vector3 p, float d, Color c, float e = 0, Transform parent = null) => Prim(PrimitiveType.Sphere, n, p, Vector3.one * d, c, e, parent);

    void Light(Vector3 local, Color c, float intensity, float range)
    {
        var go = new GameObject("Activity Light");
        go.transform.SetParent(set, false);
        go.transform.localPosition = local;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = c;
        l.intensity = intensity;
        l.range = range;
    }

    /// <summary>튀어 오르는 작은 빛 조각 (성공 효과)</summary>
    void Pop(Vector3 world, Color c, int count = 6)
    {
        for (int i = 0; i < count; i++)
        {
            var t = Prim(PrimitiveType.Cube, "Pop", Vector3.zero, Vector3.one * 0.12f, c, 3f, null);
            t.SetParent(null);
            t.position = world;
            var v = new Vector3(UnityEngine.Random.Range(-1.5f, 1.5f), UnityEngine.Random.Range(2f, 3.5f), UnityEngine.Random.Range(-1.5f, 1.5f));
            pops.Add((t, v, 0.9f));
        }
    }

    void UpdatePops(float dt)
    {
        for (int i = pops.Count - 1; i >= 0; i--)
        {
            var (t, v, life) = pops[i];
            life -= dt;
            if (life <= 0 || !t) { if (t) Destroy(t.gameObject); pops.RemoveAt(i); continue; }
            v.y -= 6f * dt;
            t.position += v * dt;
            t.localScale = Vector3.one * 0.12f * Mathf.Clamp01(life * 1.6f);
            t.Rotate(300 * dt, 200 * dt, 0);
            pops[i] = (t, v, life);
        }
    }

    Vector3 W(Vector3 local) => set.position + local;

    // ---------------- 장면들 ----------------
    interface IScene
    {
        Vector3 CamPos { get; }
        Vector3 CamLook { get; }
        void Tick(float dt);
    }

    /// <summary>자세가 적용된 다음 프레임 끝에 할 일 (손에 든 물건 맞추기)</summary>
    interface ILate
    {
        void Late();
    }

    /// <summary>두 손으로 center 의 물건(반지름 half)을 양옆에서 잡는다</summary>
    void Grip(Vector3 center, float half)
    {
        var side = player.SideL;
        player.SetReach(true, center + side * half);
        player.SetReach(false, center - side * half);
    }

    /// <summary>
    /// 농구 슛: 코트 오른쪽 골대를 향해 선다. 기다릴 땐 오른손 드리블, Space 를 누르면 두 손으로 공을 이마 위로 올리고
    /// 무릎을 굽힌다. 떼면 팔을 뻗어 손에서 공이 떠나고, 림 → 바닥 → 다시 두 손으로 받는다.
    /// </summary>
    class Basketball : IScene, ILate
    {
        readonly ActivityGame a;
        readonly PowerGame g;
        readonly Transform ball;
        readonly Vector3 rim, playerPos, fwd = Vector3.right;
        const float R = 0.12f, PUSH = 0.15f, FLY = 0.7f, AFTER = 0.35f;
        int round;
        float ts = -1, holdT, dribble;
        bool inHands, landed;
        Vector3 from, to, bounce, floorPos;
        public Vector3 CamPos => a.W(new Vector3(0.6f, 2.1f, -3.2f));
        public Vector3 CamLook => a.W(new Vector3(5.6f, 2.2f, 0.2f));

        public Basketball(ActivityGame a, PowerGame g)
        {
            this.a = a;
            this.g = g;
            rim = a.W(new Vector3(7.22f, 3.05f, 0)); // 정식 림 높이 3.05 m
            playerPos = a.W(new Vector3(3.4f, 0, 0));
            a.player.Teleport(playerPos);
            a.player.transform.rotation = Quaternion.Euler(0, 90, 0);
            ball = a.Ball("Basketball", Vector3.zero, R * 2, Palette.Hex(0xE8662A), 0.15f);
            ball.position = playerPos + fwd * 0.35f + Vector3.up * R;
        }

        public void Tick(float dt)
        {
            if (g.Round != round)
            {
                round = g.Round;
                ts = 0;
                landed = false;
                var shot = g.Shot.Value;
                if (shot.Judge != Judge.Miss) { to = rim + Vector3.up * 0.05f; bounce = new Vector3(-0.5f, -0.6f, 0); }
                else if (shot.Short) { to = rim + new Vector3(-0.25f, 0, 0); bounce = new Vector3(-1.6f, -0.2f, 0.4f); }
                else { to = rim + new Vector3(0.28f, 0.5f, 0.1f); bounce = new Vector3(-1.4f, -0.4f, -0.6f); }
            }
            float charge = g.Holding ? (float)g.Power : 0;
            holdT = g.Holding ? holdT + dt : 0;
            Vector3 chest = playerPos + fwd * 0.32f + Vector3.up * 1.08f;
            Vector3 setPoint = playerPos + fwd * 0.2f + Vector3.up * 1.9f;
            inHands = false;
            ActPose pose;
            Vector3? grip = null;
            Vector3? dribbleHand = null;
            if (ts >= 0)
            {
                ts += dt;
                if (ts < PUSH)
                {
                    // 무릎을 펴며 두 손으로 공을 머리 위로 밀어 올린다
                    float e = ts / PUSH;
                    inHands = true;
                    grip = setPoint + Vector3.up * 0.3f * e + fwd * 0.15f * e;
                    pose = new ActPose { bodyY = 0.05f * e, headX = -0.35f };
                }
                else if (ts < PUSH + FLY)
                {
                    float f = (ts - PUSH) / FLY;
                    ball.position = Vector3.Lerp(from, to, f) + Vector3.up * Mathf.Sin(f * Mathf.PI) * 1.1f;
                    ball.Rotate(-700 * dt, 0, 0, Space.Self);
                    pose = new ActPose { armL = -2.8f, armR = -2.8f, armLz = -0.12f, armRz = -0.12f, headX = -0.4f };
                }
                else if (ts < PUSH + FLY + AFTER)
                {
                    float t = ts - PUSH - FLY;
                    if (!landed)
                    {
                        landed = true;
                        if (g.Last != Judge.Miss)
                        {
                            Sfx.I?.Play("swish");
                            a.Pop(rim, g.Last == Judge.Perfect ? Palette.Hazard : Palette.Sodium, g.Last == Judge.Perfect ? 10 : 6);
                        }
                    }
                    var p = to + bounce * t + Vector3.down * 4.9f * t * t;
                    if (p.y < R) p.y = R;
                    ball.position = floorPos = p;
                    ball.Rotate(-400 * dt, 0, 0, Space.Self);
                    pose = new ActPose { armL = -0.3f, armR = g.Last == Judge.Miss ? -0.3f : -2.9f, armRz = 0.3f, headX = -0.2f };
                }
                else
                {
                    // 굴러 온 공을 두 손으로 받는다
                    float u = Mathf.Min(1, (ts - PUSH - FLY - AFTER) / 0.3f);
                    ball.position = Vector3.Lerp(floorPos, chest, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 0.5f;
                    grip = Vector3.Lerp(chest, ball.position, 1 - u);
                    pose = new ActPose { lean = 0.1f, headX = 0.1f };
                    if (u >= 1) inHands = true;
                }
                if (g.Pause <= 0 && ts > PUSH) ts = -1;
            }
            else if (g.Holding)
            {
                // Space 를 누르는 동안: 공을 가슴에서 이마 위로 올리고 무릎을 굽힌다
                float e = Mathf.SmoothStep(0, 1, Mathf.Min(1, holdT / 0.3f));
                inHands = true;
                grip = Vector3.Lerp(chest, setPoint, e);
                pose = new ActPose { bodyY = -0.1f * charge, headX = -0.3f, lean = 0.05f, legL = -0.25f * charge, legR = -0.25f * charge };
            }
            else
            {
                // 기다리는 동안 오른손으로 드리블: 손바닥이 공 위를 누른다
                dribble += dt * 6.5f;
                float u = Mathf.Abs(Mathf.Cos(dribble));
                Vector3 spot = playerPos + fwd * 0.35f - a.player.SideL * 0.22f;
                float handY = 0.95f;
                ball.position = new Vector3(spot.x, R + (handY - R * 2) * u, spot.z);
                ball.Rotate(300 * dt, 0, 0, Space.Self);
                var palm = ball.position + Vector3.up * (R + 0.01f);
                palm.y = Mathf.Max(palm.y, handY - 0.08f);
                dribbleHand = palm;
                pose = new ActPose { armL = -0.35f, armLz = 0.15f, bodyY = -0.04f, headX = 0.15f, lean = 0.08f };
            }
            a.player.SetPose(pose);
            if (grip is Vector3 gp) a.Grip(gp, R + 0.04f);
            if (dribbleHand is Vector3 dh) a.player.SetReach(false, dh);
        }

        public void Late()
        {
            if (!inHands) return;
            // 공은 늘 두 손 사이에 있다 (떠 있는 게 아니라 쥐고 있다)
            ball.position = (a.player.Hand(true) + a.player.Hand(false)) * 0.5f + fwd * 0.04f;
            from = ball.position; // 손을 떠나는 자리
        }
    }

    /// <summary>야간 자율학습: 도서관 앞 책상. 졸음이 차오르면 고개가 떨어지고, Space 로 볼을 치며 깨어난다</summary>
    class NightStudy : IScene
    {
        readonly ActivityGame a;
        readonly AwakeGame g;
        readonly Transform zz, pageL, pageR;
        int wakes, page;
        float slap, turn = 1;
        // 옆 앞에서: 졸린 얼굴과 책상이 함께 보이게
        public Vector3 CamPos => a.W(new Vector3(1.9f, 1.55f, 0.15f));
        public Vector3 CamLook => a.W(new Vector3(0, 0.95f, 0.3f));

        public NightStudy(ActivityGame a, AwakeGame g)
        {
            this.a = a;
            this.g = g;
            a.player.Teleport(a.W(Vector3.zero));
            a.player.transform.rotation = Quaternion.identity; // 도서관(+z) 쪽 책상을 본다
            var wood = Palette.Hex(0x8A6A4A);
            var metal = Palette.Hex(0x2A2F37);
            // 의자: 앉은 엉덩이 높이(0.46)
            a.Box("Seat", new Vector3(0, 0.43f, -0.05f), new Vector3(0.6f, 0.06f, 0.55f), Palette.Hex(0x5A3E2B));
            a.Box("Chair Back", new Vector3(0, 0.8f, -0.33f), new Vector3(0.6f, 0.7f, 0.06f), Palette.Hex(0x5A3E2B));
            foreach (var x in new[] { -0.26f, 0.26f }) foreach (var z in new[] { -0.28f, 0.18f }) a.Box("Chair Leg", new Vector3(x, 0.2f, z), new Vector3(0.05f, 0.4f, 0.05f), metal);
            // 책상: 팔을 앞으로 뻗은 손 높이
            a.Box("Desk", new Vector3(0, 0.76f, 0.6f), new Vector3(1.3f, 0.06f, 0.75f), wood);
            foreach (var x in new[] { -0.6f, 0.6f }) foreach (var z in new[] { 0.3f, 0.9f }) a.Box("Desk Leg", new Vector3(x, 0.37f, z), new Vector3(0.06f, 0.74f, 0.06f), metal);
            a.Box("Book Cover", new Vector3(0, 0.8f, 0.5f), new Vector3(0.62f, 0.02f, 0.42f), Palette.Court);
            pageL = a.Box("Page L", new Vector3(-0.15f, 0.815f, 0.5f), new Vector3(0.28f, 0.015f, 0.38f), Palette.Hex(0xFFFAF0));
            pageR = a.Box("Page R", new Vector3(0.15f, 0.815f, 0.5f), new Vector3(0.28f, 0.015f, 0.38f), Palette.Hex(0xFFFAF0));
            a.Cyl("Lamp Base", new Vector3(-0.5f, 0.8f, 0.8f), new Vector3(0.18f, 0.02f, 0.18f), metal);
            a.Cyl("Lamp Pole", new Vector3(-0.5f, 1.02f, 0.8f), new Vector3(0.03f, 0.22f, 0.03f), metal);
            a.Cyl("Lamp Shade", new Vector3(-0.42f, 1.24f, 0.7f), new Vector3(0.2f, 0.07f, 0.2f), Palette.Hazard, 1.2f);
            a.Light(new Vector3(-0.3f, 1.2f, 0.55f), Palette.Hex(0xFFD8A0), 1.6f, 2.6f);
            zz = new GameObject("Zzz").transform;
            zz.SetParent(a.set, false);
            var tm = zz.gameObject.AddComponent<TextMesh>();
            tm.text = "Z z z";
            tm.font = Resources.Load<Font>("Fonts/BlackHanSans");
            zz.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
            tm.characterSize = 0.06f;
            tm.fontSize = 64;
            tm.color = Palette.Chalk;
            tm.anchor = TextAnchor.MiddleCenter;
            zz.gameObject.SetActive(false);
        }

        public void Tick(float dt)
        {
            if (g.Wakes != wakes)
            {
                wakes = g.Wakes;
                slap = 1;
                a.Pop(a.W(new Vector3(0, 2.0f, 0)), Palette.Hazard, 4);
            }
            slap = Mathf.Max(0, slap - dt * 2.5f);
            int p = Mathf.FloorToInt((float)g.Pages * 5);
            if (p != page && g.Doze <= 0)
            {
                page = p;
                turn = 0; // 오른손이 책장을 집어 왼쪽으로 넘긴다
            }
            if (turn < 1)
            {
                turn = Mathf.Min(1, turn + dt * 2.5f);
                pageR.localRotation = Quaternion.Euler(0, 0, 180 * Mathf.Sin(turn * Mathf.PI) * 0.6f);
            }
            float sleepy = g.Doze > 0 ? 1 : (float)g.Sleepy;
            zz.gameObject.SetActive(g.Doze > 0);
            zz.position = a.W(new Vector3(0.3f, 1.65f + Mathf.Sin((float)g.Time * 3) * 0.06f, 0));
            zz.rotation = Quaternion.LookRotation(zz.position - a.rig.transform.position);
            a.player.SetPose(new ActPose { chair = 1, headX = 0.25f + sleepy * 0.75f, lean = 0.08f + sleepy * 0.3f });
            // 왼손은 왼쪽 책장을 누르고, 오른손은 오른쪽 책장 → 넘기기 → 졸리면 볼을 친다
            a.player.SetReach(true, a.W(new Vector3(-0.15f, 0.84f, 0.42f)));
            Vector3 right = a.W(new Vector3(0.18f - turn * (turn < 1 ? 0.3f : 0), 0.84f + Mathf.Sin(turn * Mathf.PI) * 0.12f, 0.42f));
            if (slap > 0)
            {
                Vector3 cheek = a.player.Mouth - a.player.SideL * 0.24f;
                right = Vector3.Lerp(right, cheek, Mathf.Min(1, Mathf.Sin(slap * Mathf.PI) * 1.6f));
            }
            a.player.SetReach(false, right);
        }
    }

    /// <summary>스트리트 댄스: 그래피티 벽 앞. 화살표 세 줄이 머리 위 판정선으로 내려오고, 맞추면 그 방향 춤 동작</summary>
    class Dance : IScene
    {
        readonly ActivityGame a;
        readonly RhythmGame g;
        readonly Transform[] notes;
        readonly Transform[] rings = new Transform[3];
        readonly Transform floor;
        readonly float[] move = new float[3];
        readonly Vector3[] hits = new Vector3[3];
        static readonly Color[] LaneColor = { Palette.Court, Palette.Sense, Palette.Sodium };
        const float DIST = 1.6f;
        int judged;
        public Vector3 CamPos => a.W(new Vector3(0, 1.9f, -6.4f));
        public Vector3 CamLook => a.W(new Vector3(0, 1.9f, 0));

        public Dance(ActivityGame a, RhythmGame g)
        {
            this.a = a;
            this.g = g;
            a.player.Teleport(a.W(Vector3.zero));
            a.player.transform.rotation = Quaternion.Euler(0, 180, 0); // 카메라(-z)를 본다
            floor = a.Cyl("Dance Floor", new Vector3(0, 0.03f, 0), new Vector3(3.2f, 0.01f, 3.2f), Palette.Sense, 0.4f);
            a.Light(new Vector3(0, 2.8f, -2.0f), Palette.Hex(0xFFD8F0), 3.5f, 8f); // 무대 조명 (밤에도 춤이 보이게)
            for (int i = 0; i < 3; i++)
            {
                // 카메라가 +z 를 보므로 화면 왼쪽 = -x
                hits[i] = new Vector3((i - 1) * 0.9f, 2.35f, -0.4f);
                var r = a.Cyl("Hit Ring " + i, hits[i], new Vector3(0.5f, 0.015f, 0.5f), LaneColor[i], 0.8f);
                r.localRotation = Quaternion.Euler(90, 0, 0);
                rings[i] = r;
            }
            notes = new Transform[RhythmGame.NOTES];
            for (int i = 0; i < RhythmGame.NOTES; i++)
            {
                var n = a.Box("Note " + i, Vector3.zero, new Vector3(0.36f, 0.36f, 0.08f), LaneColor[g.Lanes[i]], 2f);
                n.gameObject.SetActive(false);
                notes[i] = n;
            }
        }

        public void Tick(float dt)
        {
            for (int i = 0; i < RhythmGame.NOTES; i++)
            {
                float left = (float)(g.Notes[i] - g.Time);
                bool show = g.Judged[i] == null && left < RhythmGame.LEAD + 0.1f && left > -0.25f;
                notes[i].gameObject.SetActive(show);
                if (show)
                {
                    notes[i].localPosition = hits[g.Lanes[i]] + Vector3.up * (float)(left / RhythmGame.LEAD * DIST);
                    notes[i].localRotation = Quaternion.Euler(0, 0, 45); // 다이아몬드 화살표
                }
            }
            int n = Count(g.Judged);
            if (n != judged)
            {
                judged = n;
                if (g.Last != Judge.Miss)
                {
                    move[g.LastLane] = 1;
                    if (g.Last == Judge.Perfect) a.Pop(a.W(hits[g.LastLane]), LaneColor[g.LastLane], 5);
                }
            }
            for (int i = 0; i < 3; i++)
            {
                move[i] = Mathf.Max(0, move[i] - dt * 2.5f);
                rings[i].localScale = new Vector3(0.5f, 0.015f, 0.5f) * (1 + move[i] * 0.5f);
            }
            floor.GetComponent<Renderer>().sharedMaterial.SetColor("_EmissionColor", Palette.Sense * (0.4f + Mathf.Max(move[0], Mathf.Max(move[1], move[2])) * 1.6f));
            float beat = Mathf.Sin((float)g.Time * 7) * 0.5f + 0.5f;
            // 주인공이 카메라를 보므로 화면 왼쪽 줄 = 주인공의 오른팔(armR)
            a.player.SetPose(new ActPose
            {
                armR = -0.4f - move[0] * 2.0f - move[1] * 0.6f,
                armL = -0.4f - move[2] * 2.0f - move[1] * 0.6f,
                armRz = 0.2f + move[0] * 1.3f,
                armLz = 0.2f + move[2] * 1.3f,
                bodyY = -move[1] * 0.18f + beat * 0.03f,
                legR = move[0] * -0.4f - move[1] * 0.3f,
                legL = move[2] * -0.4f + move[1] * 0.3f,
                headY = (move[2] - move[0]) * 0.4f,
                lean = move[1] * 0.15f,
            });
        }
    }

    /// <summary>봉사활동: 왼손에 봉투, 오른손에 집게. 허리를 숙여 집게 끝으로 쓰레기를 집어 봉투에 넣는다</summary>
    class Volunteer : IScene, ILate
    {
        readonly ActivityGame a;
        readonly CollectGame g;
        readonly Transform[] trash = new Transform[CollectGame.COUNT];
        readonly bool[] got = new bool[CollectGame.COUNT];
        readonly Vector3 center;
        readonly Transform tongs;
        const float TONG = 0.45f;
        float px, pz, pickT;
        int pick = -1;
        // Core 좌표는 웹처럼 up = -z 라서 Unity 에 놓을 때 z 를 뒤집는다
        float UX => (float)g.X;
        float UZ => -(float)g.Z;
        public Vector3 CamPos => center + new Vector3(UX * 0.8f, 6.2f, UZ * 0.8f - 5.4f);
        public Vector3 CamLook => center + new Vector3(UX * 0.85f, 0.4f, UZ * 0.85f);

        public Volunteer(ActivityGame a, CollectGame g)
        {
            this.a = a;
            this.g = g;
            center = a.W(new Vector3(0, 0, -3.5f)); // 무대(앞쪽 +z)에서 떨어진 광장
            a.player.Teleport(center);
            a.player.transform.rotation = Quaternion.identity;
            Color[] cols = { Palette.Strength, Palette.Chalk, Palette.Hex(0x8A93A0) };
            for (int i = 0; i < CollectGame.COUNT; i++)
            {
                var t = new GameObject("Trash " + i).transform;
                t.SetParent(a.set, false);
                t.position = center + new Vector3((float)g.Items[i].X, 0, -(float)g.Items[i].Z);
                if (i % 3 == 0) a.Cyl("Can", new Vector3(0, 0.06f, 0), new Vector3(0.08f, 0.06f, 0.08f), cols[0], 0, t).localRotation = Quaternion.Euler(0, 0, 90);
                else if (i % 3 == 1) a.Box("Box", new Vector3(0, 0.05f, 0), new Vector3(0.16f, 0.1f, 0.12f), cols[1], 0, t);
                else a.Ball("Paper", new Vector3(0, 0.07f, 0), 0.13f, cols[2], 0, t);
                a.Cyl("Ring", new Vector3(0, 0.02f, 0), new Vector3(0.5f, 0.005f, 0.5f), Palette.Hazard, 1.5f, t).name = "Ring";
                trash[i] = t;
            }
            // 봉투(왼손)와 집게(오른손): 팔에 붙어 함께 움직인다
            var bag = new GameObject("Bag").transform;
            a.Box("Bag Body", new Vector3(0, -0.13f, 0), new Vector3(0.2f, 0.24f, 0.14f), Palette.Social, 0.2f, bag);
            a.HoldInHand(true, bag);
            tongs = new GameObject("Tongs").transform;
            a.Box("Tong A", new Vector3(-0.012f, -TONG / 2, 0), new Vector3(0.015f, TONG, 0.02f), Palette.Hex(0x8A909C), 0, tongs);
            a.Box("Tong B", new Vector3(0.012f, -TONG / 2, 0), new Vector3(0.015f, TONG, 0.02f), Palette.Hex(0x8A909C), 0, tongs);
            a.HoldInHand(false, tongs);
        }

        Vector3 TongTip => tongs.TransformPoint(0, -TONG, 0);

        public void Tick(float dt)
        {
            float dx = UX - px, dz = UZ - pz;
            bool moving = dx * dx + dz * dz > 1e-6f;
            if (moving && pick < 0)
            {
                var look = Quaternion.LookRotation(new Vector3(dx, 0, dz));
                a.player.transform.rotation = Quaternion.Slerp(a.player.transform.rotation, look, dt * 12);
            }
            px = UX;
            pz = UZ;
            a.player.Teleport(center + new Vector3(UX, 0, UZ));
            for (int i = 0; i < CollectGame.COUNT; i++)
            {
                if (g.Items[i].Got && !got[i])
                {
                    got[i] = true;
                    if (pick >= 0) trash[pick].gameObject.SetActive(false); // 앞의 것은 바로 봉투로
                    pick = i;
                    pickT = 0;
                    trash[i].Find("Ring").gameObject.SetActive(false);
                }
                if (!got[i]) trash[i].Rotate(0, 60 * dt, 0);
            }
            if (pick >= 0)
            {
                pickT += dt / 0.55f;
                // 허리를 숙여 집게 끝을 쓰레기에 대고 → 들어 올려 → 봉투에 넣는다
                float down = Mathf.Sin(Mathf.Min(1, pickT) * Mathf.PI);
                a.player.SetPose(new ActPose { lean = 0.5f * down, bodyY = -0.06f * down, armL = -0.3f, armLz = 0.2f, headX = 0.35f * down });
                Vector3 target = pickT < 0.5f
                    ? trash[pick].position + Vector3.up * (TONG + 0.35f)
                    : a.player.Hand(true) + Vector3.up * (TONG + 0.1f);
                a.player.SetReach(false, target);
                if (pickT >= 1)
                {
                    a.Pop(a.player.Hand(true) + Vector3.up * 0.2f, Palette.Social, 5);
                    trash[pick].gameObject.SetActive(false);
                    pick = -1;
                }
            }
            else a.player.Walk(moving ? 0.6f : 0);
        }

        public void Late()
        {
            // 집게 끝에 쓰레기가 물려 따라온다
            if (pick >= 0 && pickT >= 0.45f) trash[pick].position = TongTip + Vector3.down * 0.06f;
        }
    }
}
