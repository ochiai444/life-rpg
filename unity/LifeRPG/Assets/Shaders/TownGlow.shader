// 젖은 바닥에 비친 불빛. 한 메시에 두 가지가 들어 있다:
//   웅덩이 빛(uv1.w = 0)  가로등 · 창문 아래에 둥글게 번진 빛
//   줄기 빛(uv1.w = 1)    등에서 보는 사람 쪽으로 길게 늘어지는 반사. 꼭짓점을 카메라 쪽으로 돌려 놓는다
// 저녁에만 보인다 (_TownNight).
Shader "Life/TownGlow"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-50" "RenderType"="Transparent" }
        Pass
        {
            Blend One One ZWrite Off Cull Off Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _TownNight;
            struct A { float4 p : POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; float4 lamp : TEXCOORD1; };
            struct V { float4 pos : SV_POSITION; float4 c : COLOR; float3 uv : TEXCOORD0; float2 w : TEXCOORD1; };
            V vert(A a)
            {
                V o; float3 p = a.p.xyz; float fade = 1;
                if (a.lamp.w > 0.5)
                {
                    float2 to = _WorldSpaceCameraPos.xz - a.lamp.xy; float D = max(length(to), 0.01); float2 dir = to / D;
                    float r = D * a.lamp.z / (a.lamp.z + max(_WorldSpaceCameraPos.y, 0.5));   // 거울처럼 비치는 자리
                    r = min(r, 5.5); float s = r * 0.4, e = min(r * 1.45 + 0.6, D - 0.4);   // 너무 멀리(풀밭 위까지) 늘어지지 않게
                    p.xz = a.lamp.xy + dir * lerp(s, e, a.uv.y) + float2(-dir.y, dir.x) * a.uv.x * (0.22 + 0.012 * D);
                    fade = smoothstep(2.5, 7, D) * (1 - smoothstep(45, 65, D));
                }
                o.pos = TransformWorldToHClip(p);
                fade *= 1.0 * saturate(1 - distance(p, _WorldSpaceCameraPos) / 80);
                o.c = a.c * fade * _TownNight; o.uv = float3(a.uv, a.lamp.w); o.w = p.xz;
                return o;
            }
            float h2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(h2(i), h2(i + float2(1, 0)), f.x), lerp(h2(i + float2(0, 1)), h2(i + 1), f.x), f.y); }
            float4 frag(V i) : SV_Target
            {
                float k;
                if (i.uv.z > 0.5)
                {
                    float x = 1 - i.uv.x * i.uv.x;
                    k = x * x * smoothstep(0, 0.35, i.uv.y) * smoothstep(1, 0.45, i.uv.y) * (0.55 + 0.9 * noise(i.w * float2(5, 5))) ;
                }
                else
                {
                    float r = saturate(1 - dot(i.uv.xy, i.uv.xy));
                    k = r * r * (0.8 + 0.4 * noise(i.w * 1.7));
                }
                return float4(i.c.rgb * k, 0);
            }
            ENDHLSL
        }
    }
}
