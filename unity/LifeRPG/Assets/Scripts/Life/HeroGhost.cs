// 걸어 다닐 때 주인공이 물건에 가려지면 가려진 부분만 연한 주황 실루엣으로 보여 준다. 카메라는 건드리지 않는다.
// 얼마나 가려졌는지는 그래픽 카드가 작은 그림으로 세고(2~3 프레임 늦게 옴, 1초에 서른 번), 여기서 부드럽게 따라간다: 발끝만 가리면 거의 0, 몸이 많이 가릴수록 또렷하게.
// 3인칭으로 걸을 때만 켠다. 1인칭 · 이야기 · 대화 · 미니게임의 전용 카메라로 바뀌면 그 프레임에 바로 끈다.
using LifeRpg.Core;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

public class HeroGhost : MonoBehaviour
{
    /// <summary>이만큼 가려질 때까지는 안 보이고(From), 이만큼이면 가장 또렷하다(Full)</summary>
    const float From = 0.07f, Full = 0.55f, Strongest = 0.5f, AtNight = 0.5f;
    const float Appear = 0.22f, Vanish = 0.28f;   // 나타나고 사라지는 데 걸리는 시간 (초)
    static readonly Color Tint = new(1f, 0.47f, 0.15f);

    /// <summary>주인공이 가려진 비율 (0~1)</summary>
    public float Hidden { get; private set; }
    /// <summary>지금 실루엣의 진하기 (0 이면 그리지 않는다)</summary>
    public float Shown { get; private set; }
    /// <summary>비교용: 끄면 아무것도 재거나 그리지 않는다</summary>
    public bool On = true;

    LifeGame game;
    Camera cam;
    Material mat;
    GhostPass pass;
    HeroRig rig;
    SkinnedMeshRenderer body;
    float speed;

    static readonly int ColorId = Shader.PropertyToID("_GhostColor"), NearId = Shader.PropertyToID("_GhostNear"), SizeId = Shader.PropertyToID("_GhostSize"), Night = Shader.PropertyToID("_TownNight");

    /// <summary>걸어 다니는 3인칭인지</summary>
    public bool Walking => On && game && game.State == LifeGame.Mode.Play && !game.StoryOpen && game.lifeCam && game.lifeCam.View != CameraView.First && !game.lifeCam.Dedicated;

    void Awake()
    {
        game = GetComponent<LifeGame>();
        var s = Resources.Load<Shader>("Life/HeroGhost");
        if (!s || !s.isSupported || !SystemInfo.supportsAsyncGPUReadback) { enabled = false; return; }
        mat = new Material(s) { hideFlags = HideFlags.HideAndDontSave };
        pass = new GhostPass(this);
    }

    void OnEnable() => RenderPipelineManager.beginCameraRendering += Draw;
    void OnDisable() => RenderPipelineManager.beginCameraRendering -= Draw;
    void OnDestroy() { pass?.Dispose(); if (mat) Destroy(mat); }

