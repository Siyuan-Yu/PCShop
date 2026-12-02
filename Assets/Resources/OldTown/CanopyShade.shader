Shader "PCShop/Forest floor shade"
{
    Properties { _Squared("Foundation",Float)=0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-12" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../Shaders/CitySeasons.hlsl"
            half _Squared, _OldTownNightFactor, _CityRain;
            struct Input {float3 pos:POSITION;float2 uv:TEXCOORD0;};
            struct Output {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float2 world:TEXCOORD1;};
            Output Vert(Input v){Output o;o.pos=TransformObjectToHClip(v.pos);o.uv=v.uv;o.world=TransformObjectToWorld(v.pos).xz;return o;}
            half4 Frag(Output i):SV_Target
            {
                float2 local=i.uv*2.-1.;
                half distance=_Squared>.5?max(abs(local.x),abs(local.y)):dot(local,local);
                half occlusion=1.-smoothstep(_Squared>.5?.63:.05,.99,distance);
                if (_Squared<.5) occlusion*=1.-.76*_CitySeason.w;
                half alpha=occlusion*.34;
                half3 shadow=half3(.006,.012,.025);
                if (_Squared<.5 && (_CitySeason.x+_CitySeason.z+_CitySeason.w)>.001 && max(fwidth(i.world.x),fwidth(i.world.y))<.25)
                {
                    float2 grid=i.world*2.6;
                    float2 cell=floor(grid);
                    half seed=frac(52.9829*frac(dot(cell,float2(.06711,.00584))));
                    half cover=smoothstep(.99,.38,distance)*step(.62,seed);
                    half4 litter=_CitySeason.z>0?PlantSprite(frac(grid),3,2):PlantSprite(frac(grid),3,0);
                    half scatter=cover*litter.a*(_CitySeason.x*.65+_CitySeason.z*.82);
                    half frost=_CitySeason.w*occlusion*smoothstep(.78,.98,seed)*.10;
                    half a=alpha+(1-alpha)*(scatter+frost);
                    half3 mixed=(shadow*alpha*(1-scatter-frost)+(litter.rgb*scatter+half3(.51,.54,.53)*frost)*(1.-.78*_OldTownNightFactor)*(1.-.25*_CityRain))/max(.001,a);
                    return half4(mixed,a);
                }
                return half4(shadow,alpha);
            }
            ENDHLSL
        }
    }
}
