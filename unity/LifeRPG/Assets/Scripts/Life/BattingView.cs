// 본편 야구 화면: 학교 작은 운동장을 야구장으로 쓴다 (골대는 잠깐 치운다). 투수는 지금 시기의 친구.
//   투수의 몸짓을 보고 있다가 공이 몸 앞에 올 때 Space 로 휘두른다. 공의 길과 맞았는지는 Core 의 BattingGame 이 정한다.
using LifeRpg.Core;
using UnityEngine;

public class BattingView : SportView
{
    static readonly Vector3 Plate = new(18.3f, 0, 29.5f);
    const float BallR = 0.07f, BatLong = 0.8f;
    BattingGame B => (BattingGame)Game;
    Transform bat, glove;
    int seen, contact;
    bool thrown;
    float happy;
    BattingGame.Phases last;
    Vector3 handNow;

    protected override string CountText => B.IsPractice ? "연습" : $"{B.Round} / {B.Rounds}";

    protected override void Setup()
    {
        fwd = Vector3.forward;
        side = Vector3.right;
        origin = Plate;
        foreach (var p in LifeProp.Find("goal-south", "goal-north")) Hide(p.gameObject);
        CallRival("stage");
        MakeBall(BallR, p => Mathf.Abs(Mathf.Abs(p.z) - 0.62f - 0.3f * p.y * p.y) < 0.05f ? new Color(0.8f, 0.16f, 0.14f) : new Color(0.97f, 0.96f, 0.92f));
        // 흙 자리 · 홈 · 투수판 · 선 (경기 동안만)
        Material dirt = Mat(Palette.Hex(0xA9713F), 0, 0.05f), chalk = Mat(Palette.Hex(0xF1EFE6), 0.12f, 0.1f);
        Shape(PrimitiveType.Cylinder, set, W(0, 0.056, 0), new Vector3(3.3f, 0.006f, 3.3f), dirt, false);
        Shape(PrimitiveType.Cylinder, set, W(0, 0.056, 11.3), new Vector3(2.4f, 0.006f, 2.4f), dirt, false);
        Shape(PrimitiveType.Cube, set, W(0, 0.068, 0), new Vector3(0.44f, 0.02f, 0.3f), chalk, false);
        Shape(PrimitiveType.Cube, set, W(0, 0.066, -0.15), new Vector3(0.31f, 0.02f, 0.31f), chalk, false).rotation = Quaternion.Euler(0, 45, 0);
        Shape(PrimitiveType.Cube, set, W(0, 0.07, 11.3), new Vector3(0.6f, 0.03f, 0.15f), chalk, false);
        foreach (int s in new[] { -1, 1 })
        {
            Shape(PrimitiveType.Cube, set, W(s * 2.7, 0.055, 2.7), new Vector3(0.07f, 0.008f, 5.2f), chalk, false).rotation = Quaternion.Euler(0, 45 * s, 0);
            Shape(PrimitiveType.Cube, set, W(s * 0.75, 0.064, 0), new Vector3(0.05f, 0.008f, 1.5f), chalk, false);
        }
        // 방망이: 손잡이에서 끝으로 굵어진다 (z 가 끝 쪽)
        Material wood = Mat(Palette.Hex(0xC98B4B), 0, 0.45f), grip = Mat(Palette.Hex(0x2B2E36));
        bat = new GameObject("Bat").transform;
        bat.SetParent(set, false);
        void Rod(float from, float to, float r, Material m) { var c = Shape(PrimitiveType.Cylinder, bat, new Vector3(0, 0, (from + to) / 2), new Vector3(r * 2, (to - from) / 2, r * 2), m); c.localRotation = Quaternion.Euler(90, 0, 0); }
        Rod(-0.05f, -0.02f, 0.034f, grip); Rod(-0.03f, 0.22f, 0.02f, grip); Rod(0.2f, 0.42f, 0.026f, wood); Rod(0.4f, 0.56f, 0.036f, wood); Rod(0.54f, BatLong, 0.045f, wood);
        glove = Shape(PrimitiveType.Sphere, set, Vector3.zero, new Vector3(0.2f, 0.24f, 0.13f), Mat(Palette.Hex(0x7A4322), 0, 0.35f));
        seen = contact = 0;
        thrown = false;
        happy = 0;
        last = B.Phase;
        handNow = W(0, 1, 11);
        Place(me, W(-0.78, 0, 0), side);
        if (rival != null) Place(rival, W(0, 0, 11.45), -fwd);
    }

