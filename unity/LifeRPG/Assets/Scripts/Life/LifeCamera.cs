// 본편(Life 씬) 카메라: V(게임패드 View/Select)로 3인칭 가까이 → 3인칭 멀리 → 1인칭 → 2인칭.
// - 네 시점 모두 Cinemachine 3 ThirdPersonFollow 하나로 만든다: 1인칭은 거리 0, 2인칭은 축을 180° 돌린다.
//   그래서 벽 처리(AvoidObstacles)와 전용 카메라(대화 · 미니게임 · 이야기, Priority 100)로 넘어가고 돌아오는 방식이 모두 같다.
// - 버튼 없이 마우스만 움직여도 돈다. 커서는 숨기고, 플레이 중이 아니거나 Alt 를 누르는 동안만 나온다.
// - 이동은 보는 방향 기준 (PlayerController.MoveFrame). 1 · 2인칭은 몸도 그쪽을 본다.
// 시즌 모드(Town 씬)는 기존 CameraRig 를 그대로 쓴다.
using LifeRpg.Core;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-50)] // CinemachineBrain 보다 먼저 축을 옮긴다
public class LifeCamera : MonoBehaviour
{
    public Transform player;
    public CinemachineCamera cm;
    public CinemachineThirdPersonFollow body;

    /// <summary>거리 · 높이 · 회전 속도는 모두 여기 (Assets/Resources/Life/CameraSettings.asset)</summary>
    public LifeCameraSettings settings;

    /// <summary>입력을 받아도 되는지 (null 이면 늘 받는다). LifeGame 이 정한다</summary>
    public System.Func<bool> InputGate;
    /// <summary>V · 휠로 설정이 바뀌었다 (true: 시점, false: 거리)</summary>
    public System.Action<bool> Changed;

    /// <summary>고른 시점 · 거리 · 감도. 저장 파일의 것을 그대로 가리킨다</summary>
    public CameraPrefs Prefs { get; private set; } = new();
    public CameraView View => Prefs.View;

    Transform frame;   // 수평 방향만: 이동의 기준
    Transform rig;     // 카메라의 축: 위치 + 카메라가 보는 방향
    PlayerController pc;
    CharacterController cc;
    readonly HeroHide hide = new();
    float yaw, pitch, scale = 1f, dist, swing, bodyYaw;
    float eyeY, eyeZ;
    float swingGoal, side = 1, sideGoal = 1;   // side: 어깨 오프셋의 배수. 1 오른쪽, -1 왼쪽, 더 크면 더 옆으로
    bool eyeReady, swingReady, wasDedicated, locked;
    int skipLook;
    LifeCameraSettings S => settings;
    InputAction look, next;

    public Transform Pivot => rig;
    /// <summary>피규어 몸이면 설정 파일의 figure… 값을 쓴다. LifeGame 이 Snap 전에 정한다</summary>
    public bool figure;
    public float Yaw => yaw;
    public float Pitch => pitch;

    /// <summary>대화 · 미니게임 · 이야기의 전용 카메라가 화면을 쓰는 중</summary>
    public bool Dedicated => CinemachineCore.VirtualCameraCount > 0 && CinemachineCore.GetVirtualCamera(0) != cm;
    bool Third => View == CameraView.Near || View == CameraView.Far;
    float Small => Mathf.InverseLerp(0.48f, 1f, scale);

    void Awake()
    {
        if (!settings) settings = Resources.Load<LifeCameraSettings>("Life/CameraSettings");
        if (!settings) settings = ScriptableObject.CreateInstance<LifeCameraSettings>();
        pc = player.GetComponent<PlayerController>();
        cc = player.GetComponent<CharacterController>();
        frame = new GameObject("Move Frame").transform;
        rig = new GameObject("Camera Pivot").transform;
        cm.Follow = rig;
        PlayerController.MoveFrame = frame;
        pitch = StartPitch;
        ApplySettings();
    }

