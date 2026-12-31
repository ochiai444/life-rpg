// 아기 의뢰 「엄마의 콧노래」 · 「벽에 그은 첫 줄」의 무대: 아기 방 안의 여러 자리, 양말, 곰 인형, 벽의 키 눈금.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class StoryStage
{
    static readonly Dictionary<string, string> FxBabyQuests = new()
    {
        ["엄마가 빨래를 개며 콧노래를"] = "laundry",
        ["양말 한 짝이 엄마 어깨에"] = "card:sock",
        ["양말을 개는 손에 맞춰"] = "sock-off",
        ["엄마가 양말을 주인공 발에"] = "sock-on",
        ["아기 침대 밑에서 콩알만 한"] = "tiny-sock",
        ["양손에 양말을 낀 채로"] = "sock-puppets",
        ["네 마디 끝에서 콧노래가"] = "hum-stops",
        ["엄마가 빨래를 무릎에 놓고"] = "listen-room",
        ["불이 어두워진다. 콧노래가"] = "sleep-song",
        ["잠든 주인공의 손가락이"] = "card:band",
        ["엄마가 귀에 연필을 꽂고"] = "measure-ready",
        ["주인공이 섰다가 스르르"] = "flop",
        ["이번에는 서자마자 앉는다"] = "flop-bear",
        ["또 주저앉는다. 엄마가 책을"] = "flop-both",
        ["엄마가 소매로 턱을"] = "chin",
        ["엄마가 숨을 참고 살금살금"] = "tiptoe",
        ["머리 위에 책이 얹힌다"] = "book-on",
        ["벽에 짧은 줄 하나"] = "line-one",
        ["화면이 벽을 따라 천천히"] = "wall-up",
    };

    Transform bear, sock, book, heightLine;

    /// <summary>키 눈금 자리: 창문과 액자 사이의 벽</summary>
    public static readonly Vector3 HeightWall = new(-1.7f, 0, 5.93f);

    /// <summary>첫 키 눈금과 «. 한 번 그으면 방에 계속 남는다</summary>
    public void HeightLine(bool on)
    {
        if (on == heightLine) return;
        if (!on) { Destroy(heightLine.gameObject); heightLine = null; return; }
        heightLine = Group(transform, "Height Line", Home + HeightWall + new Vector3(0, 0.78f, 0));
        // 조금 구불구불한 연필 줄
        for (int i = 0; i < 6; i++)
        {
            var bit = Lit(Box(heightLine, new Vector3(-0.2f + i * 0.08f, i % 2 * 0.014f, 0), new Vector3(0.088f, 0.022f, 0.012f), 0xF4F1E8), 0xF4F1E8, 0.35f);
            bit.localRotation = Quaternion.Euler(0, 0, i % 2 * 14 - 7);
        }
        foreach (float x in new[] { 0.36f, 0.45f })
            foreach (int s in new[] { -1, 1 })
            {
                var c = Lit(Box(heightLine, new Vector3(x, s * 0.03f, 0), new Vector3(0.085f, 0.022f, 0.012f), 0xFF6B1A), 0xFF6B1A, 0.9f);
                c.localRotation = Quaternion.Euler(0, 0, s * 42);
            }
    }

    /// <summary>의뢰 단계마다 방 안의 다른 자리에서. 맡은 단계가 아니면 false</summary>
    public bool StandHomeQuest(string story, string step, PlayerController player, Transform mom)
    {
        if (story is not ("baby-q1" or "baby-q2") || !mom) return false;
        Vector3? at = (story, step) switch
        {
            ("baby-q1", "pair") => new Vector3(4.6f, 0, 1.2f),
            ("baby-q1", "sing") => new Vector3(1.75f, 0, 3.0f),
            ("baby-q2", "milk") => new Vector3(-3.0f, 0, -1.7f),
            ("baby-q2", "wall") => HeightWall + new Vector3(1.0f, 0, -0.75f),
            _ => new Vector3(1.25f, 0, 0.5f),   // 깔개 위: 앞을 가리는 가구가 없다
        };
        if (at is { } spot)
        {
            if (!borrowed.Exists(b => b.t == mom)) borrowed.Add((mom, mom.position, mom.rotation));
            Put(mom, Home + spot, Home + spot + Vector3.left);
        }
        if (step == "wall")
        {
            player.Teleport(Home + HeightWall + new Vector3(0, 0.05f, -0.42f));
            player.transform.rotation = Quaternion.LookRotation(Vector3.back);
            Turn(mom, player.transform.position);
            Frame(Home + HeightWall + new Vector3(0.45f, 1.45f, -5.3f), Home + HeightWall + new Vector3(0.45f, 0.5f, 0), 34);
            return true;
        }
        FrameHome(player, mom);
        if (story == "baby-q1" && step is "laundry" or "last") Laundry(mom);
        if (story == "baby-q1" && step == "laundry") ShoulderSock(mom);
        if (story == "baby-q2" && step == "stand") { Bear(mom); HeldBook(mom); }
        if (story == "baby-q2" && step == "peek") HeldBook(mom);
        return true;
    }

    void Laundry(Transform mom)
    {
        var p = Group(Temp, "Laundry", mom.position + new Vector3(0.75f, 0, -0.15f));
        Box(p, new Vector3(0, 0.14f, 0), new Vector3(0.66f, 0.28f, 0.5f), 0xC79A5A);
        for (int i = 0; i < 7; i++)
        {
            var c = Box(p, new Vector3(-0.2f + i % 3 * 0.2f, 0.3f + i / 3 * 0.08f, -0.08f + i % 2 * 0.15f), new Vector3(0.26f, 0.09f, 0.24f), Colors[i % Colors.Length]);
            c.localRotation = Quaternion.Euler(0, i * 37, i % 2 * 12 - 6);
        }
    }

    Transform Sock(Transform parent, Vector3 pos, float size, int color = 0xFFD23F)
    {
        var s = Group(parent, "Sock", pos);
        s.localScale = Vector3.one * size;
        Box(s, new Vector3(0, 0.1f, 0), new Vector3(0.1f, 0.2f, 0.1f), color);
        Box(s, new Vector3(0, 0.03f, 0.07f), new Vector3(0.1f, 0.08f, 0.2f), color);
        Box(s, new Vector3(0, 0.2f, 0), new Vector3(0.11f, 0.04f, 0.11f), 0xF4F1E8);
        return s;
    }

    void ShoulderSock(Transform mom)
    {
        sock = Sock(mom, new Vector3(-0.3f, 0.92f, 0.04f), 1.15f);
        sock.localRotation = Quaternion.Euler(0, 0, 14);
        trays.Add(sock);
    }

    void HeldBook(Transform mom)
    {
        book = Group(mom, "Thick Book", new Vector3(0, 0.62f, 0.36f));
        Box(book, Vector3.zero, new Vector3(0.36f, 0.1f, 0.27f), 0x3D5BD0);
        Box(book, new Vector3(0.01f, 0, -0.01f), new Vector3(0.35f, 0.07f, 0.275f), 0xF4F1E8);
        trays.Add(book);
        var pencil = Group(mom, "Pencil", new Vector3(0.37f, 1.33f, 0.05f));
        Box(pencil, Vector3.zero, new Vector3(0.035f, 0.035f, 0.32f), 0xFFD23F);
        Box(pencil, new Vector3(0, 0, 0.18f), new Vector3(0.025f, 0.025f, 0.05f), 0x2A2F37);
        trays.Add(pencil);
    }

    void Bear(Transform mom)
    {
        bear = Group(Temp, "Bear", mom.position + new Vector3(-1.75f, 0, -0.1f));
        Round(PrimitiveType.Sphere, bear, new Vector3(0, 0.2f, 0), new Vector3(0.32f, 0.36f, 0.28f), 0xA8703F);
        Round(PrimitiveType.Sphere, bear, new Vector3(0, 0.48f, 0), Vector3.one * 0.3f, 0xB97F4B);
        Round(PrimitiveType.Sphere, bear, new Vector3(0, 0.44f, -0.13f), new Vector3(0.13f, 0.1f, 0.08f), 0xF0D3AE);
        foreach (int s in new[] { -1, 1 })
        {
            Round(PrimitiveType.Sphere, bear, new Vector3(s * 0.12f, 0.62f, 0), Vector3.one * 0.11f, 0xA8703F);
            Round(PrimitiveType.Sphere, bear, new Vector3(s * 0.06f, 0.51f, -0.14f), Vector3.one * 0.035f, 0x1A1414);
            Round(PrimitiveType.Sphere, bear, new Vector3(s * 0.12f, 0.07f, -0.12f), new Vector3(0.13f, 0.13f, 0.2f), 0xA8703F);
        }
    }

    /// <summary>머리 뼈에 붙은 것 중 가장 높은 곳</summary>
    static float HeadTop(Transform t)
    {
        var head = Rig(t).head;
        float top = head.position.y;
        foreach (var r in t.GetComponentsInChildren<Renderer>()) if (r.enabled) top = Mathf.Max(top, r.bounds.max.y);
        return top;
    }

    IEnumerator Topple(Transform t, float deg, float seconds)
    {
        if (!t) yield break;
        var from = t.localRotation;
        for (float k = 0; k < 1 && t; k += Time.deltaTime / seconds) { t.localRotation = from * Quaternion.Euler(0, 0, deg * k * k); yield return null; }
    }

    IEnumerator Flop(float stand)
    {
        Sit(Hero, false);
        yield return new WaitForSeconds(stand);
        Bow(Hero, 20);
        Sit(Hero, true);
        Sfx.I?.Play("step", 0.5f);
        yield return new WaitForSeconds(0.35f);
        Bow(Hero, 0);
    }

    IEnumerator PlayBabyQuests(string fx)
    {
        var mom = Who("mom") ? Who("mom") : minjun;
        switch (fx)
        {
            case "laundry": Sfx.I?.Play("hum-low", 0.6f); Bow(mom, 16); yield return new WaitForSeconds(0.9f); break;
            case "sock-off":
                if (sock) Destroy(sock.gameObject);
                Sfx.I?.Play("hum-low", 0.6f);
                break;
            case "sock-on":
                Bow(mom, 22);
                if (Hero) trays.Add(Sock(Hero, new Vector3(0.14f, 0.02f, 0.06f), 1.7f));
                yield return new WaitForSeconds(0.6f);
                Bow(mom, 0);
                break;
            case "tiny-sock":
                sock = Sock(Temp, mom.position + new Vector3(-0.42f, 0, -0.6f), 0.75f, 0xFF8FB0);
                sock.rotation = Quaternion.Euler(0, 200, 0);
                Sfx.I?.Play("click", 0.5f);
                hop = 0.4f;
                break;
            case "sock-puppets":
                if (sock) Destroy(sock.gameObject);
                if (Hero) foreach (int s in new[] { -1, 1 }) { var p = Sock(Hero, new Vector3(s * 0.34f, 0.5f, 0.1f), 1.1f, s < 0 ? 0xFFD23F : 0xFF8FB0); p.localRotation = Quaternion.Euler(180, 0, 0); trays.Add(p); }
                Sfx.I?.Play("hum-low", 0.6f);
                for (int i = 0; i < 2; i++) { pc.Wave(); yield return new WaitForSeconds(0.8f); }
                break;
            case "hum-stops": Sfx.I?.Music(false); yield return new WaitForSeconds(0.7f); break;
            case "listen-room": Sfx.I?.Music(false); Bow(mom, 14); yield return new WaitForSeconds(1.2f); Bow(mom, 0); break;
            case "sleep-song":
                Sfx.I?.Play("hum-low", 0.45f);
                View.Dark(0.62f, 2.2f);
                Sit(Hero, true); Bow(Hero, 30); Bow(mom, 20);
                yield return new WaitForSeconds(2.2f);
                break;

            case "measure-ready": yield return new WaitForSeconds(0.4f); break;
            case "flop": yield return Flop(0.8f); break;
            case "flop-bear": StartCoroutine(Topple(bear, 85, 0.6f)); yield return Flop(0.15f); break;
            case "flop-both": yield return Flop(0.4f); Sit(mom, true); Sfx.I?.Play("step", 0.5f); yield return new WaitForSeconds(0.5f); break;
            case "chin": Bow(mom, 24); yield return new WaitForSeconds(0.7f); Bow(mom, 0); break;
            case "tiptoe": Turn(mom, Home + HeightWall); WaveBy(mom); yield return new WaitForSeconds(0.7f); break;
            case "book-on":
                if (Hero)
                {
                    float top = HeadTop(Hero) - 0.07f;
                    book = Group(Temp, "Thick Book", new Vector3(pc.transform.position.x, top, pc.transform.position.z));
                    Box(book, Vector3.zero, new Vector3(0.42f, 0.08f, 0.32f), 0x3D5BD0);
                    Box(book, new Vector3(0, 0, -0.01f), new Vector3(0.41f, 0.055f, 0.32f), 0xF4F1E8);
                }
                Bow(mom, 18);
                Sfx.I?.Play("page", 0.5f);
                yield return new WaitForSeconds(0.6f);
                break;
            case "line-one":
                if (book) Destroy(book.gameObject);
                Bow(mom, 0);
                yield return StepAside();
                HeightLine(true);
                Sfx.I?.Play("page", 0.5f);
                Frame(Home + HeightWall + new Vector3(0.35f, 1.35f, -4.1f), Home + HeightWall + new Vector3(0.35f, 0.5f, 0), 34);
                yield return new WaitForSeconds(0.6f);
                break;
            case "wall-up":
                dolly = StartCoroutine(Dolly(Home + HeightWall + new Vector3(0.35f, 1.9f, -2.9f), Home + HeightWall + new Vector3(0.2f, 1.9f, 0), 3.2f));
                yield return new WaitForSeconds(3.2f);
                break;
            default: yield return PlayQuests(fx); break;
        }
    }

    /// <summary>줄이 보이게 벽에서 한 걸음 옆으로 비켜 벽을 본다</summary>
    IEnumerator StepAside()
    {
        pc.Teleport(Home + HeightWall + new Vector3(-0.62f, 0.05f, -0.62f));
        Turn(pc.transform, Home + HeightWall);
        yield return null;
    }

    /// <summary>다음 시기의 의뢰 (아직 없다)</summary>
    IEnumerator PlayQuests(string fx) { yield break; }
}
