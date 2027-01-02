// 물건에 가려진 주인공을 연한 실루엣으로 (HeroGhost.cs 가 그린다).
// 0 재기: 작은 그림에 주인공을 그려 가려진 점 / 전체 점을 센다
// 1 표시: 화면에 보이는 주인공 자리를 스텐실 1 로. 팔이나 머리카락이 몸을 가린 자리도 "보이는 주인공" 이라 실루엣이 안 생긴다
// 2 실루엣: 물건 뒤에 있고 표시(1 주인공, 2 비쳐 보이는 나무 · 기둥 · 철망의 TownMark)가 없는 점만, 한 점에 한 번씩
Shader "Life/HeroGhost"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Back

        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        half4 _GhostColor;
        float _GhostNear;   // 이만큼(m) 넘게 앞에 있는 물건만 가린 것으로 본다: 신발 밑창과 바닥이 겹쳐도 나타나지 않게
        struct In { float4 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Out { float4 pos : SV_POSITION; };
        Out Same(In v) { UNITY_SETUP_INSTANCE_ID(v); Out o; o.pos = TransformWorldToHClip(TransformObjectToWorld(v.pos.xyz)); return o; }
        Out Closer(In v)
        {
            UNITY_SETUP_INSTANCE_ID(v);
            float3 p = TransformObjectToWorld(v.pos.xyz);
            Out o; o.pos = TransformWorldToHClip(p + normalize(_WorldSpaceCameraPos - p) * _GhostNear);
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "Measure"
            ZTest LEqual ZWrite On
            HLSLPROGRAM
            #pragma vertex Same
            #pragma fragment Frag
            float4 _GhostSize;   // 작은 그림의 1/너비, 1/높이
            float2 Frag(Out i) : SV_Target
            {
                float scene = LinearEyeDepth(SampleSceneDepth(i.pos.xy * _GhostSize.xy), _ZBufferParams);
                return float2(scene < LinearEyeDepth(i.pos.z, _ZBufferParams) - _GhostNear ? 1 : 0, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Seen"
            ZTest LEqual ZWrite Off ColorMask 0 Offset -1, -1
            Stencil { Ref 1 WriteMask 1 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex Same
            #pragma fragment Frag
            half4 Frag(Out i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "Ghost"
            Cull Off ZTest Greater ZWrite Off Blend SrcAlpha OneMinusSrcAlpha, Zero One
            Stencil { Ref 0 ReadMask 3 WriteMask 1 Comp Equal Pass IncrSat }
            HLSLPROGRAM
            #pragma vertex Closer
            #pragma fragment Frag
            half4 Frag(Out i) : SV_Target { return _GhostColor; }
            ENDHLSL
        }
    }
}