    void OnDestroy()
    {
        if (PlayerController.MoveFrame == frame) PlayerController.MoveFrame = null;
        PlayerController.MirrorSide = false;
        if (frame) Destroy(frame.gameObject);
        if (rig) Destroy(rig.gameObject);
        hide.Dispose();
    }

    void OnEnable()
    {
        look = InputSystem.actions.FindAction("Player/Look");
        next = new InputAction("CameraView", InputActionType.Button, "<Keyboard>/v");
        next.AddBinding("<Gamepad>/select");
        next.Enable();
        CinemachineCore.CameraUpdatedEvent.AddListener(OnCameraPlaced);
    }

    void OnDisable()
    {
        next?.Disable();
        next?.Dispose();
        next = null;
        CinemachineCore.CameraUpdatedEvent.RemoveListener(OnCameraPlaced);
        LockCursor(false);
    }

    // ---------------- 시점 ----------------
    float StartPitch => View switch { CameraView.Far => S.farPitch, CameraView.First => 0, CameraView.Second => S.secondPitch, _ => S.startPitch };

    /// <summary>저장에서 읽은 설정으로 바꾼다. 이후 V · 휠은 이 객체를 바로 고친다</summary>
    public void Use(CameraPrefs prefs)
    {
        Prefs = prefs;
        pitch = StartPitch;
        ApplySettings();
    }

    public void SetView(CameraView v)
    {
        var from = View;
        Prefs.View = v;
        // 앞에서 볼 때는 지금 주인공이 보는 쪽을 앞으로 삼는다 (갑자기 뒤돌지 않게)
        if (v == CameraView.Second && from != CameraView.First) yaw = player.eulerAngles.y;
        bool glide = Third && (from == CameraView.Near || from == CameraView.Far);
        if (!glide) pitch = StartPitch;
        float d = dist;
        ApplySettings();
        if (glide) { dist = d; body.CameraDistance = d; }   // 가까이 ↔ 멀리는 미끄러지듯
    }

    /// <summary>설정 파일 값과 지금 시점을 Cinemachine 에 넣는다 (실행 중에 설정을 바꿨으면 다시 부르면 된다)</summary>
    public void ApplySettings()
    {
        var lens = cm.Lens;
        lens.NearClipPlane = S.nearClip;
        lens.FieldOfView = View switch { CameraView.Far => S.farFieldOfView, CameraView.First => S.firstFieldOfView, CameraView.Second => S.secondFieldOfView, _ => S.fieldOfView };
        cm.Lens = lens;
        // 몸보다 굵은 공으로 벽을 찾으면 벽에 붙어 섰을 때 처음부터 겹친다
        float r = cc ? cc.radius * scale * 0.9f : S.collisionRadius;
        body.AvoidObstacles.CameraRadius = Mathf.Min(S.collisionRadius, r);
        body.AvoidObstacles.DampingIntoCollision = View == CameraView.First ? 0 : S.dampingIntoWall;
        body.AvoidObstacles.DampingFromCollision = S.dampingFromWall;
        body.Damping = View == CameraView.First ? Vector3.zero : S.damping;
        body.ShoulderOffset = Third ? Shoulder : Vector3.zero;
        body.VerticalArmLength = Third ? (figure ? S.figureVerticalArm : S.verticalArm) * scale : 0;
        PlayerController.MirrorSide = View == CameraView.Second;
        body.CameraDistance = dist = WantDistance;
        swingReady = false;
        bodyYaw = player.eulerAngles.y;
        eyeReady = false;
        Cut();
    }

    Vector3 Shoulder => S.shoulder * Mathf.Lerp(0.6f, 1f, Small);
    /// <summary>지금 어깨 자리 (1 오른쪽, 음수는 왼쪽)</summary>
    public float Side => side;

    float WantDistance => Mathf.Lerp(0.7f, 1f, Small) * View switch
    {
        CameraView.Near => (figure ? S.figureDistance : S.distance) * Mathf.Clamp((float)Prefs.ZoomNear, S.minZoom, S.maxZoom),
        CameraView.Far => S.farDistance * Mathf.Clamp((float)Prefs.ZoomFar, S.minZoom, S.maxZoom),
        CameraView.Second => S.secondDistance,
        _ => 0,
    };

