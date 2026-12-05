Shader "PCShopSell/HonorDisplayGlass"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (0.8, 0.89, 0.89, 0.085)
        _EdgeOpacity ("Edge opacity", Range(0, 1)) = 0.16
        _Dome ("Rounded cover", Float) = 0
        _ShowcaseGlow ("Display light on the back pane", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _EdgeOpacity;
                half _Dome;
                half _ShowcaseGlow;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 local = input.positionOS.xyz;
                float3 roundNormal = normalize(float3(local.x, max(0.0, local.y - 0.216) * 1.05, local.z));
                output.positionOS = local;
                output.positionWS = TransformObjectToWorld(local);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(lerp(input.normalOS, roundNormal, _Dome));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normal = normalize(input.normalWS);
                half3 view = normalize(GetWorldSpaceViewDir(input.positionWS));
                half edge = pow(1.0h - saturate(dot(normal, view)), 2.0h);
                half3 reflected = reflect(-view, normal);
                half glint = _Dome * pow(saturate(dot(reflected, normalize(half3(-0.60h, 0.65h, -0.40h)))), 23.0h);
                float2 lightUV = (input.positionOS.xy - float2(-.035, 1.50)) * float2(7.2, 4.1);
                half lamp = _ShowcaseGlow * (1.0 - smoothstep(.02, 1.0, dot(lightUV, lightUV)));
                half3 tint = lerp(_BaseColor.rgb, half3(1.0h, .76h, .47h), lamp * .85h);
                return half4(lerp(tint, half3(1, 1, 1), glint * .65h),
                    saturate(_BaseColor.a + _EdgeOpacity * edge + glint * .48h + lamp * .26h));
            }
            ENDHLSL
        }
    }
}
