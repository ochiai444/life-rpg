// 줄거리 화면의 한 부분: 눈앞이 어두워지고 소리와 불빛만 남는 장면, 그리고 이야기 안에서 손으로 하는 짧은 일.
//   beat  소리에 맞춰 Space (박자가 틀려도 되고, 가만히 있어도 잠시 뒤 넘어간다)
//   hold  Space 를 누르고 있는 동안 나아간다 (주황 실 따라가기 · 같이 달리기)
//   mute  들리는 소리를 1~4 나 클릭으로 하나씩 줄인다
// 실패는 없다. 모두 Esc 로 그만둘 수 있다.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public partial class StoryView
{
    sealed class Blob
    {
        public RectTransform rt; public Image img;
        public Vector2 pos, goal; public float size, sizeGoal, alpha, alphaGoal, pulse;
        public Color color;
    }

    RectTransform sense, soundBox, barRoot;
    Image darkness, barFill;
    Color darkColor = Color.black;
    float dark, darkGoal, darkSpeed = 1;
    readonly Dictionary<string, Blob> blobs = new();
    readonly List<Image> thread = new();
    static Sprite soft;
    /// <summary>불빛 전체가 위아래로 흔들리는 정도 (안긴 채 뛰는 걸음)</summary>
    public float Bob;
    /// <summary>꾹 누르기를 스스로 한다 (Play 모드 확인용)</summary>
    public bool AutoHold;

    void BuildSense()
    {
        darkness = UiKit.Img(UiKit.Stretch(root, "Dark"), "Fill", new Color(0, 0, 0, 0), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        darkness.rectTransform.anchorMin = Vector2.zero; darkness.rectTransform.anchorMax = Vector2.one;
        sense = UiKit.Stretch(root, "Sense");
        soundBox = UiKit.Stretch(root, "Sounds");
        barRoot = UiKit.Rect(root, "Hold", new Vector2(0.5f, 0), new Vector2(0, 280), new Vector2(620, 26));
        UiKit.Img(barRoot, "Track", new Color(0.12f, 0.14f, 0.17f, 0.9f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620, 26));
        barFill = UiKit.Img(barRoot, "Fill", Palette.Sodium, new Vector2(0, 0.5f), new Vector2(4, 0), new Vector2(0, 18));
        barFill.rectTransform.pivot = new Vector2(0, 0.5f);
        barRoot.gameObject.SetActive(false);
        if (!soft)
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float d = Mathf.Clamp01(1 - new Vector2(x - n / 2f + 0.5f, y - n / 2f + 0.5f).magnitude / (n / 2f));
                px[y * n + x] = new Color(1, 1, 1, d * d * (3 - 2 * d));
            }
            tex.SetPixels32(px);
            tex.Apply();
            soft = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }
    }

    /// <summary>화면을 어둡게 (0 보임 ~ 1 완전히 가림). color 를 주면 그 색으로 (뿌연 아침 빛)</summary>
    public void Dark(float to, float seconds = 0.8f, Color? color = null)
    {
        if (color != null || dark <= 0) darkColor = color ?? Color.black;
        darkGoal = to;
        darkSpeed = seconds <= 0 ? 1000 : 1 / seconds;
        if (seconds <= 0) dark = to;
    }

    /// <summary>뭉개진 불빛 하나를 놓거나 바꾼다. 자리는 화면 가운데가 (0,0), 1920x1080 기준</summary>
    public void Light(string id, float x, float y, float size, Color color, float alpha)
    {
        if (!blobs.TryGetValue(id, out var b))
        {
            var img = UiKit.Img(sense, id, color, new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(size, size), soft);
            img.type = Image.Type.Simple;
            blobs[id] = b = new Blob { rt = img.rectTransform, img = img, pos = new Vector2(x, y), size = size * 0.6f };
        }
        b.goal = new Vector2(x, y); b.sizeGoal = size; b.color = color; b.alphaGoal = alpha;
    }

    public void LightOff(string id) { if (blobs.TryGetValue(id, out var b)) b.alphaGoal = 0; }
    public void LightsOff() { foreach (var b in blobs.Values) b.alphaGoal = 0; }
    public void Pulse(string id, float k = 1) { if (blobs.TryGetValue(id, out var b)) b.pulse = Mathf.Max(b.pulse, k); }

    /// <summary>세상의 점들을 잇는 빛나는 실 (흑백 화면 위에 색으로 남는다). grow 는 밝게 지나온 만큼, null 이면 지운다</summary>
    public void Thread(Vector3[] world, float grow = 0)
    {
        int need = world == null ? 0 : world.Length - 1;
        while (thread.Count < need) thread.Add(UiKit.Img(sense, "Thread", Palette.Sodium, new Vector2(0, 0), Vector2.zero, Vector2.zero));
        var cam = Camera.main;
        for (int i = 0; i < thread.Count; i++)
        {
            bool on = i < need && cam;
            thread[i].gameObject.SetActive(on);
            if (!on) continue;
            Vector3 a = cam.WorldToScreenPoint(world[i]), b = cam.WorldToScreenPoint(world[i + 1]);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(sense, a, null, out var la);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(sense, b, null, out var lb);
            var rt = thread[i].rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = (la + lb) / 2;
            bool lit = (i + 1f) / need <= grow + 0.001f;
            rt.sizeDelta = new Vector2((lb - la).magnitude + 3, lit ? 10 : 5);
            rt.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(lb.y - la.y, lb.x - la.x) * Mathf.Rad2Deg);
            thread[i].color = lit ? Palette.Hex(0xFF8A2A) : new Color(1f, 0.42f, 0.1f, 0.6f);
        }
    }

    /// <summary>세상의 한 점에 뭉개진 색 하나 (흑백 화면 위의 분홍)</summary>
    public void LightAt(string id, Vector3 world, float size, Color color, float alpha)
    {
        if (!Camera.main) return;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(sense, Camera.main.WorldToScreenPoint(world), null, out var p);
        Light(id, p.x, p.y, size, color, alpha);
    }

    void ClearSense()
    {
        foreach (var b in blobs.Values) Destroy(b.rt.gameObject);
        blobs.Clear();
        Thread(null);
        ClearSounds();
        Bob = 0;
        dark = darkGoal = 0;
        darkColor = Color.black;
        barRoot.gameObject.SetActive(false);
        PaintSense(0);
    }

    void PaintSense(float dt)
    {
        dark = Mathf.MoveTowards(dark, darkGoal, dt * darkSpeed);
        darkness.color = new Color(darkColor.r, darkColor.g, darkColor.b, dark);
        sense.anchoredPosition = new Vector2(0, Bob > 0 ? Mathf.Abs(Mathf.Sin(Time.time * 7.5f)) * 46 * Bob : 0);
        foreach (var b in blobs.Values)
        {
            float k = 1 - Mathf.Exp(-dt * 2.6f);
            b.pos = Vector2.Lerp(b.pos, b.goal, k);
            b.size = Mathf.Lerp(b.size, b.sizeGoal, k);
            b.alpha = Mathf.Lerp(b.alpha, b.alphaGoal, k);
            b.pulse = Mathf.MoveTowards(b.pulse, 0, dt * 1.3f);
            b.rt.anchoredPosition = b.pos;
            b.rt.sizeDelta = Vector2.one * b.size * (1 + 0.03f * Mathf.Sin(Time.time * 2.1f + b.pos.x) + 0.22f * b.pulse);
            b.img.color = new Color(b.color.r, b.color.g, b.color.b, Mathf.Clamp01(b.alpha * (1 + 0.8f * b.pulse)));
        }
    }

    // ---------------- 손으로 하는 일 ----------------
    /// <summary>beat:소리:번수:간격 · hold:이름:초 · mute:소리,소리</summary>
    static bool IsAct(string fx) => fx.StartsWith("beat:") || fx.StartsWith("hold:") || fx.StartsWith("mute:");

    IEnumerator Act(string fx)
    {
        var p = fx.Split(':');
        if (p[0] == "beat") yield return Beat(p[1], int.Parse(p[2]), float.Parse(p[3], System.Globalization.CultureInfo.InvariantCulture));
        else if (p[0] == "hold") yield return Hold(p[1], float.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture));
        else yield return Mute(p[1].Split(','));
        Waiting = "";
    }

    IEnumerator Beat(string sound, int times, float every)
    {
        hint.text = "Space · 클릭: 소리에 맞춰 누르기      Esc: 그만두기";
        advance = false;
        Waiting = "beat";
        int hit = 0;
        float next = Time.time, last = -9, end = Time.time + 3.5f + every * (times + 2);
        while (hit < times && !Aborted && Time.time < end)
        {
            if (Time.time >= next) { Sfx.I?.Play(sound); stage.Rang(sound); last = Time.time; next += every; }
            if (advance)
            {
                advance = false;
                hit++;
                stage.Pressed(sound, hit, Time.time - last < 0.5f);
            }
            yield return null;
        }
        Waiting = "";
        for (float t = 0; t < 0.9f && !Aborted; t += Time.deltaTime) yield return null;
    }

    IEnumerator Hold(string name, float seconds)
    {
        hint.text = "Space · E · 마우스를 누르고 있기      Esc: 그만두기";
        barRoot.gameObject.SetActive(true);
        Waiting = "hold";
        float p = 0, idle = 0;
        while (p < 1 && !Aborted)
        {
            var kb = Keyboard.current; var ms = Mouse.current;
            bool on = AutoHold || (kb != null && (kb.spaceKey.isPressed || kb.eKey.isPressed || kb.enterKey.isPressed)) || (ms != null && ms.leftButton.isPressed);
            idle = on ? 0 : idle + Time.deltaTime;
            if (idle > 6) on = true;   // 가만히 있어도 이야기가 멈추지는 않는다
            if (on) p = Mathf.Min(1, p + Time.deltaTime / seconds);
            barFill.rectTransform.sizeDelta = new Vector2(612 * p, 18);
            stage.Held(name, p, on);
            yield return null;
        }
        stage.Held(name, p, false);
        barRoot.gameObject.SetActive(false);
        Waiting = "";
        advance = false;
    }

    // ---- 소리 줄이기 ----
    sealed class SoundRow { public string id; public Text label; public Image bg; public bool on = true; public float x, y; }
    readonly List<SoundRow> sounds = new();

    /// <summary>소리 자막을 소리 나는 자리에 띄운다</summary>
    public void Sounds(params (string id, string label, float x, float y)[] list)
    {
        ClearSounds();
        foreach (var (id, label, x, y) in list)
        {
            int k = sounds.Count;
            var bg = UiKit.Img(soundBox, id, new Color(0.13f, 0.15f, 0.19f, 0.95f), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(330, 76), UiKit.Cut);
            bg.raycastTarget = true;
            var btn = bg.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => MuteSound(k));
            var t = UiKit.Label(bg.transform, "T", $"<color=#FF6B1A>{k + 1}</color>  {label}", 32, UiKit.Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(320, 70));
            sounds.Add(new SoundRow { id = id, label = t, bg = bg, x = x, y = y });
            Sfx.I?.Loop(id, 1);
        }
    }

    void ClearSounds()
    {
        foreach (var s in sounds) { Sfx.I?.Loop(s.id, 0); Destroy(s.bg.gameObject); }
        sounds.Clear();
        muteGoal = null;
    }

    string[] muteGoal;

    /// <summary>소리 하나를 줄인다. 지금 줄일 차례가 아닌 소리는 살짝 흔들리기만 한다</summary>
    public void MuteSound(int i)
    {
        UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
        if (Waiting != "mute" || i < 0 || i >= sounds.Count || !sounds[i].on) return;
        var s = sounds[i];
        if (Array.IndexOf(muteGoal, s.id) < 0) { StartCoroutine(Shake(s)); return; }
        s.on = false;
        Sfx.I?.Loop(s.id, 0);
        Sfx.I?.Play("click", 0.5f);
        s.label.color = new Color(1, 1, 1, 0.18f);
        s.bg.color = new Color(0.1f, 0.11f, 0.14f, 0.35f);
    }

    IEnumerator Shake(SoundRow s)
    {
        for (float t = 0; t < 0.3f && s.bg; t += Time.deltaTime) { s.bg.rectTransform.anchoredPosition = new Vector2(s.x + Mathf.Sin(t * 60) * 8, s.y); yield return null; }
        if (s.bg) s.bg.rectTransform.anchoredPosition = new Vector2(s.x, s.y);
    }

    IEnumerator Mute(string[] ids)
    {
        muteGoal = ids;
        var names = new List<string>();
        for (int i = 0; i < sounds.Count; i++) if (Array.IndexOf(ids, sounds[i].id) >= 0 && sounds[i].on) names.Add((i + 1).ToString());
        hint.text = string.Join(" · ", names) + " 또는 클릭: 소리 줄이기      Esc: 그만두기";
        Waiting = "mute";
        float end = Time.time + 14;
        while (!Aborted && sounds.Exists(s => s.on && Array.IndexOf(ids, s.id) >= 0))
        {
            if (Time.time > end) { int k = sounds.FindIndex(s => s.on && Array.IndexOf(ids, s.id) >= 0); MuteSound(k); end = Time.time + 1; }
            yield return null;
        }
        Waiting = "";
        for (float t = 0; t < 0.7f && !Aborted; t += Time.deltaTime) yield return null;
    }
}