    protected override void AutoPlay()
    {
        if (B.Phase == BattingGame.Phases.Flying && !B.Current.Swung && B.PhaseTime >= B.Current.FlightTime - B.Config.SwingDelay + AutoError) B.Press("space");
    }

    protected override void Track(float dt)
    {
        if (B.Phase != last)
        {
            if (B.Phase == BattingGame.Phases.Windup) thrown = false;
            last = B.Phase;
        }
        if (!thrown && B.Phase == BattingGame.Phases.Flying) { thrown = true; Sfx.I?.Play("swish", 0.35f); }
        var p = B.Current;
        if (B.SwingTime >= 0 && B.SwingTime < dt + 0.02f && p.Swung) Sfx.I?.Play("swish", 0.7f);
        if (B.Marks.Count != seen)
        {
            seen = B.Marks.Count;
            contact = 0;
            Say(BattingGame.Label(p), B.Marks[^1], 1.9f);
            switch (p.Outcome)
            {
                case BatOutcome.HomeRun: Sfx.I?.Play("bat", 1); Sfx.I?.Play("great", 0.7f); Pop(ball.position, Palette.Hazard, 12, 0.05f); break;
                case BatOutcome.Hit: Sfx.I?.Play("bat", 0.85f); Sfx.I?.Play("good", 0.5f); Pop(ball.position, Palette.Social, 7, 0.05f); break;
                case BatOutcome.Foul: Sfx.I?.Play("bat", 0.45f); break;
                default: Sfx.I?.Play("bump", 0.6f); break;
            }
            score.text = B.Hits > 0 ? $"{B.Hits}안타" : "";
        }
        if (B.Phase == BattingGame.Phases.After && p.Path != null)
            while (contact < p.Path.Contacts.Count && p.Path.Contacts[contact].Time <= B.PhaseTime)
            {
                var c = p.Path.Contacts[contact++];
                Sfx.I?.Play(c.Kind == BallHit.Wall ? "net" : "bounce", Mathf.Clamp01((float)c.Speed / 12) * 0.5f);
            }
    }

    protected override (Vector3, Vector3, float) Camera()
    {
        // 타자 오른쪽 뒤에서 투수와 공을 마주 본다. 맞으면 공을 따라 본다
        var pos = W(1.15, 2.0, -3.8);
        Vector3 look = W(0.1, 0.75, 8);
        float fov = 41;
        if (B.Phase == BattingGame.Phases.After && B.Current.Path != null && ball)
        {
            float k = Smooth(0.05f, 0.5f, (float)B.PhaseTime);
            look = Vector3.Lerp(look, ball.position, 0.75f * k);
            pos += Vector3.up * (0.5f * k);
        }
        return (pos, look, fov);
    }

