// 아기 메인 「비 오는 밤의 다섯 소리」의 무대: 아기 방과, 까만 화면에 뭉개진 불빛으로만 남은 기억.
// 아기의 기억에서는 누구의 얼굴도, 밴드를 채우는 모습도 보여 주지 않는다 (STORY.md 9장).
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class StoryStage
{
    static readonly Dictionary<string, string> FxBaby = new()
    {
        ["창문에 빗방울이 하나둘"] = "window",
        ["빗소리가 굵어진다. 엄마가"] = "rain-loud",
        ["스탠드 불이 꺼진다"] = "lamp-off",
        ["검은 화면. 빗소리와"] = "night-run|빗소리 · 빠른 숨소리",
        ["뛰는 걸음에 맞춰 어둠이"] = "bob",
        ["뭉개진 주황 동그라미"] = "orange",
        ["땡. 동그라미가"] = "beat:ting:1:1.9",
        ["멀리서 떨리는 목소리가"] = "second+beat:voice:1:1.9",
        ["팡. 얼굴에 떨어지던"] = "beat:pang:1:1.9+shade",
        ["타닥, 탁. 박자가 어긋난"] = "beat:step:1:2.1",
        ["빗소리가 끊긴다. 하얀"] = "ceiling",
        ["톡, 톡. 작고 고른"] = "warm+beat:tok:2:1.3",
        ["낮은 콧노래. 자막에는"] = "hum|♪  ♪ ♪   ♪",
        ["따뜻한 손이 왼쪽 손목을"] = "hand",
        ["톡, 톡. 소리가 천천히"] = "lights-out",
        ["뿌연 아침 빛. 엄마 얼굴이"] = "dawn",
        ["이마를 짚던 손이 내려오다"] = "wrist",
        ["남색 밴드 카드. 주황색"] = "!card:band",
        ["지금의 방. 스탠드 불이"] = "lamp-on|스탠드 불이 다시 켜져 있다",
        ["일기장 구석에 빈칸 다섯"] = "card:slots",
        ["창문으로 햇볕이 들어와"] = "sunpatch",
        ["엄마가 일기장의 어제 칸"] = "card:sun",
    };

    static readonly Color Orange = new(1f, 0.55f, 0.16f), Milk = new(1f, 0.96f, 0.88f), Skin = new(0.93f, 0.7f, 0.56f);

    /// <summary>엄마 앞 낮은 침상에 아기를 앉히듯 올려 두고, 창문이 뒤에 보이게 잡는다</summary>
    public void FrameHome(PlayerController player, Transform mom)
    {
        if (!mom) return;
        var at = mom.position;
        var seat = Group(Temp, "Crib", at + new Vector3(-0.95f, 0, 0));
        Box(seat, new Vector3(0, 0.22f, 0), new Vector3(0.9f, 0.44f, 0.8f), 0xF8F0E3);
        Box(seat, new Vector3(0, 0.46f, 0), new Vector3(0.84f, 0.08f, 0.74f), 0x9FD4FF);
        seat.gameObject.AddComponent<BoxCollider>().size = new Vector3(0.9f, 1.0f, 0.8f);
        player.Teleport(at + new Vector3(-0.95f, 0.53f, 0));
        player.transform.rotation = Quaternion.LookRotation(Vector3.right);
        Put(mom, at, at + Vector3.left);
        var lamp = Group(Temp, "Lamp", at + new Vector3(-0.6f, 1.9f, -2.4f)).gameObject.AddComponent<Light>();
        lamp.type = LightType.Point; lamp.range = 7; lamp.intensity = 5; lamp.color = Palette.Hex(0xFFD9A8);
        Frame(at + new Vector3(-1.1f, 1.55f, -4.5f), at + new Vector3(-0.45f, 0.5f, 0), 35);
    }

    /// <summary>기억 속에서 다시 시작할 때도 화면은 어둡다. 아침 기억만 뿌옇게 밝다</summary>
    public void EnterMemory(string step)
    {
        Sfx.I?.Music(false);
        if (step == "morning") return;
        View.Dark(1, step == "run" ? 0.8f : 0.3f);
        if (step == "run") Rain(0.9f, false);
    }

    IEnumerator PlayBaby(string fx)
    {
        switch (fx)
        {
            case "window":
                Rain(0.3f, false);
                // 창문 두 짝에 맺힌 빗방울
                var r = new System.Random(4);
                foreach (float x in new[] { -3.5f, 3.5f })
                    for (int i = 0; i < 16; i++)
                        Lit(Box(Temp, Home + new Vector3(x - 0.85f + (float)r.NextDouble() * 1.7f, 1.2f + (float)r.NextDouble(), 5.92f), new Vector3(0.03f, 0.05f + (float)r.NextDouble() * 0.09f, 0.01f), 0xDDEEFF), 0xDDEEFF, 0.6f);
                break;
            case "rain-loud":
                Rain(0.75f, false);
                if (minjun) minjun.rotation = Quaternion.LookRotation(Flat(Home + new Vector3(3.5f, 0, 6) - minjun.position));
                yield return new WaitForSeconds(0.4f);
                break;
            case "lamp-off": Sfx.I?.Music(false); View.Dark(0.93f, 1.6f); Rain(0.9f, false); yield return new WaitForSeconds(1.2f); break;
            case "night-run": View.Dark(1, 0.4f); Rain(0.9f, false); Sfx.I?.Loop("pant", 0.7f); break;
            case "bob": View.Bob = 1; View.Light("street", -520, 260, 260, new Color(0.45f, 0.42f, 0.7f), 0.25f); break;
            case "orange":
                View.Light("shop", 60, 90, 180, Orange, 0.35f);
                yield return new WaitForSeconds(0.3f);
                View.Light("shop", 60, 110, 560, Orange, 0.6f);
                break;
            case "second": View.Bob = 0; Sfx.I?.Loop("pant", 0); View.Light("shop", -260, 120, 520, Orange, 0.75f); View.Light("window2", 420, 150, 300, Milk, 0.35f); break;
            case "shade":
                // 머리 위를 덮는 동그란 어둠: 비가 멀어진다
                Rain(0.45f, false);
                View.Light("umbrella", 0, 420, 1500, new Color(0.05f, 0.06f, 0.12f), 0.96f);
                yield return new WaitForSeconds(0.5f);
                break;
            case "ceiling":
                Rain(0, false);
                View.LightsOff();
                yield return new WaitForSeconds(0.6f);
                for (int i = 0; i < 5; i++)
                {
                    string id = "lamp" + i;
                    View.Light(id, (i % 2 * 2 - 1) * 24, 560, 200, Milk, 0.1f);
                    yield return null;
                    View.Light(id, (i % 2 * 2 - 1) * 24, -120, 420, Milk, 0.5f);
                    yield return new WaitForSeconds(0.55f);
                    View.LightOff(id);
                }
                break;
            case "warm": View.Light("warm", 260, 40, 420, Orange, 0.3f); break;
            case "hum": Sfx.I?.Play("hum-low", 0.75f); break;
            case "hand": View.Light("hand", -340, -110, 620, new Color(1f, 0.66f, 0.42f), 0.7f); yield return new WaitForSeconds(0.5f); break;
            case "lights-out":
                Sfx.I?.Play("tok", 0.6f);
                View.LightOff("warm");
                yield return new WaitForSeconds(1f);
                Sfx.I?.Play("tok", 0.25f);
                View.LightsOff();
                yield return new WaitForSeconds(0.8f);
                break;
            case "dawn":
                View.Dark(1, 0, new Color(0.42f, 0.40f, 0.40f));
                View.Light("morning", 420, 420, 1500, Milk, 0.55f);
                View.Light("hair", 0, 150, 560, new Color(0.24f, 0.15f, 0.1f), 0.95f);
                View.Light("face", 0, 100, 400, Skin, 0.95f);
                yield return new WaitForSeconds(0.8f);
                break;
            case "wrist":
                View.Light("touch", 0, 250, 240, Skin, 0.8f);
                yield return new WaitForSeconds(0.6f);
                View.Light("touch", -420, -110, 280, Skin, 0.9f);
                View.Light("band", -420, -130, 170, new Color(0.13f, 0.2f, 0.5f), 0.95f);
                yield return new WaitForSeconds(0.8f);
                break;
            case "lamp-on": View.LightsOff(); View.Dark(0, 1.2f); Rain(0.35f, false); Sfx.I?.Music(true); yield return new WaitForSeconds(0.9f); break;
            case "sunpatch":
                for (int i = 0; i < 4; i++)
                    Lit(Box(Temp, minjunBase + new Vector3(0.75f + i % 2 * 0.62f, 0.03f, 0.35f - i / 2 * 0.62f), new Vector3(0.56f, 0.012f, 0.56f), 0xFFE9A8), 0xFFE2A0, 1.1f);
                break;
            default: yield return PlayElementary(fx); break;
        }
    }

    /// <summary>소리가 울릴 때마다 그 소리의 불빛이 커졌다 돌아온다. 누르면 더 밝게 남는다</summary>
    void BabyBeat(string sound, float k, bool pressed = false)
    {
        string id = sound switch { "ting" => "shop", "voice" => "window2", "pang" => "drop", "step" => "steps", "tok" => "warm", _ => null };
        if (id == null) return;
        if (sound == "pang") View.Light(id, 0, 330, 420, new Color(0.62f, 0.72f, 1f), pressed ? 0.6f : 0.3f);
        else if (sound == "step") View.Light(id, pressed ? 700 : 250, 60, 260, new Color(0.7f, 0.72f, 0.95f), pressed ? 0.6f : 0.35f);
        else if (pressed && sound == "ting") View.Light(id, 60, 110, 760, new Color(1f, 0.66f, 0.25f), 0.95f);
        else if (pressed && sound == "voice") View.Light(id, 420, 150, 420, Milk, 0.75f);
        else if (pressed) View.Light(id, 260, 40, 520, Orange, 0.6f);
        View.Pulse(id, k);
    }
}
