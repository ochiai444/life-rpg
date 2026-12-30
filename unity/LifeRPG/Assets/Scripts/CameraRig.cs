// 비스듬히 내려다보는 추적 카메라 + PERFECT 때 살짝 흔들림
using UnityEngine;

public class CameraRig : MonoBehaviour
{
    public Transform target;
    public Vector3 offset = new Vector3(0, 10.5f, -8.8f);
    public float follow = 5f;
    float shake;

    public void Kick(float amount) => shake = Mathf.Max(shake, amount);

    void Start()
    {
        if (TimingGame.I != null) TimingGame.I.Resolved += g => { if (g == Grade.Perfect) Kick(0.25f); };
    }

    void LateUpdate()
    {
        if (!target) return;
        Vector3 want = target.position + offset;
        // 미니게임 중에는 조금 당겨서 집중
        if (TimingGame.I != null && TimingGame.I.Open) want = target.position + offset * 0.72f;
        transform.position = Vector3.Lerp(transform.position, want, 1 - Mathf.Exp(-follow * Time.deltaTime));
        transform.LookAt(target.position + Vector3.up * 1.2f);
        if (shake > 0)
        {
            shake = Mathf.Max(0, shake - Time.deltaTime * 1.2f);
            transform.position += Random.insideUnitSphere * shake;
        }
    }
}
