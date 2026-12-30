// 훈련 스팟: 가까이 가서 E 를 누르면 미니게임 (휴식 스팟은 바로 하루를 마친다)
using System.Collections.Generic;
using UnityEngine;

public class Station : MonoBehaviour
{
    public static readonly List<Station> All = new();

    public SeasonStat stat;
    public string title = "훈련";
    public string game = "슛 타이밍";
    public float radius = 3.2f;
    public Transform ring; // 바닥의 빛나는 링 (가까우면 커진다)

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    void Update()
    {
        if (!ring) return;
        bool near = FindFirstObjectByType<PlayerController>() is { } p && p.Nearby == this;
        float s = (near ? 1.12f : 1f) + Mathf.Sin(Time.time * 3f) * 0.03f;
        ring.localScale = Vector3.Lerp(ring.localScale, new Vector3(s, 1, s), Time.deltaTime * 10f);
        ring.Rotate(0, 30f * Time.deltaTime, 0);
    }
}