    /// <summary>순간 이동이나 장면 전환 뒤 미끄러져 따라오지 않게</summary>
    void Cut() => cm.PreviousStateIsValid = false;

    /// <summary>단계(몸 크기)와 장소에 맞춰 거리와 높이를 다시 잡고, 주인공 뒤 yawDeg 방향으로 바로 옮긴다</summary>
    public void Snap(float bodyScale, float yawDeg)
    {
        scale = bodyScale;
        yaw = yawDeg;
        pitch = StartPitch;
        ApplySettings();
        Place();
    }

    // ---------------- 매 프레임 ----------------
    void LateUpdate()
    {
        if (!player) return;
        bool play = InputGate == null || InputGate();
        bool alt = Keyboard.current != null && Keyboard.current.altKey.isPressed;
        LockCursor(play && !alt && Application.isFocused);
        bool dedicated = Dedicated;
        if (play && !dedicated)
        {
            if (next.WasPressedThisFrame()) { SetView(CameraPrefs.Next(View)); Changed?.Invoke(true); }
            if (!alt) { Look(); Zoom(); }
        }
        if (wasDedicated && !dedicated) { eyeReady = swingReady = false; bodyYaw = player.eulerAngles.y; Cut(); }   // 전용 카메라가 끝났다: 고른 시점으로 바로
        wasDedicated = dedicated;
        if (Third) pitch = Mathf.Clamp(pitch, S.minPitch, S.maxPitch);
        else if (View == CameraView.First) pitch = Mathf.Clamp(pitch, S.firstMinPitch, S.firstMaxPitch);
        else pitch = Mathf.Clamp(pitch, -15f, 45f);
        if (play && !dedicated && !Third) FaceView();
        dist = Mathf.Lerp(dist, WantDistance, 1 - Mathf.Exp(-9f * Time.deltaTime));
        body.CameraDistance = dist;
        Place();
    }

    void Look()
    {
        Vector2 d = look.ReadValue<Vector2>();
        if (skipLook > 0) { skipLook--; return; }
        var dev = look.activeControl?.device;
        if (dev == null) return;
        float up = Prefs.InvertY ? -1 : 1;
        if (dev is Pointer) d *= S.lookDegPerPixel * (float)Prefs.Sensitivity;   // 마우스 이동량은 이미 한 프레임치다 (deltaTime 을 곱하지 않는다)
        else d *= S.stickDegPerSec * Time.deltaTime * new Vector2(1, 0.6f);
        yaw = Mathf.Repeat(yaw + d.x, 360);
        pitch -= d.y * up;
    }

    void Zoom()
    {
        if (!Third || Mouse.current == null) return;
        float w = Mouse.current.scroll.ReadValue().y;
        if (w == 0) return;
        if (Mathf.Abs(w) >= 20) w /= 120;   // 플랫폼에 따라 한 칸이 1 또는 120
        float k = Mathf.Pow(1 - S.zoomStep, Mathf.Clamp(w, -3, 3));
        if (View == CameraView.Near) Prefs.ZoomNear = Mathf.Clamp((float)Prefs.ZoomNear * k, S.minZoom, S.maxZoom);
        else Prefs.ZoomFar = Mathf.Clamp((float)Prefs.ZoomFar * k, S.minZoom, S.maxZoom);
        Changed?.Invoke(false);
    }

