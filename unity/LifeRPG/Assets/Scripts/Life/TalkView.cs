// 본편 NPC 와 고르는 대화 화면: 주인공과 NPC 가 마주 서고, 카메라가 가까이 가서 두 사람이 함께 보인다.
// 흐름(무엇을 말하고 무엇을 기억하는지)은 Core 의 TalkRun. 여기서는 말풍선 · 대답 고르기 · 몸짓 · 카메라를 맡는다.
//   NPC 말풍선 → 대답 2~3개 (숫자 키, ↑↓ 와 Space/Enter, 마우스. 고르는 시간 제한 없음)
//   → 주인공 말풍선 → NPC 반응(끄덕임 · 웃음 · 손짓) → 이어지는 말이 있으면 한 번 더.
//   말풍선은 Space · 클릭으로 넘기고, 가만히 두어도 읽을 시간이 지나면 넘어간다. Esc 는 언제든 대화를 끝낸다.
using System;
using System.Collections.Generic;
using LifeRpg.Core;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DefaultExecutionOrder(50)]
public class TalkView : MonoBehaviour
{
    public bool Open { get; private set; }
    public TalkRun Run { get; private set; }
    /// <summary>지금 단계 (Play 모드 확인용)</summary>
    public string PhaseName => phase.ToString();
    public int Selected => selected;

    static readonly Color BubbleFill = new(0.98f, 0.975f, 0.955f), BubbleInk = new(0.04f, 0.035f, 0.035f), SelInk = new(0.03f, 0.025f, 0.03f),
        HeroFill = new(1f, 0.93f, 0.82f), NameInk = new(0.98f, 0.98f, 0.98f);
    const float BubbleW = 640, TypeSpeed = 34f;

    enum Phase { None, Intro, NpcSay, Choose, HeroSay, NpcReply, End }
    Phase phase;
    float phaseTime, readTime, heartTime;
    string sayText = "";
    int shown;
    TalkTurn turn;
    int selected;
    Action<TalkRun> onDone;

    // UI
    RectTransform root, npcBubble, heroBubble, choiceBox;
    Text npcText, heroText, npcName, heroName, hint, heartText;
    readonly List<(Image bg, Text num, Text text, Text tone)> rows = new();

    // 3D
    PlayerController pc;
    Transform npc;
    HeroRig heroRig, npcRig;
    Quaternion npcRestRot;
    Vector3 heroGoalFwd, npcGoalFwd;
    CinemachineCamera vcam;

    // 몸짓: 0 → 1 로 흘러가는 시간들
    sealed class Body
    {
        public HeroRig rig;
        public float talk, nod = -1, laugh = -1, tilt = -1;
    }
    readonly Body heroBody = new(), npcBody = new();

