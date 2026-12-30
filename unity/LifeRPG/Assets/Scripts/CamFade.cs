using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 카메라와 주인공 사이를 가리는 높은 건물은 잠깐 감춘다 (그림자는 남긴다).
/// 집이 2층(6 m)이 되면서 위에서 내려다보는 카메라를 가리기 때문.
/// </summary>
[RequireComponent(typeof(Renderer))]
public class CamFade : MonoBehaviour
{
    public static readonly List<CamFade> All = new();
    Renderer r;
    bool hidden;

    void OnEnable() { r = GetComponent<Renderer>(); All.Add(this); }
    void OnDisable() { All.Remove(this); Show(); }

    /// <summary>카메라 → 주인공(머리·발) 선분이 이 물체를 지나면 감춘다</summary>
    public static void Check(Vector3 cam, Vector3 feet, Vector3 head)
    {
        foreach (var f in All)
        {
            var b = f.r.bounds;
            b.Expand(0.3f);
            bool block = Hits(b, cam, head) || Hits(b, cam, feet);
            if (block && !f.hidden) { f.hidden = true; f.r.shadowCastingMode = ShadowCastingMode.ShadowsOnly; }
            else if (!block && f.hidden) f.Show();
        }
    }

    static bool Hits(Bounds b, Vector3 from, Vector3 to)
    {
        var d = to - from;
        float len = d.magnitude;
        return b.IntersectRay(new Ray(from, d / len), out float t) && t < len;
    }

    void Show()
    {
        if (!hidden || !r) return;
        hidden = false;
        r.shadowCastingMode = ShadowCastingMode.On;
    }
}
