// 본편 어깨 뒤 카메라의 조절값을 한곳에 모은 설정 파일.
// Assets/Resources/Life/CameraSettings.asset 을 Inspector 에서 고치면 다음 실행부터 바로 바뀐다 (코드 수정 필요 없음).
using UnityEngine;

[CreateAssetMenu(menuName = "LIFE RPG/Camera Settings", fileName = "CameraSettings")]
public class LifeCameraSettings : ScriptableObject
{
    [Header("거리 · 높이 (고등학생 키 기준, 어린 단계는 자동으로 줄어든다)")]
    [Tooltip("주인공 발에서 카메라가 바라보는 축까지 높이 (m)")] public float pivotHeight = 1.55f;
    [Tooltip("축에서 카메라까지 거리 (m)")] public float distance = 4.2f;
    [Tooltip("어깨 쪽으로 비켜 서는 정도 (x 오른쪽, y 위)")] public Vector3 shoulder = new Vector3(0.55f, 0.15f, 0f);
    [Tooltip("축 위로 팔을 드는 길이 (m)")] public float verticalArm = 0.35f;
    [Tooltip("시야각 (도)")] public float fieldOfView = 52f;

    [Header("피규어 몸 (고등학생 새 주인공: 머리가 커서 축을 조금 낮추고 멀리 선다)")]
    [Tooltip("발에서 축까지 높이 (m)")] public float figurePivotHeight = 1.4f;
    [Tooltip("축에서 카메라까지 거리 (m)")] public float figureDistance = 4.6f;
    [Tooltip("축 위로 팔을 드는 길이 (m)")] public float figureVerticalArm = 0.3f;

    [Header("3인칭 멀리 (주변이 넓게)")]
    [Tooltip("축에서 카메라까지 거리 (m)")] public float farDistance = 9.5f;
    [Tooltip("처음 내려다보는 각도 (도)")] public float farPitch = 22f;
    [Tooltip("시야각 (도)")] public float farFieldOfView = 58f;

    [Header("휠 거리 조절 (3인칭 가까이 · 멀리, 기본 거리의 배수)")]
    public float minZoom = 0.6f, maxZoom = 1.6f;
    [Tooltip("휠 한 칸에 바뀌는 비율")] public float zoomStep = 0.1f;

    [Header("1인칭")]
    [Tooltip("시야각 (도)")] public float firstFieldOfView = 68f;
    public float firstMinPitch = -75f, firstMaxPitch = 64f;
    [Tooltip("내려다볼수록 눈을 앞으로 내미는 정도 (몸통 캡슐 안에서, 1 이면 캡슐 앞끝까지). 목 윗면 대신 옷 앞과 발이 보이게")] [Range(0, 1)] public float firstLean = 0.8f;
    [Tooltip("걸을 때 머리 움직임을 얼마나 따라갈지 (0 이면 흔들림 없음)")] public float firstBob = 0.2f;

    [Header("회전")]
    [Tooltip("처음 내려다보는 각도 (도)")] public float startPitch = 14f;
    public float minPitch = -25f, maxPitch = 55f;
    [Tooltip("마우스: 감도 1 일 때 1픽셀당 도")] public float lookDegPerPixel = 0.09f;
    [Tooltip("게임패드 오른쪽 스틱: 초당 도")] public float stickDegPerSec = 140f;

    [Header("따라가기 · 벽")]
    [Tooltip("따라가는 부드러움 (x 옆, y 위아래, z 앞뒤). 0 이면 바로 붙는다")] public Vector3 damping = new Vector3(0.1f, 0.25f, 0.3f);
    [Tooltip("벽 검사 반지름 (m). 어린 단계는 몸보다 굵지 않게 줄어든다")] public float collisionRadius = 0.25f;
    [Tooltip("이보다 가까운 것은 그리지 않는다 (m). 벽 검사 반지름보다 충분히 작아야 벽 속이 안 보인다")] public float nearClip = 0.05f;
    [Tooltip("벽에 막혔을 때 당겨 오는 속도 (작을수록 빠름)")] public float dampingIntoWall = 0.05f;
    [Tooltip("오른쪽 어깨 뒤 자리가 이보다 좁으면 (고등학생 키 기준 m) 넓은 왼쪽 어깨로 넘어간다. 0 이면 넘어가지 않는다")] public float shoulderSwap = 1.6f;
    [Tooltip("뒤가 좁을 때 카메라를 머리 위로 올리는 높이 (m). 0 이면 올리지 않는다")] public float wallLift = 0.85f;
    [Tooltip("뒤 자리가 이보다 좁아지면 올리기 시작하고 (m)")] public float liftFrom = 3.2f;
    [Tooltip("이보다 좁으면 끝까지 올린다 (m)")] public float liftFull = 1.0f;
    [Tooltip("다 올렸을 때 더 내려다보는 각도 (도)")] public float liftPitch = 12f;
    [Tooltip("벽에서 벗어났을 때 돌아가는 속도")] public float dampingFromWall = 0.6f;
}
