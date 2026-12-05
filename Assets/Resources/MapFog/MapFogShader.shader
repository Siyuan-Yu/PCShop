Shader "PCShopSell/MapFog"
{
    Properties
    {
        _Cloud ("Cloud", 2D) = "white" {}
        _Weather ("Opacity and fill", Vector) = (1,0,0,0)
        _Hole ("Player clearing", Vector) = (0,0,0,0)
        _Core ("Solid coverage", Vector) = (.5,.5,0,0)
        _Drift ("Cloud movement", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Cloud); SAMPLER(sampler_Cloud);
            CBUFFER_START(UnityPerMaterial)
            float4 _Weather, _Hole, _Core, _Drift;
            CBUFFER_END
            struct Input { float3 positionOS: POSITION; float2 uv: TEXCOORD0; };
            struct Output { float4 positionCS: SV_POSITION; float2 uv: TEXCOORD0; float2 world: TEXCOORD1; };
            Output Vert(Input v)
            {
                Output o;
                float3 world = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(world);
                o.uv = v.uv;
                o.world = world.xz;
                return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                float2 uv = i.uv + _Drift.xy;
                half4 paint = SAMPLE_TEXTURE2D(_Cloud, sampler_Cloud, saturate(uv));
                float2 p = abs(i.uv * 2 - 1);
                float2 feather = max(1 - _Core.xy, .001);
                float2 roundedEdge = max(0, p - _Core.xy + feather * .26) / feather;
                float billows = sin(uv.x * 37 + sin(uv.y * 28)) * sin(uv.y * 33 - uv.x * 15) * .15;
                float lobes = .21 * sin(uv.x * 28 + uv.y * 19) + .10 * cos(uv.y * 39 - uv.x * 24);
                float distanceToEdge = length(roundedEdge) + lobes * saturate(length(roundedEdge));
                half coverage = 1 - smoothstep(.25, 1, distanceToEdge);
                half outerFade = 1 - smoothstep(.86, 1, max(p.x, p.y));
                half centre = lerp(paint.a, coverage, _Weather.y) * outerFade;
                half hole = lerp(1, smoothstep(25, 40, distance(i.world, _Hole.xy)), _Hole.z);
                half3 mist = lerp(half3(.57, .66, .73), half3(.91, .95, .98), saturate(.70 + billows + paint.r * .32));
                return half4(mist, saturate(centre * _Weather.x * hole));
            }
            ENDHLSL
        }
    }
}
