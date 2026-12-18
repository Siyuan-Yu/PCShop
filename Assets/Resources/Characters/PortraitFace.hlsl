#ifndef PCSHOP_PORTRAIT_FACE_INCLUDED
#define PCSHOP_PORTRAIT_FACE_INCLUDED

// 坐标单位为雕刻空间的毫米。线条沿蒙皮前的脸部曲面绘制，避免叠层的视差和闪烁。
float Brush(float d, float radius, float aa)
{
    return 1.0 - smoothstep(radius-aa, radius+aa, abs(d));
}

half3 PortraitFace(half3 skin, float3 pos, half3 faceNormal, float singer, float clock)
{
    float2 p = pos.xy*1000.0;
    float x = abs(p.x);
    float y = p.y;
    float px = clamp(max(fwidth(p.x), fwidth(p.y)), .18, 18.0);
    float aa = .63*px;
    float fine = 1.0-smoothstep(1.6,7.0,px);
    float front = smoothstep(.004,.055,pos.z);
    // 颈部与头部共用肤色。沿下颌向两侧渐淡，留出靠近衣领的亮面。
    float neck = smoothstep(1102.0,1174.0,y-.30*x)
               * (1.0-smoothstep(1190.0,1210.0,y));
    skin *= lerp(half3(1,1,1),half3(.69,.50,.42),neck);
    if (front <= 0 || y<1200.0 || y>1450.0) return skin;

    half3 ink = half3(.034,.013,.014);
    half3 rose = half3(.72,.105,.074);
    half3 col = skin*half3(1.092,1.094,1.045);
    // 两颊向耳侧转暗，下颌往脖子收。明暗按头部自身朝向计算，随转头保持稳定。
    float side = 1.0-smoothstep(.22,.92,faceNormal.z);
    float under = 1.0-smoothstep(-.72,-.075,faceNormal.y);
    float midFace = SoftStroke(p.x,22)*SoftStroke(y-1281,31);
    float planes = saturate(side*.76 + under*.37)*(1.0-.65*midFace);
    col *= lerp(half3(1.035,1.025,1.01),half3(.81,.67,.61),planes);
    float cheeks = SoftStroke(x-59,22)*SoftStroke(y-1300,15);
    col *= lerp(half3(1,1,1),half3(1.04,.54,.57),cheeks*lerp(.37,.63,singer));
    float fringeY = lerp(1378.0,1360.0,singer);
    col *= 1.0-.158*SoftStroke(y-fringeY,24);
    col *= lerp(half3(1,1,1),half3(.91,.81,.73),smoothstep(.15,.87,-faceNormal.y)*(1.0-smoothstep(1220.0,1260.0,y)));

    // 眼形由上下睑围出。陈志衡较平直，温音上睑较圆、外眼角稍翘。
    float w = lerp(24.8,26.0,singer);
    float eyeY = lerp(1327.0,1318.5,singer);
    float center = lerp(41.4,42.5,singer);
    float u = (x-center)/w;
    float arch = pow(saturate(1.0-u*u),lerp(.62,.70,singer));
    float lift = u*lerp(3.2,3.4,singer);
    float lower = lift - arch*lerp(6.2,9.9,singer);
    float high = lift + arch*lerp(9.7,13.1,singer)*(1.0-.14*u);
    float v = y-eyeY;
    float cycle = lerp(4.65,3.92,singer);
    float phase = frac((clock+lerp(1.45,2.61,singer))/cycle)*cycle;
    float blink = smoothstep(.0,.074,phase)*(1.0-smoothstep(.096,.212,phase));
    float upper = lerp(high,lower+2.0*arch,blink);
    float wing = lerp(.18,.23,singer);
    float span = 1.0-smoothstep(1.0-aa/w,1.0+aa/w,abs(u));
    float shape = smoothstep(-aa,aa,min(v-lower,upper-v))*span*(1.0-blink);
    // 柔和的眼窝，睫毛在眼白上投下短阴影。
    col *= 1.0-.18*SoftStroke(v-high-2,8)*SoftStroke(u,.95);
    float rimShadow = smoothstep(upper-8,upper,v);
    half3 white = lerp(half3(.98,.856,.730),half3(.51,.31,.28),rimShadow*.67);

    float2 q = float2((x-center+.55)/lerp(11.2,13.15,singer),(v-1.5)/lerp(11.55,13.8,singer));
    float r = length(q);
    half3 iris = lerp(half3(.073,.026,.020),half3(.62,.238,.081),smoothstep(-.21,.76,-q.y));
    iris = lerp(iris,ink,smoothstep(.78,1.01,r));
    iris = lerp(iris,half3(.041,.014,.015),1.0-smoothstep(.34,.5,r));
    float glint = length(float2(q.x*sign(p.x)-.39,(q.y-.29)*1.16));
    iris += half3(.18,.072,.027)*SoftStroke(r-.63,.14)*smoothstep(.05,.67,-q.y);
    iris = lerp(iris,half3(1.43,1.23,1.0),Brush(glint,.14,aa*.075)*fine);
    iris += half3(.42,.21,.09)*Brush(length(q-float2(.50,-.36)),.10,.065)*fine;
    half3 eye = lerp(iris,white,smoothstep(.99-aa/13.0,.99+aa/13.0,r));
    col = lerp(col,eye,shape);

    float lineWeight = lerp(1.8,2.6,singer)*(.86+.26*smoothstep(-.45,.46,u))*saturate((u+1.08)*1.7)
                     * (1.0-smoothstep(.78,1.0+wing,u));
    float extension = smoothstep(.68,1.0+wing,u);
    float lid = upper + extension*(u-.68)*lerp(6.4,9.8,singer)*(1.0-blink);
    float taper = (1.0-smoothstep(1.0+wing-aa/w,1.0+wing+aa/w,u))*smoothstep(-1.07,-.88,u);
    float lash = Brush(v-lid,lineWeight+.21*min(px,4.0),aa)*taper;
    float crease = Brush(v-high-5.5,.61,aa)*span*arch*fine*(1.0-blink);
    col = lerp(col,ink,.32*crease);
    col = lerp(col,ink,lash);
    float flick = (u-.72)/.39;
    float stroke = saturate(1.0-flick*flick);
    float fin = Brush(v-lerp(high,lower,blink)-flick*6.1,1.48*stroke,aa)*stroke;
    float flick2 = (u-.87)/.32;
    float flare = saturate(1.0-flick2*flick2);
    float fin2 = Brush(v-high-4.6-flick2*8,1.35*flare,aa)*flare;
    col = lerp(col,ink,max(fin,fin2)*singer*fine*(1.0-blink));
    float lowerLash = Brush(v-lower,.89,aa)*span*smoothstep(.17,.94,u);
    col = lerp(col,ink,.81*lowerLash);
    float waterline = SoftStroke(v-lower+2.05,1.3)*arch*(1.0-blink);
    col += half3(.114,.059,.033)*fine*waterline;
    // 眉头、眉峰和眉梢分别收笔，保留鼻梁中央的亮面。
    float t = saturate((x-14.0)/58.0);
    float brow = eyeY+lerp(26.5,29.0,singer)+lerp(4.2,7.0,singer)*4*t*(1-t)+lerp(5.0,2.0,singer)*t+1.2*sign(p.x);
    float browW = lerp(3.45,2.4,singer)*pow(saturate(1.0-t),.53)*smoothstep(.0,.23,t);
    float browSpan = smoothstep(13.0,20.0,x)*(1.0-smoothstep(64.0,73.0,x));
    col = lerp(col,lerp(half3(.075,.031,.021),half3(.19,.061,.035),singer),Brush(y-brow,browW,aa)*browSpan);

    // 承接实模鼻梁的亮边和鼻尖下缘。嘴角与下唇分开画，避免一整条深色弧线。
    float ny = y-lerp(1287.0,1288.0,singer);
    float bridge = SoftStroke(p.x+2.0+.11*ny,2.05)*SoftStroke(ny-7,9);
    col += half3(.27,.174,.096)*bridge;
    float tip = SoftStroke(p.x-2-.19*ny,1.13)*SoftStroke(ny+1,4.7);
    col = lerp(col,half3(.27,.064,.041),.52*tip);
    col *= 1.0-.09*SoftStroke(x,6.8)*SoftStroke(ny+5,2.2);
    float s = p.x/lerp(24.7,23.9,singer);
    float archLip = saturate(1.0-s*s);
    float lipY = lerp(1255.5,1257.0,singer)+lerp(2.25,4.4,singer)*s*s - 1.38*s - .30*sin(4.5*s);
    float m = y-lipY;
    float mouth = 1.0-smoothstep(1.0-aa/24,1.0+aa/24,abs(s));
    col = lerp(col,rose,SoftStroke(m+1.4,5.1)*archLip*lerp(.55,.80,singer));
    float taperLip = (1.0-smoothstep(.67,1.0,abs(s)));
    float seam = Brush(m-.40*cos(s*5.6),lerp(.72+1.62*archLip,.68+.43*taperLip,singer)+.09*px,aa)*mouth;
    float parted = Brush(m-.12,1.08*archLip,aa)*(1.0-smoothstep(.32,.79,abs(s)));
    float dimple = length(float2(abs(s)-1.0,m/23.0));
    seam = max(seam,Brush(dimple,.041,aa/23)*fine);
    col = lerp(col,half3(.158,.034,.025),seam);
    col = lerp(col,half3(.94,.68,.52),parted*(1-singer)*fine*.64);
    col += half3(.34,.24,.16)*fine*SoftStroke(m+4.3,1.13)*SoftStroke(p.x+4,6);
    col *= 1.0-.092*SoftStroke(m+8,2.35)*SoftStroke(x,9);
    // 鼻翼两侧保留一点暖褐色，避免正面只看到一块亮斑。
    float nostril = SoftStroke(x-6.7,2.0)*SoftStroke(ny+5.7-.21*(x-6.7),1.18);
    col = lerp(col,half3(.33,.082,.031),nostril*fine*lerp(.43,.16,singer));
    float spot = Brush(length(p.xy-float2(-69.0,1305.0)),1.15,aa);
    col = lerp(col,ink,singer*fine*.74*spot);
    return lerp(skin,col,front);
}
#endif