    // ---------------- 화면 만들기 ----------------
    public void Build(Transform canvas)
    {
        root = UiKit.Stretch(canvas, "Talk");
        // 말풍선을 넘기는 클릭 받기 (투명)
        var catcher = UiKit.Img(root, "Click", new Color(0, 0, 0, 0), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        catcher.rectTransform.anchorMin = Vector2.zero; catcher.rectTransform.anchorMax = Vector2.one;
        catcher.raycastTarget = true;
        catcher.gameObject.AddComponent<Button>().onClick.AddListener(Advance);
        // 위아래 영화 띠
        Bar(new Vector2(0.5f, 1)); Bar(new Vector2(0.5f, 0));

        npcBubble = Bubble("Npc Bubble", BubbleFill, Palette.Hex(0x3FA7FF), out npcText, out npcName);
        heroBubble = Bubble("Hero Bubble", HeroFill, Palette.Sodium, out heroText, out heroName);

        choiceBox = UiKit.Rect(root, "Choices", new Vector2(0.5f, 0), new Vector2(0, 120), new Vector2(1180, 300));
        for (int i = 0; i < 3; i++)
        {
            int k = i;
            var bg = UiKit.Img(choiceBox, "Choice" + i, UiKit.Fill, new Vector2(0.5f, 1), new Vector2(0, -i * 96), new Vector2(1180, 84), UiKit.Cut);
            bg.raycastTarget = true;
            var btn = bg.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => Pick(k));
            var trig = bg.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => { if (phase == Phase.Choose && selected != k) { selected = k; Sfx.I?.Play("click", 0.4f); PaintRows(); } });
            trig.triggers.Add(enter);
            var num = UiKit.Label(bg.transform, "Num", (i + 1).ToString(), 36, Palette.Sodium, TextAnchor.MiddleCenter, new Vector2(0, 0.5f), new Vector2(46, 0), new Vector2(60, 70), true);
            var text = UiKit.Label(bg.transform, "Text", "", 34, UiKit.Ink, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(96, 0), new Vector2(880, 76), false, true);
            text.rectTransform.pivot = new Vector2(0, 0.5f);
            text.fontStyle = FontStyle.Bold;
            var tone = UiKit.Label(bg.transform, "Tone", "", 24, UiKit.Soft, TextAnchor.MiddleRight, new Vector2(1, 0.5f), new Vector2(-24, 0), new Vector2(200, 60));
            tone.rectTransform.pivot = new Vector2(1, 0.5f);
            rows.Add((bg, num, text, tone));
        }
        hint = UiKit.Label(root, "Hint", "", 26, UiKit.Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 34), new Vector2(1600, 40));
        hint.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2, -2);
        heartText = UiKit.Label(root, "Hearts", "", 34, Palette.Hex(0xFF6B9A), TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -44), new Vector2(1200, 52), true);
        heartText.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(3, -3);
        root.gameObject.SetActive(false);
    }

    void Bar(Vector2 anchor)
    {
        var b = UiKit.Img(root, "Band", new Color(0.02f, 0.025f, 0.04f, 0.82f), anchor, Vector2.zero, new Vector2(0, 96));
        b.rectTransform.anchorMin = new Vector2(0, anchor.y); b.rectTransform.anchorMax = new Vector2(1, anchor.y);
        b.rectTransform.sizeDelta = new Vector2(0, anchor.y > 0.5f ? 96 : 170);
    }

    RectTransform Bubble(string name, Color fill, Color edge, out Text text, out Text nameTag)
    {
        var edgeImg = UiKit.Img(root, name, edge, new Vector2(0, 0), Vector2.zero, new Vector2(BubbleW, 160), UiKit.Cut);
        var rt = edgeImg.rectTransform;
        rt.pivot = new Vector2(0.5f, 0);
        var inner = UiKit.Img(rt, "fill", fill, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, UiKit.Cut);
        inner.rectTransform.anchorMin = Vector2.zero; inner.rectTransform.anchorMax = Vector2.one;
        inner.rectTransform.offsetMin = new Vector2(4, 4); inner.rectTransform.offsetMax = new Vector2(-4, -4);
        // 꼬리 (머리 쪽을 가리키는 마름모)
        var tail = UiKit.Img(rt, "Tail", fill, new Vector2(0.5f, 0), new Vector2(0, -4), new Vector2(34, 34));
        tail.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
        tail.transform.SetSiblingIndex(0);
        var tag = UiKit.Img(rt, "Name", edge, new Vector2(0, 1), new Vector2(18, 20), new Vector2(220, 44), UiKit.Cut);
        tag.rectTransform.pivot = new Vector2(0, 0.5f);
        nameTag = UiKit.Label(tag.transform, "Text", "", 26, NameInk, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(220, 44), true);
        text = UiKit.Label(rt, "Text", "", 36, BubbleInk, TextAnchor.UpperLeft, new Vector2(0.5f, 1), new Vector2(0, -34), new Vector2(BubbleW - 64, 200), false, true);
        text.rectTransform.pivot = new Vector2(0.5f, 1);
        text.lineSpacing = 1.2f;
        text.fontStyle = FontStyle.Bold;   // 가는 글꼴이 밝은 말풍선 위에서 연해 보이지 않게
        rt.gameObject.SetActive(false);
        return rt;
    }

    // ---------------- 시작과 끝 ----------------
    public void Begin(TalkRun run, PlayerController player, Transform npcFigure, Action<TalkRun> done)
    {
        Run = run;
        onDone = done;
        pc = player;
        npc = npcFigure;
        Open = true;
        heroRig = pc.hero != null && pc.hero.isActiveAndEnabled ? pc.hero : null;
        npcRig = npc ? npc.GetComponent<HeroRig>() : null;
        heroBody.rig = heroRig; npcBody.rig = npcRig;
        heroBody.talk = npcBody.talk = 0; heroBody.nod = npcBody.nod = heroBody.laugh = npcBody.laugh = heroBody.tilt = npcBody.tilt = -1;

        root.gameObject.SetActive(true);
        root.SetAsLastSibling();
        npcName.text = run.NpcName;
        heroName.text = LifeGame.I != null && LifeGame.I.Session?.C != null ? LifeGame.I.Session.C.Name : "나";
        heartText.text = run.Outcome.Gained > 0 ? $"❤ +{run.Outcome.Gained}" + (run.Outcome.Reward > 0 ? $"   🪙 +{run.Outcome.Reward}" : "") : "";
        IconText.Set(heartText, heartText.text);
        heartTime = 0;
        heartText.color = new Color(heartText.color.r, heartText.color.g, heartText.color.b, 1);
        npcBubble.gameObject.SetActive(false);
        heroBubble.gameObject.SetActive(false);
        choiceBox.gameObject.SetActive(false);
        hint.text = "";

        FaceEachOther();
        Sfx.I?.Play("open");
        if (npcRig && npcRig.animator) npcRig.animator.SetTrigger(HeroRig.WaveId);   // 반갑게 손 인사
        SetPhase(Phase.Intro);
    }

    /// <summary>Esc: 언제든 끝낸다 (이미 고른 것만 남는다)</summary>
    public void Close()
    {
        if (!Open) return;
        Open = false;
        root.gameObject.SetActive(false);
        if (vcam) Destroy(vcam.gameObject);
        if (npc) npc.rotation = npcRestRot;
        phase = Phase.None;
        var r = Run;
        Run = null;
        onDone?.Invoke(r);
    }

    /// <summary>두 사람이 대화하기 좋은 거리에서 마주 보게 하고, 옆에서 두 사람이 함께 보이는 카메라</summary>
    void FaceEachOther()
    {
        var np = npc ? npc.position : pc.transform.position + pc.transform.forward * 1.4f;
        npcRestRot = npc ? npc.rotation : Quaternion.identity;
        float npcScale = npc ? npc.lossyScale.y : 1;
        float heroScale = heroRig ? heroRig.transform.lossyScale.y : 1;
        var away = pc.transform.position - np; away.y = 0;
        if (away.sqrMagnitude < 0.01f) away = npc ? npc.forward : Vector3.back;
        away.Normalize();
        float dist = 0.95f + 0.35f * (npcScale + heroScale);
        float eye = Mathf.Lerp(HeadY(heroRig, pc.transform, heroScale), HeadY(npcRig, npc, npcScale), 0.5f);

        // 지금 선 쪽에서 옆으로 물러나 찍는다. 벽이나 가구에 막혀 두 얼굴이 다 안 들어오면,
        // NPC 둘레를 조금씩 돌아 트인 자리를 찾는다 (집 안의 수납장 · 벽 쪽에서 말을 걸 때).
        var best = Shot(np, away, dist, eye);
        for (int turn = 20; turn <= 180 && best.clear < 0.999f; turn += 20)
            foreach (int way in new[] { 1, -1 })
            {
                var s = Shot(np, Quaternion.Euler(0, turn * way, 0) * away, dist, eye);
                if (s.clear - turn * 0.0012f > best.clear - best.turn * 0.0012f) { best = s; best.turn = turn; }
            }
        away = best.away;
        var stand = np + away * dist;
        stand.y = pc.transform.position.y;
        pc.Teleport(stand);
        var mid = (stand + np) * 0.5f;
        var look = new Vector3(mid.x, eye - 0.32f, mid.z);
        float near = best.reach;
        var camPos = look + (best.cam - look) * near;
        // 무대처럼 두 사람 모두 카메라 쪽으로 30° 돌려 선다: 마주 보면서도 두 얼굴이 다 보이게
        var toCam = camPos - mid; toCam.y = 0; toCam.Normalize();
        heroGoalFwd = Vector3.Slerp(-away, toCam, 0.34f);
        npcGoalFwd = Vector3.Slerp(away, toCam, 0.34f);
        vcam = new GameObject("Talk Camera").AddComponent<CinemachineCamera>();
        vcam.Priority = 100;
        // 가까이 붙은 만큼 넓게 찍어서 두 사람의 크기와 머리 위 말풍선 자리는 그대로 둔다
        var lens = vcam.Lens; lens.FieldOfView = Mathf.Min(58, 2 * Mathf.Atan(Mathf.Tan(17 * Mathf.Deg2Rad) / near) * Mathf.Rad2Deg); vcam.Lens = lens;
        vcam.transform.SetPositionAndRotation(camPos, Quaternion.LookRotation(look - camPos));
    }

    /// <summary>NPC 의 away 쪽에 섰을 때의 카메라. reach: 벽까지 물러날 수 있는 비율, clear: 좋은 정도 (1 = 다 트임. 설 수 없거나 얼굴이 가리면 깎는다)</summary>
    (Vector3 away, Vector3 cam, float clear, float reach, int turn) Shot(Vector3 np, Vector3 away, float dist, float eye)
    {
        var stand = np + away * dist;
        var mid = (stand + np) * 0.5f;
        var look = new Vector3(mid.x, eye - 0.32f, mid.z);
        bool room = CanStand(np, stand);
        // 카메라: 두 사람 가운데를 옆에서, 조금 주인공 등 뒤 쪽으로 (NPC 얼굴이 잘 보이게). 막히면 반대쪽.
        var side = Vector3.Cross(Vector3.up, away);
        float back = 3.9f + dist * 1.1f;
        (Vector3 away, Vector3 cam, float clear, float reach, int turn) best = (away, look + side * back, -1, 1, 0);
        foreach (int sign in new[] { 1, -1 })
        {
            var c = look + sign * side * back + away * (dist * 0.3f) + Vector3.up * (0.25f + 0.08f * back);
            var d = c - look;
            float clear = Physics.SphereCast(look, 0.18f, d.normalized, out var hit, d.magnitude, ~0, QueryTriggerInteraction.Ignore) ? hit.distance / d.magnitude : 1;
            float reach = clear >= 0.999f ? 1 : Mathf.Max(0.35f, clear - 0.05f);
            var at = look + d * reach;
            float heroEye = HeadY(heroRig, pc.transform, heroRig ? heroRig.transform.lossyScale.y : 1), npcEye = HeadY(npcRig, npc, npc ? npc.lossyScale.y : 1);
            if (!Sees(at, new Vector3(np.x, npcEye, np.z), np) || !Sees(at, new Vector3(stand.x, heroEye, stand.z), np)) clear *= 0.3f;
            if (!room) clear *= 0.2f;
            if (clear > best.clear) best = (away, c, clear, reach, 0);
        }
        return best;
    }

    /// <summary>주인공이나 NPC 자신의 충돌체 (가린 것으로 치지 않는다)</summary>
    bool Self(Collider c, Vector3 np)
    {
        if (c.transform.IsChildOf(pc.transform) || npc && c.transform.IsChildOf(npc)) return true;
        var b = c.bounds;
        return b.size.x < 1 && b.size.z < 1 && Mathf.Abs(b.center.x - np.x) < 0.1f && Mathf.Abs(b.center.z - np.z) < 0.1f;
    }

    bool Sees(Vector3 from, Vector3 to, Vector3 np)
    {
        foreach (var h in Physics.RaycastAll(from, to - from, (to - from).magnitude, ~0, QueryTriggerInteraction.Ignore)) if (!Self(h.collider, np)) return false;
        return true;
    }

    bool CanStand(Vector3 np, Vector3 stand)
    {
        float s = pc.transform.localScale.x, r = 0.3f * s;
        foreach (var c in Physics.OverlapCapsule(stand + Vector3.up * (r + 0.12f), stand + Vector3.up * Mathf.Max(r + 0.13f, 1.6f * s - r), r, ~0, QueryTriggerInteraction.Ignore)) if (!Self(c, np)) return false;
        return Sees(stand + Vector3.up * 0.7f, np + Vector3.up * 0.7f, np);
    }

    static float HeadY(HeroRig rig, Transform t, float scale)
    {
        if (rig && rig.head) return rig.head.position.y + 0.1f * scale;
        return (t ? t.position.y : 0) + 1.45f * scale;
    }

    static Vector3 HeadTop(HeroRig rig, Transform t)
    {
        if (rig && rig.head) return rig.head.TransformPoint(0, rig.headTop, 0) + Vector3.up * 0.12f;
        return (t ? t.position : Vector3.zero) + Vector3.up * 2.1f;
    }

    // ---------------- 흐름 ----------------
    void SetPhase(Phase p)
    {
        phase = p;
        phaseTime = 0;
        switch (p)
        {
            case Phase.NpcSay:
            case Phase.NpcReply:
                Say(npcBubble, npcText, p == Phase.NpcSay ? Run.NpcLine : turn.Reply);
                heroBubble.gameObject.SetActive(false);
                choiceBox.gameObject.SetActive(false);
                npcBody.talk = 1;
                if (p == Phase.NpcReply) React(npcBody, TalkRun.Reaction(turn.Tone));
                hint.text = "Space · 클릭: 넘기기      Esc: 대화 끝내기";
                break;
            case Phase.HeroSay:
                Say(heroBubble, heroText, turn.Hero);
                npcBubble.gameObject.SetActive(false);
                choiceBox.gameObject.SetActive(false);
                heroBody.talk = 1;
                React(heroBody, HeroGesture(turn.Tone));
                hint.text = "Space · 클릭: 넘기기      Esc: 대화 끝내기";
                break;
            case Phase.Choose:
                selected = 0;
                choiceBox.gameObject.SetActive(true);
                for (int i = 0; i < rows.Count; i++)
                {
                    bool on = i < Run.Choices.Count;
                    rows[i].bg.gameObject.SetActive(on);
                    if (!on) continue;
                    IconText.Set(rows[i].text, Run.ChoiceText(i));
                    rows[i].tone.text = Run.Choices[i].Tone;
                }
                choiceBox.sizeDelta = new Vector2(1180, Run.Choices.Count * 96);
                PaintRows();
                hint.text = $"1~{Run.Choices.Count} · ↑↓ 와 Space · 마우스로 골라요      Esc: 대화 끝내기";
                break;
            case Phase.End:
                npcBubble.gameObject.SetActive(false);
                heroBubble.gameObject.SetActive(false);
                choiceBox.gameObject.SetActive(false);
                hint.text = "Space · 클릭: 닫기";
                React(npcBody, "nod");
                break;
        }
    }

    static string HeroGesture(string tone) => tone switch
    {
        "장난스럽게" or "웃기" or "손뼉 치기" => "laugh",
        "궁금하게" or "손 뻗기" or "씩씩하게" => "gesture",
        _ => "nod",
    };

    void React(Body b, string kind)
    {
        switch (kind)
        {
            case "laugh": b.laugh = 0; break;
            case "gesture":
                b.tilt = 0;
                if (b.rig && b.rig.animator) b.rig.animator.SetTrigger(HeroRig.WaveId);
                break;
            default: b.nod = 0; break;
        }
    }

    void Say(RectTransform bubble, Text text, string s)
    {
        sayText = s ?? "";
        shown = 0;
        text.text = "";
        readTime = 1.3f + sayText.Length * 0.065f;
        // 말풍선 높이: 다 쓴 글 기준으로 미리 잰다
        text.text = sayText;
        float h = Mathf.Max(70, text.preferredHeight);
        text.text = "";
        bubble.sizeDelta = new Vector2(BubbleW, h + 70);
        bubble.gameObject.SetActive(true);
        Sfx.I?.Play("click", 0.5f);
    }

    /// <summary>Space · 클릭: 글이 다 안 나왔으면 다 보여 주고, 다 나왔으면 다음으로</summary>
    void Advance()
    {
        EventSystem.current?.SetSelectedGameObject(null);
        if (!Open) return;
        switch (phase)
        {
            case Phase.NpcSay:
            case Phase.NpcReply:
            case Phase.HeroSay:
                if (shown < sayText.Length) { shown = sayText.Length; return; }
                Next();
                break;
            case Phase.End:
                if (phaseTime > 0.25f) Close();
                break;
        }
    }

    void Next()
    {
        switch (phase)
        {
            case Phase.NpcSay:
                SetPhase(Run.Done ? Phase.End : Phase.Choose);
                break;
            case Phase.HeroSay:
                SetPhase(Phase.NpcReply);
                break;
            case Phase.NpcReply:
                SetPhase(turn.Next != null ? Phase.NpcSay : Phase.End);
                break;
        }
    }

    void Pick(int i)
    {
        EventSystem.current?.SetSelectedGameObject(null);   // 클릭한 버튼이 Space 로 한 번 더 눌리지 않게
        if (phase != Phase.Choose || Run == null || i < 0 || i >= Run.Choices.Count) return;
        selected = i;
        turn = Run.Choose(i);
        Sfx.I?.Play("good");
        SetPhase(Phase.HeroSay);
    }

    void PaintRows()
    {
        for (int i = 0; i < rows.Count; i++)
        {
            bool sel = i == selected;
            rows[i].bg.color = sel ? Palette.Sodium : UiKit.Fill;
            rows[i].num.color = sel ? SelInk : Palette.Sodium;
            rows[i].text.color = sel ? SelInk : UiKit.Ink;
            rows[i].tone.color = sel ? SelInk : UiKit.Soft;
            rows[i].tone.fontStyle = sel ? FontStyle.Bold : FontStyle.Normal;
        }
    }

    // ---------------- 매 프레임 ----------------
    void Update()
    {
        if (!Open || Run == null) return;
        float dt = Time.deltaTime;
        phaseTime += dt;
        // 하트 · 코인 표시: 2.5초 보여 주고 0.6초 동안 사라진다
        heartTime += dt;
        if (heartText.text != "")
        {
            float a = Mathf.Clamp01(1 - (heartTime - 2.5f) / 0.6f);
            var hc = heartText.color; hc.a = a; heartText.color = hc;
        }
        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) { Close(); return; }

        // 마주 보기 (부드럽게)
        float k = 1 - Mathf.Exp(-9 * dt);
        if (heroGoalFwd.sqrMagnitude > 0) pc.transform.rotation = Quaternion.Slerp(pc.transform.rotation, Quaternion.LookRotation(heroGoalFwd), k);
        if (npc && npcGoalFwd.sqrMagnitude > 0) npc.rotation = Quaternion.Slerp(npc.rotation, Quaternion.LookRotation(npcGoalFwd), k);

        switch (phase)
        {
            case Phase.Intro:
                if (phaseTime > 0.55f) SetPhase(Phase.NpcSay);
                break;
            case Phase.NpcSay:
            case Phase.NpcReply:
            case Phase.HeroSay:
            {
                var text = phase == Phase.HeroSay ? heroText : npcText;
                if (shown < sayText.Length)
                {
                    shown = Mathf.Min(sayText.Length, Mathf.Max(shown, (int)(phaseTime * TypeSpeed)));
                    IconText.Set(text, sayText.Substring(0, shown));
                }
                else if (text.text.Length != sayText.Length) IconText.Set(text, sayText);
                // 질문은 다 쓰면 바로 대답 고르기, 대답 · 반응은 읽을 시간이 지나면 넘어간다
                if (shown >= sayText.Length && (phase == Phase.NpcSay ? phaseTime > sayText.Length / TypeSpeed + 0.35f : phaseTime > readTime)) Next();
                break;
            }
            case Phase.Choose:
                if (kb == null) break;
                int n = Run.Choices.Count;
                if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) { selected = (selected + n - 1) % n; Sfx.I?.Play("click", 0.4f); PaintRows(); }
                if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) { selected = (selected + 1) % n; Sfx.I?.Play("click", 0.4f); PaintRows(); }
                if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) Pick(0);
                else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) Pick(1);
                else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) Pick(2);
                else if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) Pick(selected);
                return;
            case Phase.End:
                if (phaseTime > 2.4f) { Close(); return; }
                break;
        }
        if (kb != null && phase != Phase.Choose && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) Advance();
    }

    void LateUpdate()
    {
        if (!Open) return;
        float dt = Time.deltaTime;
        Animate(heroBody, dt, phase == Phase.HeroSay && shown < sayText.Length);
        Animate(npcBody, dt, (phase == Phase.NpcSay || phase == Phase.NpcReply) && shown < sayText.Length);
        PlaceBubble(npcBubble, HeadTop(npcRig, npc));
        PlaceBubble(heroBubble, HeadTop(heroRig, pc.transform));
    }

    /// <summary>Animator 가 만든 자세 위에 고개 · 몸통을 더한다: 말할 때 까딱, 끄덕임, 웃음, 갸웃</summary>
    static void Animate(Body b, float dt, bool talking)
    {
        if (!b.rig || !b.rig.head) return;
        float pitch = 0, roll = 0, spine = 0;
        b.talk = talking ? 1 : Mathf.MoveTowards(b.talk, 0, dt * 3);
        pitch += Mathf.Sin(Time.time * 9.5f) * 3.2f * b.talk;
        roll += Mathf.Sin(Time.time * 4.1f) * 2.0f * b.talk;
        if (b.nod >= 0)
        {
            b.nod += dt / 0.95f;
            if (b.nod >= 1) b.nod = -1;
            else pitch += Mathf.Max(0, Mathf.Sin(b.nod * Mathf.PI * 4)) * 13f * (1 - b.nod * 0.5f);   // 고개를 두 번 끄덕
        }
        if (b.laugh >= 0)
        {
            b.laugh += dt / 1.25f;
            if (b.laugh >= 1) b.laugh = -1;
            else
            {
                float env = Mathf.Sin(b.laugh * Mathf.PI);
                pitch += (-11f + Mathf.Sin(b.laugh * 70f) * 4.5f) * env;
                spine += (-7f + Mathf.Sin(b.laugh * 70f) * 3f) * env;
            }
        }
        if (b.tilt >= 0)
        {
            b.tilt += dt / 1.3f;
            if (b.tilt >= 1) b.tilt = -1;
            else roll += 11f * Mathf.Sin(b.tilt * Mathf.PI);
        }
        if (b.rig.spine && spine != 0) b.rig.spine.localRotation *= Quaternion.Euler(spine, 0, 0);
        b.rig.head.localRotation *= Quaternion.Euler(pitch, 0, roll);
    }

    /// <summary>화면에서 얼굴이 차지하는 네모 (왼쪽 아래 기준)</summary>
    static Rect Face(Camera cam, HeroRig rig, Transform t, RectTransform parent)
    {
        float scale = rig ? rig.transform.lossyScale.y : t ? t.lossyScale.y : 1;
        var c = rig && rig.head ? rig.head.TransformPoint(0, rig.headTop * 0.45f, 0) : (t ? t.position : Vector3.zero) + Vector3.up * 1.45f * scale;
        var r = cam.transform.right * 0.26f * scale; var u = cam.transform.up * 0.22f * scale;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, cam.WorldToScreenPoint(c - r - u), null, out var lo);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, cam.WorldToScreenPoint(c + r + u), null, out var hi);
        var half = parent.rect.size * 0.5f;
        return Rect.MinMaxRect(lo.x + half.x, lo.y + half.y, hi.x + half.x, hi.y + half.y);
    }

    void PlaceBubble(RectTransform bubble, Vector3 world)
    {
        if (!bubble.gameObject.activeSelf) return;
        var cam = Camera.main;
        if (!cam) return;
        var sp = cam.WorldToScreenPoint(world);
        if (sp.z < 0) return;
        var parent = (RectTransform)bubble.parent;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, sp, null, out var local);
        var size = parent.rect.size;
        var p = local + size * 0.5f;   // 왼쪽 아래 기준
        float half = BubbleW * 0.5f + 20;
        p.x = Mathf.Clamp(p.x, half, size.x - half);
        p.y = Mathf.Clamp(p.y + 18, 190, size.y - bubble.sizeDelta.y - 110);
        // 얼굴을 덮게 되면 덜 움직이는 쪽으로 비킨다
        var a = Face(cam, heroRig, pc.transform, parent); var b = Face(cam, npcRig, npc, parent);
        if (Covers(p))
        {
            float best = float.MaxValue, at = p.x;
            foreach (var f in new[] { a, b })
                foreach (float x in new[] { f.xMin - half + 8, f.xMax + half - 8 })
                {
                    float q = Mathf.Clamp(x, half, size.x - half);
                    if (Mathf.Abs(q - p.x) < best && !Covers(new Vector2(q, p.y))) { best = Mathf.Abs(q - p.x); at = q; }
                }
            p.x = at;
        }
        bool Covers(Vector2 o) { var r = new Rect(o.x - BubbleW / 2, o.y - 6, BubbleW, bubble.sizeDelta.y + 30); return r.Overlaps(a) || r.Overlaps(b); }
        bubble.anchoredPosition = p;
        // 꼬리는 머리 쪽으로
        var tail = bubble.Find("Tail") as RectTransform;
        if (tail) tail.anchoredPosition = new Vector2(Mathf.Clamp(local.x + size.x * 0.5f - p.x, -BubbleW * 0.4f, BubbleW * 0.4f), -4);
    }
}
