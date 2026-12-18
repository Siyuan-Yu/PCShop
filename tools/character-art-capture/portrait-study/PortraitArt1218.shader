Shader "PCShop/Art1218"
{
 Properties
 {
  _Art ("立绘", 2D) = "white" {}
  _BaseColor ("底色", Color) = (1,1,1,1)
  _Smoothness ("兼容服装参数", Float) = 0
  _Grain ("细颗粒", Float) = 0.009
  _SurfaceKind ("表面种类", Float) = 0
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
   #pragma multi_compile_local_fragment _ PORTRAIT_FACE
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #pragma multi_compile _ _ADDITIONAL_LIGHTS
   #pragma multi_compile_fog
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   CBUFFER_START(UnityPerMaterial)
   half4 _BaseColor;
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
    if(_SurfaceKind==16 || _SurfaceKind==18)
     width*=1.0-smoothstep(.071,.090,a.rest.z)*smoothstep(1.221,1.241,a.rest.y)
                 *(1.0-smoothstep(.043,.08,abs(a.rest.x)));
    v.w+=v.n*(a.layer.x*width);v.p=TransformWorldToHClip(v.w);
    v.layer=a.layer;
    if(restLength>1.9h)v.layer.x=a.layer.x>.5 ? 2 : -1;
    v.o=a.rest;// 旧模型的静态法线长度约为 1。新版把局部遮蔽编码为 2 + 遮蔽量，蒙皮法线不受影响。
    v.restN=half4(a.restN/max(1.0h,restLength),saturate(3.0h-restLength));v.fog=ComputeFogFactor(v.p.z);return v;
   }
   half SoftStroke(float distance,float radius){return exp2(-distance*distance/max(radius*radius,.000001));}
   #if defined(PORTRAIT_FACE)
   TEXTURE2D(_Art); SAMPLER(sampler_Art);
half3 pigmentAt(float2 pt) {
 return SAMPLE_TEXTURE2D_BIAS(_Art,sampler_Art,float2(pt.x/621.,1.-pt.y/828.),-.80).rgb;
}
float strokeField(float2 d, float2 start, float2 end){
 float2 fade=1.0-smoothstep(start,end,abs(d));
 return fade.x*fade.y;
}
half3 PortraitFace(half3 base, float3 pos, half3 norm, float girl, float clock){
 float2 p=pos.xy*1000.;
 float y=p.y,x=abs(p.x);
 float front=smoothstep(.021,.063,pos.z);
 float jaw=1.-smoothstep(1198.,1240.,y);
 float side=1.-smoothstep(.18,.82,norm.z);
 float under=1.-smoothstep(-.57,-.22,norm.y);
 float shade=saturate(.44*side+.20*under)*(1.-.67*SoftStroke(x,34.));
 half3 face=lerp(half3(1.09,.612,.38),half3(1.12,.651,.437),girl);
 face*=lerp(half3(1,1,1),half3(.79,.47,.38),shade);
 face*=lerp(half3(1,1,1),half3(1,.66,.63),SoftStroke(x-60,29)*SoftStroke(y-1298,14)*lerp(.65,1.,girl));
 face*=lerp(half3(1,1,1),half3(.84,.6,.49),smoothstep(1320.,1376.,y+.07*x));
 float2 e=float2(x-lerp(40.5,41.4,girl),y-lerp(1327.,1320.,girl));
 // 头部局部坐标展开在眼眶，以眼角、瞳心和上下睑匹配立绘。
 float r=step(p.x,0.);
 float2 t=float2(lerp(268.,396.,r),lerp(292.,273.,r));
 t=lerp(t,float2(lerp(251.,381.,r),lerp(318.,302.,r)),girl);
 float2 a=float2(e.x*(r*2.-1.) + (r-.5)*1.5,-e.y+.14+(r-.5)*lerp(-1.8,-2.2,girl));
 float2 art=t+float2(a.x*1.43,a.y*lerp(1.237,1.36,girl)-a.x*.19);
 half3 eye=pigmentAt(art);
 float2 rel=float2(e.x,e.y-lerp(.072,.093,girl)*e.x);
 float u=rel.x/lerp(24.7,26.,girl);
 float arc=pow(saturate(1.-u*u),.685);
 float top=lerp(11.0,13.05,girl)*arc*(1.-.22*u);
 float bot=-lerp(7.2,10.0,girl)*arc;
 float aa=clamp(fwidth(rel.y)*.7,.45,2.7);
 float uMask=1.-smoothstep(.98,1.03,abs(u));
 float coverage=smoothstep(-aa,aa,min(top-rel.y,rel.y-bot))*uMask;
 float browY=lerp(1361.,1349.,girl)+.10*e.x-.008*e.x*e.x+1.4*sign(p.x);
 float browT=saturate((e.x+24.)/52.);
 float width=lerp(3.7,2.35,girl)*pow(saturate(1.-browT),.46)*smoothstep(-24.,-16.,e.x);
 float brow=smoothstep(-24.,-21.,e.x)*(1.-smoothstep(25.,30.,e.x))*(1.-smoothstep(width-.63,width+.63,abs(y-browY)));
 face=lerp(face,lerp(half3(.07,.024,.017),half3(.17,.054,.033),girl),brow);
 face*=1.-.158*SoftStroke(rel.y-top-2.,5.)*SoftStroke(u,.83);
 face=lerp(face,eye,coverage);
 half3 ink=half3(.035,.014,.012);
 float end=smoothstep(.59,1.18,u);
 float lid=lerp(top,lerp(1.65,6.8,girl)+6.*(u-1.),end);
 float tail=(1.-smoothstep(.89,lerp(1.096,1.22,girl),u))*smoothstep(-1.04,-.52,u);
 float radius=lerp(1.20,2.40,girl)*tail*(1.+.36*u);
 float lash=1.-smoothstep(radius-aa,radius+aa,abs(rel.y-lid));
 face=lerp(face,ink,lash*smoothstep(.0,.13,tail));
 float creaseStroke=(1.-smoothstep(.29,.75+aa,abs(rel.y-top-5.6)))*arc;
 face=lerp(face,ink,.42*creaseStroke);
 float lower=(1.-smoothstep(.31,.56+aa,abs(rel.y-bot)))*uMask*smoothstep(.06,.66,u);
 face=lerp(face,ink,lower*.82);
 float wf=strokeField(e-float2(0,2.6),float2(25.,10.2),float2(31.,16.2));
 float tips=(1.-smoothstep(.05,.39,eye.r))*girl*smoothstep(1.,5.,rel.y)*wf*.67;
 face=lerp(face,eye,tips);
 for(int i=0;i<3;i++){
  float t=i*.175+.51;
  float v=rel.y-lerp(8.3,4.,(t-.51)*2.);
  float strand=1.-smoothstep(.5,1.03+aa,abs(e.x-t*26.-v*.63));
  face=lerp(face,ink,girl*strand*smoothstep(-1.,3.,v)*(1.-smoothstep(3.,7.,v))*.81);
 }
 float2 nose=float2(-p.x,y-1287.);
 float2 nz=lerp(float2(354.,354.),float2(324.,365.),girl)+float2(1.39*nose.x-.27*nose.y,-1.33*nose.y);
 half3 noseInk=pigmentAt(nz);face=lerp(face,noseInk,1.*strokeField(nose-float2(0,6),float2(5,12),float2(12,22))*(1.-smoothstep(.04,.34,noseInk.g)*smoothstep(.04,.28,.77-noseInk.g)));
 float2 d=float2(-p.x,y-lerp(1258.,1259.,girl)-lerp(2.95,1.05,girl)*pow(saturate(x/24.),2.));
 float2 s=lerp(float2(355.,398.),float2(332.,403.),girl)+float2(d.x*1.42-.23*d.y,-1.43*d.y-.15*d.x);
 half3 lip=pigmentAt(s);face=lerp(face,lip,strokeField(d,float2(25.,5.),float2(30.5,14.))*(1.-smoothstep(.08,.45,lip.g)*smoothstep(3.,8.,abs(d.y))));
 face*=1.-.62*girl*SoftStroke(p.x+67.,1.35)*SoftStroke(y-1306.,1.32);
 half3 neck=base*lerp(half3(.97,.91,.87),half3(.61,.37,.28),smoothstep(1149.,1166.,y+.48*x+.16*p.x));
 return lerp(lerp(base,neck,jaw),face,front*smoothstep(1200.,1217.,y));
}
   #endif
   half GarmentPigment(float3 p,half3 n)
   {
    half front=smoothstep(.12h,.65h,n.z),amount=0;
    float y=p.y,x=abs(p.x);
    if(_SurfaceKind==2 && x>.15 && y<1.40)
    {
     float center=lerp(.238,.255,smoothstep(.82,.88,y));
     center=lerp(center,.224,smoothstep(.88,.955,y));
     center=lerp(center,.214,smoothstep(.955,1.035,y));
     center=lerp(center,.225,smoothstep(1.035,1.110,y));
     center=lerp(center,.193,smoothstep(1.110,1.200,y));
     center=lerp(center,.183,smoothstep(1.200,1.285,y));
     center=lerp(center,.165,smoothstep(1.285,1.355,y));
     amount=front*(SoftStroke(x-center-.018,.014)*.16-SoftStroke(x-center+.012,.018)*.09);
    }
    else if(_SurfaceKind==5)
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
    half band=smoothstep(.26h,.49h,ndl);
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
    if(_SurfaceKind==11 && v.layer.y>.5h)base=half3(.0343h,.0296h,.0356h);
    if(v.layer.y>1.5h)base=half3(.0409h,.0296h,.0232h);
    #if defined(PORTRAIT_FACE)
    base=PortraitFace(base,v.o,normalize(v.restN.xyz),_SurfaceKind==18 ? 1.0 : 0.0,_Time.y);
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
    bool skin=_SurfaceKind==1 || _SurfaceKind==12 || _SurfaceKind==16 || _SurfaceKind==18;
    half3 shadowTone=_SurfaceKind==12 ? half3(.98h,.95h,.92h) : skin ? half3(.95h,.86h,.79h) : half3(.52h,.42h,.47h);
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
    color*=1+broad*(skin ? .012h : .048h);
    if(skin && v.o.y>1.108 && v.o.y<1.2){
      color*=lerp(lerp(half3(1.18,1.06,.93),half3(.77,.48,.36),smoothstep(1.147,1.175,v.o.y+abs(v.o.x)*.56)),half3(1,1,1),smoothstep(1.189,1.200,v.o.y));
    }
    if(skin && v.o.y<.652 && v.o.y>.551){
       float y=v.o.y, x=abs(v.o.x);
       float d=frac((x-.236+(y-.605)*.15)/.0124+.5)-.5;
       float joint=SoftStroke(d,.078)*(1.-smoothstep(.584,.609,y))*(1.-smoothstep(.013,.020,abs(x-.248)));
       color*=lerp(half3(1,1,1),half3(.62,.43,.29),joint);
    }
    if(!skin){
      float3 q=floor(v.o*890.);
      float grainA=frac(sin(dot(q,float3(32.87,19.145,6.32)))*4123.1)-.5;
      color*=1.+grainA*.124;
      color+=half3(.042,.014,.007)*smoothstep(.65,1.,1.-facingShape);
    }
    if(_SurfaceKind==17){
      float hairStroke=v.o.x+.037*cos(v.o.z*7.4+v.o.y*5.);
      float breaks=smoothstep(.45,1.,cos(v.o.z*9.4)*.5+.5);
      float lock=sin(hairStroke*44.+v.o.z*3.1)+.45*sin(hairStroke*69.);
      float detail=saturate(1.-fwidth(hairStroke)*10.)*step(1.,v.o.z);
      float trace=detail*max(0.,lock-.61)*(.24+.76*breaks);
      color=color*.84+half3(.011,.006,.005)+half3(.065,.025,.012)*trace;
      color*=.86+.28*smoothstep(.19,.24,facingShape);
    }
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
