// 힘 게이지: 화면 아래 가운데의 모서리 깎은 어두운 패널. 누르는 동안 왼쪽에서 오른쪽으로 주황색이 차오르고,
// 떼면 그 자리에서 잠깐 멈췄다가 비워진다. 정답 칸 · 성공 구간은 없다. 바로 전에 던진 힘만 얇은 선과 작은 말로 남긴다.
// 왼쪽에는 몇 번째인지(caption), 오른쪽에는 거리 같은 큰 글자(value).
// 농구 자유투가 처음 쓰고, 힘을 모아 차거나 치는 다른 미니게임(축구 · 테니스 등)에서도 그대로 쓸 수 있게 종목을 모른다.
//   gauge = PowerGauge.Create(canvasRoot);
//   gauge.Show(true); gauge.SetCaption("2 / 5"); gauge.SetValue("4.8m");
//   매 프레임 gauge.SetPower(power, holding);  // holding 이 true → false 로 바뀌면 멈춤 → 비움
//   결과가 나오면 gauge.Mark(power, "들어감", color);
using UnityEngine;
using UnityEngine.UI;

public class PowerGauge : MonoBehaviour
{
    /// <summary>끝까지 찼을 때 떨리는 빠르기 (rad/s). 공 · 소리 떨림도 이 값을 같이 쓴다.</summary>
    public const float ShakeRate = 47f;
    /// <summary>끝까지 찼을 때 떨림 (-1~1). 게이지 · 공 · 소리가 같은 박자로 떨리게.</summary>
    public static float Shake(float time) => Mathf.Sin(time * ShakeRate);

    /// <summary>떼고 나서 멈춰 있는 시간과 비워지는 시간 (초)</summary>
    public float HoldSeconds = 0.45f, DrainSeconds = 0.3f;

    const float BarW = 380, BarH = 24;
    RectTransform panel, bar, markLine;
    Image fill, glow;
    Text caption, value, markText;
    float shown, frozen, after = -1;
    bool wasHolding;
    Vector2 barHome;

    public float Shown => shown;

    public static PowerGauge Create(Transform parent, float bottom = 34)
    {
        var host = UiKit.Rect(parent, "Power Gauge", new Vector2(0.5f, 0), new Vector2(0, bottom), new Vector2(720, 112));
        var g = host.gameObject.AddComponent<PowerGauge>();
        g.Build(host);
        return g;
    }

    void Build(RectTransform host)
    {
        // 모서리 깎은 어두운 패널 (가장자리는 흐린 주황)
        var edge = new Color(Palette.Sodium.r, Palette.Sodium.g, Palette.Sodium.b, 0.55f);
        panel = UiKit.Panel(host, "Panel", new Vector2(0.5f, 0.5f), Vector2.zero, host.sizeDelta, edge);
        panel.GetComponent<Image>().raycastTarget = false;
        panel.Find("fill").GetComponent<Image>().color = new Color(UiKit.Fill.r, UiKit.Fill.g, UiKit.Fill.b, 0.92f);

        caption = UiKit.Label(panel, "Caption", "", 30, UiKit.Ink, TextAnchor.MiddleCenter, new Vector2(0, 0.5f), new Vector2(14, -14), new Vector2(110, 44), true);
        value = UiKit.Label(panel, "Value", "", 56, Palette.Sodium, TextAnchor.MiddleCenter, new Vector2(1, 0.5f), new Vector2(-12, -6), new Vector2(150, 70), true);

        // 막대: 어두운 홈 + 주황 채움 (+ 끝까지 차면 밝게)
        barHome = new Vector2(-22, -14);
        var track = UiKit.Img(panel, "Track", new Color(0, 0, 0, 0.55f), new Vector2(0.5f, 0.5f), barHome, new Vector2(BarW + 8, BarH + 8), UiKit.Cut);
        bar = track.rectTransform;
        fill = UiKit.Img(bar, "Fill", Palette.Sodium, new Vector2(0, 0.5f), new Vector2(4, 0), new Vector2(BarW, BarH));
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillAmount = 0;
        glow = UiKit.Img(bar, "Full", new Color(1, 0.93f, 0.75f, 0), new Vector2(0, 0.5f), new Vector2(4, 0), new Vector2(BarW, BarH));

        // 바로 전에 던진 힘: 얇은 선 + 그 위 작은 말
        markLine = UiKit.Img(bar, "Last", UiKit.Ink, new Vector2(0, 0.5f), new Vector2(4, 0), new Vector2(3, BarH + 16)).rectTransform;
        markLine.pivot = new Vector2(0.5f, 0.5f);
        markText = UiKit.Label(markLine, "Word", "", 20, UiKit.Ink, TextAnchor.LowerCenter, new Vector2(0.5f, 1), new Vector2(0, 2), new Vector2(120, 26));
        markText.rectTransform.pivot = new Vector2(0.5f, 0);
        markLine.gameObject.SetActive(false);
    }

    public void Show(bool on) => gameObject.SetActive(on);
    public void SetCaption(string s) => caption.text = s;
    public void SetValue(string s) => value.text = s;

    /// <summary>바로 전 기록을 지우고 빈 게이지로</summary>
    public void Clear()
    {
        shown = frozen = 0; after = -1; wasHolding = false;
        markLine.gameObject.SetActive(false);
        Draw(0, false);
    }

    /// <summary>바로 전에 던진 힘 (0~1) 에 얇은 선과 작은 말</summary>
    public void Mark(float power, string word, Color color)
    {
        markLine.gameObject.SetActive(true);
        markLine.anchoredPosition = new Vector2(4 + Mathf.Clamp01(power) * BarW, 0);
        var c = color; c.a = 0.95f;
        markLine.GetComponent<Image>().color = c;
        markText.text = word;
        markText.color = c;
    }

    /// <summary>매 프레임: 지금 힘 (0~1) 과 누르고 있는지</summary>
    public void SetPower(float power, bool holding)
    {
        if (holding) { shown = Mathf.Clamp01(power); after = -1; }
        else if (wasHolding) { frozen = shown; after = 0; }   // 뗀 순간: 그 자리에서 멈춘다
        wasHolding = holding;
        if (!holding && after >= 0)
        {
            after += Time.deltaTime;
            float u = Mathf.Clamp01((after - HoldSeconds) / DrainSeconds);
            shown = frozen * (1 - u * u);
            if (u >= 1) after = -1;
        }
        Draw(shown, holding && shown >= 1);
    }

    void Draw(float p, bool full)
    {
        fill.fillAmount = p;
        // 끝까지 차면 살짝 떨리고 밝게 깜빡인다 (공 · 소리와 같은 박자)
        float sh = full ? Shake(Time.time) : 0;
        bar.anchoredPosition = barHome + new Vector2(2.5f * sh, 0);
        var gc = glow.color; gc.a = full ? 0.18f + 0.14f * sh : 0; glow.color = gc;
        glow.fillAmount = 1;
    }
}
