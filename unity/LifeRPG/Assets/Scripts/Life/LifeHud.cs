// 걸어 다닐 때의 화면 (LifeGame 의 한 부분). 목표 그림: docs/design/concepts/02-hud.png
//   왼쪽 위: 얼굴 · OVR · 능력치 막대 넷 · 얇은 피로 막대 (너비는 화면의 20% 이하)
//   가운데 위: 날짜 · 시간대와 해/달   오른쪽 위: 코인 · 퀘스트 · 이야기 목표 한 줄   아래: 작은 버튼
// 이름 · 레벨 · 경험치 · 능력치 숫자는 메뉴 맨 위에, 날씨는 아침 알림과 게시판에 있다.
// 글자는 22 아래로 줄이지 않는다: 1280x720 에서는 2/3 크기로 그려진다.
using System;
using System.Collections.Generic;
using System.Linq;
using LifeRpg.Core;
using UnityEngine;
using UnityEngine.UI;

public partial class LifeGame
{
    const float HudMargin = 20, CardWidth = 372;
    static readonly Color Dim = new(0.72f, 0.75f, 0.81f);

    RectTransform hudCard, questRows, buttonBar;
    HudFrame coinBox, questBox, goalBox, promptBox;
    RawImage hudFace, skyIcon;
    RenderTexture facePhoto;
    Text hudOvr, hudDay, hudCoins, hudPrompt, goalText;
    readonly HudSegments[] statBars = new HudSegments[4];
    HudSegments fatigueBar;
    string questShown, goalNow, goalOther;
    /// <summary>알림이 쌓이기 시작하는 높이 (오른쪽 위 칸들 바로 아래)</summary>
    float toastTop = -300;

    void BuildHud()
    {
        // ---------- 왼쪽 위 ----------
        var tl = new Vector2(0, 1);
        hudCard = HudFrame.Add(hudRoot, "Player", tl, new Vector2(HudMargin, -HudMargin), new Vector2(CardWidth, 146), new Vector4(22, 0, 22, 0)).rectTransform;
        hudFace = UiKit.Rect(hudCard, "Face", tl, new Vector2(13, -13), new Vector2(92, 120)).gameObject.AddComponent<RawImage>();
        hudFace.raycastTarget = false;
        hudFace.uvRect = new Rect(0.07f, 0, 0.86f, 1);
        Divider(110);
        UiKit.Label(hudCard, "OVR", "OVR", 24, UiKit.Ink, TextAnchor.MiddleCenter, tl, new Vector2(113, -22), new Vector2(70, 28), true);
        hudOvr = UiKit.Label(hudCard, "Overall", "", 58, Color.white, TextAnchor.MiddleCenter, tl, new Vector2(113, -52), new Vector2(70, 64), true);
        Divider(186);
        for (int i = 0; i < 4; i++)
        {
            float y = -13 - i * 25;
            Small(hudCard, "Stat", Rules.StatNames[i], 22, UiKit.Ink, TextAnchor.MiddleLeft, tl, new Vector2(192, y + 1.5f), new Vector2(66, 24));
            statBars[i] = Segments(y - 5, 15, StatColor(i), 7);
        }
        Small(hudCard, "FatigueL", "피로", 22, Dim, TextAnchor.MiddleLeft, tl, new Vector2(192, -109.5f), new Vector2(66, 24));
        fatigueBar = Segments(-120, 6, Palette.Hazard, 1);

        // ---------- 가운데 위 ----------
        var day = HudFrame.Add(hudRoot, "Day", new Vector2(0.5f, 1), new Vector2(0, -HudMargin), new Vector2(300, 54), default, 20);
        hudDay = UiKit.Label(day.transform, "Day", "", 30, Color.white, TextAnchor.MiddleCenter, C, new Vector2(-20, 0), new Vector2(230, 44), true);
        skyIcon = UiKit.Rect(day.transform, "Sky", C, new Vector2(88, 0), new Vector2(38, 38)).gameObject.AddComponent<RawImage>();
        skyIcon.raycastTarget = false;

        // ---------- 오른쪽 위 ----------
        var tr = new Vector2(1, 1);
        coinBox = HudFrame.Add(hudRoot, "Coins", tr, new Vector2(-HudMargin, -HudMargin), new Vector2(170, 54), new Vector4(18, 0, 18, 0));
        hudCoins = UiKit.Label(coinBox.transform, "Coins", "", 30, Color.white, TextAnchor.MiddleCenter, C, Vector2.zero, new Vector2(150, 44), true);
        questBox = HudFrame.Add(hudRoot, "Quests", tr, new Vector2(-HudMargin, -84), new Vector2(290, 150), new Vector4(22, 0, 22, 0));
        UiKit.Label(questBox.transform, "T", "퀘스트", 24, Color.white, TextAnchor.MiddleLeft, tl, new Vector2(28, -9), new Vector2(200, 30), true);
        var rule = UiKit.Img(questBox.transform, "Rule", Palette.Sodium, tl, new Vector2(18, -42), new Vector2(254, 3));
        rule.raycastTarget = false;
        questRows = UiKit.Rect(questBox.transform, "Rows", tl, new Vector2(20, -50), new Vector2(260, 100));
        goalBox = HudFrame.Add(hudRoot, "Story Goal", tr, new Vector2(-HudMargin, -250), new Vector2(290, 44), new Vector4(14, 0, 14, 0));
        goalText = Small(goalBox.transform, "Goal", "", 23, Color.white, TextAnchor.MiddleCenter, C, Vector2.zero, new Vector2(280, 36));
        goalBox.gameObject.SetActive(false);

        // ---------- 아래 ----------
        promptBox = HudFrame.Add(hudRoot, "Prompt", new Vector2(0.5f, 0), new Vector2(0, 92), new Vector2(300, 52), new Vector4(14, 0, 14, 0));
        hudPrompt = UiKit.Label(promptBox.transform, "Text", "", 28, Color.white, TextAnchor.MiddleCenter, C, Vector2.zero, new Vector2(900, 44), true);
        promptBox.gameObject.SetActive(false);
        buttonBar = UiKit.Rect(hudRoot, "Buttons", Vector2.zero, new Vector2(HudMargin, HudMargin), new Vector2(600, 42));
        AddHudButton("가방", "B", ShowBag);
        AddHudButton("도감", "C", ShowCollection);
        AddHudButton("일기", "J", ShowDiary);
        AddHudButton("지도", "M", ToggleMap);
        AddHudButton("메뉴", "Esc", ShowMenu);

        void Divider(float x) => UiKit.Img(hudCard, "Divider", Palette.Sodium, tl, new Vector2(x, -16), new Vector2(3, 114));
        HudSegments Segments(float y, float height, Color c, int count)
        {
            var s = UiKit.Rect(hudCard, "Bar", tl, new Vector2(261, y), new Vector2(94, height)).gameObject.AddComponent<HudSegments>();
            s.count = count;
            s.color = c;
            s.raycastTarget = false;
            return s;
        }
    }

