Shader "Hidden/PCShop/Seasonal forest atlas"
{
    Properties { _MainTex("Forest pigment",2D)="white"{} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "CitySeasons.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            struct Input {float4 position:POSITION;float2 uv:TEXCOORD0;};
            struct Pixel {float4 position:SV_POSITION;float2 uv:TEXCOORD0;};
            Pixel Vert(Input v)
            {
                Pixel o;o.position=TransformObjectToHClip(v.position.xyz);o.uv=v.uv;return o;
            }
            half4 Frag(Pixel i):SV_Target
            {
                float2 grid=i.uv*float2(4,2);
                int tile=(int)floor(grid.x)+4*(int)floor(grid.y);
                float2 uv=frac(grid);
                half4 paint=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv);
                if(uv.y<=.097) return paint;
                const half cultivars[8]={.149,.369,.392,.47,.545,.94,.376,.76};
                half cultivar=cultivars[tile];
                return SeasonCrown(paint,cultivar,1-step(.025,abs(cultivar-.38)),CrownBoughUV(uv));
            }
            ENDHLSL
        }
    }
}