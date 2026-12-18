Shader "PCShop/Art1218"
{
 Properties { _Girl("温音",Float)=0 _Part("部件",Float)=0 }
 SubShader
 {
 Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
 Pass
 {
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #pragma target 3.5
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float _Girl, _Part;
 CBUFFER_END
 struct A {float4 p:POSITION;float3 n:NORMAL;float2 id:TEXCOORD0;float2 layer:TEXCOORD1;float3 rest:TEXCOORD2;float3 rn:TEXCOORD3;};
 struct V {float4 p:SV_POSITION;float3 w:TEXCOORD0;half3 n:TEXCOORD1;float2 id:TEXCOORD2;float3 o:TEXCOORD3;half4 rest:TEXCOORD4;float layer:TEXCOORD5;};
 V Vert(A a){
   V v;v.w=TransformObjectToWorld(a.p.xyz);v.n=TransformObjectToWorldNormal(a.n);
   float width=clamp(1.1/(abs(UNITY_MATRIX_P._m11)*_ScreenParams.y),.00098,.0022);
   if(_Part==1&&a.id.y==0)width*=1-smoothstep(.067,.091,a.rest.z);
   v.w+=v.n*(a.layer.x*width);v.p=TransformWorldToHClip(v.w);v.id=a.id;
   v.o=a.rest;v.rest=half4(a.rn/max(length(a.rn),1),saturate(length(a.rn)-2));v.layer=a.layer.x;return v;
 }
 float Band(float d,float w,float aa){return 1-smoothstep(w-aa,w+aa,abs(d));}
 float3 Face(float3 p,float3 n){
   float g=_Girl;
   float y=p.y,x=abs(p.x);
   float aa=clamp(.58*max(fwidth(p.y),fwidth(p.x)),.38,3.1);
   float3 skin=float3(1,.78,.59);
   float shade=max(1-smoothstep(.19,.26,n.z),1-smoothstep(-.74,-.55,n.y));
   skin*=lerp(float3(1,.99,.99),float3(.96,.812,.78),shade*.50);
   skin+=float3(.00,-.048,-.02)*exp2(-pow(abs((x-59)/23),2)-pow(abs((y-1299)/12),2));
   if(p.z<39)return lerp(float3(.93,.62,.46),skin,smoothstep(-10,34,p.z));
   float2 e=float2(x-41.2,y-lerp(1326.,1320.,g));
   float u=e.x/lerp(24.,25.7,g);
   float arc=pow(saturate(1-u*u),.65);
   float arch=lerp(14.0,15.1,g)*arc*(1-.19*u);
   float bottom=-lerp(10.3,11.2,g)*arc;
   float h=e.y-u*lerp(1.5,3.1,g);
   float mask=smoothstep(-aa,aa,min(min(h-bottom,arch-h),24.-abs(e.x)));
   float2 q=float2((e.x+1.+sign(p.x)*1.0)/lerp(13.4,14.3,g),(e.y-1.85)/15.1);
   float r=length(q);
   float3 ink=float3(.196,.105,.104);
   float3 eye=lerp(float3(.38,.17,.11),float3(.706,.374,.223),1-smoothstep(-.59,.17,q.y));
   eye=lerp(eye,ink,.97*max(1-smoothstep(.39,.445,r),smoothstep(.82,.98,r)));
   eye=lerp(eye,1,Band(length(q-float2(sign(p.x)*.36,.28)),.191,aa*.071));
   eye=lerp(eye,float3(1,.94,.856),smoothstep(.99-aa*.068,.99+aa*.068,r));
   skin=lerp(skin,eye,mask);
   float extension=smoothstep(.77,1.16,u)*g;
   float lid=lerp(arch,lerp(1.7,6.1,g)+(u-1.)*10,extension);
   float weight=lerp(2.47,2.71,g)*smoothstep(-1.06,-.70,u)*(1-smoothstep(.84,lerp(1.02,1.18,g),u));
   skin=lerp(skin,ink,Band(h-lid,weight+.13*aa,aa)*smoothstep(.0,.51,weight));
   float t=(x-15)/53.;
   float brow=lerp(1353.,1349.,g)+6.9*saturate(4*t*(1-t))+3*t;
   float thickness=lerp(4.0,2.6,g)*smoothstep(0,.13,t)*(1-smoothstep(.52,1.03,t));
   skin=lerp(skin,float3(.28,.138,.105),Band(y-brow,thickness,aa)*smoothstep(0,.5,thickness));
   float dy=y-1288.;
   float tri=max(abs(p.x+.29*dy)-2.75+.18*dy,abs(dy)-4.7);
   skin=lerp(skin,float3(.93,.565,.36),1-smoothstep(-aa,aa,tri));
   float s=p.x/lerp(21.,19.,g);
   float mouth=y-lerp(1259.,1261.,g)-3.7*s*s+.88*s;
   skin=lerp(skin,float3(.765,.369,.222),Band(mouth,1.06+.13*aa,aa)*(1-smoothstep(.94,1.06,abs(s))));
   return skin;
 }
 half4 Frag(V v):SV_Target{
   int k=round(v.id.x),m=round(v.id.y);
   bool f=_Girl>.5;
   if(_Part==4)return half4(SRGBToLinear(half3(.818,.733,.640)),1);
   float3 normal=normalize(v.n);
   float lit=smoothstep(.14,.205,dot(normal,float3(-.42,.72,-.55)));
   float3 c=float3(.22,.16,.175),gold=float3(.98,.76,.45),cream=float3(1,.93,.82);
   float3 black=float3(.206,.155,.182);
   float3 shadow=float3(.78,.69,.70);
   if(_Part==1){
     if(m==0){
       c=Face(v.o*1000,normalize(v.rest.xyz));lit=1;
       float hairline=(f?1.371:1.39)-.022*smoothstep(.044,.073,abs(v.o.x))-.024*smoothstep(.078,.096,abs(v.o.x));
       if(v.o.y>hairline && v.o.z>0.012)c=f?float3(.452,.183,.128):float3(.31,.151,.107);
     }
     if(m==1||m==13){
       c=f?float3(.591,.285,.201):float3(.43,.234,.182);
       float p=v.rest.y+.24*v.rest.z;
       lit=smoothstep(-.06,.01,p);
       float h=v.o.y+.009*cos(floor(v.o.z*.5)*4.+v.o.x*3.2)+.01*v.rest.x;
       float glint=step(1.,v.o.z)*smoothstep(.29,.37,p)*smoothstep(1.409,1.418,h)*(1-smoothstep(1.444,1.456,h));
       c*=1+glint*.171;
       shadow=float3(.70,.656,.735);
     }
     if(m==15)c=cream;
     if(m==3)c=float3(.268,.147,.12);
   }else if(_Part==2){
     if(m==0){
       c=float3(1,.778,.595);
       lit= v.o.y>1.096 ? 1-smoothstep(1.158,1.163,v.o.y+.42*abs(v.o.x)) : lit;
       shadow=float3(.90,.725,.66);
     }
     if(m==5)c=f?float3(.725,.34,.29):float3(.689,.321,.198);
     if(m==6)c=f?black:float3(.52,.22,.134);
     if(m==10)c=float3(.194,.165,.20);
     if(m==11)c=gold;
     if(m==15)c=cream;
     if(f&&(k==3||v.o.y>1.085&&m==5&&abs(v.o.x)<.085))c=black;
     if(m==0&&v.o.y<.7)lit=.53+.47*lit;
     if(!f&&k==29)c=cream;
     if(f&&k==22)c=float3(.777,.176,.135);
   }else{
     if(m==7)c=f?float3(.348,.22,.202):float3(.265,.258,.334);
     if(m==8)c=f?float3(.256,.173,.157):float3(.55,.47,.44);
     if(m==9)c=f?float3(.251,.165,.138):float3(.921,.79,.68);
     if(m==15)c=cream;
     if(m==11)c=gold;
     if(f&&m==7)lit=smoothstep(.42,.47,cos(atan2(v.o.x,v.o.z)*10.+2.4))*.7+.3;
   }
   if(v.layer>.5){
      if(_Part==1&&m==0)clip(.12-dot(normal,SafeNormalize(GetWorldSpaceViewDir(v.w))));
      c=c*float3(.50,.37,.39)+float3(.104,.063,.049);
   }else{
      c*=lerp(shadow,1.,lit);
      c*=1-.27*v.rest.w;
   }
   return half4(SRGBToLinear(saturate(c)),1);
 }
 ENDHLSL
 }
 }
}