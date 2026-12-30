// 비스듬히 내려다보는 추적 카메라 + PERFECT 때 살짝 흔들림
using UnityEngine;

public class CameraRig : MonoBehaviour
{
    public Transform target;
    public Vector3 offset = new Vector3(0, 10.5f, -8.8f);
    public float follow = 5f;
    float shake;
    Vector3? cinePos, cineLook;
    Vector3 lookNow;

    public void Kick(float amount) => shake = Mathf.Max(shake, amount);
    /// <summary>미니게임 장면의 고정 카메라 (매 프레임 불러도 된다)</summary>
    public void SetCine(Vector3 pos, Vector3 look) { cinePos = pos; cineLook = look; }
    public void ClearCine() { cinePos = null; cineLook = null; }

    void Start()
    {
        if (ActivityGame.I != null) ActivityGame.I.Resolved += g => { if (g == SeasonGrade.Perfect) Kick(0.25f); };
        if (target) lookNow = target.position + Vector3.up * 1.0f;
    }

    void LateUpdate()
    {
        if (!target) return;
        Vector3 want = cinePos ?? target.position + offset;
        Vector3 look = cineLook ?? target.position + Vector3.up * 1.0f;
        float k = 1 - Mathf.Exp(-(cinePos != null ? 4f : follow) * Time.deltaTime);
        transform.position = Vector3.Lerp(transform.position, want, k);
        lookNow = Vector3.Lerp(lookNow, look, k);
        transform.LookAt(lookNow);
        if (shake > 0)
        {
            shake = Mathf.Max(0, shake - Time.deltaTime * 1.2f);
            transform.position += Random.insideUnitSphere * shake;
        }
        CamFade.Check(transform.position, target.position + Vector3.up * 0.2f, target.position + Vector3.up * 1.5f);
    }
}