    void Draw(ScriptableRenderContext _, Camera c)
    {
        if (!cam) cam = Camera.main;
        if (c != cam || pass == null) return;
        if (!Walking || !Body()) { Hidden = Shown = speed = 0; pass.Forget(); return; }
        float goal = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(From, Full, Hidden));
        Shown = Mathf.SmoothDamp(Shown, goal, ref speed, goal > Shown ? Appear * 0.5f : Vanish * 0.5f, Mathf.Infinity, Mathf.Min(Time.deltaTime, 0.05f));
        if (Shown < 0.004f && goal <= 0) Shown = 0;
        if (!pass.Due && Shown <= 0) return;   // 가려지지 않은 동안은 1초에 서른 번 재는 것 말고는 하는 일이 없다
        var tint = Tint * Mathf.Lerp(1, AtNight, Shader.GetGlobalFloat(Night));   // 저녁에는 둘레가 어두운 만큼 낮춰야 혼자 빛나지 않는다
        mat.SetColor(ColorId, new Color(tint.r, tint.g, tint.b, Shown * Strongest));
        mat.SetFloat(NearId, 0.05f * Mathf.Max(0.5f, game.player.transform.localScale.x));
        c.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
    }

    bool Body()
    {
        var hero = game.player ? game.player.hero : null;
        if (hero != rig || !body) { rig = hero; body = rig ? rig.GetComponentInChildren<SkinnedMeshRenderer>() : null; }
        return body && body.enabled && body.gameObject.activeInHierarchy && body.sharedMesh && body.shadowCastingMode != ShadowCastingMode.ShadowsOnly;
    }

    sealed class GhostPass : ScriptableRenderPass
    {
        const int W = 256, H = 128, Last = 8;   // 마지막 밉 = 1x1 평균
        static readonly ShaderTagId Mark = new("TownMark");
        readonly HeroGhost ghost;
        RTHandle count;
        bool waiting;
        float next;
        public bool Due => !waiting && Time.unscaledTime >= next;
        int turn;   // 끈 뒤에 늦게 온 답은 버린다

        sealed class CountData { public Renderer body; public Material mat; public int parts; public TextureHandle count, depth; public RenderTexture rt; public System.Action<AsyncGPUReadbackRequest> done; }
        sealed class DrawData { public Renderer body; public Material mat; public int parts; public RendererListHandle faded; }

        public GhostPass(HeroGhost g)
        {
            ghost = g;
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
        }

        public void Forget() { turn++; waiting = false; next = 0; }
        public void Dispose() { Forget(); count?.Release(); count = null; }

        void Read(AsyncGPUReadbackRequest q, int asked)
        {
            if (asked != turn) return;
            waiting = false;
            if (q.hasError || !ghost) return;
            var v = q.GetData<Vector2>();
            ghost.Hidden = v[0].y > 1e-5f ? Mathf.Clamp01(v[0].x / v[0].y) : 0;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var res = frame.Get<UniversalResourceData>();
            var camData = frame.Get<UniversalCameraData>();
            int parts = ghost.body.sharedMesh.subMeshCount;
            if (Due && res.cameraDepthTexture.IsValid())   // 화질 세 단계 모두 깊이 그림을 만들어 둔다
            {
                count ??= RTHandles.Alloc(W, H, GraphicsFormat.R32G32_SFloat, filterMode: FilterMode.Point, useMipMap: true, autoGenerateMips: false, name: "Hero Ghost Count");
                using var b = graph.AddUnsafePass<CountData>("Hero Ghost Count", out var d);
                int asked = turn;
                waiting = true;
                next = Time.unscaledTime + 1 / 30f;
                d.body = ghost.body; d.mat = ghost.mat; d.parts = parts; d.rt = count.rt;
                d.done = q => Read(q, asked);
                d.count = graph.ImportTexture(count);
                d.depth = graph.CreateTexture(new TextureDesc(W, H) { format = GraphicsFormat.D32_SFloat, name = "Hero Ghost Count Depth" });
                b.UseTexture(d.count, AccessFlags.ReadWrite);
                b.UseTexture(d.depth, AccessFlags.ReadWrite);
                b.UseTexture(res.cameraDepthTexture);
                b.AllowPassCulling(false);
                b.SetRenderFunc(static (CountData d, UnsafeGraphContext x) =>
                {
                    var cmd = CommandBufferHelpers.GetNativeCommandBuffer(x.cmd);
                    cmd.SetRenderTarget(d.count, d.depth);
                    cmd.ClearRenderTarget(true, true, Color.clear);
                    cmd.SetGlobalVector(SizeId, new Vector4(1f / W, 1f / H));
                    for (int i = 0; i < d.parts; i++) cmd.DrawRenderer(d.body, d.mat, i, 0);
                    cmd.GenerateMips(d.rt);
                    cmd.RequestAsyncReadback(d.rt, Last, d.done);
                });
            }
            if (ghost.Shown <= 0) return;
            using (var b = graph.AddRasterRenderPass<DrawData>("Hero Ghost", out var d))
            {
                var info = frame.Get<UniversalRenderingData>();
                var draw = RenderingUtils.CreateDrawingSettings(Mark, info, camData, frame.Get<UniversalLightData>(), SortingCriteria.CommonOpaque);
                d.faded = graph.CreateRendererList(new RendererListParams(info.cullResults, draw, new FilteringSettings(RenderQueueRange.opaque)));
                d.body = ghost.body; d.mat = ghost.mat; d.parts = parts;
                b.UseRendererList(d.faded);
                b.SetRenderAttachment(res.activeColorTexture, 0);
                b.SetRenderAttachmentDepth(res.activeDepthTexture, AccessFlags.ReadWrite);
                b.SetRenderFunc(static (DrawData d, RasterGraphContext x) =>
                {
                    x.cmd.DrawRendererList(d.faded);
                    for (int i = 0; i < d.parts; i++) x.cmd.DrawRenderer(d.body, d.mat, i, 1);
                    for (int i = 0; i < d.parts; i++) x.cmd.DrawRenderer(d.body, d.mat, i, 2);
                });
            }
        }
    }
}
