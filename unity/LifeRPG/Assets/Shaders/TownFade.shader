// URP Lit 과 똑같은 재료 (나무 · 가는 기둥 · 철망용). 카메라와 주인공 사이를 가리는 부분만 점무늬로 비쳐 보인다.
// 충돌이 없는 잎이 화면을 덮거나, 기둥 때문에 카메라가 주인공 머리에 붙지 않게 하려는 것. 그림자는 그대로 남는다.
// LifeCamera 가 _TownHero(가슴 자리, w = 켬)와 _TownCam(카메라 자리)을 넣는다. 다른 카메라(지도 · 이야기)에는 아무 일도 없다.
Shader "Life/TownFade"
{
    Properties
    {
        _WorkflowMode("WorkflowMode", Float) = 1.0
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _Cutoff("Alpha Cutoff", Range(0.0, 1.0)) = 0.5
        _Smoothness("Smoothness", Range(0.0, 1.0)) = 0.5
        _SmoothnessTextureChannel("Smoothness texture channel", Float) = 0
        _Metallic("Metallic", Range(0.0, 1.0)) = 0.0
        _MetallicGlossMap("Metallic", 2D) = "white" {}
        _SpecColor("Specular", Color) = (0.2, 0.2, 0.2)
        _SpecGlossMap("Specular", 2D) = "white" {}
        [ToggleOff] _SpecularHighlights("Specular Highlights", Float) = 1.0
        [ToggleOff] _EnvironmentReflections("Environment Reflections", Float) = 1.0
        _BumpScale("Scale", Float) = 1.0
        _BumpMap("Normal Map", 2D) = "bump" {}
        _Parallax("Scale", Range(0.005, 0.08)) = 0.005
        _ParallaxMap("Height Map", 2D) = "black" {}
        _OcclusionStrength("Strength", Range(0.0, 1.0)) = 1.0
        _OcclusionMap("Occlusion", 2D) = "white" {}
        [HDR] _EmissionColor("Color", Color) = (0,0,0)
        _EmissionMap("Emission", 2D) = "white" {}
        _DetailMask("Detail Mask", 2D) = "white" {}
        _DetailAlbedoMapScale("Scale", Range(0.0, 2.0)) = 1.0
        _DetailAlbedoMap("Detail Albedo x2", 2D) = "linearGrey" {}
        _DetailNormalMapScale("Scale", Range(0.0, 2.0)) = 1.0
        [Normal] _DetailNormalMap("Normal Map", 2D) = "bump" {}
        _ClearCoatMask("_ClearCoatMask", Float) = 0.0
        _ClearCoatSmoothness("_ClearCoatSmoothness", Float) = 0.0
        _Surface("__surface", Float) = 0.0
        _Cull("__cull", Float) = 2.0
        _AlphaToMask("__alphaToMask", Float) = 0.0
        [ToggleUI] _ReceiveShadows("Receive Shadows", Float) = 1.0
    }

    HLSLINCLUDE
    #pragma target 3.5
    #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
    float4 _TownHero, _TownCam;
    /// 이 점이 비쳐 보이는 정도 (0 그대로, 1 거의 안 보임)
    float FadeAmount(float4 pos)
    {
        float3 cam = _WorldSpaceCameraPos;
        if (_TownHero.w < 0.5 || distance(cam, _TownCam.xyz) > 0.05) return 0;
        float3 p = ComputeWorldSpacePosition(GetNormalizedScreenSpaceUV(pos), pos.z, UNITY_MATRIX_I_VP);
        float3 d = _TownHero.xyz - cam; float len = max(length(d), 0.01); d /= len;
        float t = dot(p - cam, d), size = _TownHero.w;
        float side = length(p - cam - d * t);
        // 길목의 굵기: 주인공 쪽은 몸 둘레만큼, 카메라 쪽은 화면을 다 덮지 않을 만큼
        float wide = lerp(1.5, 0.95 * size, saturate(t / len));
        float k = 1 - smoothstep(wide * 0.6, wide, side);
        k *= 1 - smoothstep(len - 0.55 * size, len - 0.25 * size, t);      // 주인공 뒤와 옆은 그대로
        return max(k, 1 - smoothstep(1.5, 3.2, distance(p, cam)));         // 카메라 코앞
    }
    void TownFade(float4 pos) { clip(1 - FadeAmount(pos) * 0.94 - InterleavedGradientNoise(pos.xy, 0) * 0.999 + 0.0005); }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "True" }
        LOD 300
        Cull [_Cull]

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            AlphaToMask [_AlphaToMask]
            HLSLPROGRAM
            #pragma vertex LitPassVertex
            #pragma fragment Frag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local_fragment _EMISSION
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            void Frag(Varyings i, out half4 color : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint layers : SV_Target1
            #endif
            )
            {
                TownFade(i.positionCS);
                LitPassFragment(i, color
                #ifdef _WRITE_RENDERING_LAYERS
                    , layers
                #endif
                );
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment Frag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            half Frag(Varyings i) : SV_Target { TownFade(i.positionCS); return DepthOnlyFragment(i); }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment Frag
            #pragma shader_feature_local _ALPHATEST_ON
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            void Frag(Varyings i, out half4 normal : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint layers : SV_Target1
            #endif
            )
            {
                TownFade(i.positionCS);
                DepthNormalsFragment(i, normal
                #ifdef _WRITE_RENDERING_LAYERS
                    , layers
                #endif
                );
            }
            ENDHLSL
        }

        // 비쳐 보이며 남은 점들을 스텐실 2 로 표시한다: 그 점마다 주인공 실루엣(HeroGhost)이 찍혀 얼룩지지 않게. 실루엣을 그릴 때만 불린다
        Pass
        {
            Name "TownMark"
            Tags { "LightMode" = "TownMark" }
            ZTest LEqual ZWrite Off ColorMask 0
            Stencil { Ref 2 WriteMask 2 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment Frag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            half Frag(Varyings i) : SV_Target
            {
                float k = FadeAmount(i.positionCS);
                clip(1 - k * 0.94 - InterleavedGradientNoise(i.positionCS.xy, 0) * 0.999 + 0.0005);
                clip(k - 0.02 - 0.5 * InterleavedGradientNoise(i.positionCS.yx, 7));   // 덜 비치는 데로 갈수록 실루엣에 자리를 내준다
                return DepthOnlyFragment(i);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
