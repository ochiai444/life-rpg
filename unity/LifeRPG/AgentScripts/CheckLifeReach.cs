// 본편 Life 씬 동네가 막히지 않는지 검사: unity command script run --file AgentScripts/CheckLifeReach.cs --entry CheckLifeReach.Run
// 주인공 충돌체(반지름 0.3 m, 높이 1.6 m)로 시작 자리에서 0.5 m 칸을 퍼져 나가며 갈 수 있는 곳을 찾고,
// 동네의 자리(LifeSpot)마다 닿는 거리(reach) 안에 갈 수 있는 칸이 있는지, 주민 자리 2 m 안에 갈 수 있는 칸이 있는지 본다.
using System.Collections.Generic;
using System.Linq;
using LifeRpg.Core;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class CheckLifeReach
{
    public static string Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Life.unity");
        Physics.SyncTransforms();
        var player = Object.FindFirstObjectByType<PlayerController>();
        player.gameObject.SetActive(false);
        const float step = 0.5f, R = 0.32f, Hgt = 1.81f;   // 가장 큰 캡슐: 반지름은 고등학생 0.32, 키는 대학생 1.7 x 1.06
        const int X0 = -70, X1 = 70, Z0 = -70, Z1 = 70;
        bool Free(Vector3 p) => !Physics.CheckCapsule(p + Vector3.up * (R + 0.05f), p + Vector3.up * (Hgt - R), R, ~0, QueryTriggerInteraction.Ignore);
        var seen = new HashSet<(int, int)>();
        var q = new Queue<(int, int)>();
        var start = ((int)Mathf.Round(0 / step), (int)Mathf.Round(-10 / step));
        q.Enqueue(start); seen.Add(start);
        while (q.Count > 0)
        {
            var (i, j) = q.Dequeue();
            foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                var n = (i + di, j + dj);
                if (n.Item1 * step < X0 || n.Item1 * step > X1 || n.Item2 * step < Z0 || n.Item2 * step > Z1 || seen.Contains(n)) continue;
                if (!Free(new Vector3(n.Item1 * step, 0, n.Item2 * step))) continue;
                seen.Add(n); q.Enqueue(n);
            }
        }
        bool Near(Vector3 p, float reach) => seen.Any(c => new Vector2(c.Item1 * step - p.x, c.Item2 * step - p.z).sqrMagnitude <= reach * reach);
        var bad = new List<string>();
        int spots = 0;
        foreach (var s in Object.FindObjectsByType<LifeSpot>(FindObjectsSortMode.None))
        {
            if (s.world != "town") continue;
            spots++;
            if (!Near(s.transform.position, s.reach * 0.9f)) bad.Add($"자리 '{s.label}' ({s.transform.position.x:F1}, {s.transform.position.z:F1})");
        }
        var data = GameData.FromFolder(System.IO.Path.Combine(Application.dataPath, "Resources", "Data"));
        int res = 0;
        foreach (var r in data.Residents)
        {
            res++;
            if (!Near(new Vector3((float)r.X, 0, (float)r.Z), 2f)) bad.Add($"주민 '{r.Name}' ({r.X:F1}, {r.Z:F1})");
        }
        player.gameObject.SetActive(true);
        return $"갈 수 있는 칸 {seen.Count} ({seen.Count * step * step:F0} m²), 자리 {spots}개 · 주민 {res}명 검사, 막힘 {bad.Count}" + (bad.Count > 0 ? ": " + string.Join(" / ", bad) : "");
    }
}
