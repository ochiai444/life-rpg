// 본편 축구 화면: 학교 작은 운동장에서 피규어 주인공이 직접 프리킥을 찬다. 골키퍼는 축구부 박 코치.
//   ← → 로 방향(바닥의 점선이 따라 돈다), Space 를 누르고 있으면 몇 걸음 물러나며 힘을 모으고 떼면 달려가 찬다.
//   공의 길 · 골키퍼가 몸을 날리는 곳은 모두 Core 의 FreeKickSim 이 정한 그대로 보여 준다.
using LifeRpg.Core;
using UnityEngine;

public class FreeKickView : SportView
{
    /// <summary>북쪽 골대 가운데 (BuildLife 의 작은 운동장)</summary>
    public static readonly Vector3 GoalAt = new(18.3f, 0, 43.5f);

    FreeKickGame K => (FreeKickGame)Game;
    Transform[] dots;
    Vector3 goal, ballFrom, standFrom;
    int contact, seen;
    bool kicked, shown;
    FreeKickGame.Phases last;
    float happy;

    protected override bool UsesGauge => true;
    protected override string CountText => K.IsPractice ? "연습" : $"{K.Round} / {K.Rounds}";
    float R => (float)K.Config.BallRadius;
    Vector3 Spot(int i) { var (d, x) = K.Spots[Mathf.Min(i, K.Spots.Count - 1)]; return goal - fwd * (float)d - side * (float)x; }
    Vector3 Aimed => (goal + side * (float)K.Aim - origin).normalized;
    Vector3 StandAt(Vector3 at, float back) => at - fwd * back - side * 0.42f;

    protected override void Setup()
    {
        fwd = Vector3.forward;
        side = Vector3.right;
        goal = GoalAt;
        origin = Spot(0);
        foreach (var p in LifeProp.Find("goal-south")) Hide(p.gameObject);
        CallRival("coach");
        MakeBall(R, Football);
        var glow = Mat(Palette.Sodium, 1.2f);
        dots = new Transform[11];
        for (int i = 0; i < dots.Length; i++) dots[i] = Shape(PrimitiveType.Cube, set, Vector3.zero, new Vector3(0.1f, 0.012f, i == dots.Length - 1 ? 0.3f : 0.24f), glow, false);
        contact = seen = 0;
        kicked = shown = false;
        happy = 0;
        last = K.Phase;
        Place(me, StandAt(origin, 1.1f), fwd);
        MoveBall(W(0, R, 0), R);
    }

    /// <summary>흰 바탕에 검은 점 열두 개</summary>
    static Color Football(Vector3 p)
    {
        const float g = 1.618034f;
        float best = -1;
        foreach (var v in new[] { new Vector3(0, 1, g), new Vector3(0, 1, -g), new Vector3(1, g, 0), new Vector3(1, -g, 0), new Vector3(g, 0, 1), new Vector3(g, 0, -1) })
            best = Mathf.Max(best, Mathf.Abs(Vector3.Dot(p, v.normalized)));
        return best > 0.935f ? new Color(0.09f, 0.1f, 0.12f) : new Color(0.95f, 0.95f, 0.93f);
    }

    protected override void AutoPlay()
    {
        float want = Mathf.Clamp((K.KeeperX > 0 ? -1 : 1) * 1.8f + AutoError, -2.8f, 2.8f);
        if (K.Phase == FreeKickGame.Phases.Aim)
        {
            K.Release("left"); K.Release("right");
            if (Mathf.Abs((float)K.Aim - want) < 0.08f) { if (K.PhaseTime > 0.8f) K.Press("space"); }
            else K.Press(K.Aim < want ? "right" : "left");
        }
        else if (K.Phase == FreeKickGame.Phases.Charging) { K.Release("left"); K.Release("right"); if (K.Power >= 0.72f) K.Release("space"); }
    }

