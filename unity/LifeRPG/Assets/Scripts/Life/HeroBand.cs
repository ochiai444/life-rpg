// 고등학생 주인공의 오른쪽 손목 밴드. 피규어(메시 하나)에는 처음부터 양쪽 밴드가 들어 있어서,
// 오른쪽 것을 받기 전에는 그 상자를 손목 굵기로 줄이고 피부색으로 바꾼 사본을 보여 준다. 원본 메시 파일은 그대로 둔다.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public static class HeroBand
{
    static readonly Dictionary<Mesh, Mesh> bare = new();   // 원본 → 맨 손목

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() => bare.Clear();

    public static void Set(HeroRig hero, bool worn)
    {
        if (!hero || !hero.name.StartsWith("hero-high-")) return;
        var r = hero.GetComponentInChildren<SkinnedMeshRenderer>(true);   // 1인칭용 머리 없는 사본은 이 뒤에 붙는다
        var src = bare.FirstOrDefault(p => p.Value == r.sharedMesh).Key;
        if (!src) src = r.sharedMesh;
        if (!worn && !bare.ContainsKey(src)) bare[src] = Bare(src, r.bones);
        r.sharedMesh = worn ? src : bare[src];
    }

    static Mesh Bare(Mesh src, Transform[] bones)
    {
        int arm = System.Array.FindIndex(bones, b => b && b.name == "Forearm.R");
        var w = src.boneWeights;
        var toBone = src.bindposes[arm];
        var toMesh = toBone.inverse;
        var v = src.vertices;
        bool OnArm(int i) => w[i].boneIndex0 == arm;
        // 팔뚝에 붙은 상자는 둘: 팔꿈치까지 닿는 것이 피부, 손목에만 있는 것이 밴드
        int skin = -1, band = -1;
        for (int s = 0; s < src.subMeshCount; s++)
        {
            var on = src.GetTriangles(s).Where(OnArm).ToList();
            if (on.Count == 0) continue;
            if (on.Max(i => toBone.MultiplyPoint3x4(v[i]).y) > -0.05f) skin = s; else band = s;
        }
        var m = Object.Instantiate(src);
        m.name = src.name + " (bare wrist)";
        if (skin < 0 || band < 0) return m;
        var t = src.GetTriangles(band);
        List<int> keep = new(), move = new(src.GetTriangles(skin));
        for (int i = 0; i < t.Length; i += 3) (OnArm(t[i]) ? move : keep).AddRange(new[] { t[i], t[i + 1], t[i + 2] });
        foreach (int i in t.Where(OnArm).Distinct())
        {
            var p = toBone.MultiplyPoint3x4(v[i]);
            v[i] = toMesh.MultiplyPoint3x4(new Vector3(p.x * 0.79f, p.y, p.z * 0.79f));   // 밴드 0.138 → 팔 0.11
        }
        m.vertices = v;
        m.SetTriangles(keep, band, false);
        m.SetTriangles(move, skin, false);
        return m;
    }
}