    /// <summary>1인칭은 몸이 보는 쪽과 같고, 2인칭은 카메라를 보되 옆으로 걸을 때만 그쪽으로 조금 튼다</summary>
    void FaceView()
    {
        if (View == CameraView.First) { player.rotation = Quaternion.Euler(0, yaw, 0); return; }
        float want = yaw;
        var v = pc.Velocity;
        v.y = 0;
        if (v.sqrMagnitude > 0.2f)
        {
            float side = Vector3.Dot(v.normalized, Quaternion.Euler(0, yaw, 0) * Vector3.right);
            want += side * 50f;
        }
        bodyYaw = Mathf.LerpAngle(bodyYaw, want, 1 - Mathf.Exp(-12f * Time.deltaTime));
        player.rotation = Quaternion.Euler(0, bodyYaw, 0);
    }

    void Place()
    {
        frame.rotation = Quaternion.Euler(0, yaw, 0);
        var p = player.position;
        switch (View)
        {
            case CameraView.First:
                rig.SetPositionAndRotation(Eye(), Quaternion.Euler(pitch, yaw, 0));
                break;
            case CameraView.Second:
                var from = p + Vector3.up * S.secondPivotHeight * scale;
                swingGoal = FindSwing(from);
                swing = swingReady ? Mathf.Lerp(swing, swingGoal, 1 - Mathf.Exp(-8f * Time.deltaTime)) : swingGoal;
                swingReady = true;
                rig.SetPositionAndRotation(from, Quaternion.Euler(pitch, yaw + 180 + swing, 0));
                break;
            default:
                rig.SetPositionAndRotation(p + Vector3.up * (figure ? S.figurePivotHeight : S.pivotHeight) * scale, Quaternion.Euler(pitch, yaw, 0));
                if (!swingReady) sideGoal = 1;
                sideGoal = FindSide();
                side = swingReady ? Mathf.Lerp(side, sideGoal, 1 - Mathf.Exp(-8f * Time.deltaTime)) : sideGoal;
                var o = Shoulder;
                o.x *= side;
                body.ShoulderOffset = o;
                swingReady = true;
                break;
        }
    }

    /// <summary>3인칭: 오른쪽 어깨가 벽에 막혀 몸에 붙거나 주인공이 가려지면 왼쪽 어깨로, 그래도 좁으면 더 옆으로 비켜 선다. 오른쪽이 넉넉해지면 돌아온다</summary>
    float FindSide()
    {
        float min = S.shoulderSwap * scale, best = sideGoal, bestRoom = -1;
        if (min <= 0) return 1;
        foreach (float side in Sides)
        {
            float room = Room(side);
            if (side == 1 && sideGoal != 1) room /= 1.5f;      // 돌아올 때는 더 넉넉해야 한다 (경계에서 왔다 갔다 하지 않게)
            if (room >= min) return side;
            if (side == sideGoal) room += 0.25f * scale;       // 비슷하면 있던 자리에 그대로
            if (room > bestRoom) { bestRoom = room; best = side; }
        }
        return best;
    }
    static readonly float[] Sides = { 1, -1, -1.8f, 1.8f, -2.6f, 2.6f };

    /// <summary>그쪽 어깨에서 뒤로 물러설 수 있는 거리. ThirdPersonFollow 와 같은 순서로 축 → 어깨 → 뒤를 훑는다. 거기서 주인공이 가려지면 좁은 것으로 친다</summary>
    float Room(float side)
    {
        float r = body.AvoidObstacles.CameraRadius;
        var root = rig.position;
        var o = Shoulder;
        o.x *= side;
        var arm = frame.rotation * o + rig.rotation * Vector3.up * body.VerticalArmLength;
        float len = arm.magnitude;
        if (len > 0.001f && RuntimeUtility.SphereCastIgnoreTag(new Ray(root, arm / len), r * 1.05f, out var hit, len, ~0, "Player")) arm *= hit.distance / len;
        float room = RuntimeUtility.SphereCastIgnoreTag(new Ray(root + arm, -rig.forward), r, out hit, WantDistance, ~0, "Player") ? hit.distance : WantDistance;
        var chest = player.position + Vector3.up * 0.8f * scale;
        var to = root + arm - rig.forward * room - chest;
        if (RuntimeUtility.RaycastIgnoreTag(new Ray(chest, to), out hit, to.magnitude, ~0, "Player")) room *= 0.3f;
        return room;
    }

