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

    CharacterController cc;
    InputAction move, sprint, interact;
    Vector3 velocity;
    float phase, vy;

    public Station Nearby { get; private set; }
    /// <summary>데모 녹화 등에서 입력 대신 쓰는 이동값 (null 이면 키보드)</summary>
    public Vector2? AutoMove { get; set; }
    public bool Locked => TimingGame.I != null && TimingGame.I.Open;

    void Awake() => cc = GetComponent<CharacterController>();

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
        var g = GameLoop.I;
        if (g == null || g.State != RunState.Running || Locked || Nearby == null) return;
        if (Nearby.stat == Stat.Rest) { Sfx.I?.Play("rest"); g.Rest(); return; }
        TimingGame.I.Begin(Nearby);
    }

    void Update()
    {
        var g = GameLoop.I;
        bool canMove = g != null && g.State == RunState.Running && !Locked;
        Vector2 m = canMove ? (AutoMove ?? move.ReadValue<Vector2>()) : Vector2.zero;
        Vector3 dir = new Vector3(m.x, 0, m.y);
        if (dir.sqrMagnitude > 1) dir.Normalize();
        float speed = sprint.IsPressed() ? runSpeed : walkSpeed;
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
        Animate(velocity.magnitude / runSpeed);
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
        if (body)
        {
            float bob = Mathf.Abs(Mathf.Sin(phase)) * 0.08f * Mathf.Clamp01(amount * 2.2f);
            float idle = Mathf.Sin(Time.time * 2f) * 0.015f;
            body.localPosition = new Vector3(0, bob + idle, 0);
        }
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

    public void Teleport(Vector3 p)
    {
        cc.enabled = false;
        transform.position = p;
        cc.enabled = true;
        velocity = Vector3.zero;
    }
}
