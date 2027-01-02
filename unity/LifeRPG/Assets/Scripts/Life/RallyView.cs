// 본편 테니스 화면: 햇살 공원 북쪽의 작은 테니스장에서 지금 시기의 친구와 공을 주고받는다.
//   ← → 로 공이 올 자리(바닥의 동그라미)로 가서, 공이 왔을 때 Space 로 친다. 빨리 치면 왼쪽, 늦게 치면 오른쪽으로 간다.
//   공의 길과 점수는 Core 의 RallyGame 이 정한다.
using LifeRpg.Core;
using UnityEngine;

public class RallyView : SportView
{
    /// <summary>코트 가운데와 내가 보는 쪽 (BuildLife.TennisCourt)</summary>
    public static readonly Vector3 CourtAt = new(-42, 0, 34.5f);
    /// <summary>몸은 라켓 자리보다 이만큼 왼쪽에 선다: 공이 몸 오른쪽으로 와서 머리에 가리지 않는다</summary>
    const float Aside = 0.62f;
    const float BallR = 0.065f, Floor = 0.05f;
    RallyGame T => (RallyGame)Game;
    Transform mine, theirs, ring, shade;
    int seenHits, contact, seen;
    float rivalSwing = -1, happy, bounceT;
    bool sad;
    RallyBall ballSeen;
    Vector3 parked;
    int mySide = 1, sure;
    float step;

    protected override string CountText => T.IsPractice ? "연습" : $"{T.Round} / {T.Rounds}";

