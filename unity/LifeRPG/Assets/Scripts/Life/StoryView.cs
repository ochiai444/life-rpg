// 줄거리 장면 화면: 자막(연출) · 대사 · 고르기 · 그림 카드 · 되감기 표시(«). 한 단계(step)의 조각(beat)을 위에서부터 차례로 보여 준다.
//   넘기기 Space · Enter · E · 클릭 (가만히 두어도 읽을 시간이 지나면 넘어간다). 고르기 1 · 2 · 3, ↑↓ 와 Space, 마우스. 시간 제한 없음.
//   Esc 는 언제든 그만두기: 그 단계 처음부터 다시 할 수 있다.
// 무엇을 말하고 기억하는지는 Core(StoryEvent · TalkRun), 몸으로 보여 주는 것은 StoryStage.
using System;
using System.Collections;
using System.Collections.Generic;
using LifeRpg.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public partial class StoryView : MonoBehaviour
{
    public bool Open { get; private set; }
    /// <summary>Esc 로 그만뒀는지</summary>
    public bool Aborted { get; private set; }
    /// <summary>지금 기다리는 것 (Play 모드 확인용): text · choose · press · beat · hold · mute</summary>
    public string Waiting { get; private set; } = "";
    public string Shown => text.text;

    static readonly Color SelInk = new(0.03f, 0.025f, 0.03f);

    RectTransform root, panel, choiceBox, card, marks;
    Text nameText, text, hint, cardName;
    Image nameTag;
    CanvasGroup marksGroup;
    readonly List<(Image bg, Text num, Text text, Text tone)> rows = new();
    bool advance;
    int pick = -1, selected, count;
    float openedAt;
    StoryStage stage;

    public void Build(Transform canvas, StoryStage storyStage)
    {
        stage = storyStage;
        stage.View = this;
        root = UiKit.Stretch(canvas, "Story");
        var catcher = UiKit.Img(UiKit.Stretch(root, "ClickArea"), "Click", new Color(0, 0, 0, 0), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        catcher.rectTransform.anchorMin = Vector2.zero; catcher.rectTransform.anchorMax = Vector2.one;
        catcher.raycastTarget = true;
        var cb = catcher.gameObject.AddComponent<Button>();
        cb.transition = Selectable.Transition.None;
        cb.onClick.AddListener(() => Advance());
        BuildSense();
        foreach (float y in new[] { 0f, 1f })
        {
            var b = UiKit.Img(root, "Band", new Color(0.02f, 0.025f, 0.04f, 0.88f), new Vector2(0.5f, y), Vector2.zero, Vector2.zero);
            b.rectTransform.anchorMin = new Vector2(0, y); b.rectTransform.anchorMax = new Vector2(1, y);
            b.rectTransform.sizeDelta = new Vector2(0, y > 0.5f ? 84 : 250);
        }
        // 되감기 표시: 양쪽 가장자리의 «
        marks = UiKit.Stretch(root, "Rewind Marks");
        marksGroup = marks.gameObject.AddComponent<CanvasGroup>();
        marksGroup.blocksRaycasts = false;
        marksGroup.alpha = 0;
        foreach (float x in new[] { 0f, 1f })
            UiKit.Label(marks, "Mark", "«", 170, Palette.Sodium, TextAnchor.MiddleCenter, new Vector2(x, 0.55f), new Vector2(x > 0.5f ? -50 : 50, 0), new Vector2(160, 220));

        panel = UiKit.Rect(root, "Text", new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(1240, 250));
        nameTag = UiKit.Img(panel, "Name", Palette.Sodium, new Vector2(0, 1), new Vector2(0, 26), new Vector2(240, 50), UiKit.Cut);
        nameText = UiKit.Label(nameTag.transform, "T", "", 28, UiKit.Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(240, 50), true);
        text = UiKit.Label(panel, "Line", "", 38, UiKit.Ink, TextAnchor.UpperLeft, new Vector2(0.5f, 1), new Vector2(0, -44), new Vector2(1200, 140), false, true);
        text.lineSpacing = 1.2f;
        hint = UiKit.Label(root, "Hint", "", 24, UiKit.Soft, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 16), new Vector2(1600, 34));

        choiceBox = UiKit.Rect(root, "Choices", new Vector2(0.5f, 0), new Vector2(0, 286), new Vector2(1180, 228));
        for (int i = 0; i < 3; i++)
        {
            int k = i;
            var bg = UiKit.Img(choiceBox, "Choice" + i, UiKit.Fill, new Vector2(0.5f, 1), new Vector2(0, -i * 76), new Vector2(1180, 68), UiKit.Cut);
            bg.raycastTarget = true;
            var btn = bg.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => Pick(k));
            var trig = bg.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => Select(k));
            trig.triggers.Add(enter);
            var num = UiKit.Label(bg.transform, "Num", (i + 1).ToString(), 34, Palette.Sodium, TextAnchor.MiddleCenter, new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(60, 70), true);
            var t = UiKit.Label(bg.transform, "Text", "", 32, UiKit.Ink, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(96, 0), new Vector2(880, 72), false, true);
            t.fontStyle = FontStyle.Bold;
            var tone = UiKit.Label(bg.transform, "Tone", "", 24, UiKit.Soft, TextAnchor.MiddleRight, new Vector2(1, 0.5f), new Vector2(-24, 0), new Vector2(200, 60));
            rows.Add((bg, num, t, tone));
        }
        card = UiKit.Panel(root, "Prop Card", new Vector2(0.5f, 0.5f), new Vector2(0, 90), new Vector2(360, 380));
        cardName = UiKit.Label(card, "Name", "", 34, UiKit.Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 20), new Vector2(340, 50), true);
        root.gameObject.SetActive(false);
    }

    public void Show()
    {
        Open = true;
        Aborted = false;
        openedAt = Time.unscaledTime;
        root.gameObject.SetActive(true);
        root.SetAsLastSibling();
        ClearSense();
        Clear();
    }

    public void Hide()
    {
        Open = false;
        Waiting = "";
        marksGroup.alpha = 0;
        ClearSense();
        root.gameObject.SetActive(false);
    }

    void Clear()
    {
        text.text = ""; hint.text = "";
        nameTag.gameObject.SetActive(false);
        choiceBox.gameObject.SetActive(false);
        card.gameObject.SetActive(false);
    }

    // ---------------- 조각 보여 주기 ----------------
    /// <summary>조각들을 차례로. minigame 은 미니게임을 열고 끝나면 등급을 넣어 주는 함수 (없는 단계면 null)</summary>
    public IEnumerator Play(List<StoryBeat> beats, LifeSession session, Func<Action<Grade>, IEnumerator> minigame = null)
    {
        var grade = Grade.Good;
        foreach (var b in beats)
        {
            if (Aborted) yield break;
            if (b.IfKind != null) yield return Play(session.StoryIf(b) ? b.Then : b.Else, session, minigame);
            else if (b.ByEnding != null) yield return Play(session.ForEnding(b), session);
            else if (b.ByGrade != null) yield return Play(b.ForGrade(grade), session);
            else if (b.Talk != null) yield return Talk(session.StoryTalk(b), session);
            else if (b.Line != null) { Say(b.Who, session.StoryName(b.Who), b.Line); yield return Read(b.Line); }
            else if (minigame != null && b.Cue.Contains("미니게임"))
            {
                Clear();
                root.gameObject.SetActive(false);
                yield return minigame(g => grade = g);
                root.gameObject.SetActive(true);
                if (Aborted) yield break;
            }
            else yield return Cue(b.Cue);
        }
    }

    IEnumerator Cue(string cue)
    {
        Clear();
        // 연출 표의 값: [!]이름[+이름…][|바꿔 보여 줄 자막]. ! 는 만드는 사람에게 하는 말이라 글로 보여 주지 않는다
        string fx = StoryStage.FxOf(cue) ?? "", caption = cue;
        bool silent = fx.StartsWith("!");
        if (silent) { fx = fx.Substring(1); caption = ""; }
        int bar = fx.IndexOf('|');
        if (bar >= 0) { caption = fx.Substring(bar + 1); fx = fx.Substring(0, bar); }
        text.text = caption;
        text.color = UiKit.Soft;
        text.fontStyle = FontStyle.Italic;
        bool hasCard = false, acted = false;
        foreach (var part in fx.Split('+'))
        {
            if (part == "") continue;
            if (part.StartsWith("card:")) { ShowCard(part.Substring(5)); hasCard = true; }
            if (IsAct(part)) { acted = true; yield return Act(part); }
            else yield return Perform(part);
            if (Aborted) yield break;
        }
        if (acted) { }
        else if (caption != "" || hasCard) yield return Read(caption == "" ? cue : caption);
        else for (float t = 0; t < 0.4f && !Aborted; t += Time.deltaTime) yield return null;
        card.gameObject.SetActive(false);
    }

    /// <summary>몸으로 보여 주는 연출. Esc 를 누르면 끝까지 기다리지 않는다 (무대는 EndScene 이 치운다)</summary>
    IEnumerator Perform(string fx)
    {
        bool done = false;
        stage.StartCoroutine(Go());
        while (!done && !Aborted) yield return null;

        IEnumerator Go() { yield return stage.Play(fx); done = true; }
    }

    void Say(string who, string speaker, string line)
    {
        Clear();
        bool named = !string.IsNullOrEmpty(speaker);
        nameTag.gameObject.SetActive(named);
        nameTag.color = who == "hero" ? Palette.Sodium : Palette.Hex(0x2B7FD6);
        nameText.text = speaker;
        text.fontStyle = FontStyle.Bold;
        text.color = UiKit.Ink;
        IconText.Set(text, line);
        Sfx.I?.Play("click", 0.4f);
    }

    IEnumerator Talk(TalkRun run, LifeSession session)
    {
        while (!run.Done)
        {
            Say(run.NpcKey, run.NpcName, run.NpcLine);
            count = run.Choices.Count;
            for (int i = 0; i < rows.Count; i++)
            {
                rows[i].bg.gameObject.SetActive(i < count);
                if (i >= count) continue;
                IconText.Set(rows[i].text, run.ChoiceText(i));
                rows[i].tone.text = run.Choices[i].Tone;
            }
            choiceBox.sizeDelta = new Vector2(1180, count * 76);
            choiceBox.gameObject.SetActive(true);
            hint.text = $"1~{count} · ↑↓ 와 Space · 마우스로 골라요      Esc: 그만두기";
            selected = 0;
            pick = -1;
            Paint();
            Waiting = "choose";
            while (pick < 0 && !Aborted) yield return null;
            Waiting = "";
            if (Aborted) yield break;
            var turn = run.Choose(pick);
            Sfx.I?.Play("good");
            Say("hero", session.C.Name, turn.Hero);
            yield return Read(turn.Hero);
            if (Aborted) yield break;
            Say(run.NpcKey, run.NpcName, turn.Reply);
            if (stage.InRewind && turn.Reply.Contains("와르르")) stage.GhostFall();
            yield return Read(turn.Reply);
            if (Aborted) yield break;
        }
    }

    /// <summary>읽을 시간을 주고, 넘기면 바로</summary>
    IEnumerator Read(string s)
    {
        hint.text = "Space · 클릭: 넘기기      Esc: 그만두기";
        advance = false;
        Waiting = "text";
        float until = Time.unscaledTime + 1.6f + s.Length * 0.075f;
        while (!advance && !Aborted && Time.unscaledTime < until) yield return null;
        Waiting = "";
    }

    /// <summary>밴드에 대기처럼, 누를 때까지 기다린다</summary>
    public IEnumerator Press(string goal, string prop, string act = "밴드에 대기")
    {
        Clear();
        text.fontStyle = FontStyle.Bold;
        text.color = UiKit.Ink;
        text.text = goal;
        if (prop != null) ShowCard(prop);
        hint.text = $"E · Space · 클릭: {act}      Esc: 그만두기";
        advance = false;
        Waiting = "press";
        while (!advance && !Aborted) yield return null;
        Waiting = "";
        card.gameObject.SetActive(false);
    }

    // ---------------- 그림 카드 ----------------
    static readonly Dictionary<string, string> CardNames = new()
    {
        ["league"] = "나이트 리그", ["league-back"] = "안 나와도 물은 줌", ["bracket"] = "대진표", ["league-bottle"] = "결승 선수",
        ["flag"] = "종이 깃발", ["block"] = "빨간 블록", ["band"] = "남색 밴드", ["dolls"] = "인형 두 개", ["diary"] = "내일 칸",
        ["slots"] = "소리 빈칸 다섯 개", ["sun"] = "어제 칸 옆의 해",
        ["snap"] = "끊어진 밴드", ["fray"] = "해진 실", ["yarn"] = "주황 실", ["unfold"] = "펴진 밴드", ["long"] = "길어진 밴드", ["forward"] = "카드 뒷면",
        ["form"] = "축제 신청서", ["form2"] = "축제 신청서", ["mic"] = "작년에 쓴 마이크",
        ["whistle"] = "낡은 호루라기", ["rice"] = "식은 떡볶이", ["plain"] = "무늬 없는 밴드",
        ["needle"] = "뜨개바늘", ["letter"] = "밴드 안쪽의 글자", ["bread"] = "마지막 단팥빵", ["candy"] = "할머니의 사탕",
        ["cake"] = "옆으로 누운 케이크", ["forward-band"] = "직접 뜬 작은 밴드", ["towel"] = "마른 수건", ["dino-box"] = "공룡 스티커 상자", ["new-day"] = "새 내일 칸",
        ["sock"] = "양말 한 짝", ["pencil"] = "연필", ["buns"] = "단팥빵", ["chest"] = "« 가 찍힌 나무 상자", ["chest-in"] = "상자 안", ["key"] = "가게 열쇠", ["yarn-ball"] = "짝 없는 주황 실뭉치", ["recipe"] = "단팥빵 레시피", ["dough"] = "반죽 열두 개", ["regulars"] = "미나의 단골 노트", ["last-bread"] = "남은 빵 하나",
        ["plan"] = "유나의 계획표", ["plan-half"] = "계획표 반쪽", ["memo"] = "유나의 쪽지", ["shoes"] = "끈이 꽁꽁 묶인 운동화", ["half-bread"] = "단팥빵 반쪽",
        ["note"] = "은지의 수첩", ["phone"] = "옛 전화기의 수화기", ["tape"] = "오래된 테이프", ["cassette"] = "고장 난 카세트", ["cassette-back"] = "카세트 뒷면",
        ["duck"] = "오리 손잡이 우산", ["dots"] = "물방울무늬 우산", ["old"] = "살이 휜 노란 우산",
        ["blue"] = "파란 실", ["white"] = "하얀 실", ["orange"] = "실 세 가지", ["threads"] = "실 세 가지", ["tag"] = "이름표", ["bracelet"] = "» 팔찌", ["pair-bands"] = "« 와 »", ["bell"] = "오븐 종", ["bag"] = "따뜻한 빵 봉지",
        ["sticker"] = "공룡 스티커", ["sticker-green"] = "목 긴 공룡", ["sticker-blue"] = "물 마시는 공룡", ["sticker-horn"] = "뿔 세 개짜리 공룡", ["stickers"] = "공룡 스티커 세 장",
    };

    void ShowCard(string prop)
    {
        for (int i = card.childCount - 1; i >= 0; i--) if (card.GetChild(i).name == "art") Destroy(card.GetChild(i).gameObject);
        cardName.text = CardNames.TryGetValue(prop, out var n) ? n : prop;
        void Art(int hex, float x, float y, float w, float h, float rot = 0)
        {
            var img = UiKit.Img(card, "art", Palette.Hex(hex), new Vector2(0.5f, 0.5f), new Vector2(x, y + 30), new Vector2(w, h));
            img.rectTransform.localRotation = Quaternion.Euler(0, 0, rot);
        }
        switch (prop)
        {
            case "league": case "league-back":
                Art(0xF4F1E8, 0, 0, 220, 240, 3);
                if (prop == "league-back") { Art(0x5AB4E8, 0, 10, 60, 90, 3); Art(0x2B7FD6, 0, 66, 34, 20, 3); Art(0xB8B2A4, 0, -70, 120, 8, 3); break; }
                Art(0x1B2350, 0, 74, 196, 60, 3); Art(0xFF8A3A, 0, 74, 120, 12, 3);
                Art(0xFF6B1A, 0, -30, 90, 90); Art(0xFF6B1A, 0, -30, 90, 90, 45); Art(0x2A1C14, 0, -30, 5, 112); Art(0x2A1C14, 0, -30, 112, 5);
                break;
            case "bracket":
                Art(0xF4F1E8, 0, 0, 290, 230);
                foreach (float y in new[] { 70f, 20f, -30f, -80f }) Art(0x2B2F3A, -96, y, 70, 8);
                foreach (float y in new[] { 45f, -55f }) { Art(0x2B2F3A, -58, y, 8, 58); Art(0x2B2F3A, -24, y, 60, 8); }
                Art(0x2B2F3A, 8, -5, 8, 108); Art(0x2B2F3A, 50, -5, 80, 8);
                for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6; Art(0xE8343A, -70 + Mathf.Cos(a) * 62, 62 + Mathf.Sin(a) * 44, 36, 8, i * 30 + 90); }
                break;
            case "league-bottle":
                Art(0x3D9BD6, 0, -20, 110, 190); Art(0xF4F1E8, 0, 92, 54, 30); Art(0x7CC4EE, -34, -20, 12, 170); Art(0xF4F1E8, 0, -20, 124, 56, -2);
                UiKit.Label(card, "art", "결승 선수", 26, Palette.Hex(0x1B2350), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(130, 50), true);
                break;
            case "flag": Art(0x8B5E3C, -60, 0, 12, 230); Art(0xFF6B1A, 14, 65, 140, 90); Art(0xFFD23F, 14, 65, 40, 40, 45); break;
            case "block": Art(0xB52222, 0, -8, 170, 170); Art(0xFF3B3B, 0, 8, 170, 150); Art(0xFF7A6B, 0, 72, 170, 22); break;
            case "band":
                Art(0x1B2A5A, 0, 0, 280, 92); Art(0x2A3F85, 0, 38, 280, 10);
                var mark = UiKit.Label(card, "art", "«", 100, Palette.Sodium, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 38), new Vector2(160, 120));
                mark.fontStyle = FontStyle.Bold;
                break;
            case "dolls":
                foreach (var (x, shirt, hair) in new[] { (-62f, 0x3D7BFF, 0x4A2E1E), (62f, 0xFFD23F, 0x1A1414) })
                {
                    Art(shirt, x, -50, 80, 100); Art(0xE0A27A, x, 38, 96, 84); Art(hair, x, 84, 104, 26);
                    Art(0x1A1414, x - 20, 36, 11, 16); Art(0x1A1414, x + 20, 36, 11, 16);
                }
                break;
            case "snap":
                Art(0x1B2A5A, -78, 10, 124, 86, 8); Art(0x1B2A5A, 80, -8, 124, 86, -10);
                for (int i = 0; i < 4; i++) { Art(0xFF6B1A, -34 + i * 14, 34 - i * 16, 26, 6, 40 + i * 50); Art(0xFF6B1A, 20 + i * 10, -30 + i * 14, 24, 6, -30 - i * 40); }
                break;
            case "fray":
                Art(0x1B2A5A, 0, 0, 290, 92);
                Art(0xFF6B1A, -86, 0, 100, 8); Art(0xFF6B1A, 92, 0, 96, 8);
                for (int i = 0; i < 6; i++) Art(0xFF8A3A, -22 + i * 11, i % 2 * 26 - 10, 34, 4, 62 - i * 25);   // 반쯤 풀린 자리
                break;
            case "yarn":
                for (int i = 0; i < 7; i++) Art(i % 2 == 0 ? 0xFF6B1A : 0xE85A10, -50, 0, 130, 14, i * 26);
                Art(0xFF6B1A, 62, -58, 130, 7, -8); Art(0x1B2A5A, 80, 30, 120, 60);
                break;
            case "unfold": Art(0x1B2A5A, -76, 0, 150, 88); Art(0x3D5BD0, 62, 0, 126, 88); Art(0x8FA4F0, 0, 0, 5, 88); Art(0xFF6B1A, -76, 0, 90, 7); break;   // 접혀 있던 자리는 새것처럼 파랗다
            case "long": Art(0x1B2A5A, 0, 0, 316, 70); Art(0x3D5BD0, 74, 0, 100, 70); Art(0xFF6B1A, -40, 0, 210, 7); break;
            case "forward":
                Art(0xF4F1E8, 0, 0, 250, 220); Art(0xE6E0D0, 0, -104, 250, 12);
                UiKit.Label(card, "art", "»", 150, Palette.Sodium, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 42), new Vector2(220, 180)).fontStyle = FontStyle.Bold;
                break;
            case "form": case "form2":
                Art(0xF4F1E8, 0, 0, 230, 240); Art(0x3D7BFF, 0, 92, 190, 26);
                for (int i = 0; i < 3; i++) Art(0x9AA0AA, 0, -20 - i * 30, 180, 8);
                Art(0x2B211C, -52, 38, 70, 16); Art(0xE8343A, -52, 43, 92, 5, 3); Art(0xE8343A, -52, 33, 92, 5, -2);   // 이름 위에 두 줄
                if (prop == "form2") Art(0x2B211C, 56, 38, 70, 16, 2);   // 지우지 않고 옆에 다시
                break;
            case "mic":
                Art(0x2A2F37, 26, -52, 40, 150, 24); Art(0x4A505C, -20, 50, 96, 96, 24); Art(0x6A7180, -20, 50, 96, 10, 24); Art(0x6A7180, -20, 50, 10, 96, 24);
                Art(0xF4F1E8, 18, -34, 44, 18, 24);
                break;
            case "whistle":
                // 둥근 몸통(팔각) · 위로 붙은 납작한 부리 · 소리 구멍 · 고리와 해진 끈
                Art(0xC9A23A, 26, -34, 128, 128); Art(0xC9A23A, 26, -34, 128, 128, 45); Art(0xC9A23A, -50, 14, 150, 34); Art(0xE8D08A, -50, 28, 150, 6);
                Art(0xA8842A, 26, -34, 88, 88); Art(0xA8842A, 26, -34, 88, 88, 45); Art(0x5A4312, 26, -44, 34, 34, 45); Art(0x2B211C, -12, 24, 30, 16);
                Art(0x8D909A, 104, 18, 30, 30, 45); Art(0x2A2F37, 104, 18, 14, 14, 45);
                Art(0xE8343A, 112, 52, 8, 54, -10); Art(0xE8343A, 92, 92, 8, 56, 50); Art(0xE8343A, 40, 104, 70, 8, -6); Art(0xE8343A, 0, 98, 26, 5, 24); Art(0xE8343A, 2, 108, 24, 4, -18);
                break;
            case "rice":
                Art(0xF4F1E8, 0, -50, 250, 60); Art(0xC8331E, 0, -14, 230, 60);
                Art(0xF2E3CF, 0, 14, 190, 66, 4); Art(0xE86A4A, 0, 46, 170, 10, 4);   // 한 덩어리가 된 떡
                Art(0xC79A5A, 62, 76, 8, 110, -24);
                break;
            case "plain": Art(0x1B2A5A, 0, 0, 290, 92); Art(0x2A3F85, 0, 38, 290, 10); break;
            case "needle":
                Art(0xC79A5A, -14, 4, 14, 250, 28); Art(0xE0B87A, -20, 4, 5, 230, 28); Art(0xC79A5A, 14, 4, 14, 250, -28); Art(0xE0B87A, 8, 4, 5, 230, -28);
                Art(0x8A5A2E, -76, 116, 30, 30, 28); Art(0x8A5A2E, 76, 116, 30, 30, -28);
                Art(0x1B2A5A, 0, -52, 150, 54); Art(0xFF6B1A, 0, -52, 150, 6);
                break;
            case "letter":
            {
                Art(0x3D5BD0, 0, 0, 330, 120); Art(0x1B2A5A, 0, 66, 330, 14); Art(0x1B2A5A, 0, -66, 330, 14);   // 접혀 있던 안쪽은 새것처럼 파랗다
                var words = UiKit.Label(card, "art", "내일 보자", 62, Palette.Sodium, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 32), new Vector2(330, 110), true);
                words.rectTransform.localRotation = Quaternion.Euler(0, 0, 2);
                for (int i = 0; i < 9; i++) Art(0xFF8A3A, -130 + i * 32, -42 + i % 2 * 5, 20, 5, i % 2 * 14 - 7);
                break;
            }
            case "bread":
                Art(0xB8743A, -70, 0, 128, 132, 6); Art(0xD9954E, -72, 14, 116, 96, 6); Art(0xB8743A, 74, -6, 128, 132, -8); Art(0xD9954E, 76, 8, 116, 96, -8);
                Art(0x4A1E1A, -8, -10, 26, 96, 8); Art(0x4A1E1A, 16, -16, 26, 90, -8); Art(0x5E2822, 2, -62, 60, 22);   // 삐져나온 팥
                break;
            case "candy":
                Art(0xFFD23F, 0, 0, 110, 84); Art(0xFFF1B0, -18, 18, 40, 16, 20); Art(0xFF8FB0, -84, 0, 56, 56, 45); Art(0xFF8FB0, 84, 0, 56, 56, 45);
                Art(0xFFD23F, -66, 0, 30, 30, 45); Art(0xFFD23F, 66, 0, 30, 30, 45);
                break;
            case "sock":
                Art(0xFFD23F, -24, 24, 84, 150); Art(0xFFD23F, 26, -62, 170, 74); Art(0xF4F1E8, -24, 88, 92, 26); Art(0xE0B030, 96, -62, 30, 74);
                break;
            case "bell":
                Art(0xB8862E, 0, 74, 40, 30); Art(0xE0B030, 0, 34, 110, 70); Art(0xE0B030, 0, -18, 160, 60); Art(0xB8862E, 0, -54, 196, 20); Art(0x6B4A32, 0, -78, 34, 34); Art(0xFFE69A, -34, 10, 14, 80);
                break;
            case "bag":
                Art(0xC79A5A, 0, -20, 170, 180); Art(0xDDB072, 0, 66, 182, 22); Art(0xD9954E, -30, 84, 70, 40); Art(0xE8AE62, 34, 90, 70, 44); Art(0xFF5D5D, 0, -30, 70, 50);
                break;
            case "sticker": case "sticker-green": case "sticker-blue": case "sticker-horn": case "stickers":
            {
                void Dino(int kind, float x, float k)
                {
                    int c = kind == 0 ? 0x4FBF6A : kind == 1 ? 0x4DABF7 : 0xFF8A3A;
                    void P(int hex, float px, float py, float w, float h, float rot = 0) => Art(hex, x + px * k, py * k, w * k, h * k, rot);
                    P(0xFFFFFF, 0, 0, 250, 210);
                    P(c, -4, -24, 130, 62); P(c, -44, -66, 24, 40); P(c, 34, -66, 24, 40); P(c, -84, -10, 60, 20, 24);
                    if (kind == 0) { P(c, 52, 30, 26, 100); P(c, 70, 78, 56, 28); P(0x1A1414, 80, 82, 8, 8); }
                    else if (kind == 1) { P(c, 72, -44, 70, 26, -28); P(c, 98, -66, 46, 28); P(0x1A1414, 100, -60, 8, 8); P(0xBFE4FF, 100, -90, 40, 8); }
                    else { P(0xD96A20, 56, 6, 34, 96); P(c, 86, -8, 62, 46); P(0xF4F1E8, 78, 34, 10, 38, -14); P(0xF4F1E8, 100, 32, 10, 34, -24); P(0xF4F1E8, 122, 6, 10, 24, -50); P(0x1A1414, 90, 0, 8, 8); }
                }
                if (prop == "stickers") for (int i = 0; i < 3; i++) Dino(i, (i - 1) * 98, 0.38f);
                else Dino(prop == "sticker-blue" ? 1 : prop == "sticker-horn" ? 2 : 0, 0, 1);
                break;
            }
            case "duck": case "dots": case "old":
            {
                int c = prop == "duck" ? 0x4DABF7 : prop == "dots" ? 0xE8506A : 0xF2C230;
                Art(0x2A2F37, 0, 60, 12, 90); Art(c, 0, -30, 74, 150); Art(c, 0, -30, 46, 170);
                if (prop == "duck") { Art(0xFFD23F, 0, 104, 74, 64); Art(0xFF8A3A, 48, 98, 34, 18); Art(0x1A1414, 14, 112, 9, 9); }
                else Art(0x6B4A32, 14, 108, 40, 14);
                if (prop == "dots") for (int i = 0; i < 8; i++) Art(0xFFFFFF, i % 2 * 30 - 15, -88 + i * 17, 14, 14, 45);
                if (prop == "old") { Art(0x8D909A, 52, -46, 8, 120, -22); Art(0x8D909A, -48, -60, 8, 90, 16); }
                break;
            }
            case "blue": case "white": case "orange": case "threads":
            {
                bool all = prop is "orange" or "threads";
                foreach (var (hex, x) in all ? new[] { (0x3D7BFF, -84f), (0xF4F1E8, 0f), (0xFF6B1A, 84f) } : new[] { (prop == "blue" ? 0x3D7BFF : 0xF4F1E8, 0f) })
                {
                    float k = all ? 0.55f : 1;
                    Art(hex, x, 0, 130 * k, 130 * k); Art(hex, x, 0, 128 * k, 128 * k, 45);
                    for (int i = 0; i < 4; i++) Art(hex == 0xF4F1E8 ? 0xC9C4B8 : hex == 0x3D7BFF ? 0x2B5FD6 : 0xD9530F, x + (i - 1.5f) * 26 * k, 0, 7 * k, 130 * k, 24);
                }
                break;
            }
            case "tag":
            {
                Art(0xF4F1E8, -84, 40, 120, 8, -24); Art(0xFFD23F, 26, 0, 170, 110); Art(0x6B4A32, -40, 0, 16, 16, 45);
                UiKit.Label(card, "art", "1등", 56, Palette.Hex(0x2A2F37), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(36, 30), new Vector2(160, 90)).fontStyle = FontStyle.Bold;
                break;
            }
            case "bracelet": case "pair-bands":
            {
                bool pair = prop == "pair-bands";
                if (pair) { Art(0x1B2A5A, 0, 52, 250, 66, 3); var l = UiKit.Label(card, "art", "«", 74, Palette.Sodium, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 88), new Vector2(120, 100)); l.fontStyle = FontStyle.Bold; }
                float y = pair ? -38 : 0;
                foreach (var (hex, i) in new[] { (0x3D7BFF, 0), (0xF4F1E8, 1), (0xFF6B1A, 2) })
                    for (int k = 0; k < 7; k++) { Art(hex, -108 + k * 36, y + (1 - i) * 20 + 6, 26, 12, -40); Art(hex, -108 + k * 36, y + (1 - i) * 20 - 6, 26, 12, 40); }
                Art(0xF2A65A, 70, y + 34, 60, 3, 30);   // 고양이 털 한 가닥
                break;
            }
            case "plan":
                Art(0xF4F1E8, 0, 0, 200, 230); Art(0x4DABF7, 0, 104, 200, 22);
                for (int i = 0; i < 14; i++) { Art(0x2A2F37, -10 + i % 3 * 6, 80 - i * 13, 150 - i % 4 * 14, 8, i % 2 == 0 ? 2 : -2); Art(0x2A2F37, i % 2 * 20 - 20, 76 - i * 13, 120, 4, -4); }
                Art(0x3D5BD0, 112, -70, 12, 110, -30); Art(0xE8506A, 118, -30, 12, 110, -52);
                break;
            case "plan-half":
            {
                Art(0xF4F1E8, 0, 0, 170, 210); for (int i = 0; i < 9; i++) Art(0x1F242D, 88, 96 - i * 24, 22, 22, 45);   // 찢은 자국
                for (int i = 0; i < 4; i++) Art(0xBFB49E, -10, 20 - i * 30, 120, 5);
                Art(0xBFB49E, -10, 50, 120, 5);
                break;
            }
            case "memo":
            {
                Art(0x2A2F37, 0, 0, 170, 250); Art(0xDDEBFF, 0, 4, 150, 210); Art(0xFFFFFF, 0, 26, 134, 100);
                UiKit.Label(card, "art", "벤치로 와.\n뛰지 말고", 24, Palette.Hex(0x2A2F37), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 26), new Vector2(134, 96)).fontStyle = FontStyle.Bold;
                break;
            }
            case "shoes":
                foreach (int s in new[] { -1, 1 })
                {
                    float x = s * 62, y = s * -8;
                    Art(0xF4F1E8, x, y - 46, 116, 22); Art(0xE8506A, x, y - 14, 106, 46); Art(0xE8506A, x - 26, y + 18, 54, 34); Art(0x9A2A44, x - 26, y + 36, 46, 8);
                    for (int i = 0; i < 5; i++) Art(0xFFFFFF, x + 8 + i % 2 * 12 - 6, y + 12 + i * 15, 18, 18, 45);   // 매듭 다섯 개
                }
                break;
            case "half-bread":
                Art(0xE8D2A8, 0, -64, 220, 70, 3); Art(0xB8743A, -12, 10, 140, 132, 6); Art(0xD9954E, -14, 24, 126, 96, 6); Art(0x4A1E1A, 60, 6, 26, 104, 6); Art(0x5E2822, 66, -22, 22, 40, 6);
                break;
            case "chest":
                Art(0x8A5A3B, 0, -30, 240, 130); Art(0x9C6A42, 0, 50, 256, 50); Art(0x6B4A32, 0, 22, 256, 6);
                foreach (int s in new[] { -1, 0, 1 }) { Art(0xE8DCC0, s * 82, -10, 14, 172); Art(0xE8DCC0, s * 82, 78, 30, 22, 45); }
                UiKit.Label(card, "art", "«", 92, Palette.Sodium, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(42, -26), new Vector2(110, 110)).fontStyle = FontStyle.Bold;
                break;
            case "chest-in": case "key": case "yarn-ball":
            {
                void Key(float x, float y, float k) { Art(0xC9A23A, x - 50 * k, y, 70 * k, 70 * k); Art(0xC9A23A, x - 50 * k, y, 70 * k, 70 * k, 45); Art(0x151A22, x - 50 * k, y, 28 * k, 28 * k, 45); Art(0xC9A23A, x + 36 * k, y, 120 * k, 18 * k); Art(0xC9A23A, x + 60 * k, y - 20 * k, 16 * k, 30 * k); Art(0xC9A23A, x + 88 * k, y - 16 * k, 16 * k, 24 * k); }
                void Yarn(float x, float y, float k) { Art(0xFF6B1A, x, y, 130 * k, 130 * k); Art(0xFF6B1A, x, y, 130 * k, 130 * k, 45); for (int i = 0; i < 4; i++) Art(0xD9530F, x + (i - 1.5f) * 26 * k, y, 7 * k, 126 * k, 24); Art(0xFF6B1A, x + 80 * k, y - 66 * k, 90 * k, 7 * k, -10); }
                if (prop == "key") { Key(-14, 6, 1.1f); break; }
                if (prop == "yarn-ball") { Yarn(-10, 10, 1.1f); break; }
                Art(0x5A3A26, 0, 0, 290, 210); Art(0x2B1C12, 0, 0, 266, 186);
                Key(-62, 48, 0.72f); Yarn(76, 30, 0.6f);
                Art(0x4B4E5E, -52, -46, 130, 76); Art(0xF4F1E8, -52, -38, 104, 34); foreach (int s in new[] { -1, 1 }) Art(0x4B4E5E, -52 + s * 24, -40, 14, 14, 45);
                break;
            }
            case "recipe":
            {
                Art(0xF0E6D2, 0, 0, 210, 230); Art(0xD9CDB2, 0, 0, 4, 230); Art(0xD9CDB2, 0, 38, 210, 4); Art(0xD9CDB2, 0, -38, 210, 4);
                for (int i = 0; i < 6; i++) Art(0x6B4A32, -26 + i % 2 * 8, 90 - i * 24, 120 - i % 3 * 16, 5);
                Art(0xFFFFFF, 52, -66, 46, 42); for (int i = 0; i < 4; i++) Art(0xFFFFFF, 34 + i * 13, -36 + (i is 1 or 2 ? 6 : 0), 9, 30);   // 밀가루 손자국
                Art(0xFFFFFF, 80, -58, 9, 24, -50);
                break;
            }
            case "dough":
                Art(0x8A5A3B, 0, 0, 300, 220);
                for (int i = 0; i < 12; i++)
                {
                    float x = -102 + i % 4 * 68, y = 66 - i / 4 * 66;
                    if (i == 10) { Art(0xF2DDB4, x, y - 12, 62, 14); Art(0xF2DDB4, x + 2, y + 8, 34, 34, 6); Art(0xE0C590, x + 2, y - 3, 36, 6); continue; }   // 설명하기 어려운 하나
                    Art(0xF2DDB4, x, y, 44, 44); Art(0xF2DDB4, x, y, 44, 44, 45); Art(0xFFF0D0, x - 7, y + 8, 14, 10);
                }
                break;
            case "regulars":
            {
                Art(0x3F6E66, 0, 0, 250, 220); Art(0xF8F0E3, 6, 0, 226, 204);
                for (int i = 0; i < 5; i++) Art(0xD9CDB2, 6, 48 - i * 32, 196, 3);
                for (int i = 1; i < 5; i++) Art(0x9A8E78, -30 + i * 7, 60 - i * 32, 100 - i * 8, 6);
                UiKit.Label(card, "art", "1. " + LifeGame.I.Session.C.Name, 30, Palette.Hex(0xD9530F), TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), new Vector2(6, 68), new Vector2(190, 44)).fontStyle = FontStyle.Bold;
                break;
            }
            case "last-bread":
                Art(0xE6E0D0, 0, -40, 280, 34); Art(0xF8F4EA, 0, -26, 250, 16); Art(0xB8743A, 0, 16, 136, 78); Art(0xD9954E, 0, 28, 124, 58); Art(0xF0C080, -22, 42, 44, 12); Art(0x2B1C12, 0, 34, 18, 8);
                break;
            case "buns":
                foreach (int s in new[] { -1, 1 }) { float x = s * 66, y = s * -10; Art(0xB8743A, x, y, 122, 84); Art(0xD9954E, x, y + 12, 110, 64); Art(0xF0C080, x - 20, y + 28, 40, 12); Art(0x2B1C12, x, y + 18, 18, 8); }
                break;
            case "note":
            {
                Art(0x8A5A3B, 0, 0, 250, 190); Art(0xF8F0E3, -60, 4, 112, 168); Art(0xF8F0E3, 60, 4, 112, 168); Art(0xC9BBA0, 0, 4, 6, 168);
                for (int i = 0; i < 5; i++) Art(0xBFB49E, -60, 58 - i * 26, 80, 5);
                UiKit.Label(card, "art", "«", 110, Palette.Sodium, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(60, 40), new Vector2(120, 130)).fontStyle = FontStyle.Bold;
                break;
            }
            case "phone":
                Art(0x2F5D50, 0, -44, 190, 90); Art(0x2F5D50, 0, 10, 130, 44); Art(0xF4F1E8, 0, -34, 78, 78); Art(0xF4F1E8, 0, -34, 78, 78, 45); Art(0x2F5D50, 0, -34, 30, 30, 45);
                Art(0x4F8F7C, 0, 62, 220, 34); Art(0x4F8F7C, -92, 38, 50, 44); Art(0x4F8F7C, 92, 38, 50, 44); Art(0xBFE3D6, 0, 72, 150, 6);
                for (int i = 0; i < 6; i++) Art(0x24463D, -118 + i % 2 * 12, 18 - i * 20, 26, 10, i % 2 == 0 ? 30 : -30);
                break;
            case "tape":
                Art(0x2A2F37, 0, 0, 240, 150); Art(0xF4F1E8, 0, 22, 200, 70); Art(0xFF6B1A, 0, 48, 200, 12); Art(0x2A2F37, 0, 8, 130, 36);
                foreach (int s in new[] { -1, 1 }) { Art(0xF4F1E8, s * 44, 8, 26, 26); Art(0xF4F1E8, s * 44, 8, 26, 26, 45); }
                Art(0xFFD23F, 74, 44, 16, 120, -28); Art(0x1A1414, 46, -10, 10, 16, -28); Art(0x4B4E5E, 0, -58, 120, 20);
                break;
            case "cassette":
                Art(0x4B4E5E, 0, 0, 250, 160); Art(0x31343F, 0, 10, 226, 100);
                foreach (int s in new[] { -1, 1 }) { Art(0x1C1F26, s * 68, 10, 70, 70); Art(0x1C1F26, s * 68, 10, 70, 70, 45); Art(0x8D909A, s * 68, 10, 22, 22, 45); }
                for (int i = 0; i < 5; i++) Art(i == 1 ? 0x2A2F37 : 0x8D909A, -84 + i * 42, -60, 34, 22);
                UiKit.Label(card, "art", "«", 34, Palette.Sodium, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(-42, -56), new Vector2(40, 40)).fontStyle = FontStyle.Bold;
                Art(0x9A5530, 108, 66, 26, 20);
                break;
            case "cassette-back":
            {
                Art(0x4B4E5E, 0, 0, 270, 170); Art(0xF0E0B0, 0, 0, 244, 146); Art(0xD9B96A, 0, 66, 244, 10);
                var l = UiKit.Label(card, "art", "고장 나면\n다시소리사\n상점가 골목", 27, Palette.Hex(0x3A2A1C), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, -6), new Vector2(240, 150));
                l.fontStyle = FontStyle.Bold;
                break;
            }
            case "cake":
                Art(0xF4F1E8, 0, -96, 270, 14); Art(0xF4F1E8, -128, 0, 14, 200); Art(0xF4F1E8, 128, 0, 14, 200);
                Art(0xFFF6E6, 20, -22, 118, 132, 90); Art(0xFF8FB0, -44, -22, 26, 132); Art(0xE0B98A, 26, -22, 14, 132);
                foreach (float y in new[] { -62f, -22f, 18f }) Art(0xE8343A, -70, y, 28, 28, 45);
                break;
            case "forward-band":
            {
                Art(0x1B2A5A, 0, 0, 250, 84, 2);
                var m2 = UiKit.Label(card, "art", "»", 92, Palette.Sodium, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(4, 40), new Vector2(160, 120));
                m2.fontStyle = FontStyle.Bold; m2.rectTransform.localRotation = Quaternion.Euler(0, 0, -7);
                for (int i = 0; i < 7; i++) Art(0x2A3F85, -108 + i * 36, i % 2 * 8 + 34, 24, 7, i % 3 * 12 - 12);   // 삐뚤빼뚤한 코
                break;
            }
            case "towel":
                Art(0xF4F1E8, 0, 10, 250, 190); Art(0xE6E0D0, 0, -80, 250, 14);
                for (int i = 0; i < 3; i++) Art(0xFF8A3A, -84 + i * 34, 10, 12, 190);
                break;
            case "dino-box":
                Art(0xC79A5A, 0, -30, 220, 150); Art(0xDDB072, 0, 56, 240, 34);
                Art(0x8FCB9B, -8, -22, 96, 54); Art(0x8FCB9B, 44, 12, 26, 70); Art(0x8FCB9B, 60, 44, 48, 26); Art(0x8FCB9B, -30, -56, 20, 30); Art(0x8FCB9B, 14, -56, 20, 30);   // 바랜 공룡
                break;
            case "new-day":
                Art(0xF4F1E8, -76, 0, 146, 210); Art(0xF4F1E8, 76, 0, 146, 210);
                for (int i = 0; i < 6; i++) Art(0xD8D4C8, -76, 78 - i * 31, 112, 9);
                Art(0xFF6B1A, 76, 0, 112, 176); Art(0xFFFDF6, 76, 0, 100, 164);
                break;
            case "slots":
                Art(0xF4F1E8, 0, 0, 290, 210);
                for (int i = 0; i < 5; i++) { Art(0xFF6B1A, -108 + i * 54, -40, 44, 60); Art(0xF4F1E8, -108 + i * 54, -40, 36, 52); }
                for (int i = 0; i < 3; i++) Art(0x9AA0AA, -30, 74 - i * 30, 190, 9);
                break;
            case "sun":
                Art(0xF4F1E8, 0, 0, 290, 210);
                for (int i = 0; i < 4; i++) Art(0x9AA0AA, -60, 66 - i * 34, 130, 9);
                for (int i = 0; i < 4; i++) Art(0xFFB02E, 82, 20, 104, 12, i * 45);
                Art(0xFFD23F, 82, 20, 56, 56, 45); Art(0xFFD23F, 82, 20, 56, 56);
                break;
            case "diary":
                Art(0xF4F1E8, -76, 0, 146, 210); Art(0xF4F1E8, 76, 0, 146, 210);
                for (int i = 0; i < 6; i++) Art(0x9AA0AA, -76, 78 - i * 31, 112, 9);   // 어제 칸은 꽉 찼다
                Art(0xFF6B1A, 76, 0, 112, 176); Art(0xF4F1E8, 76, 0, 100, 164);          // 내일 칸은 비어 있다
                break;
        }
        card.gameObject.SetActive(true);
        Sfx.I?.Play("open", 0.6f);
    }

    // ---------------- 입력 ----------------
    /// <summary>넘기기 (Play 모드 확인에서도 부른다)</summary>
    public void Advance()
    {
        EventSystem.current?.SetSelectedGameObject(null);
        if (Open && Time.unscaledTime - openedAt > 0.2f) advance = true;
    }

    public void Pick(int i)
    {
        EventSystem.current?.SetSelectedGameObject(null);
        if (Waiting == "choose" && i >= 0 && i < count) { selected = i; pick = i; }
    }

    public void Abort() { if (Open) Aborted = true; }

    void Select(int i)
    {
        if (Waiting != "choose" || selected == i) return;
        selected = i;
        Sfx.I?.Play("click", 0.4f);
        Paint();
    }

    void Paint()
    {
        for (int i = 0; i < rows.Count; i++)
        {
            bool sel = i == selected;
            rows[i].bg.color = sel ? Palette.Sodium : UiKit.Fill;
            rows[i].num.color = sel ? SelInk : Palette.Sodium;
            rows[i].text.color = sel ? SelInk : UiKit.Ink;
            rows[i].tone.color = sel ? SelInk : UiKit.Soft;
        }
    }

    void Update()
    {
        if (!Open || !root.gameObject.activeSelf) return;
        PaintSense(Time.deltaTime);
        marksGroup.alpha = stage.Gray * (1 - dark) * (0.65f + 0.35f * Mathf.Sin(Time.time * 3.2f));
        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb.escapeKey.wasPressedThisFrame) { Abort(); return; }
        bool go = kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame;
        if (Waiting == "mute")
        {
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) MuteSound(0);
            if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) MuteSound(1);
            if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) MuteSound(2);
            if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) MuteSound(3);
            return;
        }
        if (Waiting != "choose") { if (go || kb.eKey.wasPressedThisFrame) Advance(); return; }
        if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) Select((selected + count - 1) % count);
        if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) Select((selected + 1) % count);
        if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) Pick(0);
        else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) Pick(1);
        else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) Pick(2);
        else if (go) Pick(selected);
    }
}
