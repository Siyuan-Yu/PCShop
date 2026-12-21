// 笔触固定在蒙皮前的脸面上。坐标用毫米，x 向眼尾，y 向上。
float PaperEdge(float edge,float feather)
{
    return 1.0-smoothstep(-feather,feather,edge);
}

float PaperBrow(float x,float y,int style,float aa)
{
    float width=23, rise=-4, arch=4.8, radius=3.3, lift=0, offset=0;
    if(style==1){width=22;rise=0;arch=.65;radius=3.05;lift=-1;}
    else if(style==2){width=14;rise=0;arch=.55;radius=3.3;lift=1;offset=-3;}
    else if(style==3){width=29;rise=-1;arch=1.55;radius=2.55;lift=-1;}
    else if(style==4){width=25;rise=1;arch=1;radius=5.6;lift=-2;}
    else if(style==5){width=25;rise=-2.4;arch=6.2;radius=2.05;lift=-1;}
    else if(style==6){width=22;rise=-1.2;arch=9.2;radius=3.3;lift=-2;}
    else if(style==7){width=22;rise=5;arch=3.6;radius=3.05;lift=-2;}
    else if(style==8){width=23;rise=8.8;arch=3.8;radius=3.7;lift=-3.8;}
    else if(style==9){width=25;rise=3;arch=8.6;radius=4.1;lift=-3;}
    else if(style==10){width=21;rise=-7.3;arch=2.5;radius=3.7;lift=0;}
    else if(style==11){width=15;rise=1.4;arch=1.6;radius=5.8;lift=-2;offset=-2;}
    float u=(x-47-offset)/width;
    float t=clamp(u,-1,1);
    float bend=style==9 ? min((t+1)*.77,(1-t)*1.43) : (1-t*t)*(1+.18*t);
    float dy=y-1384-lift-rise*t-arch*bend;
    float pressure=1.0-.64*smoothstep(.15,1.15,t)-.16*(1-smoothstep(-1,-.62,t));
    return PaperEdge(length(float2(max(abs(u)-1,0)*width,dy))-radius*pressure,aa);
}

TEXTURE2D(_Hairline);
SAMPLER(sampler_Hairline);

// 同一张脸上画出原来的闭口、开口与露齿笑。控制两端的笔压，侧看不再露出管状截面。
half3 TownSmile(half3 base,float x,float y,float aa,float detail,float expression)
{
    float tip=saturate(x/10);
    float nose=length(float2(max(x-10,0),y-1315-3.8*tip*tip));
    base=lerp(base,half3(.29,.086,.049),.76*PaperEdge(nose-lerp(1.9,.95,tip),aa));
    base+=half3(.14,.072,.035)*SoftStroke(x,4)*SoftStroke(y-1323,1.9)*detail;
    float u=saturate(x/26);
    if(expression > -2.5)
    {
        float rise=6.7*u*u;
        float stroke=length(float2(max(x-26,0),y-1285-rise));
        float smile=PaperEdge(stroke-lerp(2.42,1.4,u*u),aa);
        base*=1-half3(.036,.12,.1)*SoftStroke(y-1285-rise,5)*SoftStroke(x,24)*detail;
        return lerp(base,half3(.195,.052,.038),smile*.94);
    }
    bool grin=expression < -3.5;
    float width=grin ? 41 : 32;
    u=saturate(x/width);
    float top=1292+5*u*u;
    float bottom=lerp(1276,1297,u*u);
    float open=PaperEdge(max(x-width,max(y-top,bottom-y)),aa);
    half3 mouth=half3(.117,.036,.029);
    float tongue=PaperEdge(y-1283+10*u*u,aa)*detail;
    mouth=lerp(mouth,half3(.58,.166,.138),tongue);
    if(grin)mouth=lerp(mouth,half3(1,.883,.701),PaperEdge(max(y-top+1.85,1285+11*u*u-y),aa));
    return lerp(base,mouth,open);
}

