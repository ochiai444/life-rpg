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
    [Tooltip("본편 고등학생 피규어. 켜져 있으면 블록 몸 대신 이 Animator 로 움직인다")]
    public HeroRig hero;
    [Tooltip("본편: 시기 x 남/여 피규어 몸 전부 (이름 hero-{시기}-{boy|girl}). LifeGame 이 하나만 켜서 hero 에 넣는다")]
    public HeroRig[] heroes;
    bool HeroOn => hero && hero.isActiveAndEnabled && hero.animator;

    CharacterController cc;
    Transform upper, head;   // 허리 위(기울이기)와 목(끄덕이기) 관절. 실행 중에 만든다
    InputAction move, sprint, interact;
    Vector3 velocity;
    float phase, vy;

    /// <summary>데모 녹화 등에서 입력 대신 쓰는 이동값 (null 이면 키보드)</summary>
    public Vector2? AutoMove { get; set; }
    /// <summary>데모 녹화 · 캡처에서 Shift 대신 달리기</summary>
    public bool AutoSprint { get; set; }
    /// <summary>본편(Life 씬): 움직여도 되는지</summary>
    public static System.Func<bool> MoveGate;
    /// <summary>본편(Life 씬): E 키를 눌렀을 때</summary>
    public static System.Action UseOverride;
    /// <summary>본편(Life 씬): 이 Transform 의 수평 방향을 기준으로 움직인다 (null 이면 화면 고정 방향)</summary>
    public static Transform MoveFrame;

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

    /// <summary>앞에 있는 것 사용 (키 E, 또는 스크립트에서 호출)</summary>
    public void Use() => UseOverride?.Invoke();

    void Update()
    {
        bool canMove = MoveGate == null || MoveGate();
        Vector2 m = canMove ? (AutoMove ?? move.ReadValue<Vector2>()) : Vector2.zero;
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
        else Animate(velocity.magnitude / runSpeed);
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
