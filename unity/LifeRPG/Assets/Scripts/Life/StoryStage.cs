// 줄거리 무대: 유치원 앞 블록 성(서 있음 · 무너짐 · 다음 날의 더 큰 성), 되감기 화면(흑백 · 어두움), 까만 그림자 사람, 장면 카메라.
// 새 장소는 짓지 않는다. 지금 있는 자리에 필요한 것만 잠깐 세웠다가 치운다 (STORY.md 11장).
// 대본의 연출 글(cue) 중 몸으로 보여 줄 것은 Fx 표에 적는다. 표에 없는 글은 자막으로만 나온다.
using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public partial class StoryStage : MonoBehaviour
{
    public enum Castle { None, Building, Standing, Rubble, Big }

    /// <summary>성 자리와 그 앞 (유치원 앞 공부 자리 오른쪽 빈터). 앞은 -z (광장 쪽)</summary>
    public static readonly Vector3 CastlePos = new(7f, 0.03f, 19.2f), Front = new(5.0f, 0.1f, 17.5f), MinjunPos = new(9.1f, 0, 17.8f);

    /// <summary>대본 연출 글의 앞부분 → 연출 이름. ! 로 시작하면 만드는 사람에게 하는 말("조작이 멈춘다" 등)이라 자막 없이 몸으로만 보여 준다</summary>
    public static readonly Dictionary<string, string> Fx = new()
    {
        ["민준이 제자리에서 폴짝폴짝"] = "hop",
        ["민준이 먼저 유치원 쪽으로"] = "leave",
        ["종이 깃발 카드가 뜬다"] = "!card:flag",
        ["성 가까이 오면 조작이 멈춘다"] = "!run",
        ["발이 맨 아래 블록에 걸린다"] = "!crash",
        ["음악이 멎는다"] = "!quiet",
        ["민준이 무너진 성을 보다가"] = "sad",
        ["블록이 소매 속 밴드에 닿는다"] = "card:block",
        ["소매 틈으로 «"] = "!card:band",
        ["화면이 흑백으로 바뀌고"] = "!tape",
        ["성이 다시 서 있다"] = "stand",
        ["멀리서 작은 그림자가"] = "ghost-run",
        ["성 그림자가 소리 없이"] = "ghost-fall",
        ["테이프 감기는 소리. 성이 다시"] = "!again",
        ["이번에는 주인공이 가만히"] = "!stand-close",
        ["민준의 그림자가 까치발로"] = "dolls",
        ["작은 그림자가 달려온다. 소리"] = "ghost-crash",
        ["색이 천천히 돌아온다"] = "color",
        ["인형 두 개를 찾아"] = "card:dolls",
        ["민준이 소매로 코를"] = "cheer",
        ["일기장이 펼쳐진다"] = "card:diary",
        ["일기장이 덮인다"] = "!music",
        ["성장 화면이 뜨기 전"] = "!",
        ["새끼손가락을 건다"] = "wave",
    };

    public static string FxOf(string cue)
    {
        foreach (var table in AllFx) foreach (var kv in table) if (cue.StartsWith(kv.Key)) return kv.Value;
        return null;
    }

    PlayerController pc;
    Transform minjun, ghostHero, ghostMinjun;
    HeroRig minjunRig;
    bool minjunSad;
    float hop;
    Vector3 minjunBase;

    // 성
    struct Block { public Vector3 pos, size, fall; public Quaternion fallRot; public int color; public bool top; }
    static readonly int[] Colors = { 0xFF3B3B, 0xFFD23F, 0x3D7BFF, 0x1FD18B, 0xFF8FB0, 0xF4F1E8 };
    readonly List<(Transform t, Block b)> blocks = new();
    Transform castleRoot, dolls, flag;
    BoxCollider castleBody;
    Castle shown = Castle.None;
    float fallen;   // 0 서 있음, 1 무너짐
    Coroutine falling;

    // 되감기 화면
    Volume volume;
    float gray, grayGoal;
    public bool InRewind => grayGoal > 0;
    public float Gray => gray;

    CinemachineCamera cam;
    CinemachineBrain brain;
    float shake;
    Transform rolled;
    Coroutine dolly;
    Vector3 camPos;

    static readonly Dictionary<int, Material> mats = new();
    static Material Mat(int hex)
    {
        if (mats.TryGetValue(hex, out var m) && m) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", Palette.Hex(hex));
        m.SetFloat("_Smoothness", 0.3f);
        return mats[hex] = m;
    }

    static Transform Box(Transform parent, Vector3 pos, Vector3 size, int color)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = Mat(color);
        return go.transform;
    }

    void Awake()
    {
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        var ca = profile.Add<ColorAdjustments>();
        ca.saturation.Override(-100);
        ca.postExposure.Override(-0.45f);
        ca.contrast.Override(18);
        var vg = profile.Add<Vignette>();
        vg.intensity.Override(0.5f);
        vg.smoothness.Override(0.6f);
        volume = new GameObject("Rewind Volume").AddComponent<Volume>();
        volume.transform.SetParent(transform, false);
        volume.isGlobal = true;
        volume.priority = 100;
        volume.weight = 0;
        volume.profile = profile;
    }

    // ---------------- 성 ----------------
    /// <summary>성을 그 모습으로 바로 바꾼다 (움직임 없이)</summary>
    public void Show(Castle c)
    {
        if (falling != null) { StopCoroutine(falling); falling = null; }
        if (c == Castle.None)
        {
            if (castleRoot) Destroy(castleRoot.gameObject);
            castleRoot = null;
            blocks.Clear();
            shown = c;
            return;
        }
        bool big = c == Castle.Big;
        if (!castleRoot || big != (shown == Castle.Big)) BuildCastle(big);
        shown = c;
        foreach (var (t, b) in blocks) t.gameObject.SetActive(c != Castle.Building || !b.top);
        flag.gameObject.SetActive(big);
        dolls.gameObject.SetActive(big);
        SetFallen(c == Castle.Rubble ? 1 : 0);
    }

    void BuildCastle(bool big)
    {
        if (castleRoot) Destroy(castleRoot.gameObject);
        blocks.Clear();
        castleRoot = new GameObject("Block Castle").transform;
        castleRoot.SetParent(transform, false);
        castleRoot.position = CastlePos;
        castleRoot.rotation = Quaternion.Euler(0, 8, 0);
        castleRoot.localScale = Vector3.one * (big ? 1.3f : 1f);
        const float u = 0.26f;
        var r = new System.Random(11);
        int n = 0;
        void Add(float x, float y, float z, float w = 1, float h = 1, float d = 1, bool top = false)
        {
            float a = (float)r.NextDouble() * Mathf.PI * 2, rad = 0.35f + (float)r.NextDouble() * 1.05f;
            var b = new Block
            {
                pos = new Vector3(x * u, y * u, z * u), size = new Vector3(w, h, d) * u * 0.97f, color = Colors[n++ % Colors.Length], top = top,
                // 앞(-z, 주인공 쪽)으로는 많이 굴러가지 않게
                fall = new Vector3(Mathf.Cos(a) * rad * 1.15f, u * 0.5f * Mathf.Min(h, w), Mathf.Max(-0.55f, Mathf.Sin(a) * rad * 0.8f)),
                fallRot = Quaternion.Euler(0, (float)r.NextDouble() * 360, h > w ? 90 : 0),
            };
            blocks.Add((Box(castleRoot, b.pos, b.size, b.color), b));
        }
        for (int x = 0; x < 5; x++) { Add(x - 2, 0.5f, 1); if (x != 2) Add(x - 2, 0.5f, -1); }   // 앞벽 가운데는 문
        Add(-2, 0.5f, 0); Add(2, 0.5f, 0); Add(0, 0.5f, 0);
        Add(0, 1.5f, -1, 3); Add(0, 1.5f, 1, 5); Add(0, 1.5f, 0, 3);
        foreach (int s in new[] { -2, 2 }) { Add(s, 1.5f, -1); Add(s, 2.5f, -1); Add(s, 3.25f, -1, 0.6f, 0.5f, 0.6f); }
        Add(0, 2.5f, 0.4f, 2); Add(0, 3.5f, 0.4f, 1.6f, 1, 1.2f, true);   // 꼭대기 방 (마지막 탑)
        Add(-0.6f, 4.25f, 0.4f, 0.4f, 0.5f, 1.2f, true); Add(0.6f, 4.25f, 0.4f, 0.4f, 0.5f, 1.2f, true);
        float roof = 4f * u;
        if (big) foreach (int s in new[] { -2, 2 }) { Add(s, 2.5f, 1); Add(s, 3.5f, 1, 1.2f, 1, 1.2f); }
        dolls = new GameObject("Dolls").transform;
        dolls.SetParent(castleRoot, false);
        dolls.localPosition = new Vector3(0, roof, 0.4f * u);
        dolls.localScale = Vector3.one * 1.5f;
        Doll(-0.075f, 0x3D7BFF, 0x4A2E1E);
        Doll(0.075f, 0xFFD23F, 0x1A1414);
        flag = new GameObject("Flag").transform;
        flag.SetParent(castleRoot, false);
        flag.localPosition = new Vector3(0, roof, 0.75f * u);
        Box(flag, new Vector3(0, 0.22f, 0), new Vector3(0.02f, 0.44f, 0.02f), 0x8B5E3C);
        Box(flag, new Vector3(0.11f, 0.36f, 0), new Vector3(0.2f, 0.13f, 0.012f), 0xFF6B1A);
        castleBody = castleRoot.gameObject.AddComponent<BoxCollider>();
        castleBody.center = new Vector3(0, 0.6f, 0);
        castleBody.size = new Vector3(5 * u, 1.2f, 3 * u);
    }

    void Doll(float x, int shirt, int hair)
    {
        Box(dolls, new Vector3(x, 0.05f, 0), new Vector3(0.07f, 0.1f, 0.06f), shirt);
        Box(dolls, new Vector3(x, 0.135f, 0), new Vector3(0.085f, 0.075f, 0.08f), 0xE0A27A);
        Box(dolls, new Vector3(x, 0.18f, 0), new Vector3(0.09f, 0.025f, 0.085f), hair);
    }

    void SetFallen(float k)
    {
        fallen = k;
        foreach (var (t, b) in blocks)
        {
            // 높은 블록일수록 조금 늦게 떨어진다
            float e = Mathf.Clamp01(k * 1.35f - b.pos.y * 0.3f);
            if (k >= 1) e = 1;
            var p = Vector3.Lerp(b.pos, b.fall, e);
            p.y = Mathf.Lerp(b.pos.y, b.fall.y, e * e) + Mathf.Sin(e * Mathf.PI) * 0.12f;
            t.localPosition = p;
            t.localRotation = Quaternion.Slerp(Quaternion.identity, b.fallRot, e);
        }
        if (castleBody) castleBody.enabled = k <= 0;
    }

    IEnumerator FallTo(float goal, float seconds)
    {
        float from = fallen;
        if (goal > 0) { dolls.gameObject.SetActive(false); flag.gameObject.SetActive(false); }
        for (float t = 0; t < 1; t += Time.deltaTime / seconds) { SetFallen(Mathf.Lerp(from, goal, t)); yield return null; }
        SetFallen(goal);
        falling = null;
    }

    void Fall(float goal, float seconds)
    {
        if (!castleRoot) Show(Castle.Standing);
        if (falling != null) StopCoroutine(falling);
        foreach (var (t, _) in blocks) t.gameObject.SetActive(true);
        shown = goal > 0 ? Castle.Rubble : Castle.Standing;
        falling = StartCoroutine(FallTo(goal, seconds));
    }

    // ---------------- 장면 ----------------
    public void BeginScene(PlayerController player, Transform friend)
    {
        pc = player;
        minjun = friend;
        minjunRig = friend ? friend.GetComponent<HeroRig>() : null;
        minjunBase = friend ? friend.position : Vector3.zero;
        hop = 0;
    }

    public void EndScene()
    {
        StopAllCoroutines();
        falling = null;
        Rewind(false);
        gray = 0;
        volume.weight = 0;
        minjunSad = false;
        EndCast();
        pc.AutoMove = null;
        Moving = false;
        if (cam) Destroy(cam.gameObject);
        cam = null;
        if (rolled) Destroy(rolled.gameObject);
        rolled = null;
        Sfx.I?.Music(true);
    }

    /// <summary>주인공을 연출로 움직이는 중 (LifeGame 의 MoveGate 가 본다)</summary>
    public bool Moving { get; private set; }

    public void Sad(bool on) => minjunSad = on;

    /// <summary>되감기 켜기 · 끄기: 색을 빼고 어둡게, 진짜 민준은 숨기고 까만 그림자가 대신 선다</summary>
    public void Rewind(bool on)
    {
        grayGoal = on ? 1 : 0;
        if (minjun) minjun.gameObject.SetActive(!on);
        if (!on)
        {
            if (ghostHero) Destroy(ghostHero.gameObject);
            if (ghostMinjun) Destroy(ghostMinjun.gameObject);
            ghostHero = ghostMinjun = null;
            return;
        }
        if (!ghostMinjun && minjun) ghostMinjun = Ghost(minjun, minjunBase, Quaternion.LookRotation(Flat(CastlePos - minjunBase)));
    }

    Transform Ghost(Transform of, Vector3 pos, Quaternion rot, int? color = 0x050507)
    {
        var g = Instantiate(of.gameObject, transform).transform;
        g.name = "Shadow of " + of.name;
        g.gameObject.SetActive(true);
        g.SetPositionAndRotation(pos, rot);
        g.localScale = of.lossyScale;
        if (color is not int hex) return g;   // 얼굴까지 보이는 기억
        foreach (var r in g.GetComponentsInChildren<Renderer>(true))
        {
            var ms = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < ms.Length; i++) ms[i] = Mat(hex);
            r.sharedMaterials = ms;
        }
        return g;
    }

    static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

    /// <summary>대본의 연출 하나. 끝날 때까지 기다려야 하는 것만 시간이 걸린다</summary>
    public IEnumerator Play(string fx)
    {
        switch (fx)
        {
            case "hop": hop = 1.6f; break;
            case "leave": yield return RunFriend(Flat(MinjunPos - minjunBase).normalized, 1.3f); break;
            case "run": yield return RunHero(); break;
            case "crash":
                Fall(1, 0.75f);
                shake = 0.5f;
                Sfx.I?.Play("crash");
                yield return new WaitForSeconds(0.9f);
                break;
            case "quiet": Sfx.I?.Music(false); yield return RollBlock(); break;
            case "sad": minjunSad = true; break;
            case "card:band": case "tape": Sfx.I?.Play("tape"); break;
            case "stand": Fall(0, 1.1f); Sfx.I?.Music(false); yield return new WaitForSeconds(1.1f); break;
            case "again": Sfx.I?.Play("tape"); Fall(0, 1.1f); yield return new WaitForSeconds(1.1f); yield return GhostRun(); break;
            case "stand-close": Sfx.I?.Play("tape"); Fall(0, 1.1f); yield return new WaitForSeconds(1.1f); Close(); break;
            case "ghost-run": yield return GhostRun(); break;
            case "ghost-fall": if (fallen < 1) { Fall(1, 0.9f); yield return new WaitForSeconds(0.9f); } break;
            case "dolls": dolls.gameObject.SetActive(true); Sfx.I?.Play("click", 0.4f); break;
            case "ghost-crash":
                FrameCastle();
                yield return GhostRun();
                Fall(1, 0.9f);
                yield return new WaitForSeconds(0.9f);
                break;
            case "color": Rewind(false); minjunSad = true; yield return new WaitForSeconds(0.8f); break;
            case "cheer": minjunSad = false; hop = 0.6f; break;
            case "music": Sfx.I?.Music(true); break;
            case "wave":
                if (minjunRig && minjunRig.animator) minjunRig.animator.SetTrigger(HeroRig.WaveId);
                pc.Wave();
                break;
            default: yield return PlayMore(fx); break;
        }
    }

    /// <summary>되감기에서 고른 뒤 "와르르": 손이 닿지 않고 성은 그대로 무너진다</summary>
    public void GhostFall()
    {
        if (fallen < 1) Fall(1, 0.9f);
        if (ghostHero) { Destroy(ghostHero.gameObject); ghostHero = null; }
    }

    /// <summary>빨간 블록 하나가 주인공 발 앞으로 굴러온다 (장면이 끝나면 치운다)</summary>
    IEnumerator RollBlock()
    {
        if (rolled) Destroy(rolled.gameObject);
        rolled = Box(transform, Vector3.zero, Vector3.one * 0.25f, Colors[0]);
        var to = pc.transform.position + pc.transform.forward * 0.62f;
        to.y = CastlePos.y + 0.125f;
        var from = Vector3.Lerp(CastlePos, to, 0.25f) + Vector3.up * 0.125f;
        for (float t = 0; t < 1; t += Time.deltaTime / 0.9f)
        {
            float e = 1 - (1 - t) * (1 - t);
            rolled.position = Vector3.Lerp(from, to, e) + Vector3.up * Mathf.Abs(Mathf.Sin(e * Mathf.PI * 3)) * 0.05f;
            rolled.rotation = Quaternion.LookRotation(to - from) * Quaternion.Euler(e * 270, 0, 0);
            yield return null;
        }
        rolled.position = to;
    }

    IEnumerator GhostRun()
    {
        if (ghostHero) Destroy(ghostHero.gameObject);
        if (!pc.hero) yield break;
        var to = CastlePos + new Vector3(-0.35f, 0, -0.75f);
        var from = to + new Vector3(-5.2f, 0, -3.4f);
        ghostHero = Ghost(pc.hero.transform, from, Quaternion.LookRotation(Flat(to - from)));
        var an = ghostHero.GetComponent<HeroRig>().animator;
        for (float t = 0; t < 1; t += Time.deltaTime / 1.35f)
        {
            if (!ghostHero) yield break;
            if (an) an.SetFloat(HeroRig.Speed, 5.5f);
            ghostHero.position = Vector3.Lerp(from, to, t);
            yield return null;
        }
        if (an) an.SetFloat(HeroRig.Speed, 0);
    }

    IEnumerator RunFriend(Vector3 dir, float seconds)
    {
        if (!minjun) yield break;
        minjun.rotation = Quaternion.LookRotation(dir);
        for (float t = 0; t < seconds; t += Time.deltaTime)
        {
            if (minjunRig && minjunRig.animator) minjunRig.animator.SetFloat(HeroRig.Speed, 5.5f);
            minjunBase += dir * 4.2f * Time.deltaTime;
            yield return null;
        }
        if (minjunRig && minjunRig.animator) minjunRig.animator.SetFloat(HeroRig.Speed, 0);
    }

    /// <summary>깃발을 들고 성 앞까지 뛴다</summary>
    IEnumerator RunHero() => RunTo(Front, 2.5f);

    /// <summary>주인공이 to 까지 뛴다 (seconds 가 지나면 멈춘다)</summary>
    IEnumerator RunTo(Vector3 to, float seconds)
    {
        Moving = true;
        for (float t = 0; t < seconds; t += Time.deltaTime)
        {
            var d = Flat(to - pc.transform.position);
            if (d.magnitude < 0.35f) break;
            var local = Quaternion.Euler(0, -(PlayerController.MoveFrame ? PlayerController.MoveFrame.eulerAngles.y : 0), 0) * d.normalized;
            pc.AutoMove = new Vector2(local.x, local.z);
            yield return null;
        }
        pc.AutoMove = null;
        Moving = false;
    }

    // ---------------- 카메라 ----------------
    void Cam(Vector3 pos, Vector3 look, float fov)
    {
        if (dolly != null) { StopCoroutine(dolly); dolly = null; }
        if (!cam)
        {
            cam = new GameObject("Story Camera").AddComponent<CinemachineCamera>();
            cam.Priority = 100;
        }
        var lens = cam.Lens; lens.FieldOfView = fov; cam.Lens = lens;
        camPos = pos;
        cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos));
    }

    /// <summary>주인공(왼쪽) · 성 · 민준(오른쪽)이 함께. 아래쪽은 대답 칸 자리라 사람이 화면 가운데보다 위에 오게 낮은 곳을 본다</summary>
    public void FrameCastle() => Cam(new Vector3(6.6f, 1.75f, 11.6f), new Vector3(7.0f, -0.05f, 18.4f), 36);
    /// <summary>성 꼭대기로 천천히 다가간다</summary>
    void Close() => dolly = StartCoroutine(Dolly(new Vector3(6.9f, 1.75f, 16.0f), CastlePos + Vector3.up * 0.75f, 2.2f));

    IEnumerator Dolly(Vector3 pos, Vector3 look, float seconds)
    {
        if (!cam) yield break;
        Vector3 p0 = camPos;
        var r0 = cam.transform.rotation;
        for (float t = 0; t < 1; t += Time.deltaTime / seconds)
        {
            if (!cam) yield break;
            float e = t * t * (3 - 2 * t);
            camPos = Vector3.Lerp(p0, pos, e);
            cam.transform.rotation = Quaternion.Slerp(r0, Quaternion.LookRotation(look - pos), e);
            yield return null;
        }
    }

    /// <summary>주인공(과 상대)을 옆에서 잡는다. 막히지 않은 쪽을 고른다</summary>
    public void FramePeople(Transform a, Transform b)
    {
        var pa = a.position;
        var pb = b ? b.position : pa;
        var mid = (pa + pb) * 0.5f;
        var axis = b ? Flat(pb - pa).normalized : a.forward;
        float h = 0.62f * Mathf.Max(a.lossyScale.y, b ? b.lossyScale.y : 0) * 1.7f;
        var look = mid + Vector3.up * h;
        Vector3 best = look; float bestClear = -1;
        foreach (float deg in b ? new[] { 90f, -90f, 65f, -65f, 115f, -115f } : new[] { 25f, -25f, 60f, -60f, 120f, -120f })
        {
            var dir = Quaternion.Euler(0, deg, 0) * axis + Vector3.up * 0.18f;
            dir.Normalize();
            const float dist = 4.6f;
            float clear = Physics.SphereCast(look, 0.2f, dir, out var hit, dist, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : dist;
            if (clear <= bestClear + 0.01f) continue;
            bestClear = clear;
            best = look + dir * Mathf.Max(1.8f, clear - 0.1f);
        }
        Cam(best, look + Vector3.down * 0.45f, 34);
    }

    // ---------------- 매 프레임 ----------------
    void LateUpdate()
    {
        gray = Mathf.MoveTowards(gray, grayGoal, Time.deltaTime / 0.7f);
        volume.weight = gray;
        if (cam)
        {
            shake = Mathf.MoveTowards(shake, 0, Time.deltaTime);
            cam.transform.position = camPos + (Vector3)(Random.insideUnitCircle * shake * 0.16f);
        }
        LateCast();
        if (!minjun || pc == null) return;
        if (LifeGame.I && LifeGame.I.StoryOpen)
        {
            hop = Mathf.Max(0, hop - Time.deltaTime);
            minjun.position = minjunBase + Vector3.up * (hop > 0 ? Mathf.Abs(Mathf.Sin(hop * 9f)) * 0.22f : 0);
        }
        if (minjunSad && minjunRig && minjunRig.head)
            minjunRig.head.localRotation *= Quaternion.Euler(24 + Mathf.Max(0, Mathf.Sin(Time.time * 6f)) * 5f, 0, 0);
    }
}
