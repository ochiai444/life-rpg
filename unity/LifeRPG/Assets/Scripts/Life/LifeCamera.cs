// 본편(Life 씬) 카메라: V(게임패드 View/Select)로 3인칭 가까이 → 3인칭 멀리 → 1인칭.
// - 세 시점 모두 Cinemachine 3 ThirdPersonFollow 하나로 만든다: 1인칭은 거리 0.
//   그래서 벽 처리(AvoidObstacles)와 전용 카메라(대화 · 미니게임 · 이야기, Priority 100)로 넘어가고 돌아오는 방식이 모두 같다.
// - 버튼 없이 마우스만 움직여도 돈다. 단, 커서가 게임에 잠겨 있을 때만 (규칙은 아래 "커서").
// - 이동은 보는 방향 기준 (PlayerController.MoveFrame). 1인칭은 몸도 그쪽을 본다.
// 시즌 모드(Town 씬)는 기존 CameraRig 를 그대로 쓴다.
using System.Collections.Generic;
using LifeRpg.Core;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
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
    float yaw, pitch, scale = 1f, dist;
    float eyeY, eyeZ;
    float side = 1, sideGoal = 1;   // side: 어깨 오프셋의 배수. 1 오른쪽, -1 왼쪽, 더 크면 더 옆으로
    float lift;      // 뒤가 좁을 때 카메라를 머리 위로 올린 정도 (0~1)
    bool eyeReady, sideReady, wasDedicated;
    bool locked, freed, away, wasPlay;   // freed: Alt 로 커서를 꺼냈다, away: 다른 창에 다녀와 아직 클릭하지 않았다
    int skipFrames;
    float skipUntil;
    LifeCameraSettings S => settings;
    InputAction look, next;

    public Transform Pivot => rig;
    /// <summary>피규어 몸이면 설정 파일의 figure… 값을 쓴다. LifeGame 이 Snap 전에 정한다</summary>
    public bool figure;
    /// <summary>카메라를 막는 것. 나무줄기 · 가는 기둥 · 철망(Ignore Raycast 레이어)은 지나가고, 대신 비쳐 보인다 (Shaders/TownFade)</summary>
    public const int Solid = ~(1 << 2);
    public float Yaw => yaw;
    public float Pitch => pitch;

    /// <summary>대화 · 미니게임 · 이야기의 전용 카메라가 화면을 쓰는 중</summary>
    public bool Dedicated => CinemachineCore.VirtualCameraCount > 0 && CinemachineCore.GetVirtualCamera(0) != cm;
    bool Third => View != CameraView.First;
    /// <summary>마우스가 시점을 움직여도 되는지: 커서가 실제로 게임에 잠겨 있고, 잠그며 생긴 큰 이동량이 지나갔다</summary>
    public bool MouseLook => locked && Cursor.lockState == CursorLockMode.Locked && Application.isFocused && Time.frameCount > skipFrames && Time.unscaledTime >= skipUntil;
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
        if (frame) Destroy(frame.gameObject);
        if (rig) Destroy(rig.gameObject);
        hide.Dispose();
        Shader.SetGlobalVector(FadeHero, Vector4.zero);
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
    float StartPitch => View switch { CameraView.Far => S.farPitch, CameraView.First => 0, _ => S.startPitch };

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
        bool glide = Third && from != CameraView.First;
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
        lens.FieldOfView = View switch { CameraView.Far => S.farFieldOfView, CameraView.First => S.firstFieldOfView, _ => S.fieldOfView };
        cm.Lens = lens;
        // 몸보다 굵은 공으로 벽을 찾으면 벽에 붙어 섰을 때 처음부터 겹친다
        float r = cc ? cc.radius * scale * 0.9f : S.collisionRadius;
        body.AvoidObstacles.CollisionFilter = Solid;
        body.AvoidObstacles.CameraRadius = Mathf.Min(S.collisionRadius, r);
        body.AvoidObstacles.DampingIntoCollision = View == CameraView.First ? 0 : S.dampingIntoWall;
        body.AvoidObstacles.DampingFromCollision = S.dampingFromWall;
        body.Damping = View == CameraView.First ? Vector3.zero : S.damping;
        body.ShoulderOffset = Third ? Shoulder : Vector3.zero;
        body.VerticalArmLength = Third ? Arm : 0;
        body.CameraDistance = dist = WantDistance;
        sideReady = false;
        eyeReady = false;
        Cut();
    }

    float Arm => (figure ? S.figureVerticalArm : S.verticalArm) * scale;
    Vector3 Shoulder => S.shoulder * Mathf.Lerp(0.6f, 1f, Small);
    /// <summary>지금 어깨 자리 (1 오른쪽, 음수는 왼쪽)</summary>
    public float Side => side;

    float WantDistance => Mathf.Lerp(0.7f, 1f, Small) * View switch
    {
        CameraView.Near => (figure ? S.figureDistance : S.distance) * Mathf.Clamp((float)Prefs.ZoomNear, S.minZoom, S.maxZoom),
        CameraView.Far => S.farDistance * Mathf.Clamp((float)Prefs.ZoomFar, S.minZoom, S.maxZoom),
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
        UpdateCursor(play);
        bool dedicated = Dedicated;
        if (play && !dedicated)
        {
            if (next.WasPressedThisFrame()) { SetView(CameraPrefs.Next(View)); Changed?.Invoke(true); }
            Look();
            Zoom();
        }
        if (wasDedicated && !dedicated) { eyeReady = sideReady = false; Cut(); }   // 전용 카메라가 끝났다: 고른 시점으로 바로
        wasDedicated = dedicated;
        if (Third) pitch = Mathf.Clamp(pitch, S.minPitch, S.maxPitch);
        else pitch = Mathf.Clamp(pitch, S.firstMinPitch, S.firstMaxPitch);
        if (play && !dedicated && !Third) player.rotation = Quaternion.Euler(0, yaw, 0);   // 1인칭은 몸도 보는 쪽으로
        dist = Mathf.Lerp(dist, WantDistance, 1 - Mathf.Exp(-9f * Time.deltaTime));
        body.CameraDistance = dist;
        Place();
    }

    void Look()
    {
        Vector2 d = look.ReadValue<Vector2>();
        var dev = look.activeControl?.device;
        float up = Prefs.InvertY ? -1 : 1;
        // 마우스는 커서가 게임에 잠겨 있을 때만 받는다: 창 제목 줄을 끌거나 버튼을 누르러 갈 때 시점이 돌지 않게
        if (dev is Pointer && !MouseLook) { dev = Gamepad.current; d = Gamepad.current?.rightStick.ReadValue() ?? Vector2.zero; }
        if (dev == null) return;
        if (dev is Pointer) d *= S.lookDegPerPixel * (float)Prefs.Sensitivity;   // 마우스 이동량은 이미 한 프레임치다 (deltaTime 을 곱하지 않는다)
        else d *= S.stickDegPerSec * Time.deltaTime * new Vector2(1, 0.6f);
        yaw = Mathf.Repeat(yaw + d.x, 360);
        pitch -= d.y * up;
    }

    void Zoom()
    {
        if (!Third || Mouse.current == null || !MouseLook) return;
        float w = Mouse.current.scroll.ReadValue().y;
        if (w == 0) return;
        if (Mathf.Abs(w) >= 20) w /= 120;   // 플랫폼에 따라 한 칸이 1 또는 120
        float k = Mathf.Pow(1 - S.zoomStep, Mathf.Clamp(w, -3, 3));
        if (View == CameraView.Near) Prefs.ZoomNear = Mathf.Clamp((float)Prefs.ZoomNear * k, S.minZoom, S.maxZoom);
        else Prefs.ZoomFar = Mathf.Clamp((float)Prefs.ZoomFar * k, S.minZoom, S.maxZoom);
        Changed?.Invoke(false);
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
            default:
                rig.SetPositionAndRotation(p + Vector3.up * (figure ? S.figurePivotHeight : S.pivotHeight) * scale, Quaternion.Euler(pitch, yaw, 0));
                if (!sideReady) sideGoal = 1;
                sideGoal = FindSide();
                side = sideReady ? Mathf.Lerp(side, sideGoal, 1 - Mathf.Exp(-8f * Time.deltaTime)) : sideGoal;
                var o = Shoulder;
                o.x *= side;
                body.ShoulderOffset = o;
                Lift(Room(side));
                sideReady = true;
                break;
        }
    }

    /// <summary>뒤가 좁으면 카메라를 머리 위로 올려 내려다본다: 가까운 머리가 화면 가운데를 덮지 않고 아래쪽에 머물게</summary>
    void Lift(float room)
    {
        float want = S.wallLift <= 0 ? 0 : 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(S.liftFull, S.liftFrom, room / scale));
        lift = sideReady ? Mathf.Lerp(lift, want, 1 - Mathf.Exp(-(want > lift ? 14f : 5f) * Time.deltaTime)) : want;
        body.VerticalArmLength = Arm + lift * S.wallLift * scale;
        rig.rotation = Quaternion.Euler(Mathf.Max(pitch, Mathf.Min(pitch + lift * S.liftPitch, S.maxPitch)), yaw, 0);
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
        var arm = frame.rotation * o + rig.rotation * Vector3.up * Arm;
        var hand = Resolve(root, root + arm, r * 1.05f);
        var end = Resolve(hand, hand - rig.forward * WantDistance, r);
        float room = Mathf.Max(0, Vector3.Dot(hand - end, rig.forward));
        var chest = player.position + Vector3.up * 0.8f * scale;
        var to = end - chest;
        if (RuntimeUtility.RaycastIgnoreTag(new Ray(chest, to), out _, to.magnitude, Solid, "Player")) room *= 0.3f;
        return room;
    }

    /// <summary>ThirdPersonFollow.ResolveCollisions 와 같은 식 (벽에 스칠 때도 같은 답이 나오게)</summary>
    static Vector3 Resolve(Vector3 root, Vector3 tip, float r)
    {
        var dir = tip - root;
        float len = dir.magnitude;
        if (len < 0.001f || !RuntimeUtility.SphereCastIgnoreTag(new Ray(root, dir / len), r, out var hit, len, Solid, "Player")) return tip;
        return tip - dir / len * (hit.point + hit.normal * r - tip).magnitude;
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

    static readonly int FadeHero = Shader.PropertyToID("_TownHero"), FadeCam = Shader.PropertyToID("_TownCam");

    /// <summary>카메라가 놓인 바로 뒤(그리기 전): 1인칭이면 머리를, 벽에 밀려 몸속까지 들어왔으면 몸 전체를 감춘다</summary>
    void OnCameraPlaced(CinemachineBrain brain)
    {
        if (!player || brain.gameObject != gameObject) return;
        var part = HeroHide.Part.None;
        bool fade = !Dedicated && Third;
        Shader.SetGlobalVector(FadeHero, fade ? (Vector4)(player.position + Vector3.up * 1.05f * scale) + new Vector4(0, 0, 0, Mathf.Max(0.5f, scale)) : Vector4.zero);
        Shader.SetGlobalVector(FadeCam, transform.position);
        if (!Dedicated)
        {
            if (View == CameraView.First) part = HeroHide.Part.Head;
            else if (pc.hero && pc.hero.head)
            {
                var head = pc.hero.head.TransformPoint(0, 0.28f, 0);
                if ((transform.position - head).magnitude < (lift > 0.5f ? 0.95f : 0.7f) * scale) part = HeroHide.Part.All;
            }
        }
        hide.Set(pc.hero, part);
    }

    // ---------------- 커서 ----------------
    // 플레이 중에는 커서를 잠가 숨긴다. Alt 로 꺼내거나 다른 창에 다녀오면, 게임 화면의 빈 곳을 클릭할 때까지 나온 채로 둔다.
    // 메뉴 · 대화 · 이야기 · 미니게임 동안은 늘 나오고, 끝나면 스스로 다시 잠근다 (Alt 로 꺼내 둔 것이면 그대로).
    void OnApplicationFocus(bool focus) { if (!focus) away = true; }

    void UpdateCursor(bool play)
    {
        bool click = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Application.isFocused && InScreen();
        if (play && Keyboard.current != null && (Keyboard.current.leftAltKey.wasPressedThisFrame || Keyboard.current.rightAltKey.wasPressedThisFrame)) freed = true;
        // 방금 메뉴나 대화를 끝낸 클릭은 잠그는 클릭으로 치지 않는다
        else if (play && wasPlay && click && !OverUi()) freed = away = false;
        else if (!play && click) away = false;   // 메뉴에서 게임 화면을 눌렀으면 이미 돌아온 것이다
        wasPlay = play;
        LockCursor(play && !freed && !away && Application.isFocused);
    }

    /// <summary>마우스가 게임 화면 안에 있는지 (창 제목 줄 · 테두리는 밖이다)</summary>
    static bool InScreen()
    {
        var p = Mouse.current.position.ReadValue();
        return p.x >= 0 && p.y >= 0 && p.x < Screen.width && p.y < Screen.height;
    }

    static readonly List<RaycastResult> hits = new();
    static bool OverUi()
    {
        var es = EventSystem.current;
        if (!es) return false;
        hits.Clear();
        es.RaycastAll(new PointerEventData(es) { position = Mouse.current.position.ReadValue() }, hits);
        return hits.Count > 0;
    }

    void LockCursor(bool on)
    {
        if (on == locked && (!on || Cursor.lockState == CursorLockMode.Locked)) return;
        if (on) { skipFrames = Time.frameCount + 2; skipUntil = Time.unscaledTime + 0.05f; }   // 커서를 가운데로 옮기며 생기는 큰 이동량은 버린다
        locked = on;
        Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !on;
    }
}
