Shader "PCShop/WenYinSilk"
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
   struct A{float4 v:POSITION;float3 n:NORMAL;float4 lit:COLOR;float4 shade:TEXCOORD0;float3 p:TEXCOORD1;float2 flow:TEXCOORD2;};
   struct V{float4 v:SV_POSITION;float3 n:TEXCOORD0;float3 p:TEXCOORD1;float4 lit:TEXCOORD2;float4 shade:TEXCOORD3;float3 w:TEXCOORD4;float2 flow:TEXCOORD5;};
   V Vert(A a){
    V o;o.w=TransformObjectToWorld(a.v.xyz);o.v=TransformWorldToHClip(o.w);
    o.n=TransformObjectToWorldNormal(a.n);o.p=a.p;o.flow=a.flow;
    o.lit=a.lit;o.shade=a.shade;return o;
   }
   float bell(float a){return exp2(-a*a);}
   float spot(float2 v,float r){
      float a=length(v);
      float aa=max(.015,.55*fwidth(a));return 1.-smoothstep(r-aa,r+aa,a);
   }
   float3 eye(float x,float y,float3 lower,float3 upper){
      float2 p=float2((x-sign(x)*33.75+.34)/12.5,(y-261.05)/13.2);
      float radius=length(p);
      float3 c=lerp(upper,lower,smoothstep(-.5,.65,p.y));
      c+=float3(.135,.074,.025)*bell((radius-.674)*6.5)*smoothstep(.04,.5,p.y);
      c=lerp(c,float3(.22,.09,.078),smoothstep(.77,1.,radius));
      c=lerp(c,float3(.215,.103,.088),spot((p+float2(0,.15))*float2(1.2,1.),.49));
      c=lerp(c,upper,.52*(1.-smoothstep(-.62,-.18,p.y)));
      c+=float3(.088,.054,.028)*spot(p-float2(.34,.44),.13);
      c=lerp(c,float3(1.,.946,.875),spot(p+float2(.365,.335),.166));
      c=lerp(c,float3(1.,.84,.68),spot(p-float2(.5,.22),.069));
      return c;
   }
   float3 warmIris(float2 p,float3 lit,float3 shade){
      float r=length(p);
      float angle=atan2(p.y,p.x);
      float edge=smoothstep(.74,1.,r);
      float3 c=lerp(shade,lit,smoothstep(-.58,.65,p.y));
      float irisStreak=sin(21.*angle+.76*sin(angle*6.))*sin(31.*angle);
      float lower=bell((r-.69)*5.8)*smoothstep(-.3,.44,p.y);
      c+=float3(.116,.074,.038)*lower*(.86+.23*irisStreak);
      c=lerp(c,float3(.251,.12,.084),edge*.88);
      c=lerp(c,float3(.18,.082,.068),spot((p+float2(0,.1))*float2(1.16,1.),.48));
      c=lerp(c,shade,.56*(1.-smoothstep(-.42,-.08,p.y)));
      c+=float3(.063,.032,.021)*bell((p.y+.16)*13.)*bell((p.x-.32)*2.6);
      c+=float3(.116,.064,.025)*spot((p-float2(.27,.53))*float2(.78,1.4),.113);
      c=lerp(c,float3(1.,.958,.883),spot(p+float2(.32,.281),.146));
      c=lerp(c,float3(1.,.826,.647),spot(p-float2(.47,.18),.072));
      return c;
   }
   half4 Frag(V v):SV_Target{
    float3 n=normalize(v.n);
    float mode=round(v.shade.w);
    bool sculpted=mode==12;
    if(sculpted)mode=9;
    if(mode==4) return half4(SRGBToLinear(half3(.83,.752,.676)),1);
    float3 p=v.p*820.;float y=1368.-p.y;
    // 头部控制笼上移了 18 个造型单位。还原局部坐标供妆色与发丝使用。
    if(mode==1||mode==3||mode==5||mode==6||mode==9||mode==10||mode==11){y+=18.;p.x/=.978;}
    // 面部与眼部的妆色坐标随横向变形一同还原。
    if(mode==9||mode==10||mode==11){p.x-=v.flow.y;y-=v.flow.x;}
    float x=abs(p.x);
    float3 view=SafeNormalize(GetWorldSpaceViewDir(v.w));
    float facing=saturate(dot(n,view));
    float d=dot(n,normalize(float3(-.43,.68,-.65)));
    float3 lit=v.lit.rgb;
    float3 shade=v.shade.rgb;
    float ao=1.-v.lit.a;
    float wrap=saturate(.5+.5*d);
    float3 c=lerp(shade,lit,.14+.38*wrap+.33*smoothstep(-.16,.41,d)+.15*wrap*wrap);
    float rim=1.-smoothstep(.04,.29,facing);
    if(mode==1){
      float shadow=.22*(1.-smoothstep(-.49,.38,d))+.075*(1-facing);
      shadow+=ao*.96+.215*bell((y-239)/23);
      c=lerp(lit,shade,saturate(shadow));
      c+=float3(.006,-.105,-.056)*bell((x-47)/21)*bell((y-278)/13);
      c+=float3(.0,-.057,-.042)*bell((x-2)/11)*bell((y-283)/11);
      c+=float3(.0,-.085,-.065)*bell((x-34)/23)*bell((y-248)/9);
      c+=float3(.00,-.066,-.043)*bell(x/14)*bell((y-310)/5);
      c+=float3(.02,.028,.034)*bell(x/13)*bell((y-296)/9);
      c*=1.-.15*rim*float3(.8,1.4,1.6);
      c+=float3(.002,-.034,-.026)*bell((x-53.)/20.)*bell((y-251.)/23.);
    }
    else if(mode==9){
      float shadow=(.245*(1.-smoothstep(-.38,.42,d))+.08*(1.-facing))*(1.-.54*bell(x/11.)*bell((y-282.)/8.));
      shadow+=.79*ao+.19*bell((y-234.)/20.);
      float cheek=bell((x-47.)/23.)*bell((y-275.)/12.);
      float eyelid=bell((x-39.)/24.)*bell((y-251.)/8.8);
      float bridge=bell((p.x+4.)/4.)*bell((y-280.)/7.6);
      float blush=bell(x/10.)*bell((y-283.)/8.);
      c=lerp(lit,shade,saturate(shadow));
      c+=float3(.01,-.11,-.064)*cheek;
      c-=float3(.039,.114,.083)*eyelid;
      c-=float3(.004,.034,.021)*blush+float3(.011,.033,.023)*bridge;
      c+=float3(.029,.045,.036)*bell((p.x-1.8)/3.6)*bell((y-277.)/8.2);
      c+=float3(.006,-.071,-.042)*bell(x/14.5)*bell((y-307.)/5.4);
      c-=float3(.018,.037,.024)*bell(x/9.)*bell((y-313.)/2.7);
      c+=float3(.02,.025,.021)*bell(x/14)*bell((y-322)/6.);
      c*=1.-float3(.17,.26,.29)*rim;
      c-=float3(.03,.051,.034)*bell((x-50.)/16.)*bell((y-267.)/6.);
      if(sculpted){
        // 沿用模型的局部坐标，让鼻翼、笑肌和下颌底面的颜色随转头移动。
        float wing=bell((x-5.7)/3.4)*bell((y-286.3+.19*(x-5.7))/1.35);
        float underside=bell((y-287.)/3.3)*bell(x/10.6);
        float smile=bell((x-18.6)/5.3)*bell((y-303.4)/3.9);
        float jaw=smoothstep(.34,.92,-n.y)*smoothstep(296.,338.,y);
        float temple=bell((x-67.)/15.)*bell((y-248.)/33.);
        c-=float3(.042,.073,.063)*wing+float3(.007,.024,.018)*underside;
        c-=float3(.019,.045,.042)*smile+float3(.021,.059,.053)*temple;
        c-=float3(.017,.05,.038)*jaw;
        c+=float3(.013,.018,.013)*bell((x-42.)/20.)*bell((y-287.)/10.);
      }
    }
    else if(mode==10)c=warmIris(float2((-p.x+sign(p.x)*34.2+.28)/11.56,(y-259.98)/11.91),lit,shade);
    else if(mode==13)c=warmIris(v.flow,lit,shade);
    else if(mode==11){
       float q=(x-35.6)/21.4;
       float top=261.75-1.11*q-9.84*pow(saturate(1.-q*q),.76)*(1.+.08*q);
       float base=smoothstep(-.8,6.4,y-top);
       c=lerp(shade,lit,.12+.88*base-.33*smoothstep(.66,1.,abs(q)));
    }
    else if(mode==2)c=lit;
    else if(mode==3){
      // 解析发丝方向来自每一绺的控制笼，在转身时保持发丝和亮带的位置。
      float s=v.flow.x;
      float t=v.flow.y;
      float hasFlow=smoothstep(.01,.13,t);
      float shift=s+.03*sin(4*t+6*s)+.06*sin(1.1*t);
      float freqFade=1.-smoothstep(.017,.098,fwidth(shift));
      float streak=(.48*sin(25*shift+1.4*t)+.33*sin(47*shift-1.3*t)+.19*sin(87*shift-2.1*t))*freqFade*hasFlow;
      float wide=sin(shift*9.+t*1.42);
      float arc=saturate(1.-abs(s));
      float diffuse=saturate(.15+.60*wrap+.22*smoothstep(-.13,.74,d)+.105*arc-.102*abs(s)+.028*wide+.014*streak);
      float h=y+16.*n.y+5.*sin(5.*s+1.1*t)+2.5*streak;
      float shine=bell((h-172.)/11.)+.59*bell((h-278.)/19.)+.41*bell((h-414.)/22.);
      float edge=smoothstep(.65,1.,abs(s));
      float sheen=shine*(.7+.24*wide+.38*streak)*(.25+.75*saturate(d+.27))*hasFlow;
      c=lerp(shade,lit,diffuse)*float3(.96,.943,.91);
      float glaze=sin(shift*15.+.91*t+.31*wide)*.5+.5;
      c+=float3(.208,.139,.094)*(sheen*(.91+.18*glaze)+.18*pow(saturate(d),8.)+.051*streak);
      c*=1.-.093*bell((y-130.)/28.)*bell(x/19.);
      c*=1.-float3(.52,.60,.57)*ao;
      c*=1.-.083*edge-.28*rim;
      c+=float3(.135,.073,.035)*(1.-smoothstep(.01,.35,facing))*saturate(n.y*1.5)*saturate(1.-ao*2.);
    }
    else if(mode==5)c=eye(-p.x,y,lit,shade);
    else if(mode==6){
       float q=(x-35.)/21.;
       float top=262.9-1.85*q-12.6*pow(saturate(1.-q*q),.72)*(1.-.03*q);
       c=lerp(shade,lit,.16+.84*smoothstep(.51,7.5,y-top));
    }
    else if(mode==7){
       c=lerp(shade,lit,.19+.81*smoothstep(-.59,.53,d));
       c+=.24*pow(saturate(d),14.);
       c=lerp(c,lit,.3*rim);
       c*=1.-.25*ao;
    }
    else if(mode==8){
      float2 cloth=float2(p.x+.1*p.z+3.*sin(.16*y), y+.22*x+1.3*sin(.22*x));
      float2 g=frac(cloth/16.)-.5;
      float r=length(g);
      float angle=atan2(g.y,g.x);
      float sewing=bell((r-.249-.098*cos(angle*5.))*16.)+bell(r*9.)+.23*(1.+sin(angle*5.+.4));
      float fibre=.5+.5*sin(2.5*cloth.x)*cos(2.5*cloth.y);
      c=(c+float3(.122,.048,.029)*(sewing+.25*fibre))*(1.-.46*ao);
    }
    else{
      if(y>277&&y<385&&x<34&&lit.r>.9)c*=lerp(float3(1,1,1),float3(.92,.73,.65),1.-smoothstep(321.,350.,y+.22*x));
      if(y>611 && y<900 && lit.r>.33 && lit.r<.43){
          float a=atan2(p.x,p.z*1.4);
          float pleat=smoothstep(.15,.45,cos(16.*a+.63));
          c=lerp(shade,lit,.24+.40*wrap+.33*pleat);
      }
      c+=.066*pow(saturate(d),5.);
      if(y>1255. && lit.r<.31 && lit.r>.26)c+=.06*smoothstep(.29,.58,d);
      if(lit.r>.9 && y>705.)ao*=.4;
      if(lit.r>.55 && lit.r<.83 && y>362 && y<742 && lit.g<.42){
         float v=sin(.129*y-.033*x+.00057*(x-30.)*(x-30.));
         float folds=bell((y-577.)/29.)+bell((y-671.)/29.)+.54*bell((y-445.)/31.);
         c*=1.-.083*saturate(folds)*pow(saturate(.5+.5*v),3.);
      }
      c*=1.-float3(.4,.49,.38)*ao;
      c*=1.-.21*rim;
    }
    return half4(SRGBToLinear(saturate(c)),1);
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
  UsePass "Universal Render Pipeline/Lit/DepthOnly"
 }
}
