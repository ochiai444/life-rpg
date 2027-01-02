// 본편의 상호작용 자리 (행동 · 친구 · 게시판 · 상점 · 알바 · 성적 · 휴식). BuildLife 가 놓고, LifeGame 이 단계에 맞게 켜고 끈다.
using System.Collections.Generic;
using UnityEngine;

public class LifeSpot : MonoBehaviour
{
    public static readonly List<LifeSpot> All = new();

    /// <summary>intel · strength · sense · social · rest · job · friend · board · shop · grades · door(집에 들어가기) · exit(나가기)</summary>
    public string key;
    public string label;
    public string icon;
    /// <summary>friend 일 때: "stage" 면 그 단계의 친구, 아니면 주민 id</summary>
    public string npc;
    /// <summary>다른 미니게임을 쓰는 자리 ("memory": 도서관, "field": 작은 운동장, "tennis": 테니스장)</summary>
    public string variant;
    public float reach = 2.4f;
    /// <summary>중 · 고등학생의 운동 자리. 이야기가 찾는 "체력 자리"(농구장)에는 들지 않는다</summary>
    public bool IsSport => show == "teen";
    /// <summary>teen(중 · 고등학생) · all · notUni · uni · work (알바할 수 있을 때)</summary>
    public string show = "all";
    /// <summary>home(아기 방) · town · house(집 안, LifeHouse 가 만든다)</summary>
    public string world = "town";
    /// <summary>이름표 높이</summary>
    public float labelY = 2.6f;
    public Transform marker;

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    void Update()
    {
        if (marker) marker.localRotation = Quaternion.Euler(0, Time.time * 90f, 0);
    }
}
