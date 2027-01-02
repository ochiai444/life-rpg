using System.Collections.Generic;
using UnityEngine;

/// <summary>운동 미니게임이 잠깐 감추는 동네 물건 (골대 등). 이 아래 물건은 BuildLife.Bake 가 합치지 않는다.</summary>
public class LifeProp : MonoBehaviour
{
    public string id;

    /// <summary>지금 켜져 있는 것 중 이름이 맞는 것</summary>
    public static List<LifeProp> Find(params string[] ids)
    {
        var l = new List<LifeProp>();
        foreach (var p in FindObjectsByType<LifeProp>(FindObjectsSortMode.None)) if (System.Array.IndexOf(ids, p.id) >= 0) l.Add(p);
        return l;
    }
}
