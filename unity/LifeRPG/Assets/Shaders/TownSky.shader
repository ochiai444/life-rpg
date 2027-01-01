// 동네 하늘: 낮에는 옅은 구름이 뜬 파란 하늘, 저녁에는 남보라 → 분홍 → 주황 노을. 지평선에 산 · 먼 동네 불빛 · 송신탑 그림자.
// 카메라를 따라다니는 큰 공의 안쪽에 그린다. _TownNight (0 낮 ~ 1 저녁) 은 TownMood 가 넣는다.
Shader "Life/TownSky"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _TownNight;
            float4 _TownFog;
            struct V { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            V vert(float4 p : POSITION)
            {
                V o; o.dir = p.xyz;
                o.pos = TransformWorldToHClip(_WorldSpaceCameraPos + normalize(p.xyz) * 50);
                #if UNITY_REVERSED_Z
                o.pos.z = o.pos.w * 1e-6;
                #else
                o.pos.z = o.pos.w * 0.99999;
                #endif
                return o;
            }
            float h1(float n) { return frac(sin(n * 127.1) * 43758.5453); }
            float h2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(h2(i), h2(i + float2(1, 0)), f.x), lerp(h2(i + float2(0, 1)), h2(i + 1), f.x), f.y);
            }
            float fbm(float2 p) { return noise(p) * 0.5 + noise(p * 2.1 + 3) * 0.3 + noise(p * 4.3 + 7) * 0.2; }
            float4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float flat = max(length(d.xz), 1e-3), el = d.y / flat, az = atan2(d.x, d.z) * 57.29578;   // 0 = 북쪽
                float up = saturate(d.y);
                float3 day = lerp(float3(0.56, 0.76, 0.92), float3(0.13, 0.38, 0.78), pow(up, 0.55));
                float3 night = lerp(float3(0.95, 0.30, 0.13), float3(0.60, 0.13, 0.30), smoothstep(0.0, 0.14, d.y));
                night = lerp(night, float3(0.17, 0.065, 0.28), smoothstep(0.08, 0.32, d.y));
                night = lerp(night, float3(0.030, 0.028, 0.10), smoothstep(0.25, 0.75, d.y));
                // 구름: 높은 데서 납작하게
                float2 c = d.xz / (max(d.y, 0) + 0.16);
                float cloud = smoothstep(0.52, 0.78, fbm(c * float2(0.9, 1.7))) * smoothstep(0.03, 0.14, d.y) * (1 - smoothstep(0.55, 0.9, d.y));
                day = lerp(day, float3(0.95, 0.97, 1.0), cloud * 0.75);
                night = lerp(night, lerp(float3(1.0, 0.36, 0.22), float3(0.34, 0.11, 0.34), smoothstep(0.05, 0.35, d.y)), cloud * 0.6);
                float2 sp = float2(az * 2.2, d.y * 130); float star = step(0.9965, h2(floor(sp))) * smoothstep(0.45, 0.1, length(frac(sp) - 0.5)) * smoothstep(0.3, 0.55, d.y);
                night += star * 0.7;
                float3 col = lerp(day, night, _TownNight);
                // 산
                float hill = 0.075 + 0.05 * sin(az * 0.035 + 1.2) + 0.03 * sin(az * 0.09) + 0.012 * noise(float2(az * 0.5, 1)) + 0.085 * exp(-pow((az + 34) / 17.0, 2));
                float3 hillC = lerp(float3(0.33, 0.50, 0.60), float3(0.085, 0.045, 0.14), _TownNight);
                col = lerp(col, hillC, smoothstep(0, 0.0025, hill - el));
                // 송신탑 (북서쪽 산꼭대기)
                float tx = abs(az + 34), top = el - 0.158;
                float w = top < 0.07 ? 0.30 : top < 0.088 ? 0.85 : top < 0.15 ? 0.12 : 0.05;
                float tower = step(tx, w) * step(-0.02, top) * step(top, 0.185);
                col = lerp(col, lerp(float3(0.72, 0.76, 0.80), float3(0.30, 0.17, 0.32), _TownNight) + step(0.07, top) * step(top, 0.088) * _TownNight * float3(1.4, 0.7, 0.3), tower);
                // 먼 동네: 높이가 다른 지붕과 불 켜진 창
                for (int k = 0; k < 2; k++)
                {
                    float colW = k == 0 ? 2.6 : 4.2, s = az / colW + k * 0.37, id = floor(s), fx = frac(s);
                    float roof = (k == 0 ? 0.045 : 0.012) + h1(id + k * 91) * (k == 0 ? 0.065 : 0.05);
                    float body = step(el, roof);
                    float3 b = lerp(k == 0 ? float3(0.46, 0.59, 0.68) : float3(0.40, 0.50, 0.58), k == 0 ? float3(0.065, 0.038, 0.12) : float3(0.045, 0.030, 0.09), _TownNight);
                    float2 g = float2(fx * (k == 0 ? 5 : 6), el / (k == 0 ? 0.011 : 0.014)), gi = floor(g), gf = frac(g);
                    float win = step(0.66, h2(gi + id * 17 + k * 5)) * step(0.25, gf.x) * step(gf.x, 0.75) * step(0.3, gf.y) * step(gf.y, 0.75) * step(el, roof - 0.006);
                    b += win * _TownNight * float3(1.5, 0.72, 0.24) * (0.5 + 0.5 * h1(gi.x + gi.y * 7 + id));
                    col = lerp(col, b, body);
                }
                // 지평선 아래는 안개 색
                col = lerp(col, _TownFog.rgb, smoothstep(0.004, -0.02, el));
                return float4(col, 1);
            }
            ENDHLSL
        }
    }
}
