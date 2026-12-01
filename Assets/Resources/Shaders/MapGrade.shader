Shader "Hidden/PCShopSell/MapGrade"
{
    Properties
    {
        _MainTex ("Map capture", 2D) = "white" {}
        _MapSoftLuma ("Soft luminance", 2D) = "black" {}
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
        #include "UnityCG.cginc"

        sampler2D _MainTex, _MapSoftLuma;
        float4 _MainTex_TexelSize;

        float3 ToDisplay(float3 rgb)
        {
            #if defined(UNITY_COLORSPACE_GAMMA)
            return rgb;
            #else
            return LinearToGammaSpace(rgb);
            #endif
        }

        float LuminanceAt(float2 uv)
        {
            float3 rgb = ToDisplay(tex2D(_MainTex, uv).rgb);
            return dot(rgb, float3(.2126, .7152, .0722));
        }

        float4 BlurHorizontal(v2f_img input) : SV_Target
        {
            float2 offset = float2(abs(_MainTex_TexelSize.x) * 3, 0);
            float luma = LuminanceAt(input.uv) * .28;
            luma += (LuminanceAt(input.uv - offset) + LuminanceAt(input.uv + offset)) * .24;
            luma += (LuminanceAt(input.uv - 2 * offset) + LuminanceAt(input.uv + 2 * offset)) * .12;
            return float4(luma, luma, luma, 1);
        }

        float4 BlurVertical(v2f_img input) : SV_Target
        {
            float2 offset = float2(0, abs(_MainTex_TexelSize.y) * 1.5);
            float luma = tex2D(_MainTex, input.uv).r * .28;
            luma += (tex2D(_MainTex, input.uv - offset).r + tex2D(_MainTex, input.uv + offset).r) * .24;
            luma += (tex2D(_MainTex, input.uv - 2 * offset).r + tex2D(_MainTex, input.uv + 2 * offset).r) * .12;
            return float4(luma, luma, luma, 1);
        }

        float3 ToHsl(float3 rgb)
        {
            float hi = max(max(rgb.r, rgb.g), rgb.b);
            float lo = min(min(rgb.r, rgb.g), rgb.b);
            float chroma = hi - lo;
            float light = (hi + lo) * .5;
            float3 difference = (rgb.gbr - rgb.brg) / max(chroma, .00001);
            float hue = hi == rgb.r ? difference.r : hi == rgb.g ? 2 + difference.g : 4 + difference.b;
            float saturation = chroma / max(1 - abs(2 * light - 1), .00001);
            return float3(frac(hue / 6), saturation, light);
        }

        float3 ToRgb(float3 hsl)
        {
            float3 hue = saturate(abs(frac(hsl.x + float3(0, 2.0 / 3, 1.0 / 3)) * 6 - 3) - 1);
            return hsl.z + (hue - .5) * hsl.y * (1 - abs(2 * hsl.z - 1));
        }

        float4 Grade(v2f_img input) : SV_Target
        {
            float3 rgb = ToDisplay(tex2D(_MainTex, input.uv).rgb);
            float3 hsl = ToHsl(rgb);
            float hueDegrees = hsl.x * 360;
            float yellow = smoothstep(35, 60, hueDegrees) * (1 - smoothstep(100, 125, hueDegrees));
            hsl.x += yellow * (17.0 / 360);
            hsl.y *= 1 - yellow * .22;

            float light = hsl.z;
            light += (pow(light, .80) - light) * (1 - .9 * smoothstep(.25, .62, light));
            float neutral = 1 - smoothstep(.10, .26, hsl.y);
            light += neutral * smoothstep(.06, .25, light) * (1 - smoothstep(.55, .80, light)) * .14;
            float detail = dot(rgb, float3(.2126, .7152, .0722)) - tex2D(_MapSoftLuma, input.uv).r;
            hsl.z = saturate(light + clamp(detail, -.15, .15) * .42);

            rgb = saturate(ToRgb(hsl) * float3(.975, 1, 1.045));
            #if !defined(UNITY_COLORSPACE_GAMMA)
            rgb = GammaToLinearSpace(rgb);
            #endif
            return float4(rgb, 1);
        }
        ENDCG

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment BlurHorizontal
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment BlurVertical
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Grade
            ENDCG
        }
    }
    Fallback Off
}
