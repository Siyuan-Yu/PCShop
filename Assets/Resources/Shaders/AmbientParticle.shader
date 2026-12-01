Shader "PCShop/Ambient Particle"
{
    // Flat, unlit, alpha-blended sprite for small world particles (dust, steam, leaves, confetti).
    // Per-particle colour is honoured, which Universal Render Pipeline/Unlit does not do.
    Properties
    {
        _BaseMap("Sprite", 2D) = "white" {}
        _BaseColor("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
            CBUFFER_END

            struct A { float3 position:POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; };
            struct V { float4 clipPos:SV_POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; };

            V Vert(A a)
            {
                V v;
                v.clipPos = TransformObjectToHClip(a.position);
                v.color = a.color;
                v.uv = TRANSFORM_TEX(a.uv, _BaseMap);
                return v;
            }

            half4 Frag(V v):SV_Target
            {
                half4 sprite = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, v.uv);
                return sprite * v.color * _BaseColor;
            }
            ENDHLSL
        }
    }
}