    /// <summary>작은 글자: 굵은 제목 글꼴은 작아지면 뭉개져서 맑은 고딕 굵게로 쓴다</summary>
    static Text Small(Transform parent, string name, string s, int size, Color c, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 box)
    {
        var t = UiKit.Label(parent, name, s, size, c, align, anchor, pos, box);
        t.fontStyle = FontStyle.Bold;
        return t;
    }

    static Color StatColor(int i) => i switch { 0 => Palette.Hex(0x3D9BFF), 1 => Palette.Strength, 2 => Palette.Sense, _ => Palette.Social };

    void AddHudButton(string name, string key, Action act)
    {
        float x = buttonBar.childCount * 112;
        var b = HudFrame.Add(buttonBar, name, Vector2.zero, new Vector2(x, 0), new Vector2(104, 40), new Vector4(0, 10, 0, 10), 0, new Color(0.4f, 0.44f, 0.52f));
        b.line = 2;
        b.raycastTarget = true;
        var button = b.gameObject.AddComponent<Button>();
        button.targetGraphic = b;
        button.onClick.AddListener(() => { if (State == Mode.Play) act(); });
        Small(b.transform, "t", $"{name} <color=#FF8A3A>{key}</color>", 22, UiKit.Ink, TextAnchor.MiddleCenter, C, Vector2.zero, new Vector2(100, 36));
    }

    /// <summary>시기가 바뀌었을 때 얼굴 사진을 다시 찍는다</summary>
    void TakePortrait()
    {
        if (!player.hero) { hudFace.color = Color.clear; return; }
        facePhoto = HudPortrait.Take(player.hero, dayCycle ? dayCycle.sun : null, facePhoto);
        hudFace.texture = facePhoto;
        hudFace.color = Color.white;
    }

    public void RefreshHud()
    {
        if (Session == null) return;
        var c = Session.C;
        hudOvr.text = Rules.Overall(c).ToString();
        for (int i = 0; i < 4; i++) statBars[i].Amount = c.Stats[i] / 100f;
        fatigueBar.Amount = (float)(c.Fatigue / Rules.FatigueMax);
        fatigueBar.color = c.Fatigue >= 80 ? Palette.Strength : Palette.Hazard;
        // 시간대는 지금 보이는 빛을 따른다 (이야기가 저녁으로 바꿔 둔 동안에는 저녁)
        int slot = shownSlot >= 0 ? shownSlot : Rules.SlotIndex(c);
        hudDay.text = $"{Session.Day}일차  {Rules.Slots[slot]}";
        skyIcon.texture = IconText.Icon(slot == 2 ? "🌙" : "☀");
        IconText.Set(hudCoins, $"🪙 {MiniJson.Number(Session.Save.Coins)}{(Session.Save.Luck ? " 🍀" : "")}");
        float coinW = Mathf.Max(150, hudCoins.preferredWidth + 44);
        coinBox.rectTransform.sizeDelta = new Vector2(coinW, 54);

        var qs = Session.Save.Quests.List;
        string key = string.Join("|", qs.Select(q => $"{q.Id}{q.Text}{q.Progress}{q.Done}"));
        if (key != questShown) { questShown = key; DrawQuests(qs); }
        LayoutRight();
    }

