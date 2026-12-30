// 미니게임 규칙 (화면과 분리). 웹판 web/src/core/minigames.ts 와 같은 규칙·같은 숫자.
//   game.Update(dt) / game.Press(key) / game.Release(key) / game.Done / game.Grade
// key: "space" | "left" | "right" | "up" | "down"
using System;
using System.Collections.Generic;
using UnityEngine;

public enum Judge { Perfect, Good, Miss }

public abstract class MiniGame
{
    public bool Done;
    public float Time;
    public abstract float Ratio { get; }
    /// <summary>웹의 gradeFromRatio: PERFECT ≥0.95, GREAT ≥0.7, GOOD ≥0.4, 그 아래 BAD(=Miss)</summary>
    public Grade Grade => Ratio >= 0.95f ? Grade.Perfect : Ratio >= 0.7f ? Grade.Great : Ratio >= 0.4f ? Grade.Good : Grade.Miss;
    public virtual void Update(float dt) => Time += dt;
    public abstract void Press(string key);
    public virtual void Release(string key) { }

    protected static float Rand(System.Random rng) => (float)rng.NextDouble();
}

/// <summary>힘 조절 (농구 슛): Space 를 꾹 눌러 힘을 모으고 초록 칸에서 떼기. 3번</summary>
public class PowerGame : MiniGame
{
    public const float PAUSE = 1.5f;
    public readonly int Rounds;
    public readonly float Width;
    public int Round, Points;
    public float Power, Speed = 0.9f, PauseLeft, Center = 0.6f;
    public bool Holding;
    public Judge? Last;
    /// <summary>마지막 슛: 힘과 결과 (공 궤적에 쓴다). 날아가는 동안만 있다</summary>
    public (float power, Judge judge, bool shortShot)? Shot;
    int dir = 1;
    readonly System.Random rng;

    public PowerGame(System.Random rng, int rounds = 3, float width = 0.18f)
    {
        this.rng = rng;
        Rounds = rounds;
        Width = width;
        NewZone();
    }
    void NewZone() => Center = 0.4f + Rand(rng) * 0.45f;
    public (float lo, float hi) Zone => (Center - Width / 2, Center + Width / 2);
    public override float Ratio => Points / (2f * Rounds);

    public override void Update(float dt)
    {
        base.Update(dt);
        if (Done) return;
        if (PauseLeft > 0)
        {
            PauseLeft -= dt;
            if (PauseLeft <= 0)
            {
                Shot = null;
                if (Round >= Rounds) Done = true;
                else NewZone();
            }
            return;
        }
        if (!Holding) return;
        Power += dir * Speed * dt;
        if (Power >= 1) { Power = 1; dir = -1; }
        else if (Power <= 0) { Power = 0; dir = 1; }
    }

    public override void Press(string key)
    {
        if (key != "space" || Done || PauseLeft > 0 || Holding) return;
        Holding = true;
        Power = 0;
        dir = 1;
    }

    public override void Release(string key)
    {
        if (key != "space" || !Holding) return;
        Holding = false;
        float d = Mathf.Abs(Power - Center);
        if (d <= Width / 4) { Points += 2; Last = Judge.Perfect; }
        else if (d <= Width / 2) { Points += 1; Last = Judge.Good; }
        else Last = Judge.Miss;
        Shot = (Power, Last.Value, Power < Center);
        Round++;
        Speed += 0.25f;
        PauseLeft = PAUSE;
    }
}

/// <summary>졸음 참기 (야간 자율학습): 졸음 게이지가 빨간 칸에 오면 Space. 너무 일찍 누르면 딴짓, 늦으면 꾸벅</summary>
public class AwakeGame : MiniGame
{
    public const float DURATION = 10f, RED = 0.6f, GOAL = 1f;
    public float Sleepy, Pages, Doze;
    public int Dozes, Fidgets, Wakes;
    public Judge? Last;
    float rate = 0.3f;
    readonly System.Random rng;

    public AwakeGame(System.Random rng) => this.rng = rng;
    public float Remaining => Mathf.Max(0, DURATION - Time);
    public override float Ratio => Mathf.Clamp01(Pages / GOAL - Fidgets * 0.06f - Dozes * 0.15f);

    public override void Update(float dt)
    {
        base.Update(dt);
        if (Done) return;
        if (Time >= DURATION) { Done = true; return; }
        if (Doze > 0)
        {
            Doze -= dt;
            if (Doze <= 0) Sleepy = 0.2f;
            return;
        }
        Pages += dt * 0.11f;
        Sleepy += rate * dt;
        if (Sleepy >= 1)
        {
            Dozes++;
            Doze = 1.2f;
            Last = Judge.Miss;
        }
    }

    public override void Press(string key)
    {
        if (key != "space" || Done || Doze > 0) return;
        if (Sleepy >= RED)
        {
            Last = Sleepy >= 0.85f ? Judge.Good : Judge.Perfect;
            Sleepy = 0;
            Wakes++;
            rate = 0.28f + Rand(rng) * 0.22f;
        }
        else
        {
            Fidgets++;
            Last = Judge.Miss;
        }
    }
}

