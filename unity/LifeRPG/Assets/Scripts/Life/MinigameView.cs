// 본편 미니게임 화면 (uGUI 2D). 규칙은 LifeRpg.Core 의 Minigame — 웹판과 같은 규칙·같은 판정.
// 키: Space · ←↑→↓(WASD) · 1~8, 고르는 게임은 버튼을 눌러도 된다. 끝나면 등급을 onDone 으로 돌려준다.
using System;
using System.Collections.Generic;
using System.Linq;
using LifeRpg.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class MinigameView : MonoBehaviour
{
    public const float COUNTDOWN = 1.5f;
    public bool Open { get; private set; }
    public Minigame Game { get; private set; }

    RectTransform root, stage;
    Text title, help, status, judge, big;
    Action<Grade> onDone;
    float countdown, endTimer = -1, judgeT;
    int judgedSeen;
    readonly List<Image> pool = new();
    readonly List<Text> textPool = new();
    readonly List<Button> buttons = new();
    int imgUsed, textUsed;
    string lastKind, id;
    /// <summary>테스트·데모: 사람 대신 스스로 푼다</summary>
    public bool Auto;

    static readonly (Key key, string name)[] KeyMap =
    {
        (Key.Space, "space"), (Key.LeftArrow, "left"), (Key.RightArrow, "right"), (Key.UpArrow, "up"), (Key.DownArrow, "down"),
        (Key.A, "left"), (Key.D, "right"), (Key.W, "up"), (Key.S, "down"),
        (Key.Digit1, "1"), (Key.Digit2, "2"), (Key.Digit3, "3"), (Key.Digit4, "4"), (Key.Digit5, "5"), (Key.Digit6, "6"), (Key.Digit7, "7"), (Key.Digit8, "8"),
        (Key.Numpad1, "1"), (Key.Numpad2, "2"), (Key.Numpad3, "3"), (Key.Numpad4, "4"), (Key.Numpad5, "5"), (Key.Numpad6, "6"), (Key.Numpad7, "7"), (Key.Numpad8, "8"),
    };

    public void Build(Transform canvas)
    {
        root = UiKit.Stretch(canvas, "Minigame");
        var dim = root.gameObject.AddComponent<Image>();
        dim.color = new Color(0.03f, 0.04f, 0.07f, 0.82f);
        var panel = UiKit.Panel(root, "Panel", new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(1240, 860));
        title = UiKit.Label(panel, "Title", "", 52, Palette.Sodium, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -56), new Vector2(1100, 70), true);
        help = UiKit.Label(panel, "Help", "", 26, UiKit.Soft, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -118), new Vector2(1100, 40), false, true);
        stage = UiKit.Rect(panel, "Stage", new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(1120, 560));
        status = UiKit.Label(panel, "Status", "", 28, UiKit.Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 56), new Vector2(1100, 44));
        judge = UiKit.Label(panel, "Judge", "", 64, Palette.Hazard, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 240), new Vector2(800, 90), true);
        big = UiKit.Label(root, "Big", "", 150, Palette.Sodium, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 200), true);
        big.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(5, -5);
        root.gameObject.SetActive(false);
    }

    /// <param name="activity">행동 종류: 같은 게임이라도 태권도는 격파, 소꿉놀이는 친구라고 말한다</param>
    public void Begin(string activity, Minigame game, string titleText, string helpText, Action<Grade> done)
    {
        Game = game;
        id = activity;
        onDone = done;
        Open = true;
        countdown = COUNTDOWN;
        endTimer = -1;
        judgedSeen = 0;
        judgeT = 0;
        lastKind = null;
        IconText.Set(title, titleText);
        IconText.Set(help, helpText);
        judge.text = "";
        root.gameObject.SetActive(true);
        root.SetAsLastSibling();
        Sfx.I?.Play("open");
        Rebuild();
    }

    public void Close()
    {
        Open = false;
        Game = null;
        root.gameObject.SetActive(false);
    }

    void Update()
    {
        if (!Open || Game == null) return;
        float dt = Mathf.Min(Time.deltaTime, 0.1f);
        if (countdown > 0)
        {
            countdown -= dt;
            big.text = countdown > 0.5f ? Mathf.CeilToInt(countdown - 0.5f).ToString() : "GO!";
            if (Game is CollectGame) ReadKeys(); // 방향키는 미리 눌러 둘 수 있다
            Draw();
            return;
        }
        if (endTimer < 0)
        {
            big.text = "";
            if (Auto) AutoPlay();
            else ReadKeys();
            Game.Update(dt);
            ReportJudges();
            if (Game.Done)
            {
                endTimer = 1.2f;
                var g = Game.Grade;
                big.text = Rules.Id(g) + (g == Grade.Perfect ? "!" : "");
                big.color = g switch { Grade.Perfect => Palette.Hazard, Grade.Great => Palette.Social, Grade.Good => Palette.Chalk, _ => Palette.Strength };
                Sfx.I?.Play(g switch { Grade.Perfect => "perfect", Grade.Great => "great", Grade.Good => "good", _ => "miss" });
            }
        }
        else
        {
            endTimer -= dt;
            if (endTimer <= 0)
            {
                var g = Game.Grade;
                big.text = "";
                big.color = Palette.Sodium;
                Close();
                onDone?.Invoke(g);
                return;
            }
        }
        if (judgeT > 0)
        {
            judgeT -= dt;
            if (judgeT <= 0) judge.text = "";
        }
        Draw();
    }

    void ReadKeys()
    {
        var kb = Keyboard.current;
        if (kb == null) return;
        foreach (var (key, name) in KeyMap)
        {
            var k = kb[key];
            if (k.wasPressedThisFrame) Press(name);
            if (k.wasReleasedThisFrame) Game.Release(name);
        }
    }

    public void Press(string key)
    {
        if (!Open || Game == null || Game.Done || endTimer >= 0) return;
        if (countdown > 0)
        {
            if (Game is CollectGame) Game.Press(key);
            return;
        }
        Game.Press(key);
        if (Game is TalkGame || Game is QuizGame || Game is MemoryGame || Game is OrderGame) Sfx.I?.Play("click");
    }

    void ReportJudges()
    {
        int n = Game switch
        {
            TimingGame t => t.Round,
            PowerGame p => p.Round,
            StackGame s => s.Drops,
            ReactGame r => r.Round,
            RhythmGame r => r.Judged.Count(j => j != null),
            AwakeGame a => a.Wakes + a.Fidgets + a.Dozes,
            QuizGame q => q.Results.Count(x => x != null),
            CollectGame c => c.Count,
            MemoryGame m => m.Pairs + m.Mistakes,
            OrderGame o => o.Results.Count,
            MashGame m => m.Count,
            _ => 0,
        };
        if (n == judgedSeen) return;
        judgedSeen = n;
        Judge? j = Game switch
        {
            TimingGame t => t.Last,
            PowerGame p => p.Last,
            StackGame s => s.Last,
            ReactGame r => r.Last,
            RhythmGame r => r.Last,
            AwakeGame a => a.Last,
            QuizGame q => q.Last,
            OrderGame o => o.Results.Last() ? Judge.Perfect : Judge.Miss,
            _ => null,
        };
        if (Game is MashGame) { Sfx.I?.Play("click"); return; }
        if (Game is CollectGame) { Sfx.I?.Play("hit"); ShowJudge("+1", Palette.Social); return; }
        if (j == null) return;
        ShowJudge(Minigames.Id(j.Value), j == Judge.Perfect ? Palette.Hazard : j == Judge.Good ? Palette.Social : Palette.Strength);
        Sfx.I?.Play(j switch { Judge.Perfect => "hit", Judge.Good => "click", _ => "bump" });
    }

    void ShowJudge(string s, Color c)
    {
        judge.text = s;
        judge.color = c;
        judgeT = 0.7f;
    }

    // ---------------- 그리기 (매 프레임 다시 놓는다) ----------------
    void Rebuild()
    {
        UiKit.Clear(stage);
        pool.Clear();
        textPool.Clear();
        buttons.Clear();
        lastKind = Game.Kind;
        // 고르는 게임은 버튼을 미리 만든다
        switch (Game)
        {
            case TalkGame t:
                for (int i = 0; i < t.Answers.Count; i++)
                {
                    string k = (i + 1).ToString();
                    buttons.Add(UiKit.Button(stage, "Answer", $"{k}. {t.Answers[i].text}", new Vector2(0.5f, 0.5f), new Vector2(0, 40 - i * 110), new Vector2(980, 92), () => Press(k), UiKit.Fill2, 30));
                }
                break;
            case QuizGame q:
                for (int i = 0; i < 3; i++)
                {
                    string k = (i + 1).ToString();
                    buttons.Add(UiKit.Button(stage, "Choice", "", new Vector2(0.5f, 0.5f), new Vector2(-360 + i * 360, -120), new Vector2(330, 110), () => Press(k), UiKit.Fill2, 40));
                }
                break;
            case MemoryGame m:
                for (int i = 0; i < m.Cards.Count; i++)
                {
                    string k = (i + 1).ToString();
                    buttons.Add(UiKit.Button(stage, "Card", "", new Vector2(0.5f, 0.5f), new Vector2(-405 + (i % 4) * 270, 110 - (i / 4) * 250), new Vector2(230, 220), () => Press(k), UiKit.Fill2, 90));
                }
                break;
            case OrderGame o:
                for (int i = 0; i < o.MenuItems.Length; i++)
                {
                    string k = (i + 1).ToString();
                    buttons.Add(UiKit.Button(stage, "Menu", $"{k}  {o.MenuItems[i]}", new Vector2(0.5f, 0.5f), new Vector2(-405 + i * 270, -200), new Vector2(240, 110), () => Press(k), UiKit.Fill2, 44));
                }
                break;
        }
    }

    Image Box(Vector2 pos, Vector2 size, Color c, Sprite sprite = null)
    {
        Image img;
        if (imgUsed < pool.Count) img = pool[imgUsed];
        else
        {
            img = UiKit.Img(stage, "Box", c, new Vector2(0.5f, 0.5f), pos, size);
            pool.Add(img);
        }
        imgUsed++;
        img.gameObject.SetActive(true);
        img.rectTransform.anchoredPosition = pos;
        img.rectTransform.sizeDelta = size;
        img.color = c;
        img.sprite = sprite ?? UiKit.Solid;
        img.type = img.sprite == UiKit.Cut ? Image.Type.Sliced : Image.Type.Simple;
        img.transform.SetAsLastSibling();
        return img;
    }

    Text Txt(Vector2 pos, string s, int size, Color c, bool display = false)
    {
        Text t;
        if (textUsed < textPool.Count) t = textPool[textUsed];
        else
        {
            t = UiKit.Label(stage, "Txt", "", size, c, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), pos, new Vector2(1000, 60), display);
            textPool.Add(t);
        }
        textUsed++;
        t.gameObject.SetActive(true);
        t.rectTransform.anchoredPosition = pos;
        t.fontSize = size;
        t.color = c;
        t.font = display ? UiKit.Display : UiKit.Body;
        if (t.text != s && t.GetComponent<IconText>() == null) IconText.Set(t, s);
        else if (t.GetComponent<IconText>() != null) t.GetComponent<IconText>().SetText(s);
        t.transform.SetAsLastSibling();
        return t;
    }

    void Draw()
    {
        if (Game.Kind != lastKind) Rebuild();
        imgUsed = textUsed = 0;
        switch (Game)
        {
            case TimingGame t: DrawGauge((float)t.Needle, (float)t.Target, (float)TimingGame.ZONE, Palette.Intel); status.text = $"{Math.Min(t.Round + 1, TimingGame.ROUNDS)} / {TimingGame.ROUNDS} 번째   ·   점수 {t.Points}"; break;
            case MashGame m: DrawMash(m); break;
            case RhythmGame r: DrawRhythm(r); break;
            case TalkGame t: DrawTalk(t); break;
            case QuizGame q: DrawQuiz(q); break;
            case MemoryGame m: DrawMemory(m); break;
            case OrderGame o: DrawOrder(o); break;
            case PowerGame p: DrawPower(p); break;
            case StackGame s: DrawStack(s); break;
            case ReactGame r: DrawReact(r); break;
            case AwakeGame a: DrawAwake(a); break;
            case CollectGame c: DrawCollect(c); break;
        }
        for (int i = imgUsed; i < pool.Count; i++) pool[i].gameObject.SetActive(false);
        for (int i = textUsed; i < textPool.Count; i++) textPool[i].gameObject.SetActive(false);
    }

    const float W = 900;

    /// <summary>가로 게이지: 바늘(0~1), 초록 칸(가운데 · 너비), 노란 칸(PERFECT, 절반 너비)</summary>
    void DrawGauge(float needle, float center, float width, Color c, float y = 0, bool showNeedle = true)
    {
        Box(new Vector2(0, y), new Vector2(W + 16, 92), new Color(0, 0, 0, 0.55f));
        Box(new Vector2((center - 0.5f) * W, y), new Vector2(width * W, 80), Palette.Social * new Color(1, 1, 1, 0.75f));
        Box(new Vector2((center - 0.5f) * W, y), new Vector2(width * W / 2, 80), Palette.Hazard);
        if (showNeedle) Box(new Vector2((needle - 0.5f) * W, y), new Vector2(12, 120), c == default ? Palette.Chalk : Palette.Chalk);
    }

    void DrawMash(MashGame m)
    {
        float r = (float)m.Ratio;
        Box(new Vector2(0, 0), new Vector2(W + 16, 80), new Color(0, 0, 0, 0.55f));
        Box(new Vector2((r - 1) * W / 2, 0), new Vector2(r * W, 64), Palette.Strength);
        Txt(new Vector2(0, 130), m.Tap ? "🍼 Space 연타!" : (m.Expect == "right" ? "→ !" : m.Expect == "left" ? "← !" : "← → 번갈아!"), 56, UiKit.Ink, true);
        Txt(new Vector2(0, -120), $"{m.Count} / {MashGame.TARGET}", 44, Palette.Hazard, true);
        status.text = $"남은 시간 {Math.Ceiling(m.Remaining)}초";
    }

    void DrawRhythm(RhythmGame r)
    {
        int lanes = r.LaneCount;
        string[] keyNames = lanes == 1 ? new[] { "Space" } : lanes == 2 ? new[] { "← 1", "→ 2" } : new[] { "← 1", "↓ 2", "→ 3" };
        Color[] cols = { Palette.Court, Palette.Sense, Palette.Sodium };
        const float top = 250, hit = -180;
        for (int l = 0; l < lanes; l++)
        {
            float x = (l - (lanes - 1) / 2f) * 220;
            Box(new Vector2(x, 35), new Vector2(170, 500), new Color(0, 0, 0, 0.35f));
            Box(new Vector2(x, hit), new Vector2(170, 14), cols[l]);
            Txt(new Vector2(x, hit - 50), keyNames[l], 28, UiKit.Soft);
        }
        for (int i = 0; i < r.Notes.Count; i++)
        {
            if (r.Judged[i] != null) continue;
            float left = (float)(r.Notes[i] - r.Time);
            if (left > RhythmGame.LEAD + 0.1f || left < -0.25f) continue;
            float x = (r.Lanes[i] - (lanes - 1) / 2f) * 220;
            float y = hit + left / (float)RhythmGame.LEAD * (top - hit);
            Box(new Vector2(x, y), new Vector2(120, 40), cols[r.Lanes[i]], UiKit.Cut);
        }
        status.text = $"{r.Judged.Count(j => j != null)} / {RhythmGame.NOTES}   ·   점수 {r.Points}";
    }

    void DrawTalk(TalkGame t)
    {
        Txt(new Vector2(0, 200), "💬 " + t.QuestionText, 36, UiKit.Ink);
        for (int i = 0; i < buttons.Count; i++)
        {
            bool chosen = t.Chosen == i;
            buttons[i].image.color = chosen ? (t.Answers[i].score == 2 ? Palette.Social : t.Answers[i].score == 1 ? Palette.Hazard : Palette.Strength) : UiKit.Fill2;
        }
        status.text = "1 · 2 · 3 또는 클릭";
    }

    void DrawQuiz(QuizGame q)
    {
        var cur = q.Current;
        Txt(new Vector2(0, 170), cur.Q, 46, UiKit.Ink, true);
        float rem = (float)(q.Remaining / QuizGame.LIMIT);
        Box(new Vector2((rem - 1) * W / 2, 70), new Vector2(rem * W, 14), rem > 0.5f ? Palette.Social : Palette.Strength);
        for (int i = 0; i < buttons.Count; i++)
        {
            bool has = i < cur.Choices.Length;
            buttons[i].gameObject.SetActive(has);
            if (!has) continue;
            var label = buttons[i].GetComponentInChildren<Text>();
            string s = $"{i + 1}. {cur.Choices[i]}";
            if (label.text != s) IconText.Set(label, s);
            Color c = UiKit.Fill2;
            if (q.Pause > 0 && q.Picked != null)
            {
                if (i == cur.Answer) c = Palette.Social;
                else if (i == q.Picked) c = Palette.Strength;
            }
            buttons[i].image.color = c;
        }
        status.text = $"{Math.Min(q.Idx + 1, q.Questions.Count)} / {q.Questions.Count} 문제   ·   남은 시간 {Math.Ceiling(q.Remaining)}초";
    }

    void DrawMemory(MemoryGame m)
    {
        for (int i = 0; i < buttons.Count; i++)
        {
            bool up = m.IsFaceUp(i);
            var label = buttons[i].GetComponentInChildren<Text>();
            string s = up ? m.Cards[i] : (i + 1).ToString();
            if (label.text != s && (label.GetComponent<IconText>() == null || true)) IconText.Set(label, s);
            label.fontSize = up ? 96 : 56;
            buttons[i].image.color = m.Matched[i] ? Palette.Social * new Color(1, 1, 1, 0.55f) : up ? Palette.Court : UiKit.Fill2;
        }
        status.text = $"짝 {m.Pairs} / 4   ·   실수 {m.Mistakes}   ·   남은 시간 {Math.Ceiling(m.Remaining)}초";
    }

    void DrawOrder(OrderGame o)
    {
        var order = o.Order;
        bool showing = o.Showing > 0 && o.Pause <= 0;
        Txt(new Vector2(0, 210), $"{(id == "house" ? "친구" : "손님")} {Math.Min(o.Customer + 1, OrderGame.CUSTOMERS)} / {OrderGame.CUSTOMERS}", 30, UiKit.Soft);
        for (int i = 0; i < order.Count; i++)
        {
            float x = (i - (order.Count - 1) / 2f) * 150;
            Box(new Vector2(x, 90), new Vector2(130, 130), showing ? Palette.Court * new Color(1, 1, 1, 0.6f) : new Color(0, 0, 0, 0.4f), UiKit.Cut);
            string s = showing ? o.MenuItems[order[i]] : i < o.Input.Count ? o.MenuItems[o.Input[i]] : "?";
            Txt(new Vector2(x, 90), s, 72, UiKit.Ink, true);
        }
        Txt(new Vector2(0, -60), showing ? id == "house" ? "먹고 싶은 걸 기억하세요!" : "주문을 기억하세요!" : o.Pause > 0 ? (o.Results.LastOrDefault() ? "딱 맞았어요!" : "어라, 틀렸어요") : "같은 순서대로 담아요", 32, showing ? Palette.Hazard : UiKit.Ink, true);
        foreach (var b in buttons) b.interactable = !showing && o.Pause <= 0;
        status.text = $"맞힌 메뉴 {o.Correct} / {o.Total}";
    }

    void DrawPower(PowerGame p)
    {
        var (lo, hi) = p.Zone;
        float power = (float)(p.Holding ? p.Power : p.Shot?.Power ?? 0);
        DrawGauge(power, (float)p.Center, (float)p.Width, Palette.Strength, -40);
        Box(new Vector2((power - 1) * W / 2, -40), new Vector2(power * W, 30), Palette.Strength * new Color(1, 1, 1, 0.8f));
        string tip = p.Holding ? "지금이다 싶을 때 떼세요!" : p.Pause > 0 ? (p.Shot?.Judge == Judge.Miss ? (p.Shot?.Short == true ? "힘이 모자랐어요" : "너무 셌어요") : id == "taekwondo" ? "격파!" : "들어갔다!") : "Space 를 꾹 눌러 힘 모으기";
        Txt(new Vector2(0, 110), tip, 40, UiKit.Ink, true);
        status.text = $"{Math.Min(p.Round + (p.Pause > 0 ? 0 : 1), p.Rounds)} / {p.Rounds} 번째   ·   점수 {p.Points}";
    }

    void DrawStack(StackGame s)
    {
        const float unit = 260, h = 48, baseY = -230;
        for (int i = 0; i < s.Tower.Count; i++)
        {
            var b = s.Tower[i];
            Box(new Vector2((float)b.X * unit, baseY + i * h), new Vector2((float)b.W * unit - 4, h - 4), i == 0 ? Palette.Concrete : Color.HSVToRGB(i * 0.13f % 1f, 0.6f, 0.95f));
        }
        if (s.Pause <= 0 && !s.Done) Box(new Vector2((float)s.X * unit, baseY + s.Tower.Count * h + 30), new Vector2((float)s.Top.W * unit - 4, h - 4), Palette.Hazard);
        if (s.Fell is StackGame.Block f && s.Pause > 0) Box(new Vector2((float)f.X * unit, baseY + s.Tower.Count * h - (float)(StackGame.PAUSE - s.Pause) * 300), new Vector2((float)f.W * unit, h - 4), Palette.Strength * new Color(1, 1, 1, 0.6f));
        status.text = $"{s.Drops} / {StackGame.DROPS} 개   ·   점수 {s.Points}";
    }

    void DrawReact(ReactGame r)
    {
        bool shown = r.Shown >= 0 && r.Pause <= 0 || r.Pause > 0 && r.Last != Judge.Miss;
        Box(new Vector2(0, 40), new Vector2(360, 360), shown ? Palette.Hazard * new Color(1, 1, 1, 0.85f) : Palette.Concrete, UiKit.Cut);
        Txt(new Vector2(0, 50), shown ? "👩" : "🙈", 190, UiKit.Ink);
        Txt(new Vector2(0, -190), shown ? "까꿍!" : "숨었다…", 48, shown ? Palette.Sodium : UiKit.Soft, true);
        status.text = $"{Math.Min(r.Round + 1, ReactGame.ROUNDS)} / {ReactGame.ROUNDS} 번째   ·   점수 {r.Points}";
    }

    void DrawAwake(AwakeGame a)
    {
        float sleepy = a.Doze > 0 ? 1 : (float)a.Sleepy;
        Box(new Vector2(0, 0), new Vector2(W + 16, 92), new Color(0, 0, 0, 0.55f));
        Box(new Vector2(((float)AwakeGame.RED + 1) / 2 * W - W / 2, 0), new Vector2((1 - (float)AwakeGame.RED) * W, 80), Palette.Strength * new Color(1, 1, 1, 0.6f));
        Box(new Vector2(((float)AwakeGame.RED + 0.85f) / 2 * W - W / 2, 0), new Vector2((0.85f - (float)AwakeGame.RED) * W, 80), Palette.Hazard * new Color(1, 1, 1, 0.8f));
        Box(new Vector2((sleepy - 1) * W / 2, 0), new Vector2(sleepy * W, 30), Palette.Sense);
        Txt(new Vector2(0, 130), a.Doze > 0 ? "😴 꾸벅…" : "📚 공부 중", 52, a.Doze > 0 ? Palette.Strength : UiKit.Ink, true);
        Txt(new Vector2(0, -120), $"공부 {Mathf.RoundToInt(Mathf.Clamp01((float)a.Pages) * 100)}%", 40, Palette.Hazard, true);
        status.text = $"남은 시간 {Math.Ceiling(a.Remaining)}초   ·   빨간 칸에서 Space";
    }

    void DrawCollect(CollectGame c)
    {
        const float s = 52; // 1 m = 52 px. Core 좌표는 up = -z → 화면 y = -Z
        float area = (float)(CollectGame.AREA + 0.4) * 2 * s;
        Box(new Vector2(0, 0), new Vector2(area + 20, area + 20), Palette.Hex(0x2F5A2E));
        foreach (var it in c.Items)
            if (!it.Got) Txt(new Vector2((float)it.X * s, -(float)it.Z * s), "🥫", 40, UiKit.Ink);
        Txt(new Vector2((float)c.X * s, -(float)c.Z * s), "🧑", 52, UiKit.Ink);
        status.text = $"주운 쓰레기 {c.Count} / {CollectGame.COUNT}   ·   남은 시간 {Math.Ceiling(c.Remaining)}초";
    }

    // ---------------- 스스로 풀기 (데모·자동 확인용) ----------------
    void AutoPlay()
    {
        switch (Game)
        {
            case TimingGame t: if (t.Pause <= 0 && Math.Abs(t.Needle - t.Target) < 0.015) Game.Press("space"); break;
            case MashGame m: if (Time.frameCount % 3 == 0) Game.Press(m.Tap ? "space" : m.Expect ?? "left"); break;
            case RhythmGame r:
                for (int i = 0; i < r.Notes.Count; i++)
                    if (r.Judged[i] == null && Math.Abs(r.Notes[i] - r.Time) < 0.03)
                        Game.Press(RhythmGame.LaneKeys[r.LaneCount][r.Lanes[i]][0]);
                break;
            case TalkGame t: Game.Press((t.Answers.FindIndex(a => a.score == 2) + 1).ToString()); break;
            case QuizGame q: if (q.Pause <= 0 && q.Time - q.Started > 0.6) Game.Press((q.Current.Answer + 1).ToString()); break;
            case MemoryGame m:
                if (m.Hide > 0 || Time.frameCount % 8 != 0) break;
                for (int i = 0; i < m.Cards.Count; i++)
                {
                    if (m.IsFaceUp(i)) continue;
                    if (m.Open.Count == 1 && m.Cards[i] != m.Cards[m.Open[0]]) continue;
                    Game.Press((i + 1).ToString());
                    break;
                }
                break;
            case OrderGame o: if (o.Showing <= 0 && o.Pause <= 0 && Time.frameCount % 6 == 0) Game.Press((o.Order[o.Input.Count] + 1).ToString()); break;
            case PowerGame p:
                if (p.Pause > 0) break;
                if (!p.Holding) Game.Press("space");
                else if (Math.Abs(p.Power - p.Center) < 0.012) Game.Release("space");
                break;
            case StackGame s: if (s.Pause <= 0 && Math.Abs(s.X - s.Top.X) < 0.03) Game.Press("space"); break;
            case ReactGame r: if (r.Shown >= 0.15) Game.Press("space"); break;
            case AwakeGame a: if (a.Sleepy >= 0.65) Game.Press("space"); break;
            case CollectGame c:
                var best = c.Items.Where(i => !i.Got).OrderBy(i => Math.Abs(i.X - c.X) + Math.Abs(i.Z - c.Z)).FirstOrDefault();
                foreach (var k in new[] { "left", "right", "up", "down" }) Game.Release(k);
                if (best == null) break;
                if (Math.Abs(best.X - c.X) > 0.2) Game.Press(best.X > c.X ? "right" : "left");
                if (Math.Abs(best.Z - c.Z) > 0.2) Game.Press(best.Z > c.Z ? "down" : "up");
                break;
        }
    }
}
