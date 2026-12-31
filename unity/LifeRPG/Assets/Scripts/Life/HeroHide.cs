// 카메라에서 주인공을 가린다. 그림자는 늘 남긴다.
// 피규어 몸은 메시 하나라 머리만 끌 수 없다: 머리 · 목 뼈에 붙은 삼각형을 뺀 사본을 대신 보여 주고, 원본은 그림자만 만든다.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class HeroHide
{
    public enum Part { None, Head, All }

    HeroRig rig;
    Part part;
    SkinnedMeshRenderer whole, headless;
    Mesh from;   // 머리를 뺀 사본의 원본
    readonly Dictionary<Mesh, Mesh> cut = new();

    public void Set(HeroRig hero, Part want)
    {
        if (hero != rig)
        {
            Apply(Part.None);
            if (headless) Object.Destroy(headless.gameObject);
            headless = null;
            rig = hero;
            whole = rig ? rig.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
        }
        if (headless && whole && whole.sharedMesh != from) headless.sharedMesh = Headless(whole);   // 옷차림(손목 밴드)이 바뀌었다
        if (want != part) Apply(want);
    }

    void Apply(Part want)
    {
        part = want;
        if (!whole) return;
        if (want == Part.Head && !headless) Build();
        whole.shadowCastingMode = want == Part.None ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
        if (headless) headless.gameObject.SetActive(want == Part.Head);
    }

    void Build()
    {
        headless = new GameObject("Figure (no head)").AddComponent<SkinnedMeshRenderer>();
        headless.transform.SetParent(whole.transform.parent, false);
        headless.transform.SetLocalPositionAndRotation(whole.transform.localPosition, whole.transform.localRotation);
        headless.transform.localScale = whole.transform.localScale;
        headless.gameObject.layer = whole.gameObject.layer;
        headless.sharedMesh = Headless(whole);
        headless.sharedMaterials = whole.sharedMaterials;
        headless.bones = whole.bones;
        headless.rootBone = whole.rootBone;
        headless.localBounds = whole.localBounds;
        headless.shadowCastingMode = ShadowCastingMode.Off;
    }

    Mesh Headless(SkinnedMeshRenderer r)
    {
        var src = from = r.sharedMesh;
        if (cut.TryGetValue(src, out var done)) return done;
        var hide = new bool[r.bones.Length];
        for (int i = 0; i < hide.Length; i++) hide[i] = rig.neck && r.bones[i] && r.bones[i].IsChildOf(rig.neck);
        var w = src.boneWeights;
        var m = Object.Instantiate(src);
        m.name = src.name + " (no head)";
        for (int s = 0; s < src.subMeshCount; s++)
        {
            var t = src.GetTriangles(s);
            var keep = new List<int>(t.Length);
            for (int i = 0; i < t.Length; i += 3)
                if (!hide[w[t[i]].boneIndex0]) { keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]); }
            m.SetTriangles(keep, s, false);
        }
        return cut[src] = m;
    }

    public void Dispose()
    {
        Set(null, Part.None);
        foreach (var m in cut.Values) Object.Destroy(m);
        cut.Clear();
    }
}