    void DrawQuests(List<Quest> qs)
    {
        for (int i = questRows.childCount - 1; i >= 0; i--) DestroyImmediate(questRows.GetChild(i).gameObject);
        var tl = new Vector2(0, 1);
        if (qs.Count == 0) Small(questRows, "None", "오늘은 없어요", 22, Dim, TextAnchor.MiddleLeft, tl, Vector2.zero, new Vector2(250, 28));
        for (int i = 0; i < qs.Count; i++)
        {
            var q = qs[i];
            float y = -i * 31;
            if (q.Done)
            {
                var tick = UiKit.Rect(questRows, "Done", tl, new Vector2(0, y - 3), new Vector2(23, 23)).gameObject.AddComponent<RawImage>();
                tick.texture = IconText.Icon("✅");
                tick.raycastTarget = false;
            }
            else
            {
                var box = HudFrame.Add(questRows, "Box", tl, new Vector2(1, y - 4), new Vector2(21, 21), default, 0, UiKit.Ink);
                box.line = 2;
                box.color = new Color(0, 0, 0, 0.3f);
            }
            string count = q.Goal > 1 && !q.Done ? $"  {Math.Min(q.Progress, q.Goal)}/{q.Goal}" : "";
            Small(questRows, "Text", ShortQuest(q) + count, 22, q.Done ? Dim : UiKit.Ink, TextAnchor.MiddleLeft, tl, new Vector2(33, y), new Vector2(225, 28));
        }
        questBox.rectTransform.sizeDelta = new Vector2(290, 60 + Mathf.Max(1, qs.Count) * 31);
    }

    /// <summary>작은 칸에 들어가는 짧은 말. 온전한 글은 게시판에 있다</summary>
    static string ShortQuest(Quest q) => q.Kind switch
    {
        "action" when q.Stat != null => $"{Rules.Name(q.Stat.Value)} 행동 하기",
        "great" => "GREAT 이상 받기",
        "pickup" => "코인 줍기",
        "talk" => q.Goal > 1 ? "사람들과 이야기" : "친구와 이야기",
        "pet" => "고양이 쓰다듬기",
        "buy" => "물건 사기",
        "wave" => "Q로 손 흔들기",
        "visit" when q.District != null => $"{Extras.DistrictOf(q.District.Value).Name} 가기",
        "memory" => "기억력 게임 하기",
        "job" => "카페 알바 하기",
        _ => q.Text,
    };

    /// <summary>이야기 목표 한 줄. other 가 있으면(의뢰 중에 열린 메인) 몇 초마다 번갈아 보여 준다</summary>
    void SetGoal(string goal, string other = null)
    {
        goalNow = goal;
        goalOther = other;
        bool show = goal != null;
        if (goalBox.gameObject.activeSelf != show) { goalBox.gameObject.SetActive(show); LayoutRight(); }
        if (!show) return;
        string s = other != null && Time.unscaledTime % 9f > 6f ? other : goal;
        s = $"<color=#FF8A3A>«</color> {s}";
        if (goalText.text == s) return;
        goalText.text = s;
        goalBox.rectTransform.sizeDelta = new Vector2(Mathf.Max(290, goalText.preferredWidth + 44), 44);
    }

    void LayoutRight()
    {
        float y = -84 - questBox.rectTransform.sizeDelta.y - 10;
        goalBox.rectTransform.anchoredPosition = new Vector2(-HudMargin, y);
        toastTop = hudRoot.gameObject.activeInHierarchy ? y - (goalBox.gameObject.activeSelf ? 54 : 0) : -HudMargin;
    }

    void SetPrompt(string what)
    {
        bool show = !string.IsNullOrEmpty(what);
        if (promptBox.gameObject.activeSelf != show) promptBox.gameObject.SetActive(show);
        if (!show) return;
        IconText.Set(hudPrompt, $"<color=#FF6B1A>E</color>  {what}");
        promptBox.rectTransform.sizeDelta = new Vector2(hudPrompt.preferredWidth + 56, 52);
    }

    /// <summary>창이 좁아도 왼쪽 위 칸이 화면 너비의 20% 를 넘지 않게</summary>
    void FitHud()
    {
        float w = ((RectTransform)canvas.transform).rect.width;
        hudCard.localScale = Vector3.one * Mathf.Min(1, w * 0.2f / CardWidth);
    }

    /// <summary>메뉴 맨 위: HUD 에서 뺀 것들</summary>
    void ProfileRow()
    {
        if (Session == null) return;
        var c = Session.C;
        var (xpIn, xpLen) = Rules.XpProgress(c.Xp);
        string stats = string.Join("   ", Rules.StatKeys.Select(k => $"{Rules.StatIcons[(int)k]} {Rules.Name(k)} {c[k]}"));
        Row($"{Session.Stage.Icon} {c.Name}   Lv.{Rules.Level(c)} {Rules.StageTitle(c)} · {Rules.Age(c)}살 · XP {xpIn}/{xpLen}\n<size=24>{stats}   피로 {MiniJson.Number(c.Fatigue)}</size>", 104, Palette.Sodium * new Color(1, 1, 1, 0.3f));
    }
}