    protected override void Pose(float dt)
    {
        var p = B.Current;
        float t = (float)B.PhaseTime, size = me.Size;
        Pitcher(dt, t);

        // ---- 공 ----
        float grow = 1;
        bool show = true;
        switch (B.Phase)
        {
            case BattingGame.Phases.Flying:
            {
                var (x, y, z) = B.PitchAt(p, t);
                MoveBall(Vector3.Lerp(handNow, W(x, y, z), Smooth(0, 0.12f, t)), BallR);
                grow = Mathf.Lerp(1.7f, 1.15f, t / (float)p.FlightTime);   // 멀리서도 공이 보이게
                break;
            }
            case BattingGame.Phases.After when p.Path != null:
            {
                var (x, y, z) = p.Path.At(t);
                // 맞은 자리(방망이)에서 부드럽게 이어진다
                var (bx, by, bz) = B.PitchAt(p, p.FlightTime + p.Off);
                MoveBall(W(x, y, z) + (W(bx, by, bz) - W(0, B.Config.ContactHeight, 0)) * (1 - Smooth(0, 0.25f, t)), BallR);
                grow = 1.2f + Mathf.Clamp01((float)z / 26) * 3f;   // 멀리 가도 보이게 (커진 만큼 들어 땅에 묻히지 않게)
                ball.position += Vector3.up * (BallR * (grow - 1));
                break;
            }
            case BattingGame.Phases.After: show = false; break;
            default:
                MoveBall(handNow, BallR);
                show = B.Phase != BattingGame.Phases.Reset || t > B.Config.ResetSeconds * 0.5;
                break;
        }
        if (Ending) show = p.Path != null;
        ball.gameObject.SetActive(show);
        ball.localScale = Vector3.one * BallR * 2 * grow;

        // ---- 타자: 공 쪽을 옆으로 보고 서서, 허리를 돌리며 휘두른다 ----
        bool good = p.Made && (B.Phase == BattingGame.Phases.After && t > 0.55f || Ending);
        happy = Mathf.MoveTowards(happy, good ? 1 : 0, dt * 3);
        float sw = (float)B.SwingTime, hit = (float)B.Config.SwingDelay;
        // 빨리 치면 공이 앞에, 늦게 치면 뒤에 있다: 몸을 그쪽으로 옮기고 방망이도 그 자리에서 만난다
        float gap = p.Swung && Mathf.Abs((float)p.Off) <= (float)B.Config.FoulWindow ? (float)B.PitchAt(p, p.FlightTime + p.Off).z : 0;
        float lunge = Mathf.Clamp(gap * 0.6f, -0.6f, 0.6f), meet = 90 + Mathf.Atan2(gap - lunge, 0.5f) * Mathf.Rad2Deg;
        float turn, rise, lift;   // turn: 뒤(투수 반대쪽) 0° → 공 앞 90° → 투수 쪽 180° …, rise: 방망이가 들린 각도, lift: 손 높이
        float back = B.Phase == BattingGame.Phases.Reset ? Smooth(0.1f, 0.7f, t) : 0;
        if (sw < 0) { float w = 0.5f + 0.5f * Mathf.Sin(Time.time * 4); (turn, rise, lift) = (-15 + 6 * w, 58 + 6 * w, 0.02f); }
        else if (sw < hit) { float u = sw / hit; u *= u * (1.6f - 0.6f * u); (turn, rise, lift) = (Mathf.Lerp(-15, meet, u), Mathf.Lerp(58, 0, Mathf.Clamp01(u * 1.5f)), Mathf.Lerp(0.02f, -1, u)); }
        else { float u = Smooth(hit, hit + 0.24f, sw); (turn, rise, lift) = (Mathf.Lerp(meet, 262, u), Mathf.Lerp(0, 38, u), Mathf.Lerp(-1, 0.05f, u)); }
        if (back > 0) (turn, rise, lift) = (Mathf.Lerp(turn, -15, back), Mathf.Lerp(rise, 58, back), Mathf.Lerp(lift, 0.02f, back));
        float load = B.Phase == BattingGame.Phases.Windup ? Smooth(0.6f, 1.2f, t) : B.Phase == BattingGame.Phases.Flying ? 1 : 0;
        float through = sw < 0 ? 0 : Smooth(0, hit + 0.1f, sw) * (1 - back);
        float hop = happy * Mathf.Abs(Mathf.Sin(Time.time * 8));
        if (!Ending || me.me) Place(me, W(-0.78, 0, 0) + fwd * (0.1f * through + lunge * (sw < 0 ? 0 : Smooth(0, hit, sw)) * (1 - back)), Quaternion.AngleAxis(-38 * through, Vector3.up) * side);
        Stand(me, 0.3f + 0.1f * load - 0.15f * through + 0.15f * happy * (1 - hop), hop * 2.5f + 0.4f * through * (1 - happy), 0, 12 - 6 * through, Mathf.Lerp(20 + 14 * load, -34, through), -4, 14);
        if (me.rig && me.rig.head)
        {
            // 공을 본다
            var see = show ? ball.position : W(0, 1.1, 8);
            var d = me.root.InverseTransformDirection(see - me.rig.head.position);
            float yaw = Mathf.Clamp(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -75, 75), twist = Mathf.Lerp(20 + 14 * load, -34, through);
            me.rig.head.localRotation = Quaternion.Euler(-4, yaw - twist, 0);
        }
        // 손은 몸통 둘레를 돌고 방망이가 그 앞을 지난다
        Vector3 Dir(float deg) => Quaternion.AngleAxis(-deg, Vector3.up) * -fwd;
        var chest = me.Shoulders; chest.y = me.root.position.y;
        float shoulder = me.Shoulders.y - me.root.position.y, low = (float)B.Config.ContactHeight;
        var aim = Dir(turn) * Mathf.Cos(rise * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(rise * Mathf.Deg2Rad);
        var hands = chest + Dir(Mathf.Clamp(turn * 0.72f + 18, 0, 150)) * (0.34f * size) + Vector3.up * (lift < 0 ? Mathf.Lerp(shoulder, low, -lift) : shoulder + lift);
        if (happy > 0) { hands = Vector3.Lerp(hands, me.Shoulders + me.root.forward * 0.2f + Vector3.up * (0.34f * size), happy); aim = Vector3.Slerp(aim, Vector3.up, happy * 0.8f); }
        bat.SetPositionAndRotation(hands, Quaternion.LookRotation(aim));
        if (!me.rig) return;
        Arm(me, true, hands + aim * 0.02f);
        Arm(me, false, hands + aim * 0.11f);
    }

    /// <summary>투수: 공을 모으고 → 왼발을 들었다가 → 내디디며 던진다</summary>
    void Pitcher(float dt, float t)
    {
        if (rival == null) { handNow = W(-0.35, 1.7, 11.2); return; }
        float total = (float)B.Config.WindupSeconds, s = rival.Size;
        float wind = B.Phase == BattingGame.Phases.Windup ? t / total : B.Phase == BattingGame.Phases.Flying ? 1 + t : B.Phase == BattingGame.Phases.After ? 3 : 0;
        float knee = Smooth(0.3f, 0.6f, wind) * (1 - Smooth(0.72f, 0.95f, wind)), step = Smooth(0.7f, 0.98f, wind) * (1 - Smooth(1.5f, 2.2f, wind));
        float cock = Smooth(0.45f, 0.78f, wind) * (1 - Smooth(0.86f, 1.0f, wind)), thrown = Smooth(0.86f, 1.12f, wind) * (1 - Smooth(1.5f, 2.2f, wind));
        Place(rival, W(0, 0.06, 11.45 - 0.35 * step), -fwd);
        Stand(rival, 0.14f + 0.2f * step, 0, 0, 4 + 24 * thrown - 6 * cock, 40 * cock - 35 * thrown, -8 - 10 * thrown, 8);
        if (!rival.rig) { handNow = W(-0.35, 1.5, 11.2); return; }
        if (knee > 0 && rival.thighL) { rival.thighL.localRotation = Quaternion.Euler(-85 * knee, 0, -6); rival.shinL.localRotation = Quaternion.Euler(80 * knee, 0, 0); }
        if (step > 0 && rival.thighL) { rival.thighL.localRotation *= Quaternion.Euler(-22 * step, 0, 0); rival.thighR.localRotation *= Quaternion.Euler(26 * step, 0, 0); }
        var chest = Near(rival, 0.03f, -0.16f, 0.26f);
        var behind = Near(rival, 0.42f, 0.16f, -0.2f);
        var over = Near(rival, 0.2f, 0.36f, 0.22f);
        var down = Near(rival, -0.1f, -0.34f, 0.3f);
        var right = Vector3.Lerp(Vector3.Lerp(chest, behind, Smooth(0.45f, 0.78f, wind)), over, Smooth(0.84f, 1.0f, wind));
        right = Vector3.Lerp(right, down, Smooth(1.0f, 1.2f, wind));
        right = Vector3.Lerp(right, chest, Smooth(1.6f, 2.3f, wind));
        var left = Vector3.Lerp(chest, Near(rival, -0.3f, 0.02f, 0.34f), cock);
        Arm(rival, false, right);
        Arm(rival, true, left);
        var gl = rival.rig.handL.TransformPoint(rival.rig.handOffset);
        glove.SetPositionAndRotation(gl + rival.root.forward * 0.05f, rival.root.rotation);
        if (wind <= 1.0001f || B.Phase == BattingGame.Phases.Reset) handNow = rival.rig.handR.TransformPoint(rival.rig.handOffset) + rival.root.forward * 0.05f;
    }
}
