// 동네의 평면도: BuildLife 가 길 · 보도 · 풀밭 · 물 · 집 · 나무를 놓을 때 여기에도 적고, TownMap 이 그대로 지도에 칠한다.
// 꾸밈은 재료별로 한 덩어리 메시로 합쳐서(TownMeshes) 물체 하나하나를 보고 지도를 그릴 수 없기 때문이다.
using System;
using System.Collections.Generic;
using UnityEngine;

public class TownPlan : MonoBehaviour
{
    public enum Kind { Road, Walk, Grass, Path, Mark, Water, House, Tree }

    [Serializable]
    public struct Shape
    {
        public Kind kind;
        [Tooltip("월드 (x, z) 꼭짓점. 나무는 가운데 하나만")] public Vector2[] points;
        [Tooltip("나무의 반지름")] public float radius;
    }

    public List<Shape> shapes = new();
}
