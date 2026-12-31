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

    [Header("회전")]
    [Tooltip("처음 내려다보는 각도 (도)")] public float startPitch = 14f;
    public float minPitch = -25f, maxPitch = 55f;
    [Tooltip("마우스 오른쪽 버튼 끌기: 1픽셀당 도")] public float mouseDegPerPixel = 0.16f;
    [Tooltip("게임패드 오른쪽 스틱: 초당 도")] public float stickDegPerSec = 140f;

    [Header("따라가기 · 벽")]
    [Tooltip("따라가는 부드러움 (x 옆, y 위아래, z 앞뒤). 0 이면 바로 붙는다")] public Vector3 damping = new Vector3(0.1f, 0.25f, 0.3f);
    [Tooltip("벽 검사 반지름 (m)")] public float collisionRadius = 0.25f;
    [Tooltip("벽에 막혔을 때 당겨 오는 속도 (작을수록 빠름)")] public float dampingIntoWall = 0.05f;
    [Tooltip("벽에서 벗어났을 때 돌아가는 속도")] public float dampingFromWall = 0.6f;
}
