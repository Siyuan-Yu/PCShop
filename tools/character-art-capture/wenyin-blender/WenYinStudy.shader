Shader "PCShop/WenYinStudy"
{
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
  Pass
  {
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
   struct A{float4 v:POSITION;float3 n:NORMAL;float4 lit:COLOR;float4 shade:TEXCOORD0;float3 p:TEXCOORD1;};
   struct V{float4 v:SV_POSITION;half3 n:TEXCOORD0;float3 p:TEXCOORD1;half3 lit:TEXCOORD2;half4 shade:TEXCOORD3;float3 w:TEXCOORD4;};
   V Vert(A a){
    V o;o.w=TransformObjectToWorld(a.v.xyz);o.v=TransformWorldToHClip(o.w);
    o.n=TransformObjectToWorldNormal(a.n);o.p=a.p;
    o.lit=a.lit.rgb;o.shade=a.shade;return o;
   }
   float bell(float a){return exp2(-a*a);}
   half4 Frag(V v):SV_Target{
    half3 n=normalize(v.n);
    if(v.shade.w>3.5) return half4(SRGBToLinear(half3(.83,.752,.676)),1);
    float3 p=v.p*820.;float y=1368.-p.y;
    float x=abs(p.x);
    float facing=saturate(dot(n,SafeNormalize(GetWorldSpaceViewDir(v.w))));
    float d=dot(n,normalize(half3(-.4,.66,-.64)));
    float mode=round(v.shade.w);
    float u=smoothstep(.11,.19,d);
    float3 c=lerp(v.shade.rgb,v.lit,saturate(.12+.77*u+.11*d));
    if(mode==1){
      float shadow=(1-smoothstep(-.34,-.20,d))*.32+.10*(1-facing);
      c=lerp(v.lit,v.shade.rgb,shadow);
      c+=half3(.008,-.081,-.046)*bell((x-46)/22)*bell((y-282)/14);
      c*=1.-.065*bell((y-233)/17);
    }
    else if(mode==2)c=v.lit;
    else if(mode==3){
      float q=y+14.*n.y+7.*cos(p.x*.108)+3.5*sin(p.x*.187);
      float mark=smoothstep(151.,159.,q)*(1.-smoothstep(172.,176.,q)) * smoothstep(.58,.8,d);
      c=lerp(v.shade.rgb,v.lit,.67*smoothstep(.22,.31,d)+.22*saturate(d+.18)+.105);
      c+=half3(.097,.053,.032)*mark;
    }
    else{
      if(y>321&&y<390&&x<34)c*=lerp(float3(1,1,1),float3(.87,.69,.61),1.-smoothstep(353.,363.,y-.36*x));
      c+=.027*smoothstep(.64,.90,d);
      if(y>611 && y<900 && v.lit.r>.33 && v.lit.r<.43){
          float a=atan2(p.x,p.z*1.4);
          float pleat=smoothstep(.15,.35,cos(16.*a+.63));
          c=lerp(v.shade.rgb,v.lit,.38+.25*u+.34*pleat);
      }
      if(y>700. && y<847. && v.lit.r>.91)c=lerp(v.lit*float3(.992,.91,.875),v.lit,.5*u+.5*facing);
      if(y>1255. && v.lit.r<.31 && v.lit.r>.26)c+=.06*smoothstep(.29,.58,d);
    }
    if(mode!=2)c*=1.-.30*(1.-smoothstep(.07,.235,facing));
    return half4(SRGBToLinear(saturate(c)),1);
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
  UsePass "Universal Render Pipeline/Lit/DepthOnly"
 }
}