    /// <summary>눈 자리: 시기마다 다른 머리 뼈 높이에서 읽는다. 걷는 흔들림은 조금만 따라간다. 몸통 캡슐 밖으로는 나가지 않아 벽을 뚫지 않는다</summary>
    Vector3 Eye()
    {
        var hero = pc.hero && pc.hero.isActiveAndEnabled ? pc.hero : null;
        var turn = Quaternion.Euler(0, yaw, 0);
        float y = 1.45f * scale, z = 0;
        if (hero && hero.head)
        {
            var e = hero.head.TransformPoint(0, hero.mouth.y + 0.105f, 0) - player.position;
            y = e.y;
            z = Vector3.Dot(e, player.forward);
        }
        if (!eyeReady) { eyeY = y; eyeZ = z; eyeReady = true; }
        float k = 1 - Mathf.Exp(-4f * Time.deltaTime);
        eyeY = Mathf.Lerp(eyeY, y, k);
        eyeZ = Mathf.Lerp(eyeZ, z, k);
        float room = Mathf.Max(0, (cc ? cc.radius * scale : 0.15f) - S.nearClip * 1.6f);
        return player.position + Vector3.up * (eyeY + (y - eyeY) * S.firstBob) + turn * Vector3.forward * Mathf.Lerp(Mathf.Clamp(eyeZ, 0, room), room, S.firstLean * Mathf.InverseLerp(0, 35, pitch));
    }

    /// <summary>2인칭: 바로 앞이 벽이면 옆으로 비켜서 얼굴이 보이는 자리를 찾는다</summary>
    float FindSwing(Vector3 from)
    {
        float r = body.AvoidObstacles.CameraRadius, need = WantDistance * 0.75f, best = 0, bestD = -1;
        bool behind = false;
        float side = swingGoal < 0 ? -1 : 1;   // 비키던 쪽부터 찾아 좌우로 왔다 갔다 하지 않게
        foreach (float s in Swings)
        {
            float a = s * side;
            if (!behind && Mathf.Abs(s) > 100)   // 여기부터는 등이 보인다: 얼굴 쪽에 웬만한 자리가 있으면 조금 가까워도 거기 선다
            {
                if (bestD >= WantDistance * 0.4f) return best;
                behind = true;
            }
            var dir = Quaternion.Euler(pitch, yaw + 180 + a, 0) * Vector3.back;
            float d = RuntimeUtility.SphereCastIgnoreTag(new Ray(from, dir), r, out var hit, WantDistance, ~0, "Player") ? hit.distance : WantDistance;
            if (d >= need) return a;
            if (d > bestD + 0.05f) { bestD = d; best = a; }
        }
        return best;
    }
    static readonly float[] Swings = { 0, 25, -25, 50, -50, 75, -75, 100, -100, 130, -130, 160, -160 };

    /// <summary>카메라가 놓인 바로 뒤(그리기 전): 1인칭이면 머리를, 벽에 밀려 몸속까지 들어왔으면 몸 전체를 감춘다</summary>
    void OnCameraPlaced(CinemachineBrain brain)
    {
        if (!player || brain.gameObject != gameObject) return;
        var part = HeroHide.Part.None;
        if (!Dedicated)
        {
            if (View == CameraView.First) part = HeroHide.Part.Head;
            else if (pc.hero && pc.hero.head)
            {
                var head = pc.hero.head.TransformPoint(0, 0.28f, 0);
                if ((transform.position - head).magnitude < 0.62f * scale) part = HeroHide.Part.All;
            }
        }
        hide.Set(pc.hero, part);
    }

    // ---------------- 커서 ----------------
    void LockCursor(bool on)
    {
        if (on && !locked) skipLook = 2;   // 커서를 가운데로 옮기며 생기는 큰 이동량은 버린다
        if (on == locked && (!on || Cursor.lockState == CursorLockMode.Locked)) return;
        locked = on;
        Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !on;
    }
}
