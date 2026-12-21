Shader "PCShop/PlayerPainted"
{
 Properties
 {
  _BaseColor ("底色", Color) = (1,1,1,1)
  _Smoothness ("兼容服装参数", Float) = 0
  _Grain ("细颗粒", Float) = 0.009
  _SurfaceKind ("表面种类", Float) = 0
  _FaceStyle ("眉形、眼形、眨眼相位", Vector) = (0,0,0,0)
  [PerRendererData] _Hairline ("刘海高度", 2D) = "white" {}
 }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
  Pass
  {
   Name "Painted"
   Tags { "LightMode"="UniversalForward" }
   HLSLPROGRAM
   #pragma target 3.0
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_local_fragment _ PORTRAIT_FACE TOWN_FACE
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #pragma multi_compile _ _ADDITIONAL_LIGHTS
   #pragma multi_compile_fog
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   CBUFFER_START(UnityPerMaterial)
   half4 _BaseColor;
   float4 _FaceStyle;
   half _Smoothness, _Grain, _SurfaceKind;
   CBUFFER_END
   struct A { float4 p:POSITION; float3 n:NORMAL; float2 layer:TEXCOORD1; float3 rest:TEXCOORD2; float3 restN:TEXCOORD3; };
   struct V { float4 p:SV_POSITION; float3 w:TEXCOORD0; half3 n:TEXCOORD1; float3 o:TEXCOORD2; half fog:TEXCOORD3; half2 layer:TEXCOORD4; half4 restN:TEXCOORD5; };
   V Vert(A a)
   {
    V v;v.w=TransformObjectToWorld(a.p.xyz);v.n=TransformObjectToWorldNormal(a.n);
    float pixelWorld=2*TransformWorldToHClip(v.w).w/max(abs(UNITY_MATRIX_P._m11)*_ScreenParams.y,1);
    float width=max(.0065,min(.018,pixelWorld*.7));
    half restLength=length(a.restN);
    if(restLength>1.9h)width=clamp(pixelWorld*.55,.0019,.012);
    // 鼻尖和眼窝的薄处收起轮廓壳，保留下颌和侧脸外缘。
    if((a.layer.y<-.5 && (_SurfaceKind==1 || _SurfaceKind==12)) || _SurfaceKind==16 || _SurfaceKind==18)
     width*=1.0-smoothstep(.057,.079,a.rest.z)*smoothstep(1.265,1.299,a.rest.y)
                 *(1.0-smoothstep(.043,.08,abs(a.rest.x)));
    // 额发边缘紧贴额头。收窄这里的反面壳，避免发际线下方再露出一条悬空的黑线。
    if(_SurfaceKind==2 && a.layer.y<.5h)
    {
     width*=1-.93*smoothstep(.025,.063,a.rest.z)*smoothstep(1.329,1.381,a.rest.y)
              *(1-smoothstep(1.417,1.465,a.rest.y));
     width*=1-.55*(1-smoothstep(-.070,-.035,a.rest.z))*(1-smoothstep(1.315,1.390,a.rest.y))
              *smoothstep(1.215,1.266,a.rest.y);
    }
    v.w+=v.n*(a.layer.x*width);v.p=TransformWorldToHClip(v.w);
    v.layer=a.layer;
    if(restLength>1.9h)v.layer.x=a.layer.x>.5 ? 2 : -1;
    v.o=a.rest;// 旧模型的静态法线长度约为 1。新版把局部遮蔽编码为 2 + 遮蔽量，蒙皮法线不受影响。
    v.restN=half4(a.restN/max(1.0h,restLength),saturate(3.0h-restLength));v.fog=ComputeFogFactor(v.p.z);return v;
   }
   half SoftStroke(float distance,float radius){return exp2(-distance*distance/max(radius*radius,.000001));}
   #if defined(PORTRAIT_FACE)
   #include "PortraitFace.hlsl"
   #elif defined(TOWN_FACE)
   #include "TownFace.hlsl"
   #endif
   half GarmentPigment(float3 p,half3 n)
   {
    half front=smoothstep(.12h,.65h,n.z),amount=0;
    float y=p.y,x=abs(p.x);
    if(_SurfaceKind==5)
    {
     // 翻领下方、门襟和袖内的大色块，取自衣物静止坐标，动作时不会滑动。
     half inner=SoftStroke(x-.047,.012)*smoothstep(.78,.9,y)*(1-smoothstep(1.12,1.20,y));
     half arm=SoftStroke(x-(.185+.11*(1.0-y)),.019)*smoothstep(.77,.90,y)*(1-smoothstep(1.08,1.17,y));
     amount=front*(inner*.17+arm*.16);
    }
    else if(_SurfaceKind==6)
    {
     amount=front*.08*SoftStroke(x-.165,.026)*smoothstep(.83,1.1,y);
     amount+=smoothstep(.20,.22,x)*SoftStroke(y-.705,.003)*.19;
    }
    else if(_SurfaceKind==7)
    {
     float edge=x/lerp(.175,.105,smoothstep(.82,1.03,y));
     amount=front*(pow(saturate(edge),4)*.15+SoftStroke(x-.074,.022)*(1-smoothstep(.71,.83,y))*.08);
    }
    else if(_SurfaceKind==8)
    {
     half tuck=SoftStroke(x-(.119-.36*(y-.82)),.009)*SoftStroke(y-.84,.063);
     half edge=SoftStroke(x-.129,.025)*smoothstep(.78,.94,y)*(1-smoothstep(1.05,1.15,y));
     amount=front*(tuck*.24+edge*.12);
    }
    else if(_SurfaceKind==9)
    {
     half fold=pow(saturate(.5+.5*cos(atan2(p.x,p.z)*10)),7);
     amount=fold*.21*smoothstep(.43,.50,y)*(1-smoothstep(.76,.80,y));
    }
    else if(_SurfaceKind==10)
    {
     amount=front*.12*SoftStroke(x-.044,.017)*(1-smoothstep(.67,.77,y));
    }
    return 1-amount;
   }
   half4 Frag(V v):SV_Target
   {
    half3 n=normalize(v.n),view=SafeNormalize(GetWorldSpaceViewDir(v.w));
    Light key=GetMainLight(TransformWorldToShadowCoord(v.w+n*.012));
    if(v.layer.x>.5h)
    {
     #if defined(PORTRAIT_FACE)
     // 凸起的颧骨在轮廓壳上可能有局部折返，剔除仍朝向相机的内侧碎片。
     if(v.o.y>1.19)clip(.14h-dot(n,view));
     #endif
     half light=saturate(max(key.color.r,max(key.color.g,key.color.b)));
     half3 ink=v.layer.x>1.5h ? _BaseColor.rgb*half3(.23,.15,.18)+half3(.032,.012,.015) : half3(.0467h,.0232h,.0176h);
     return half4(MixFog(ink*lerp(.35h,1.0h,light),v.fog),1);
    }
    half ndl=dot(n,key.direction);
    half band=smoothstep(.20h,.63h,ndl);
    half3 base=_BaseColor.rgb;
    if(_SurfaceKind==13)
    {
     // 小花纹沿衣服静止坐标随骨骼运动；保持大色块可读，远处自动淡出。
     float2 q=v.o.xy*26;float2 cell=floor(q);float2 flower=frac(q+float2(fmod(cell.y,2)*.5,0))-.5;
     half petal=1-smoothstep(.13,.20,length(flower)*(1+.24*cos(atan2(flower.y,flower.x)*5)));
     half leaf=1-smoothstep(.07,.12,length((flower-float2(.18,-.16))*float2(.7,1.7)));
     half fade=1-saturate(max(length(ddx(q)),length(ddy(q)))*1.8);
     base=lerp(base,base*half3(1.05,.60,.63),petal*fade*.55);
     base=lerp(base,base*half3(.55,.82,.55),leaf*fade*.45);
    }
    if(_SurfaceKind==14)
    {
     float2 q=frac(v.o.xy*float2(13,18))-.5;
     half diamond=1-smoothstep(.30,.34,abs(q.x)+abs(q.y));
     base*=lerp(1,.64,diamond*.65);
    }
    if(_SurfaceKind==15)
    {
     // 针织麻花沿衣片纵向延伸，远镜头去除细纹。
     float2 q=v.o.xy*float2(18,27);
     float col=frac(q.x)-.5;
     float cable=cos(q.y*3.14159)*.20;
     half ridge=SoftStroke(abs(col)-abs(cable),.078);
     half fade=1-smoothstep(.12,.62,max(fwidth(q.x),fwidth(q.y)));
     base*=1+fade*(ridge*.055-SoftStroke(abs(col)-.39,.07)*.070);
    }
    if(_SurfaceKind==11 && v.layer.y>.5h)
    {
     float2 q=float2(abs(v.o.x)-.131,v.o.y-1.407);
     half pinch=SoftStroke(q.y-.31*q.x,.008)*SoftStroke(q.x,.039);
     half fold=SoftStroke(q.y+.22*q.x-.014,.004)*SoftStroke(q.x,.035);
     base=half3(.042,.030,.046)*(1-.54*pinch+.68*fold+.31*v.restN.y);
    }
    if(_SurfaceKind==11 && v.layer.y<-.5h)
    {
     half glint=SoftStroke(abs(v.o.x)-.069+.45*(v.o.y-1.37),.004)*saturate(v.restN.z);
     base=lerp(half3(.063,.026,.022),half3(.186,.079,.046),saturate(v.restN.y+.2));
     base+=half3(.315,.208,.118)*glint;
    }
    if(v.layer.y>1.5h)base=half3(.0409h,.0296h,.0232h);
    #if defined(PORTRAIT_FACE)
    base=PortraitFace(base,v.o,normalize(v.restN.xyz),_SurfaceKind==18 ? 1.0 : 0.0,_Time.y);
    #elif defined(TOWN_FACE)
    if(v.layer.y<-.5h)
    {
     if(v.o.z>.037)base=TownFace(base,v.o,_FaceStyle,_Time.y,v.layer.y);
     half ear=smoothstep(.104,.121,abs(v.o.x))*SoftStroke(v.o.y-1.335,.021);
     half inside=SoftStroke(v.o.z-.013,.009)*SoftStroke(v.o.y-1.337,.013);
     base*=1-half3(.034,.234,.202)*ear*(.84+.96*inside);
    }
    #endif
    if(_SurfaceKind==17)
    {
     // 发片绘画坐标按横截面、原高度、发束编号和弧长排布。发帽保留静止位置。
     float strand=step(1.0,v.o.z);
     float seed=floor(v.o.z*.5);
     float t=v.o.z-2.0*seed;
     float u=v.o.x+.10*sin(t*6.0+seed*2.3);
     half detail=strand*(1.0-smoothstep(.06,.43,fwidth(u)));
     half ridge=1.0-smoothstep(.68,1.0,abs(v.o.x));
     half plane=smoothstep(-.12,.15,v.restN.y+.11*sin(seed*4.1));
     half lit=lerp(.60,1.32,plane)*lerp(1.0,.72+.35*ridge,strand);
     float stroke=u*(2.4+sin(seed)) + .43*sin(4.0*u+seed+t*2.7)+seed;
     half hairline=SoftStroke(frac(stroke)-.5,.068)*smoothstep(.14,.68,t);
     half brush=SoftStroke(u-.2*sin(seed*3.0),.37)*smoothstep(.0,.20,t)*(1.0-smoothstep(.71,1.0,t));
     lit*=1.0+detail*(brush*.27-hairline*.21+.09*sin(stroke*3.07));
     float h=v.o.y-1.419+.011*sin(seed+u*3.2)+.03*(1.0-v.restN.z);
     half glow=SoftStroke(h,.019)+.53*SoftStroke(h+.023,.004);
     base*=lerp(half3(.83,.72,.79),half3(1.17,1.07,.96),plane)*lit;
     base+=half3(.084,.035,.015)*glow*detail*ridge*(.26+.53*plane+.32*sin(stroke*6.4));
    }
    if(_SurfaceKind==2 && v.layer.y<.5h)
    {
     // 所有发型共用温音的柔和反光。明暗跟随发面，保留帽檐的纯色。
     half crown=smoothstep(-.55,.74,v.restN.y);
     half soft=SoftStroke(v.o.y-1.43+.024*(1-v.restN.z),.027);
     base*=lerp(half3(.83,.83,.92),half3(1.10,1.13,1.12),crown);
     base+=half3(.052,.030,.019)*soft*saturate(v.restN.z+.18);
     base+=half3(.018,.010,.008)*SoftStroke(v.o.y-1.218,.057)*saturate(v.restN.z);
    }
    bool skin=_SurfaceKind==1 || _SurfaceKind==12 || _SurfaceKind==16 || _SurfaceKind==18;
    half3 shadowTone=_SurfaceKind==12 ? half3(.98h,.95h,.92h) : skin ? half3(.86h,.78h,.73h) : half3(.62h,.62h,.69h);
    half3 pigment=lerp(base*shadowTone,base,band);
    pigment=lerp(pigment,base*1.10h,smoothstep(.55h,.85h,ndl)*.55h);
    half daylight=saturate(max(key.color.r,max(key.color.g,key.color.b)));
    half3 ambient=max(SampleSH(n),half3(.025h,.026h,.032h));
    half3 illumination=lerp(ambient*.75h,lerp(half3(1,1,1),min(key.color,1.15h),.28h),daylight);
    half3 color=pigment*illumination*lerp(.80h,1.0h,key.shadowAttenuation);
    color*=GarmentPigment(v.o,normalize(v.restN.xyz));
    color*=lerp(half3(.18h,.10h,.08h),half3(1,1,1),v.restN.w);
    half facingShape=saturate(dot(n,view));
    color*=1-smoothstep(.05h,.95h,1-facingShape)*(skin ? .07h : .12h);
    half broad=sin(v.o.x*27+sin(v.o.y*13))*sin(v.o.y*19+v.o.z*23);
    color*=1+broad*(skin ? .012h : .028h);
    if(_SurfaceKind==4)color*=lerp(.86h,1.06h,smoothstep(.018h,.11h,v.o.y));
    if(v.layer.x<-.5h && !skin && _SurfaceKind!=17)
    {
     float x=abs(v.o.x),y=v.o.y,z=v.o.z;
     float rnd=sin(41.0*v.o.x+13*y);
     half depth=smoothstep(-.76,.73,v.restN.y);
     half volume=1.0-smoothstep(.28,.86,abs(v.restN.x));
     half rim=1.0-smoothstep(.02,.32,dot(n,view));
     color*=lerp(.67,1.18,depth)*lerp(.82,1.09,volume);
     color+=base*half3(.42,.30,.19)*rim;
     // 肘部、腰线和接近鞋口的暗褶，依附于布片静止坐标。
     float sleeve=smoothstep(.137,.196,x)*smoothstep(.63,.72,y)*(1.0-smoothstep(.93,1.04,y));
     float fold=y-.848+.38*(x-.214)+.14*z+.009*rnd;
     float shade=SoftStroke(fold,.010)+.8*SoftStroke(fold+.041-.43*z,.007);
     color*=1.0+sleeve*(.19*SoftStroke(fold+.015,.013)-.32*shade);
     if(_SurfaceKind==5 || _SurfaceKind==8)
     {
      float tuck=y-.762-.038*sin(14*x+.15*rnd);
      float waist=1.0-smoothstep(.13,.168,x);
      color*=1.0+waist*(.11*SoftStroke(tuck+.012,.012)-.28*SoftStroke(tuck,.007)
                    -.18*SoftStroke(tuck-.025+.23*x,.009));
     }
     if(_SurfaceKind==10)
     {
      float crease=y-.343+.41*(x-.09)+.013*rnd;
      color*=1.0-.24*SoftStroke(crease,.017)+.13*SoftStroke(crease-.021,.016)
                -.26*SoftStroke(y-.168-.18*z,.008);
     }
     // 领口深色蕾丝，远镜头随像素覆盖范围淡出。
     if(_SurfaceKind==19)
     {
      float2 uv=v.o.xy*51;
      uv.x+=.5*floor(uv.y)+z*13.0;
      float2 cell=frac(uv)-.5;
      float d=length(cell);
      float detail=1.0-smoothstep(.15,.65,fwidth(v.o.x)*51.0);
      float rose=SoftStroke(d-.28-.07*cos(atan2(cell.y,cell.x)*5),.061);
      color+=half3(.052,.024,.018)*detail*(rose+.73*SoftStroke(d,.12))*smoothstep(.996,1.015,y)*daylight;
     }
     // 低对比度布面明暗。
     color*=1.0+.020*sin(131*v.o.x+16*y)*cos(199*y+z*51);
    }
    #if defined(_ADDITIONAL_LIGHTS)
    for(uint i=0u;i<min(GetAdditionalLightsCount(),4u);i++)
    {
     Light lamp=GetAdditionalLight(i,v.w);
     color+=base*lamp.color*min(lamp.distanceAttenuation,2.0h)*saturate(dot(n,lamp.direction)*.6h+.4h)*.40h;
    }
    #endif
    // 几何外轮廓另用背面壳；这里仅保留很淡的转折色，避免两道黑边。
    half facing=saturate(dot(n,view));
    half aa=max(fwidth(facing)*.8h,.018h);
    half inkCoverage=1-smoothstep(.17h-aa,.17h+aa,facing);
    half3 ink=min(color*.44h,half3(.024h,.015h,.011h)*max(daylight,.3h));
    color=lerp(color,ink,inkCoverage*.20h);
    float3 grain=v.o*180;
    half fade=1-saturate(max(length(ddx(grain)),length(ddy(grain)))*.4);
    color*=1+sin(grain.x)*sin(grain.y)*sin(grain.z)*_Grain*fade;
    return half4(MixFog(color,v.fog),1);
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
  UsePass "Universal Render Pipeline/Lit/DepthOnly"
 }
}