    protected override void Setup()
    {
        fwd = Vector3.left;
        side = Vector3.Cross(Vector3.up, fwd);
        origin = CourtAt;
        CallRival("stage");
        MakeBall(BallR, p => Mathf.Abs(p.y - 0.55f * Mathf.Sin(2 * Mathf.Atan2(p.z, p.x))) < 0.07f ? new Color(0.95f, 0.97f, 0.9f) : new Color(0.8f, 0.95f, 0.18f));
        ball.GetComponent<Renderer>().sharedMaterial.EnableKeyword("_EMISSION");
        ball.GetComponent<Renderer>().sharedMaterial.SetColor("_EmissionColor", new Color(0.3f, 0.36f, 0.05f));
        mine = Racket(Palette.Sodium);
        theirs = Racket(Palette.Court);
        var glow = Mat(Palette.Hazard, 1.1f);
        ring = new GameObject("Landing").transform;
        ring.SetParent(set, false);
        for (int i = 0; i < 16; i++)
        {
            float a = i / 16f * Mathf.PI * 2;
            Shape(PrimitiveType.Cube, ring, new Vector3(Mathf.Cos(a) * 0.5f, 0, Mathf.Sin(a) * 0.5f), new Vector3(0.05f, 0.012f, 0.13f), glow, false).localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0);
        }
        shade = Shape(PrimitiveType.Cylinder, set, Vector3.zero, new Vector3(0.2f, 0.004f, 0.2f), Mat(new Color(0.05f, 0.07f, 0.1f), 0, 0), false);
        sure = 0; step = 0;
        (seenHits, contact, seen, rivalSwing, happy, bounceT, sad, ballSeen) = (0, 0, 0, -1, 0, 0, false, null);
        parked = W(0, 1, T.Config.RivalLine);
        Place(me, W(-Aside, 0, -T.Config.PlayerLine - 0.3), fwd);
        if (rival != null) Place(rival, W(Aside, 0, T.Config.RivalLine + 0.3), -fwd);
    }

    /// <summary>라켓: 손잡이(원점)에서 z 쪽으로 머리</summary>
    Transform Racket(Color c)
    {
        var t = new GameObject("Racket").transform;
        t.SetParent(set, false);
        Material frame = Mat(c, 0, 0.5f), grip = Mat(Palette.Hex(0x22252C)), strings = Mat(Palette.Hex(0xE9EDEB), 0, 0.2f);
        Shape(PrimitiveType.Cube, t, new Vector3(0, 0, 0.04f), new Vector3(0.035f, 0.035f, 0.18f), grip);
        Shape(PrimitiveType.Cube, t, new Vector3(0, 0, 0.18f), new Vector3(0.025f, 0.025f, 0.12f), frame);
        const int N = 14;
        for (int i = 0; i < N; i++)
        {
            float a = i / (float)N * Mathf.PI * 2, x = Mathf.Cos(a) * 0.125f, z = 0.38f + Mathf.Sin(a) * 0.16f;
            var s = Shape(PrimitiveType.Cube, t, new Vector3(x, 0, z), new Vector3(0.022f, 0.028f, 0.075f), frame);
            s.localRotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(a) * 0.125f, 0, Mathf.Cos(a) * 0.16f));
        }
        for (int i = -2; i <= 2; i++)
        {
            float x = i * 0.042f, z = i * 0.054f;
            Shape(PrimitiveType.Cube, t, new Vector3(x, 0, 0.38f), new Vector3(0.006f, 0.006f, 0.3f * Mathf.Sqrt(1 - x * x / 0.0169f)), strings, false);
            Shape(PrimitiveType.Cube, t, new Vector3(0, 0, 0.38f + z), new Vector3(0.24f * Mathf.Sqrt(1 - z * z / 0.0272f), 0.006f, 0.006f), strings, false);
        }
        t.localScale = Vector3.one * 1.3f;   // 머리가 큰 몸에 맞춰 조금 크게
        return t;
    }

    protected override void AutoPlay()
    {
        T.Release("left"); T.Release("right");
        if (T.Phase != RallyGame.Phases.Coming) return;
        float d = (float)(T.Ball.X - T.PlayerX);
        if (Mathf.Abs(d) > 0.15f) T.Press(d > 0 ? "right" : "left");
        if (T.PhaseTime >= T.Ball.Arrive - T.Config.SwingDelay + AutoError) T.Press("space");
    }

    protected override void Track(float dt)
    {
        if (T.Ball != null && T.Ball != ballSeen)
        {
            ballSeen = T.Ball;
            contact = 0;
            if (T.Ball.FromRival)
            {
                // 상대가 받았으니 방금 친 공은 들어간 것: 이제 점수에 넣는다 (나간 공의 점수를 보여 줬다가 빼지 않게)
                sure = T.Points + (T.IsPractice ? 0 : T.RallyPoints);
                if (T.Hits > 0 && !T.IsPractice) score.text = $"{T.Hits}번 · {sure}점";
                rivalSwing = 0; Sfx.I?.Play("racket", 0.55f); }
            else { Sfx.I?.Play("racket", 1); Pop(ball.position, Palette.Hazard, 5, 0.045f); }
        }
        if (rivalSwing >= 0 && (rivalSwing += dt) > 0.6f) rivalSwing = -1;
        bounceT = Mathf.Max(0, bounceT - dt);
        if (T.Hits != seenHits)
        {
            seenHits = T.Hits;
            if (seenHits > 0) score.text = T.IsPractice ? $"{seenHits}번" : $"{seenHits}번 · {sure}점";
        }
        if (T.Ball != null && T.Phase is RallyGame.Phases.Coming or RallyGame.Phases.Going)
            while (contact < T.Ball.Path.Contacts.Count && T.Ball.Path.Contacts[contact].Time <= T.PhaseTime) { contact++; bounceT = 0.12f; Sfx.I?.Play("bounce", 0.4f); }
        if (T.Marks.Count != seen)
        {
            seen = T.Marks.Count;
            int n = T.Counts[^1];
            sad = T.End != RallyEnd.Win;
            Say(RallyGame.Label(T.End, T.Off) + (T.IsPractice || n == 0 ? "" : $"  +{n * (n + 1) / 2}점"), T.Marks[^1], 1.7f);
            score.text = T.Points > 0 ? $"{T.Points}점" : "";
            parked = ball.position;
            if (!sad) { Sfx.I?.Play("great", 0.7f); Pop(ball.position + Vector3.up * 0.3f, Palette.Hazard, 14); }
            else Sfx.I?.Play("bump", 0.5f);
        }
    }

    protected override (Vector3, Vector3, float) Camera()
    {
        // 내 뒤 높은 곳에서 코트 전체를. 옆으로 움직이면 조금 따라간다
        float x = (float)T.PlayerX * 0.45f;
        return (W(x + 0.7f, 4.6, -T.Config.PlayerLine - 5.6), W(x * 0.6f, 0, -1.3), 43);
    }

    protected override void Pose(float dt)
    {
        // ---- 공 ----
        bool has = T.Ball != null && T.Phase is RallyGame.Phases.Coming or RallyGame.Phases.Going or RallyGame.Phases.Over;
        double t = T.PhaseTime;
        if (T.Ball != null && (T.Phase == RallyGame.Phases.Over || Ending))
        {
            // 끝난 공은 가던 쪽으로 조금 더 튀어 가다 멈춘다
            var (x0, _, z0) = T.Ball.Path.At(T.Ball.Path.Duration);
            float u = Ending ? 1 : Mathf.Clamp01((float)t / 1.0f), e = 1 - (1 - u) * (1 - u);
            MoveBall(Vector3.Lerp(parked, W(x0, BallR + Floor, z0), e) + Vector3.up * (Mathf.Abs(Mathf.Sin(u * 7)) * 0.35f * (1 - u)), BallR);
        }
        else if (has) { var (x, y, z) = T.Ball.Path.At(t); MoveBall(W(x, y + Floor, z), BallR); }
        else MoveBall(rival?.rig ? rival.rig.handL.TransformPoint(rival.rig.handOffset) + Vector3.up * 0.05f : W(0, 1, T.Config.RivalLine), BallR);
        var b = ball.position;
        ball.localScale = Vector3.one * (BallR * 2 * Mathf.Lerp(1.6f, 2.7f, Mathf.InverseLerp(-8, 8, Vector3.Dot(b - origin, fwd))));   // 먼 공도 보이게
        shade.position = new Vector3(b.x, Floor + 0.012f, b.z);
        shade.localScale = new Vector3(1, 0.02f, 1) * (0.16f + 0.05f * Mathf.Clamp01(b.y));
        // 공이 올 자리: 받는 줄의 동그라미
        bool coming = T.Phase == RallyGame.Phases.Coming && !Ending;
        ring.gameObject.SetActive(coming);
        if (coming)
        {
            ring.position = W(T.Ball.X, Floor + 0.02, -T.Config.PlayerLine + 0.1);
            float near = Mathf.Clamp01((float)(1 - t / T.Ball.Arrive));
            ring.localScale = Vector3.one * (1 + 0.5f * near);
        }

        // ---- 나 ----
        bool won = !sad && (T.Phase == RallyGame.Phases.Over || Ending) && T.Ball != null;
        happy = Mathf.MoveTowards(happy, won ? 1 : 0, dt * 4);
        bool run = T.Moving != 0 && T.Phase is not RallyGame.Phases.Over && !Ending;
        if (T.SwingTime < 0 && T.Ball != null) mySide = T.Ball.X >= T.PlayerX - Aside ? 1 : -1;
        // 빨리 치면 앞으로, 늦게 치면 뒤로 한 걸음 옮겨 공이 있는 자리에서 친다
        float want = T.SwingTime >= 0 && T.SwingTime < 0.3 ? Mathf.Clamp((float)(T.MeetZ + T.Config.PlayerLine), -1.2f, 1.2f) * 0.85f : 0;
        step = Mathf.MoveTowards(step, want, dt * (want != 0 ? 11 : 3.5f));
        Player(me, mine, W(T.PlayerX - Aside, Floor, -T.Config.PlayerLine - 0.3 + step), fwd, run ? T.Moving : 0, (float)T.SwingTime, mySide, happy, dt);
        // ---- 상대 ----
        if (rival == null) return;
        float gap = (float)(T.RivalGoal - T.RivalX);
        int rs = ballSeen != null ? (ballSeen.FromRival ? (ballSeen.Path.X[0] >= T.RivalX + Aside ? -1 : 1) : ballSeen.X >= T.RivalX + Aside ? -1 : 1) : 1;
        Player(rival, theirs, W(T.RivalX + Aside, Floor, T.Config.RivalLine + 0.3), -fwd, Mathf.Abs(gap) > 0.05f ? -(int)Mathf.Sign(gap) : 0, rivalSwing >= 0 ? rivalSwing + (float)T.Config.SwingDelay : -1, rs, 0, dt);
    }

    /// <summary>한 사람의 자세: 잔걸음 · 라켓 휘두르기. moving · swingSide 는 그 사람이 보는 쪽 기준 (+ 오른쪽)</summary>
    void Player(Body b, Transform racket, Vector3 at, Vector3 face, int moving, float swing, int swingSide, float joy, float dt)
    {
        float delay = (float)T.Config.SwingDelay, s = b.Size;
        // 휘두르기 u: −1 뒤로 뺌 → 0 맞음 → 1 끝까지
        float u = swing < 0 ? -2 : swing < delay ? Mathf.Lerp(-1, 0, swing / delay) : Mathf.Min(1, (swing - delay) / 0.22f), w = swing < 0 ? 0 : 1 - Smooth(delay + 0.22f, 0.45f, swing);
        float hop = joy * Mathf.Abs(Mathf.Sin(Time.time * 8));
        float twist = swing < 0 ? 0 : swingSide * Mathf.Lerp(42, -32, Mathf.InverseLerp(-1, 1, u)) * w;
        Place(b, at, Quaternion.AngleAxis(moving * 28, Vector3.up) * face);
        b.walk += dt * 13;
        Stand(b, 0.26f + 0.1f * w - 0.1f * joy, hop * 2.5f, moving != 0 ? 0.8f : 0.1f * (1 - joy), 12 - 6 * joy, twist - moving * 14, -10, 11);
        if (!b.rig) { racket.position = at + Vector3.up; return; }
        Vector3 rt = Vector3.Cross(Vector3.up, face), hand, aim;
        var sh = b.Shoulders;
        // 기다릴 때: 오른쪽 옆에 라켓을 들고
        Vector3 ready = sh + (face * 0.16f + rt * 0.36f - Vector3.up * 0.16f) * s, readyAim = (face * 0.35f + Vector3.up * 0.75f + rt * 0.45f).normalized;
        (hand, aim) = (ready, readyAim);
        if (w > 0)
        {
            float k = Mathf.InverseLerp(-1, 1, u), a = Mathf.Lerp(-55, 125, k) * Mathf.Deg2Rad;   // 옆 뒤 → 옆 → 앞 → 반대쪽
            var dir = rt * swingSide * Mathf.Cos(a) + face * Mathf.Sin(a);
            var h = sh + dir * (0.36f * s) + Vector3.up * (Mathf.Lerp(-0.34f, 0.12f, k) * s);
            hand = Vector3.Lerp(ready, h, w);
            aim = Vector3.Slerp(readyAim, (dir + Vector3.up * Mathf.Lerp(-0.25f, 0.5f, k)).normalized, w);
        }
        if (joy > 0) { hand = Vector3.Lerp(hand, sh + (rt * 0.3f + Vector3.up * 0.42f + face * 0.08f) * s, joy); aim = Vector3.Slerp(aim, Vector3.up, joy); }
        Arm(b, false, hand);
        if (joy > 0.01f) Arm(b, true, Near(b, -0.32f, 0.44f, 0.08f), joy);
        else if (b == rival && T.Phase == RallyGame.Phases.Serve) Arm(b, true, Near(b, -0.1f, -0.1f + 0.3f * Smooth(0.4f, 0.75f, (float)T.PhaseTime), 0.32f));
        else Arm(b, true, Near(b, -0.32f, -0.12f, 0.2f));
        var grip = b.rig.handR.TransformPoint(b.rig.handOffset);
        racket.SetPositionAndRotation(grip, Quaternion.LookRotation(aim, Mathf.Abs(Vector3.Dot(aim, face)) > 0.95f ? Vector3.up : face));
    }
}
