// 본편(Life 씬) 어깨 뒤 3인칭 카메라: Cinemachine 3 ThirdPersonFollow
// - 마우스 오른쪽 버튼을 누른 채 끌면 돌린다 (왼쪽 클릭과 커서는 UI 용으로 남겨 둔다). 게임패드 오른쪽 스틱도 된다.
// - 벽 · 건물에 막히면 ThirdPersonFollow 의 AvoidObstacles 가 카메라를 주인공 쪽으로 당겨 온다.
// - 이동은 카메라가 보는 방향 기준 (PlayerController.MoveFrame).
// 시즌 모드(Town 씬)는 기존 CameraRig 를 그대로 쓴다.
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

    Transform pivot;
    float yaw, pitch, scale = 1f;
    LifeCameraSettings S => settings;
    InputAction look, hold;

    public Transform Pivot => pivot;
    /// <summary>피규어 몸(고등학생)이면 설정 파일의 figure… 값을 쓴다. LifeGame 이 Snap 전에 정한다</summary>
    public bool figure;
    float PivotH => figure ? S.figurePivotHeight : S.pivotHeight;
    public float Yaw => yaw;

    void Awake()
    {
        if (!settings) settings = Resources.Load<LifeCameraSettings>("Life/CameraSettings");
        if (!settings) settings = ScriptableObject.CreateInstance<LifeCameraSettings>();
        pitch = S.startPitch;
        ApplySettings();
        pivot = new GameObject("Camera Pivot").transform;
        cm.Follow = pivot;
        PlayerController.MoveFrame = pivot;
    }

    void OnDestroy()
    {
        if (PlayerController.MoveFrame == pivot) PlayerController.MoveFrame = null;
        if (pivot) Destroy(pivot.gameObject);
    }

    void OnEnable()
    {
        look = InputSystem.actions.FindAction("Player/Look");
        // 오른쪽 버튼을 누르는 동안만 마우스로 돌린다: 커서로 UI 를 눌러도 화면이 돌지 않게
        hold = new InputAction("CameraHold", InputActionType.Button, "<Mouse>/rightButton");
        hold.Enable();
    }

    void OnDisable()
    {
        hold?.Disable();
        hold?.Dispose();
        hold = null;
    }

    /// <summary>설정 파일 값을 Cinemachine 에 넣는다 (실행 중에 설정을 바꿨으면 다시 부르면 된다)</summary>
    public void ApplySettings()
    {
        var lens = cm.Lens; lens.FieldOfView = S.fieldOfView; cm.Lens = lens;
        body.Damping = S.damping;
        body.AvoidObstacles.CameraRadius = S.collisionRadius;
        body.AvoidObstacles.DampingIntoCollision = S.dampingIntoWall;
        body.AvoidObstacles.DampingFromCollision = S.dampingFromWall;
    }

    /// <summary>단계(몸 크기)와 장소에 맞춰 거리와 높이를 다시 잡고, 주인공 뒤 yawDeg 방향으로 바로 옮긴다</summary>
    public void Snap(float bodyScale, float yawDeg)
    {
        scale = bodyScale;
        yaw = yawDeg;
        pitch = S.startPitch;
        body.CameraDistance = (figure ? S.figureDistance : S.distance) * Mathf.Lerp(0.7f, 1f, Mathf.InverseLerp(0.48f, 1f, scale));
        body.ShoulderOffset = S.shoulder * Mathf.Lerp(0.6f, 1f, Mathf.InverseLerp(0.48f, 1f, scale));
        body.VerticalArmLength = (figure ? S.figureVerticalArm : S.verticalArm) * scale;
        Place();
        cm.PreviousStateIsValid = false;   // 순간 이동 뒤 미끄러져 따라오지 않게
    }

    void LateUpdate()
    {
        if (!player) return;
        if (InputGate == null || InputGate())
        {
            Vector2 d = look != null ? look.ReadValue<Vector2>() : Vector2.zero;
            var dev = look?.activeControl?.device;
            if (dev is Pointer)
            {
                if (hold.IsPressed()) { yaw += d.x * S.mouseDegPerPixel; pitch -= d.y * S.mouseDegPerPixel; }
            }
            else if (dev != null)
            {
                yaw += d.x * S.stickDegPerSec * Time.deltaTime;
                pitch -= d.y * S.stickDegPerSec * 0.6f * Time.deltaTime;
            }
        }
        pitch = Mathf.Clamp(pitch, S.minPitch, S.maxPitch);
        Place();
    }

    void Place()
    {
        pivot.position = player.position + Vector3.up * PivotH * scale;
        pivot.rotation = Quaternion.Euler(pitch, yaw, 0);
    }
}
