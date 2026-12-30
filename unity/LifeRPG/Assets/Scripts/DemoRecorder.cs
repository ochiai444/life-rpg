// 데모 영상 녹화: 실행 파일을  -demo <폴더>  로 켰을 때만 동작한다.
// 30fps 고정 시간으로 한 판(짧은 시즌)을 자동으로 플레이하며 프레임(JPG)과 소리(WAV)를 저장한다.
using System.Collections;
using System.IO;
using Unity.Collections;
using UnityEngine;

public class DemoRecorder : MonoBehaviour
{
    string dir;
    int frame;
    FileStream wav;
    int wavSamples, channels, rate;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-demo")
            {
                var go = new GameObject("DemoRecorder");
                go.AddComponent<DemoRecorder>().dir = args[i + 1];
            }
    }

    IEnumerator Start()
    {
        Directory.CreateDirectory(dir);
        Time.captureFramerate = 30;
        rate = AudioSettings.outputSampleRate;
        channels = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
        wav = new FileStream(Path.Combine(dir, "audio.wav"), FileMode.Create);
        wav.Write(new byte[44], 0, 44);
        AudioRenderer.Start();
        StartCoroutine(Capture());

        var g = GameLoop.I;
        var player = FindFirstObjectByType<PlayerController>();
        // 짧은 시즌: 목표 55, 3일 (영상 길이에 맞춘 데모 설정)
        g.targetOvr = 55;
        g.maxDays = 3;
        yield return Wait(3.2f);
        FindFirstObjectByType<Hud>().StartOrRestart();
        yield return Wait(1.5f);

        // 장애물을 피하는 경유지 → 스팟, 노리는 판정
        Vector3 V(float x, float z) => new Vector3(x, 0, z);
        var plan = new (Vector3[] path, Grade aim)[]
        {
            (new[] { V(-16, 11) }, Grade.Perfect),                        // 농구 코트
            (new[] { V(-8, 1), V(8, 1), V(16, 8.5f) }, Grade.Great),      // 도서관
            (new[] { V(22, 2), V(22, -12), V(16, -10.5f) }, Grade.Perfect), // 버스킹 무대 (저녁)
            (new[] { V(-4.5f, -16.8f) }, Grade.Miss),                     // 집에서 휴식 → 다음 날
            (new[] { V(-16, -10.5f) }, Grade.Perfect),                    // 그래피티 벽
            (new[] { V(-24, -11), V(-24, 4), V(-16, 11) }, Grade.Perfect),// 다시 코트
        };
        foreach (var (path, aim) in plan)
        {
            if (g.State != RunState.Running) break;
            foreach (var to in path) yield return WalkTo(player, to);
            yield return Wait(0.3f);
            bool rest = player.Nearby != null && player.Nearby.stat == Stat.Rest;
            player.Use();
            if (rest) { yield return Wait(2.2f); continue; }
            yield return Wait(0.9f);
            var tg = TimingGame.I;
            float target = aim switch { Grade.Perfect => 0f, Grade.Great => tg.ZoneWidth * 0.4f, _ => 0f };
            float t0 = Time.time;
            while (Mathf.Abs(Mathf.Abs(tg.Needle - tg.ZoneCenter) - target) > 0.02f && Time.time - t0 < 8) yield return null;
            tg.Hit();
            yield return Wait(2.6f);
        }
        yield return Wait(5f);
        Finish();
    }

    static IEnumerator Wait(float s)
    {
        float end = Time.time + s;
        while (Time.time < end) yield return null;
    }

    static IEnumerator WalkTo(PlayerController p, Vector3 to)
    {
        float t0 = Time.time;
        while (Time.time - t0 < 12)
        {
            var d = to - p.transform.position;
            d.y = 0;
            if (d.magnitude < 0.8f) break;
            d.Normalize();
            p.AutoMove = new Vector2(d.x, d.z);
            yield return null;
        }
        p.AutoMove = Vector2.zero;
        yield return null;
        p.AutoMove = null;
    }

    IEnumerator Capture()
    {
        var wait = new WaitForEndOfFrame();
        while (!done)
        {
            yield return wait;
            if (done) break;
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(dir, $"f{frame:00000}.jpg"), tex.EncodeToJPG(92));
            Destroy(tex);
            frame++;
            int n = AudioRenderer.GetSampleCountForCaptureFrame();
            if (n > 0)
            {
                var buf = new NativeArray<float>(n * channels, Allocator.Temp);
                AudioRenderer.Render(buf);
                var bytes = new byte[buf.Length * 2];
                for (int i = 0; i < buf.Length; i++)
                {
                    short v = (short)(Mathf.Clamp(buf[i], -1, 1) * 32767);
                    bytes[i * 2] = (byte)v;
                    bytes[i * 2 + 1] = (byte)(v >> 8);
                }
                wav.Write(bytes, 0, bytes.Length);
                wavSamples += buf.Length;
                buf.Dispose();
            }
        }
    }

    bool done;

    void Finish()
    {
        done = true;
        AudioRenderer.Stop();
        var w = new BinaryWriter(wav);
        wav.Seek(0, SeekOrigin.Begin);
        w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + wavSamples * 2);
        w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)channels);
        w.Write(rate); w.Write(rate * channels * 2); w.Write((short)(channels * 2)); w.Write((short)16);
        w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(wavSamples * 2);
        w.Flush();
        wav.Close();
        Application.Quit();
    }
}
