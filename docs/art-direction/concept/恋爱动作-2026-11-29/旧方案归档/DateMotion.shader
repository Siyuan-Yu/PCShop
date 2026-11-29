Shader "PCShop/UI/DateMotion"
{
    Properties
    {
        [PerRendererData] _MainTex("Drawn poses", 2D) = "white" {}
        _Flow("Bidirectional motion", 2D) = "gray" {}
        _Color("Tint", Color) = (1,1,1,1)
        _StencilComp("Stencil Comparison", Float) = 8
        _Stencil("Stencil ID", Float) = 0
        _StencilOp("Stencil Operation", Float) = 0
        _StencilWriteMask("Stencil Write Mask", Float) = 255
        _StencilReadMask("Stencil Read Mask", Float) = 255
        _ColorMask("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip("Use Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            struct input { float4 vertex:POSITION; float4 color:COLOR; float2 uv:TEXCOORD0; };
            struct output { float4 vertex:SV_POSITION; fixed4 color:COLOR; float2 uv:TEXCOORD0; float4 world:TEXCOORD1; };
            sampler2D _MainTex, _Flow;
            float4 _FrameA, _FrameB, _FlowRect, _FlowScale, _ClipRect, _MainTex_TexelSize;
            fixed4 _Color;
            float _Blend;
            output vert(input v)
            {
                output o; o.world=v.vertex; o.vertex=UnityObjectToClipPos(v.vertex);
                o.uv=v.uv; o.color=v.color*_Color; return o;
            }
            fixed4 frag(output i):SV_Target
            {
                float2 uv=clamp(i.uv,.003,.997);
                float4 field=tex2D(_Flow,_FlowRect.xy+uv*_FlowRect.zw)*2-1;
                float2 a=clamp(uv-field.rg*_FlowScale.xy*_Blend,.003,.997);
                float2 b=clamp(uv-field.ba*_FlowScale.xy*(1-_Blend),.003,.997);
                fixed4 color=lerp(tex2D(_MainTex,_FrameA.xy+a*_FrameA.zw),tex2D(_MainTex,_FrameB.xy+b*_FrameB.zw),_Blend)*i.color;
                #ifdef UNITY_UI_CLIP_RECT
                color.a*=UnityGet2DClipping(i.world.xy,_ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a-.001);
                #endif
                return color;
            }
            ENDCG
        }
    }
}
