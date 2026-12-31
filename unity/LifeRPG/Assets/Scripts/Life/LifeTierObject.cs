using UnityEngine;

/// <summary>화질 단계(0 낮음, 1 중간, 2 높음)가 minTier 이상일 때만 켜지는 조명 · 반사 프로브 · 장식. LifeQuality 가 켜고 끈다.</summary>
public class LifeTierObject : MonoBehaviour
{
    public int minTier = 1;
    [Tooltip("높음에서만 이 조명이 그림자를 드리운다")] public bool shadowsOnHigh;
}
