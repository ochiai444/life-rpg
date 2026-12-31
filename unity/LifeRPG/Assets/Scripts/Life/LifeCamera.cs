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

    [Header("어깨 뒤 (고등학생 키 기준, 단계 크기에 맞춰 줄어든다)")]
    public float pivotHeight = 1.55f;
    public float distance = 4.2f;
    public Vector3 shoulder = new Vector3(0.55f, 0.15f, 0f);
    public float verticalArm = 0.35f;

    [Header("돌리기")]
    public float mouseDegPerPixel = 0.16f;
    public float stickDegPerSec = 140f;
    public float minPitch = -25f, maxPitch = 55f;

    /// <summary>입력을 받아도 되는지 (null 이면 늘 받는다). LifeGame 이 정한다</summary>
    public System.Func<bool> InputGate;

    Transform pivot;
    float yaw, pitch = 14f, scale = 1f;
    InputAction look, hold;

    public Transform Pivot => pivot;
    public float Yaw => yaw;

    void Awake()
    {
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

    /// <summary>단계(몸 크기)와 장소에 맞춰 거리와 높이를 다시 잡고, 주인공 뒤 yawDeg 방향으로 바로 옮긴다</summary>
    public void Snap(float bodyScale, float yawDeg)
    {
        scale = bodyScale;
        yaw = yawDeg;
        pitch = 14f;
        body.CameraDistance = distance * Mathf.Lerp(0.7f, 1f, Mathf.InverseLerp(0.48f, 1f, scale));
        body.ShoulderOffset = shoulder * Mathf.Lerp(0.6f, 1f, Mathf.InverseLerp(0.48f, 1f, scale));
        body.VerticalArmLength = verticalArm * scale;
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
                if (hold.IsPressed()) { yaw += d.x * mouseDegPerPixel; pitch -= d.y * mouseDegPerPixel; }
            }
            else if (dev != null)
            {
                yaw += d.x * stickDegPerSec * Time.deltaTime;
                pitch -= d.y * stickDegPerSec * 0.6f * Time.deltaTime;
            }
        }
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        Place();
    }

    void Place()
    {
        pivot.position = player.position + Vector3.up * pivotHeight * scale;
        pivot.rotation = Quaternion.Euler(pitch, yaw, 0);
    }
}