    protected override void Track(float dt)
    {
        var cur = K.Current;
        if (K.Results.Count != seen) { seen = K.Results.Count; contact = 0; kicked = shown = false; Sfx.I?.Play("swish", 0.3f); }
        if (K.Phase != last)
        {
            if (K.Phase == FreeKickGame.Phases.Reset) { ballFrom = ball.position; standFrom = me.root.position; }
            if (K.Phase == FreeKickGame.Phases.Aim) origin = Spot(K.Round);
            last = K.Phase;
        }
        if (K.Phase == FreeKickGame.Phases.Flight)
        {
            double t = K.BallTime;
            if (!kicked && t >= 0) { kicked = true; Sfx.I?.Play("kick", 0.5f + 0.5f * (float)cur.Power); }
            while (contact < cur.Path.Contacts.Count && cur.Path.Contacts[contact].Time <= t)
            {
                var c = cur.Path.Contacts[contact++];
                float s = Mathf.Clamp01((float)c.Speed / 9);
                switch (c.Kind)
                {
                    case BallHit.Post: Sfx.I?.Play("rim", 0.5f + 0.5f * s); break;
                    case BallHit.Keeper: Sfx.I?.Play("glove", 0.9f); break;
                    case BallHit.Net: Sfx.I?.Play("net", 0.9f); break;
                    case BallHit.Wall: Sfx.I?.Play("net", 0.5f); break;
                    default: Sfx.I?.Play("bounce", 0.2f + 0.6f * s); break;
                }
            }
            if (!shown && K.Judged)
            {
                shown = true;
                Say(FreeKickGame.Label(cur.Outcome), K.Marks[^1]);
                gauge.Mark((float)cur.Power, cur.Outcome switch { KickOutcome.Over => "너무 셈", KickOutcome.Weak => "약함", _ => cur.Made ? "골" : "" }, cur.Made ? Palette.Social : UiKit.Ink);
                if (cur.Made) { Pop(ball.position, Palette.Hazard, 14); Sfx.I?.Play("great", 0.6f); }
                score.text = K.Goals > 0 ? $"{K.Goals}골" : "";
            }
        }
        bool hold = K.Phase == FreeKickGame.Phases.Charging && !Ending;
        gauge.SetPower((float)K.Power, hold);
        gauge.SetValue($"{K.Distance:0.0}m");
        ChargeSound(hold, (float)K.Power);
    }

    protected override (Vector3, Vector3, float) Camera()
    {
        // 차는 사람 오른쪽 뒤에서 골대 전체와 공을 함께
        var at = K.Phase == FreeKickGame.Phases.Reset ? Spot(K.Round + 1) : origin;
        var pos = at - fwd * 5.1f + side * 1.35f + Vector3.up * 2.75f;
        var look = Vector3.Lerp(at, goal, 0.4f) + Vector3.up * 0.45f;
        if (K.Phase == FreeKickGame.Phases.Flight && ball) look = Vector3.Lerp(look, ball.position, 0.18f);
        return (pos, look, 44);
    }

    protected override void Pose(float dt)
    {
        var phase = Ending ? FreeKickGame.Phases.Aim : K.Phase;
        var cur = K.Current;
        float p = (float)K.Power, t = (float)K.BallTime, strike = (float)K.Config.StrikeSeconds;
        bool made = cur != null && cur.Made && shown;

        // ---- 공 ----
        if (K.Phase == FreeKickGame.Phases.Flight || Ending)
        {
            var (x, y, z) = cur.Path.At(Ending ? cur.Path.Duration : t);
            MoveBall(W(x, y, z), R);
        }
        else if (K.Phase == FreeKickGame.Phases.Reset)
        {
            float u = Smooth(0, 0.85f, (float)(K.PhaseTime / K.Config.ResetSeconds));
            var to = Spot(K.Round + 1) + Vector3.up * R;
            MoveBall(Vector3.Lerp(ballFrom, to, u) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * 1.3f), R);
        }
        else MoveBall(W(0, R, 0), R);

        // ---- 바닥의 방향 점선: 찰 곳을 향하고, 휘게 모으면 같이 휜다 ----
        bool aiming = phase is FreeKickGame.Phases.Aim or FreeKickGame.Phases.Charging && !Ending && !Counting;
        for (int i = 0; i < dots.Length; i++)
        {
            dots[i].gameObject.SetActive(aiming);
            float d = 0.55f + i * 0.42f, bend = (float)K.Spin * 0.035f;
            var at = origin + Aimed * d + side * (bend * d * d);
            dots[i].SetPositionAndRotation(at + Vector3.up * 0.075f, Quaternion.LookRotation(Aimed + side * (2 * bend * d)));
        }

