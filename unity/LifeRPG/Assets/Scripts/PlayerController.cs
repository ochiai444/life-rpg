// 블록 캐릭터 이동 (프로젝트 공용 Input Actions 의 Player/Move · Sprint · Interact 사용)
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    public float walkSpeed = 5.5f;
    public float runSpeed = 9f;
    public float turnSpeed = 14f;
    public Transform body;
    public Transform legL, legR, armL, armR;
    [Header("몸 치수 (고등학생, 웹판과 같다)")]
    public float hip = 0.72f;     // 다리 길이 = 엉덩이 높이
    public float neck = 1.23f;    // 목 높이
    public float armLength = 0.53f;
    [Tooltip("본편 고등학생 피규어. 켜져 있으면 블록 몸 대신 이 Animator 로 움직인다 (시즌 모드는 비워 둔다)")]
    public HeroRig hero;
    [Tooltip("본편: 시기 x 남/여 피규어 몸 전부 (이름 hero-{시기}-{boy|girl}). LifeGame 이 하나만 켜서 hero 에 넣는다")]
    public HeroRig[] heroes;
    bool HeroOn => hero && hero.isActiveAndEnabled && hero.animator;

    CharacterController cc;
    Transform upper, head;   // 허리 위(기울이기)와 목(끄덕이기) 관절. 실행 중에 만든다
    ActPose? pose;           // 미니게임이 정한 자세 (null 이면 걷기 애니메이션)
    Vector3? reachL, reachR; // 손을 뻗을 곳 (월드). 자세보다 나중에 적용
    float walkOverride = -1; // 미니게임이 직접 정하는 걷기 세기
    InputAction move, sprint, interact;
    Vector3 velocity;
    float phase, vy;

    public Station Nearby { get; private set; }
    /// <summary>데모 녹화 등에서 입력 대신 쓰는 이동값 (null 이면 키보드)</summary>
    public Vector2? AutoMove { get; set; }
    /// <summary>데모 녹화 · 캡처에서 Shift 대신 달리기</summary>
    public bool AutoSprint { get; set; }
    public bool Locked => ActivityGame.I != null && ActivityGame.I.Open;
    /// <summary>본편(Life 씬): 움직여도 되는지 (null 이면 시즌 모드 규칙)</summary>
    public static System.Func<bool> MoveGate;
    /// <summary>본편(Life 씬): E 키를 눌렀을 때 (null 이면 시즌 모드의 훈련 스팟)</summary>
    public static System.Action UseOverride;
    /// <summary>본편(Life 씬): 이 Transform 의 수평 방향을 기준으로 움직인다 (null 이면 화면 고정 방향, 시즌 모드)</summary>
    public static Transform MoveFrame;
    /// <summary>본편 2인칭: 카메라가 앞에서 마주 보므로 A · D 를 뒤집어 화면 왼쪽 · 오른쪽에 맞춘다 (AutoMove 는 그대로)</summary>
    public static bool MirrorSide;
    /// <summary>지금 수평 속도 (카메라의 걷기 흔들림 · 2인칭 몸 방향)</summary>
    public Vector3 Velocity => velocity;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        if (!body) return;
        // 허리(0.8) 위를 한 덩어리로, 머리를 목(1.5) 관절로 묶는다: 앉기·기울이기·끄덕이기용
        upper = new GameObject("Upper").transform;
        upper.SetParent(body, false);
        upper.localPosition = new Vector3(0, hip, 0);
        head = new GameObject("Neck").transform;
        head.SetParent(upper, false);
        head.localPosition = new Vector3(0, neck - hip, 0);
        var kids = new System.Collections.Generic.List<Transform>();
        foreach (Transform c in body) kids.Add(c);
        foreach (var c in kids)
        {
            if (c == upper || c == legL || c == legR) continue;
            bool isHead = c.name is "Head" or "Hair" or "Headband" or "Eye L" or "Eye R";
            c.SetParent(isHead ? head : upper, true);
        }
    }

    /// <summary>미니게임 자세 (매 프레임 불러도 된다)</summary>
    public void SetPose(ActPose p) { pose = p; walkOverride = -1; reachL = reachR = null; }
    /// <summary>손(왼쪽=armL)을 world 의 한 점으로 뻗는다 (SetPose 다음에 부른다)</summary>
    public void SetReach(bool left, Vector3 world) { if (left) reachL = world; else reachR = world; }
    /// <summary>미니게임 중 걷기 (0~1)</summary>
    public void Walk(float amount) { pose = null; walkOverride = amount; reachL = reachR = null; }
    public void ClearPose() { pose = null; walkOverride = -1; reachL = reachR = null; }
    /// <summary>팔 길이 (어깨 → 손): 피규어면 그 몸의 치수</summary>
    public float ArmLength => HeroOn ? hero.armLength : armLength;
    /// <summary>손에 물건을 쥐여 줄 뼈와 그 안의 자리</summary>
    public Transform HandBone(bool left) => HeroOn ? (left ? hero.handL : hero.handR) : (left ? armL : armR);
    public Vector3 HandLocal => HeroOn ? hero.handOffset : new Vector3(0, -armLength * 0.92f, 0.03f);
    /// <summary>손바닥 위치 (월드)</summary>
    public Vector3 Hand(bool left) => HeroOn ? (left ? hero.handL : hero.handR).TransformPoint(hero.handOffset) : (left ? armL : armR).TransformPoint(0, -armLength * 0.92f, 0);
    /// <summary>손의 방향 (팔이 뻗은 쪽, 월드)</summary>
    public Vector3 HandDir(bool left) => -(left ? armL : armR).up;
    /// <summary>왼손(armL) 쪽 옆 방향 (월드)</summary>
    public Vector3 SideL => transform.rotation * Vector3.left;
    /// <summary>입 위치 (월드): 목 위 얼굴 앞</summary>
    public Vector3 Mouth => HeroOn ? hero.head.TransformPoint(hero.mouth) : head ? head.TransformPoint(0, 0.13f, 0.21f) : transform.position + Vector3.up * 1.35f;

    void OnEnable()
    {
        move = InputSystem.actions.FindAction("Player/Move");
        sprint = InputSystem.actions.FindAction("Player/Sprint");
        interact = InputSystem.actions.FindAction("Player/Interact");
        interact.started += OnInteract;
    }

    void OnDisable()
    {
        if (interact != null) interact.started -= OnInteract;
    }

    void OnInteract(InputAction.CallbackContext _) => Use();

    /// <summary>가까운 스팟 사용 (키 E, 또는 스크립트에서 호출)</summary>
    public void Use()
    {
        if (UseOverride != null) { UseOverride(); return; }
        var g = GameLoop.I;
        if (g == null || g.State != RunState.Running || Locked || Nearby == null) return;
        if (Nearby.stat == SeasonStat.Rest) { Sfx.I?.Play("rest"); g.Rest(); return; }
        ActivityGame.I.Begin(Nearby);
    }

    void Update()
    {
        var g = GameLoop.I;
        bool canMove = MoveGate != null ? MoveGate() : g != null && g.State == RunState.Running && !Locked;
        Vector2 m = canMove ? (AutoMove ?? move.ReadValue<Vector2>()) : Vector2.zero;
        if (MirrorSide && AutoMove == null) m.x = -m.x;
        Vector3 dir = new Vector3(m.x, 0, m.y);
        if (MoveFrame) dir = Quaternion.Euler(0, MoveFrame.eulerAngles.y, 0) * dir;
        if (dir.sqrMagnitude > 1) dir.Normalize();
        float speed = AutoSprint || sprint.IsPressed() ? runSpeed : walkSpeed;
        // 가속·감속을 부드럽게 (멈출 때 미끄러지지 않게 감속이 더 빠름)
        Vector3 target = dir * speed;
        float k = target.sqrMagnitude > velocity.sqrMagnitude ? 12f : 18f;
        velocity = Vector3.MoveTowards(velocity, target, k * speed * Time.deltaTime);
        vy = cc.isGrounded ? -1f : vy - 25f * Time.deltaTime;
        cc.Move((velocity + Vector3.up * vy) * Time.deltaTime);

        if (velocity.sqrMagnitude > 0.05f)
        {
            var look = Quaternion.LookRotation(new Vector3(velocity.x, 0, velocity.z));
            transform.rotation = Quaternion.Slerp(transform.rotation, look, turnSpeed * Time.deltaTime);
        }
        if (HeroOn) hero.animator.SetFloat(HeroRig.Speed, velocity.magnitude, 0.08f, Time.deltaTime);
        else if (pose is ActPose p) ApplyPose(p);
        else Animate(walkOverride >= 0 ? walkOverride : velocity.magnitude / runSpeed);
        FindNearby();
    }

    void Animate(float amount)
    {
        phase += Time.deltaTime * (6f + amount * 10f);
        float swing = Mathf.Sin(phase) * 45f * Mathf.Clamp01(amount * 2.2f);
        if (legL) legL.localRotation = Quaternion.Euler(swing, 0, 0);
        if (legR) legR.localRotation = Quaternion.Euler(-swing, 0, 0);
        if (armL) armL.localRotation = Quaternion.Euler(-swing * 0.8f, 0, 0);
        if (armR) armR.localRotation = Quaternion.Euler(swing * 0.8f, 0, 0);
        if (upper) upper.localRotation = Quaternion.identity;
        if (head) head.localRotation = Quaternion.identity;
        if (body)
        {
            float bob = Mathf.Abs(Mathf.Sin(phase)) * 0.08f * Mathf.Clamp01(amount * 2.2f);
            float idle = Mathf.Sin(Time.time * 2f) * 0.015f;
            body.localPosition = new Vector3(0, bob + idle, 0);
        }
    }

    void ApplyPose(ActPose p)
    {
        const float D = Mathf.Rad2Deg;
        // 블록 팔다리는 아래로 매달려 있다: X 가 음수면 앞으로 든다. armLz/armRz 는 바깥으로 벌리기
        float sit = p.chair * -90f;
        if (legL) legL.localRotation = Quaternion.Euler(sit + p.legL * D, 0, 0);
        if (legR) legR.localRotation = Quaternion.Euler(sit + p.legR * D, 0, 0);
        if (armL) armL.localRotation = Quaternion.Euler(p.armL * D, 0, -p.armLz * D);
        if (armR) armR.localRotation = Quaternion.Euler(p.armR * D, 0, p.armRz * D);
        if (upper) upper.localRotation = Quaternion.Euler(p.lean * D, 0, 0);
        if (head) head.localRotation = Quaternion.Euler(p.headX * D, p.headY * D, 0);
        // 의자에 앉으면 엉덩이가 무릎 높이(다리의 62%)로
        if (body) body.localPosition = new Vector3(0, p.bodyY - p.chair * hip * 0.38f, 0);
        if (reachL is Vector3 l) Aim(armL, l);
        if (reachR is Vector3 r) Aim(armR, r);
    }

    /// <summary>
    /// 블록 팔은 (0,-1,0) 으로 매달려 있다. Euler(x,0,z) 는 Z→X 순서라 방향 = (sin z, -cos z·cos x, -cos z·sin x).
    /// 거꾸로 풀어서 팔이 target 을 가리키게 한다 (팔꿈치가 없으니 길이는 그대로).
    /// </summary>
    void Aim(Transform arm, Vector3 target)
    {
        if (!arm) return;
        Vector3 d = arm.parent.InverseTransformDirection(target - arm.position);
        if (d.sqrMagnitude < 1e-6f) return;
        d.Normalize();
        float z = Mathf.Asin(Mathf.Clamp(d.x, -1, 1));
        float x = Mathf.Atan2(-d.z, -d.y);
        arm.localRotation = Quaternion.Euler(x * Mathf.Rad2Deg, 0, z * Mathf.Rad2Deg);
    }

    void FindNearby()
    {
        Station best = null;
        float bestD = float.MaxValue;
        foreach (var s in Station.All)
        {
            float d = Vector3.Distance(new Vector3(transform.position.x, 0, transform.position.z), new Vector3(s.transform.position.x, 0, s.transform.position.z));
            if (d < s.radius && d < bestD) { best = s; bestD = d; }
        }
        Nearby = best;
    }

    /// <summary>손 흔들기 (피규어만; 블록 몸은 그대로)</summary>
    public void Wave() { if (HeroOn) hero.animator.SetTrigger(HeroRig.WaveId); }

    public void Teleport(Vector3 p)
    {
        cc.enabled = false;
        transform.position = p;
        cc.enabled = true;
        velocity = Vector3.zero;
    }
}