half3 TownFace(half3 base,float3 p,float4 style,float clock,float expression)
{
    float x=abs(p.x)*1000, y=p.y*1000;
    float pixel=max(.25,max(fwidth(x),fwidth(y)));
    float aa=max(.48,pixel*.51);
    float detail=1-smoothstep(1.65,6,pixel);
    float fringe=1340+170*SAMPLE_TEXTURE2D_LOD(_Hairline,sampler_Hairline,float2(.5+p.x/.224,.5),0).r;
    float shade=smoothstep(fringe-17,fringe+3,y)*smoothstep(1327,1368,y);
    base*=1.0-half3(.124,.232,.221)*shade;
    float cheek=SoftStroke(x-62,22)*SoftStroke(y-1323,11.5);
    base*=1.0-half3(.008,.225,.177)*cheek;
    base+=half3(.041,.002,.001)*cheek;
    float dash=length(float2(max(abs(x-65)-2,0),y-1325-.16*(x-65)));
    base=lerp(base,half3(1,.801,.64),.58*detail*PaperEdge(dash-1.15,aa));
    if(expression < -1.5 && y<1333)base=TownSmile(base,x,y,aa,detail,expression);
    int eye=(int)style.y;
    float2 radius=float2(10.7,12.5);
    float tilt=0, bend=0, spacing=47;
    if(eye==1)radius=float2(13.4,13.4);
    else if(eye==2){radius=float2(7.6,7.6);spacing=44;}
    else if(eye==3)radius=float2(16.8,10.2);
    else if(eye==4){radius=float2(16.4,5.2);spacing=46;}
    else if(eye==5){radius=float2(8.4,16.2);spacing=44;}
    else if(eye==6){radius=float2(6.6,10.1);spacing=49;}
    else if(eye==7){radius=float2(13.4,10.2);tilt=4.6;bend=-.65;}
    else if(eye==8){radius=float2(13.4,10.7);tilt=-4.3;bend=.8;}
    else if(eye==9){radius=float2(15.1,11.9);tilt=1.75;bend=.7;}
    else if(eye==10){radius=float2(14.1,2.7);bend=6.9;}
    else if(eye==11){radius=float2(11.2,12.8);tilt=-1.5;}
    float t=(x-spacing)/radius.x;
    float u=clamp(t,-1,1);
    float vertical=y-1351-tilt*u-bend*(1-u*u);
    if(eye==10)vertical+=3;
    if(eye==11) t+=.33*(1.0-saturate(vertical*vertical/144.0))-.13;
    // 近景保留墨色渐变与一粒偏左的小高光，拉远后只读轮廓。
    float phase=frac((clock+style.z+1.87)/4.95)*4.95;
    float blink=smoothstep(.00,.073,phase)*(1-smoothstep(.087,.195,phase));
    if(eye==10 || style.w>.5)blink=0;
    float halfH=lerp(radius.y,1.55,blink);
    float2 q=float2(t,vertical/halfH);
    float dist=(length(q)-1)*min(radius.x,halfH);
    if(eye==9)dist=(length(float2(q.x,q.y*.8+sign(q.y)*.39))-1.12)*halfH;
    if(eye==10)dist=length(float2(max(abs(t)-1,0)*radius.x,vertical))-halfH;
    float coverage=PaperEdge(dist,aa);
    float2 uv=float2(q.x*sign(p.x),q.y);
    half3 ink=lerp(half3(.145,.058,.026),half3(.024,.010,.012),smoothstep(-1,.34,q.y));
    float shine=PaperEdge(length((uv-float2(.28,.34))*radius)-min(2.85,.29*radius.x),aa);
    float low=SoftStroke(q.y+.61-.36*q.x*q.x,.19)*SoftStroke(q.x,.63);
    if(eye!=10 && eye!=4)
    {
        float rim=smoothstep(-2.4,-.2,dist);
        ink+=half3(.18,.084,.029)*low*detail;
        ink*=1-.39*rim;
        base*=1-half3(.055,.11,.1)*SoftStroke(dist,3)*saturate(q.y)*detail;
        ink=lerp(ink,half3(1,.84,.58),shine*(1-blink)*detail*.94);
    }
    if(eye==9)
    {
        float tail=length(float2(max(abs((x-60)-2)-2.7,0),y-1355-(x-60)*.64));
        coverage=max(coverage,PaperEdge(tail-1.55,aa)*detail*(1-blink));
    }
    base=lerp(base,ink,coverage);
    float brow=PaperBrow(x,y,(int)style.x,aa);
    return lerp(base,half3(.101,.041,.024),brow*lerp(.91,1,saturate(x*.017)));
}
