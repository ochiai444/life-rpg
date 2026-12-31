// 본편 피규어(에디터 스크립트 BuildHero · BuildFigures 가 만든 프리팹: 주인공 여섯 시기 · 친구 · 주민)의 뼈와 몸 치수.
// PlayerController 는 이 컴포넌트가 켜져 있으면 블록 몸 대신 Animator(Speed · Wave)로 움직이고, 손 · 입 위치도 여기서 읽는다.
using UnityEngine;

public class HeroRig : MonoBehaviour
{
    public Animator animator;
    [Header("뼈 (Hips → Spine → Neck → Head, 팔 · 다리)")]
    public Transform hips, spine, neck, head, handL, handR;
    [Header("몸 치수 (전체 키 1.7 m 기준)")]
    public float hip = 0.57f;       // 골반 높이
    public float neckHeight = 0.98f;
    public float armLength = 0.39f; // 어깨 → 주먹 가운데
    [Tooltip("얼굴 앞 입 자리 (Head 뼈 기준)")] public Vector3 mouth = new(0, 0.12f, 0.28f);
    [Tooltip("머리카락 · 모자까지 머리 꼭대기 높이 (Head 뼈 기준). 이름표를 이 위에 띄운다")] public float headTop = 0.7f;
    [Tooltip("손에 든 물건 자리 (Hand 뼈 기준)")] public Vector3 handOffset = new(0, -0.075f, 0);
    [Header("CharacterController (키 1.7 단위, 실제 크기는 시기 배율로 줄어든다)")]
    public float ccHeight = 1.7f, ccRadius = 0.32f;

    public static readonly int Speed = Animator.StringToHash("Speed");
    public static readonly int WaveId = Animator.StringToHash("Wave");
}
