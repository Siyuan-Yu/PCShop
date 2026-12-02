Shader "PCShop/Old Town Street Paint"
{
    Properties
    {
        [MainTexture] _BaseMap("Painted albedo", 2D) = "white" {}
        _Pigment("Wash tint", Color) = (1,1,1,1)
        _PlantKind("Seasonal planting: natural, border, water, solid or evergreen",Float)=0
        _Cultivar("Tree cultivar",Float)=.5
        _PaperFill("Diffuse fill", Range(0,1)) = 0.52
        _Cutoff("Leaf mask", Range(0,1)) = 0.0
        [HideInInspector] _BaseColor("Shadow alpha", Color) = (1,1,1,1)
        [HideInInspector] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull [_Cull]
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "../../Resources/Shaders/CitySeasons.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _Pigment;
            half _PaperFill;
            half _Cutoff, _PlantKind, _Cultivar;
        CBUFFER_END
        half4 PlantPaint(float2 uv, float3 world,half survivor)
        {
            if (_PlantKind==0) return SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv);
            if (_PlantKind==3)
            {
                // In winter the upright card carries the withered pod. The flat
                // card carries spring petals, summer lotus or floating autumn leaves.
                bool upright=uv.x>1;
                half4 sprite;
                if(upright) { sprite=PlantSprite(frac(uv),3,3); sprite.a*=_CitySeason.w; }
                else { sprite=SeasonalSprite(frac(uv),3); sprite.a*=1.-_CitySeason.w; }
                return sprite;
            }
            if (_PlantKind==4)
            {
                half y=dot(_Pigment.rgb,half3(.27,.61,.12));
                half flower=1-step(.021,abs(_Cultivar-.369));
                half evergreen=step(.89,_Cultivar);
                half3 fresh=lerp(y*half3(1.27,1.48,.42),_Pigment.rgb,flower);
                half3 autumn=lerp(y*half3(2.1,.89,.13),y*half3(.72,.86,.40),evergreen);
                half3 rgb=fresh*_CitySeason.x+y*half3(.60,1.04,.33)*_CitySeason.y
                    +autumn*_CitySeason.z+y*half3(.53,.65,.55)*_CitySeason.w;
                rgb+=_Pigment.rgb*(1-dot(_CitySeason,half4(1,1,1,1)));
                float noise=frac(dot(floor(world*11.),float3(.123,.297,.413)));
                return half4(rgb,max(evergreen,step(_CitySeason.w,noise*.998+.001)));
            }
            half4 paint=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv);
            if (_PlantKind==5)
            {
                // This authored street-tree mesh already contains bark underneath.
                half value=dot(paint.rgb,half3(.27,.61,.12));
                paint.rgb=lerp(SeasonGrass(paint.rgb,value,0),value*half3(.52,.68,.56),_CitySeason.w);
                return paint;
            }
            int2 cell=min((int2)floor(saturate(uv)*4),3);
            int species=(3-cell.y)*4+cell.x;
            if (_PlantKind==2 && species>=12)
            {
                if(species!=15)
                {
                    // Retain the modeled summer mopheads.
                    paint.a*=1.-_CitySeason.x-_CitySeason.z-_CitySeason.w;
                    return paint;
                }
                float2 local=frac(uv*4);
                half4 spray=SeasonalSprite(local,survivor>.5?1:0);
                // Blue mopheads show through the summer domes. Only a few
                // woody sprays survive in winter.
                if(survivor>.5) spray.a*=1.-_CitySeason.y;
                else spray.a*=1.-_CitySeason.w;
                return spray;
            }
            if (dot(_CitySeason,half4(1,1,1,1))==0) return paint;
            bool crop=species==6 || species==7;
            if (crop || species==3 || species==8)
            {
                float2 tip=frac(uv*4);
                half growth=crop?1.-.28*_CitySeason.x-.09*_CitySeason.w:1;
                tip=(tip-float2(.5,0))/growth+float2(.5,0);
                half4 sprite=SeasonalSprite(tip,crop?2:(cell.x%2));
                sprite.a*=all(tip>=0) && all(tip<=1);
                if(crop && (survivor<.5 || species==7)) sprite.a*=1.-_CitySeason.w;
                return sprite;
            }
            paint.rgb=SeasonGrass(paint.rgb,frac(species*.31),0);
            bool woody=species==2 || species==10;
            if (woody) paint.rgb=lerp(paint.rgb,half3(.48,.64,.43)*dot(paint.rgb,half3(.27,.61,.12)),_CitySeason.w);
            paint.a*=1.-_CitySeason.w*(woody?.12:.72);
            return paint;
        }
        struct DepthInput
        {
            half4 color : COLOR;
            float4 positionOS : POSITION;
            half3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct DepthVaryings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; half survivor:TEXCOORD2; };
        half4 MaskedDepth(DepthVaryings input):SV_Target
        {
            clip(PlantPaint(input.uv,input.world,input.survivor).a-_Cutoff);
            return input.positionCS.z;
        }
        ENDHLSL
        Pass
        {
            Name "Painted diffuse"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma multi_compile_instancing
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            half _OldTownNightFactor;
            struct Vertex { UNITY_VERTEX_INPUT_INSTANCE_ID half4 color: COLOR; float4 positionOS: POSITION; half3 normalOS: NORMAL; float2 uv: TEXCOORD0; };
            struct Varyings { float4 positionCS: SV_POSITION; half ao: TEXCOORD3; half survivor:TEXCOORD4; float3 positionWS: TEXCOORD0; half3 normalWS: TEXCOORD1; float2 uv: TEXCOORD2; };
            Varyings Vert(Vertex v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o; VertexPositionInputs p=GetVertexPositionInputs(v.positionOS.xyz);
                o.survivor=v.color.g;o.ao=_PlantKind>=4?1:v.color.r; o.positionCS=p.positionCS; o.positionWS=p.positionWS;
                o.normalWS=TransformObjectToWorldNormal(v.normalOS); o.uv=TRANSFORM_TEX(v.uv,_BaseMap); return o;
            }
            half4 Frag(Varyings i): SV_Target
            {
                half4 paint=PlantPaint(i.uv,i.positionWS,i.survivor);
                clip(paint.a-_Cutoff);
                half3 n=normalize(i.normalWS);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half directional=smoothstep(-0.24h,0.84h,dot(n,sun.direction));
                if (_Cutoff>0) directional=.61h+.22h*directional;
                half sky=saturate(n.y*.5h+.5h);
                half3 ambient=half3(.96h,.98h,1.03h)*(_PaperFill-.085h+.095h*sky);
                half3 diffuse=(1.09h-_PaperFill)*sun.color*directional*lerp(.08h,1.h,sun.shadowAttenuation);
                half rim=1.h-saturate(dot(n,GetWorldSpaceNormalizeViewDir(i.positionWS)));
                half edge=1.h-.14h*smoothstep(.53h,.99h,rim);
                half3 lamps=0;
                #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
                if (_OldTownNightFactor > .001h)
                {
                    uint count=GetAdditionalLightsCount();
                    for (uint j=0;j<count;j++)
                    {
                        Light lamp=GetAdditionalLight(j,i.positionWS);
                        lamps+=lamp.color*lamp.distanceAttenuation*saturate(dot(n,lamp.direction))*.55h;
                    }
                }
                #endif
                AmbientOcclusionFactor contact=GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS));
                ambient*=lerp(1.h,contact.indirectAmbientOcclusion,.72h);
                diffuse*=contact.directAmbientOcclusion;
                return half4(paint.rgb*(_PlantKind==4?half3(1,1,1):_Pigment.rgb)*(ambient*lerp(1.h,.29h,_OldTownNightFactor)*i.ao+lamps*_OldTownNightFactor+diffuse*lerp(.72h,1.h,i.ao))*edge,1.h);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            ZWrite On
            HLSLPROGRAM
            #pragma multi_compile_instancing
            #pragma vertex ShadowVertex
            #pragma fragment MaskedDepth
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection;
            float3 _LightPosition;
            DepthVaryings ShadowVertex(DepthInput input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                DepthVaryings o;
                float3 world=TransformObjectToWorld(input.positionOS.xyz);
                half3 normal=TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDir=normalize(_LightPosition-world);
                #else
                    float3 lightDir=_LightDirection;
                #endif
                o.positionCS=TransformWorldToHClip(ApplyShadowBias(world,normal,lightDir));
                #if UNITY_REVERSED_Z
                    o.positionCS.z=min(o.positionCS.z,UNITY_NEAR_CLIP_VALUE);
                #else
                    o.positionCS.z=max(o.positionCS.z,UNITY_NEAR_CLIP_VALUE);
                #endif
                o.survivor=input.color.g;o.world=TransformObjectToWorld(input.positionOS.xyz);o.uv=TRANSFORM_TEX(input.uv,_BaseMap);
                return o;
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma multi_compile_instancing
            #pragma vertex DepthVertex
            #pragma fragment MaskedDepth
            DepthVaryings DepthVertex(DepthInput input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                DepthVaryings o;
                o.positionCS=TransformObjectToHClip(input.positionOS.xyz);
                o.survivor=input.color.g;o.world=TransformObjectToWorld(input.positionOS.xyz);o.uv=TRANSFORM_TEX(input.uv,_BaseMap);
                return o;
            }
            ENDHLSL
        }
    }
}