        // ---- 차는 사람 ----
        float lean = 5, bendK = 0.12f, stride = 0, twist = 0;
        float kickT = -1;   // 오른발: −1 이면 그냥 서 있기
        happy = Mathf.MoveTowards(happy, made && (K.Phase == FreeKickGame.Phases.Flight || Ending) ? 1 : 0, dt * 4);
        switch (phase)
        {
            case FreeKickGame.Phases.Charging:
                Place(me, StandAt(origin, 1.1f + 0.45f * p), Aimed);
                me.walk += dt * 7 * (p < 1 ? 1 : 0);
                (stride, bendK, lean, twist) = (p < 1 ? 0.35f : 0, 0.15f + 0.3f * p, 6 + 10 * p, 18 * p);
                break;
            case FreeKickGame.Phases.Flight:
            {
                float u = Mathf.Clamp01((t + strike) / strike), from = 1.1f + 0.45f * (float)cur.Power;
                Place(me, StandAt(origin, Mathf.Lerp(from, 0.34f, u)), Aimed);
                kickT = t < 0 ? u - 1 : t;
                (bendK, lean, twist) = (0.2f, Mathf.Lerp(8, -8, Smooth(-0.05f, 0.15f, t)) * (1 - Smooth(0.5f, 0.9f, t)), Mathf.Lerp(18, -22, Smooth(-0.08f, 0.12f, t)) * (1 - Smooth(0.5f, 0.9f, t)));
                break;
            }
            case FreeKickGame.Phases.Reset:
            {
                float u = Smooth(0, 0.9f, (float)(K.PhaseTime / K.Config.ResetSeconds));
                var to = StandAt(Spot(K.Round + 1), 1.1f);
                Place(me, Vector3.Lerp(standFrom, to, u), fwd);
                me.walk += dt * 9;
                stride = (to - standFrom).magnitude > 0.1f && u < 1 ? 0.8f : 0;
                break;
            }
            default:
                if (Ending) break;
                Place(me, StandAt(origin, 1.1f), Aimed);
                bendK = 0.12f + 0.03f * Mathf.Sin(Time.time * 3);
                break;
        }
        float hop = happy * Mathf.Abs(Mathf.Sin(Time.time * 8));
        Stand(me, bendK + 0.25f * happy * (1 - hop), happy * hop * 2.5f, stride, lean, twist, cur != null && shown && !made && phase == FreeKickGame.Phases.Flight ? 16 : -6);
        if (me.rig && me.thighR && kickT > -1)
        {
            // 오른발을 뒤로 젖혔다가 공을 지나 앞으로
            float thigh, shin;
            if (kickT < 0) { float u = 1 + kickT; thigh = u < 0.55f ? Mathf.Lerp(0, 38, u / 0.55f) : Mathf.Lerp(38, -22, (u - 0.55f) / 0.45f); shin = u < 0.55f ? Mathf.Lerp(10, 80, u / 0.55f) : Mathf.Lerp(80, 12, (u - 0.55f) / 0.45f); }
            else { float up = Smooth(0, 0.13f, kickT), down = Smooth(0.3f, 0.65f, kickT); thigh = Mathf.Lerp(Mathf.Lerp(-22, -78, up), -5, down); shin = Mathf.Lerp(12, 8, up); }
            me.thighR.localRotation = Quaternion.Euler(thigh, 0, 5);
            me.shinR.localRotation = Quaternion.Euler(shin, 0, 0);
            me.footR.localRotation = Quaternion.Euler(kickT < 0.3f ? 30 : 0, 0, 0);
        }
        if (me.rig)
        {
            if (happy > 0.01f) Cheer(me, happy);
            else if (phase is FreeKickGame.Phases.Charging || phase == FreeKickGame.Phases.Flight && t < 0.7f)
            {
                // 팔을 벌려 균형 잡기
                float w = phase == FreeKickGame.Phases.Charging ? Mathf.Clamp01(p * 3) : 1 - Smooth(0.4f, 0.7f, t), f = phase == FreeKickGame.Phases.Flight ? Smooth(-0.1f, 0.12f, t) : 0;
                Arm(me, true, Near(me, -0.42f, -0.02f, Mathf.Lerp(0.16f, -0.1f, f)), w);
                Arm(me, false, Near(me, 0.4f, -0.12f, Mathf.Lerp(-0.14f, 0.12f, f)), w);
            }
        }
        Keeper(dt, t);
    }

    /// <summary>골키퍼: 좌우로 움직이다가 공이 올 자리로 몸을 날리고, 다음 공 전에 일어난다</summary>
    void Keeper(float dt, float t)
    {
        if (rival == null) return;
        var cur = K.Current;
        var line = goal - fwd * 0.45f;
        bool flying = (K.Phase == FreeKickGame.Phases.Flight || Ending) && cur != null && t > cur.DiveStart;
        float rise = K.Phase == FreeKickGame.Phases.Reset && cur != null ? 1 - Smooth(0.15f, 0.6f, (float)(K.PhaseTime / K.Config.ResetSeconds)) : flying ? 1 : 0;
        if (rise <= 0)
        {
            Place(rival, line + side * (float)(K.Phase == FreeKickGame.Phases.Flight ? cur.KeeperX : K.KeeperX), -fwd);
            rival.walk += dt * 6;
            Stand(rival, 0.42f, 0.1f, K.Phase == FreeKickGame.Phases.Flight ? 0 : 0.22f, 14, 0, -16, 12);
            if (!rival.rig) return;
            Arm(rival, true, Near(rival, -0.36f, -0.12f, 0.24f));
            Arm(rival, false, Near(rival, 0.36f, -0.12f, 0.24f));
            return;
        }
        float dive = (float)cur.DiveX, sgn = Mathf.Sign(dive), full = Mathf.Abs(dive) < 0.02f ? 0 : Mathf.Abs(dive) + 0.16f, s = rival.Size;
        if (K.Phase == FreeKickGame.Phases.Reset) t = (float)cur.Path.Duration;
        float u = Smooth((float)cur.DiveStart, (float)cur.DiveTime, t), fall = Mathf.InverseLerp((float)cur.DiveTime, (float)cur.DiveTime + 0.35f, t); fall *= fall;
        float top = 78 * Mathf.Clamp01(full / 1.05f), ang = Mathf.Lerp(top * u, full > 0.35f ? 88 : 0, fall) * rise;
        float shift = Mathf.Max(0, full - Mathf.Sin(top * Mathf.Deg2Rad) * 1.25f * s) * u + 0.25f * full * fall;
        float air = (Mathf.Max(0, (float)cur.DiveY - 0.75f) * 0.55f + 0.16f * full) * u;
        float height = Mathf.Lerp(air, full > 0.35f ? 0.2f * s : 0, fall) * rise;
        // 공이 다 지나간 자리에서 일어나 제자리로 걸어간다
        float x = (float)cur.KeeperX + sgn * shift;
        if (K.Phase == FreeKickGame.Phases.Reset) x = Mathf.Lerp(x, (float)K.KeeperX, 1 - rise);
        rival.root.position = line + side * x + Vector3.up * height;
        rival.root.rotation = Quaternion.AngleAxis(-sgn * ang, fwd) * Quaternion.LookRotation(-fwd);
        float open = full > 0.35f ? u : 0;
        Stand(rival, Mathf.Lerp(0.42f, 0.1f, open), open, 0, 6, 0, -14, 12);
        if (rival.rig && open > 0 && rival.thighL)
        {
            // 날아갈 때 위쪽 무릎을 든다
            bool upLeft = sgn > 0;   // 마주 보고 있어서 몸의 왼쪽이 경기장의 오른쪽
            (upLeft ? rival.thighR : rival.thighL).localRotation = Quaternion.Euler(-45 * open * rise, 0, upLeft ? 10 : -10);
            (upLeft ? rival.shinR : rival.shinL).localRotation = Quaternion.Euler(60 * open * rise, 0, 0);
        }
        if (!rival.rig) return;
        var hands = goal - fwd * 0.55f + side * ((float)cur.KeeperX + dive + sgn * (full > 0 ? 0.16f : 0)) + Vector3.up * Mathf.Max(0.15f, (float)cur.DiveY);
        if (fall > 0) hands = Vector3.Lerp(hands, rival.Shoulders + rival.root.up * 0.5f, fall);
        float w = Mathf.Clamp01(u * 2.5f) * rise;
        Arm(rival, true, hands + Vector3.up * 0.07f - rival.root.right * 0.08f, w);
        Arm(rival, false, hands - Vector3.up * 0.05f + rival.root.right * 0.08f, w);
    }
}