/// <summary>리듬 (댄스): 화살표가 판정선에 닿을 때 그 줄의 키. 줄 1개(Space) 또는 3개(← ↓ →)</summary>
public class RhythmGame : MiniGame
{
    public const int NOTES = 8;
    public const float LEAD = 1.2f, PERFECT = 0.09f, GOOD = 0.18f;
    public readonly int LaneCount;
    public readonly List<float> Notes = new();
    public readonly List<int> Lanes = new();
    public readonly Judge?[] Judged = new Judge?[NOTES];
    public Judge? Last;
    public int LastLane;
    static readonly string[][] Keys3 = { new[] { "left" }, new[] { "down" }, new[] { "right" } };

    public RhythmGame(System.Random rng, int laneCount = 1)
    {
        LaneCount = laneCount;
        float t = LEAD + 0.3f;
        float[] gaps = laneCount > 1 ? new[] { 0.6f, 0.6f, 0.75f, 0.9f } : new[] { 0.45f, 0.6f, 0.6f, 0.9f };
        for (int i = 0; i < NOTES; i++)
        {
            Notes.Add(t);
            Lanes.Add(rng.Next(laneCount));
            t += gaps[rng.Next(gaps.Length)];
        }
    }

    public int LaneOf(string key)
    {
        if (LaneCount == 1) return key == "space" ? 0 : -1;
        for (int i = 0; i < LaneCount; i++) if (Array.IndexOf(Keys3[i], key) >= 0) return i;
        return -1;
    }

    public int Points
    {
        get
        {
            int s = 0;
            foreach (var j in Judged) s += j == Judge.Perfect ? 2 : j == Judge.Good ? 1 : 0;
            return s;
        }
    }
    public override float Ratio => Points / (2f * NOTES);

    public override void Update(float dt)
    {
        base.Update(dt);
        for (int i = 0; i < NOTES; i++)
            if (Judged[i] == null && Time - Notes[i] > GOOD) { Judged[i] = Judge.Miss; Last = Judge.Miss; }
        if (Time > Notes[NOTES - 1] + 0.5f) Done = true;
    }

    public override void Press(string key)
    {
        int lane = LaneOf(key);
        if (lane < 0 || Done) return;
        int best = -1;
        for (int i = 0; i < NOTES; i++)
        {
            if (Judged[i] != null || Lanes[i] != lane) continue;
            if (best < 0 || Mathf.Abs(Notes[i] - Time) < Mathf.Abs(Notes[best] - Time)) best = i;
        }
        if (best < 0) return;
        float off = Mathf.Abs(Notes[best] - Time);
        if (off <= PERFECT) Judged[best] = Judge.Perfect;
        else if (off <= GOOD) Judged[best] = Judge.Good;
        else if (off <= 0.3f) Judged[best] = Judge.Miss;
        else return;
        Last = Judged[best];
        LastLane = lane; // 판정이 난 줄만 (빈 줄을 눌러도 동작이 바뀌지 않게)
    }
}

/// <summary>줍기 (봉사활동): 제한 시간 안에 방향키로 움직여 쓰레기를 모두 줍는다</summary>
public class CollectGame : MiniGame
{
    public const float TIME = 14f, AREA = 4.2f, SPEED = 3.4f;
    public const int COUNT = 8;
    public float X, Z;
    public readonly List<(float x, float z)> Items = new();
    public readonly bool[] Got = new bool[COUNT];
    readonly HashSet<string> held = new();

    public CollectGame(System.Random rng)
    {
        for (int i = 0; i < COUNT; i++)
        {
            float a = i / (float)COUNT * Mathf.PI * 2 + Rand(rng) * 0.5f;
            float r = 1.6f + Rand(rng) * (AREA - 1.8f);
            Items.Add((Mathf.Cos(a) * r, Mathf.Sin(a) * r));
        }
    }

    public int Count
    {
        get
        {
            int n = 0;
            foreach (var g in Got) if (g) n++;
            return n;
        }
    }
    public float Remaining => Mathf.Max(0, TIME - Time);
    public override float Ratio => Count / (float)COUNT;

    public override void Update(float dt)
    {
        base.Update(dt);
        if (Done) return;
        float dx = (held.Contains("right") ? 1 : 0) - (held.Contains("left") ? 1 : 0);
        // 웹은 화면 아래(+z)가 "down". Unity 동네는 카메라가 -z 쪽에서 보므로 "up"이 +z
        float dz = (held.Contains("up") ? 1 : 0) - (held.Contains("down") ? 1 : 0);
        float len = Mathf.Sqrt(dx * dx + dz * dz);
        if (len > 0)
        {
            float lim = AREA + 0.4f;
            X = Mathf.Clamp(X + dx / len * SPEED * dt, -lim, lim);
            Z = Mathf.Clamp(Z + dz / len * SPEED * dt, -lim, lim);
        }
        for (int i = 0; i < COUNT; i++)
            if (!Got[i] && Mathf.Sqrt((Items[i].x - X) * (Items[i].x - X) + (Items[i].z - Z) * (Items[i].z - Z)) < 0.65f) Got[i] = true;
        if (Count == COUNT || Time >= TIME) Done = true;
    }

    public override void Press(string key)
    {
        if (key is "left" or "right" or "up" or "down") held.Add(key);
    }
    public override void Release(string key) => held.Remove(key);
}
