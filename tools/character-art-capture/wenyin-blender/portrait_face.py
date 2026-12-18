"""温音 · 脸部控制环、眉眼和微笑。由 refine.py --portrait 调用。"""
from math import sin,pi,exp
import wenyin as w
from wenyin import gem,lin,tint,cubic

# 横环依次记录高度、半宽、前后轴中心、半深度。
profile=[(123,9,-7,16),(143,54,-7,59),(174,79,-8,83),(203,85,-7,92),
    (226,83,-5,91),(238,80,-3,88),(246,79,-2,87),(252,78,-1,85),
    (260,77.5,0,83),(267,77.5,1,82),(274,77,1,83),(279,76,2,83),
    (284,74.5,3,82),(290,72,5,79),(297,68,9,74),(303,63,15,67),
    (308,58,21,61),(313,52,28,52),(318,46.9,34,45),
    (323,40,40,38),(328,32,48,29),(332,24.6,54,21.8),
    (336,17,59.8,14),(339,11.4,63,8.7),(340.5,4.2,65,5.3)]

def surface(x,y):
    r,d,t=lin(profile,y)
    p=.992-.19*exp(-((y-260)/39)**2)
    def g(cx,cy,l,h):return exp(-((abs(x)-cx)/l)**2-((y-cy)/h)**2)
    return (d+t*max(0.,1-(abs(x)/r)**(2/p))**(p/2)
          +5.2*g(0,270,9,21)+6.85*g(0,282,7.45,6.6)+1.27*g(6,286,5.5,5.5)
          +2.10*g(40,278,23,14)-2.34*g(35,255,25,10)+1.05*g(36,262,18,8)
          +2.35*g(0,304,17,5.7)+1.98*g(0,311,13,4.6)-0.53*g(0,317,14,4.2)
          +1.05*g(0,329,15,8))

def sculpted_rings():
    # 在鼻底、唇峰与颏唇沟之间加密横环。沿用正脸的宽度曲线。
    rows=list(profile)
    for y in (255,264,271,282,287,293,300,305.5,310.5,315.5,321,326,330,334):
        rows.append((y,*lin(profile,y)))
    return sorted(rows)

def sculpted_surface(x,y):
    def bump(cx,cy,rx,ry):
        return exp(-((abs(x)-cx)/rx)**2-((y-cy)/ry)**2)
    # 眼眶在眉骨后方，颧颊在外眼角下方有圆润的转折。眉眼和唇片随曲面投射。
    orbit=-5.4*bump(25,258,28,19)-3.4*bump(53,258,20,15)
    cheek=1.54*bump(51,284,25,18)+2.45*bump(44,300,27,17)
    bridge=-1.96*bump(0,249,12,13)+1.95*bump(0,270,13,16)+1.07*bump(0,281.3,11,9.2)
    philtrum=2.37*bump(7,285,5.7,5.4)+2.77*bump(0,301,24,13)
    lips=.8*bump(0,303.7,14,3.2)-.78*bump(0,307,12,2.1)+1.65*bump(0,310,12,3.3)
    chin=2.12*bump(0,313,19,8)+.6*bump(0,317.5,15,4)+4.13*bump(0,329,23,10.6)
    z=surface(x,y)+orbit+cheek+bridge+philtrum+lips+chin
    # 虹膜所在的弧面从内眼角向眼尾收，避免斜视时瞳孔被颧骨和眼窝拉歪。
    u,v=abs(x)-34.,y-259.
    eye=74.05-.19*u-.017*max(0.,u)**2-.003*min(0.,u)**2+.017*v-.008*v*v
    weight=cubic((abs(x)-3.)/13.)*cubic((69.-abs(x))/17.)*cubic((21.-abs(v))/13.)
    return z+weight*(eye-z)

def jaw_depth(x,y,z):
    # 让下颌在耳下先转折，再过渡到颏底，保留颏尖的高度和嘴角的深度。
    angle=cubic((y-283.)/41.)*cubic((74.-z)/65.)
    under=cubic((y-317.)/19.)*cubic((79.-z)/22.)
    return z+angle*4.8*exp(-((z+8.)/38.)**2)-under*9.9*exp(-((z-42.)/32.)**2)

def blend_cheeks(rows):
    # 顺纵向均匀平滑脸侧的深度，不改变正脸宽度、眼睑或唇峰。
    for _ in range(5):
        before=[list(row) for row in rows]
        for i,row in enumerate(rows[1:-1],1):
            for j,(x,y,z) in enumerate(row):
                influence=cubic((y-268.)/22.)*cubic((340.-y)/13.)
                influence*=max(cubic((abs(x)-9.)/23.),cubic((56.-z)/25.))
                if influence==0.:continue
                _,ya,za=before[i-1][j]
                _,yb,zb=before[i+1][j]
                target=za+(zb-za)*(y-ya)/(yb-ya)
                row[j]=(x,y,z+.48*influence*(target-z))

def position_features():
    for obj in w.face.objects:
        if obj.name.startswith(('下唇','唇峰','笑弧','嘴角','唇珠')):
            for vertex in obj.data.vertices:
                vertex.co.x*=1.105
        stud=obj.name.startswith(('金耳托','珍珠'))
        if not stud and not obj.name.startswith('耳'):continue
        for vertex in obj.data.vertices:
            vertex.co.y+=(10.5 if stud else 7.5)/820.
            vertex.co.z+=(5.8 if stud else 6.8)/820.

def sculpt_ear(s):
    # 从耳背向外绕过耳轮，再卷入耳窝。正面只露出柔和的轮缘。
    from math import cos
    sections=[(-7.,.32),(-3.,.86),(2.,1.),(7.5,1.),(11.,.87),
              (10.9,.74),(9.,.63),(7.4,.56),(6.4,.37),(6.4,.1)]
    rows=[]
    for depth,r in sections:
        row=[]
        for i in range(24):
            a=i*pi/12
            v=cos(a)*r
            u=sin(a)*r*(1.+.18*v)
            tangent=11.8*u-3.55*v
            row.append((s*(74.2+.88*depth-.48*tangent),273.-19.7*v,
                        12.2+.48*depth+.88*tangent))
        rows.append(row)
    w.grid('耳廓 · 耳轮与耳垂',rows,'指',2,2)
    gem('耳窝 · 内缘','耳窝色',2,s*80.,273.,15.8,2.32,9.3,5.9,16)
    w.lock('耳轮内弧','耳轮色',2,[
        (s*81.3,264.1,18.,.48,.6),(s*83.,265.,13.,1.,1.2),
        (s*83.7,270.,11.7,1.15,1.34),(s*83.2,274.,14.,.89,1.1),
        (s*81.,276.8,15.1,.3,.36)],2,8)
    gem('耳屏','耳轮色',2,s*80.3,275.,21.5,2.27,3.75,2.35,12)

# 上睑内窄外宽，眼尾接近下睑，外眦单独收笔。
def lids(x):
    t=(x-35.6)/21.4
    arc=max(0,1-t*t)**.76
    return (261.75-1.11*t-9.84*arc*(1+.08*t),
            261.75-1.11*t+7.22*arc*(1+.19*t))

def features(recolor,ribbon,dot,stroke,sculpt=False):
    recolor('肤','ffd5b2','c57254',12 if sculpt else 9)
    recolor('眼眶','bd785e','a65841',2)
    recolor('眼尾','753e31','68291f',2)
    recolor('眉','763f2e','4a251e',2)
    recolor('墨','381e1a','2e1615',2)
    recolor('视线','fff2dd','d38c70',11)
    recolor('焦糖','a45431','341a18',10)
    recolor('唇色','9c4435','823c31',2)
    tint('唇缘','d66550','cc5b4c',2)
    tint('唇内','f7866e','e78067',2)
    tint('桃粉','ffae8f','ed8677',2)
    tint('鼻翼','c7785b','a54f40',2)
    tint('眼角余色','df9072','d37860',2)
    tint('下眼睑','ad5d46','8f4838',2)
    tint('肤光','ffe4c4','ffa880',2)
    if sculpt:
        tint('耳窝色','ed9c76','d88260',2)
        tint('耳轮色','ffbc92','e99472',2)
    def line(label,m,ctrl,layer,sign=1,steps=30):
        # 三次曲线插值，避免笑弧和眉毛在控制点处折角。
        nodes=[ctrl[0]]+ctrl+[ctrl[-1]]
        edges=[]
        for i in range(1,len(nodes)-2):
            a,b,c,d=nodes[i-1:i+3]
            count=max(4,int(steps*(c[0]-b[0])/(ctrl[-1][0]-ctrl[0][0])))
            for k in range(count):
                t=k/count
                def interpolate(j):
                    ab=(c[j]-a[j])*(c[0]-b[0])/(c[0]-a[0])
                    cd=(d[j]-b[j])*(c[0]-b[0])/(d[0]-b[0])
                    return b[j]*(1-t*t*(3-2*t))+c[j]*t*t*(3-2*t)+ab*t*(1-t)**2-cd*t*t*(1-t)
                y=interpolate(1);r=max(.005,interpolate(2))
                edges.append((sign*(b[0]+t*(c[0]-b[0])),y-r,y+r))
        x,y,r=ctrl[-1];edges.append((sign*x,y-r,y+r))
        ribbon(label,m,edges,layer,2)
    for s in (-1,1):
        if sculpt:
            sculpt_ear(s)
        else:
            gem('耳廓','指',2,75*s,274,13,12.6,20,12)
            gem('耳窝','耳',2,78*s,274,21,7,13,5)
        gem('金耳托','珠边',2,77.8*s,290,25,6.8,7.5,5.4)
        gem('珍珠耳钉','珍珠',2,77.8*s,294,28,8.45,8.5,9.6,16)
        gem('珍珠反光','高光',2,77.8*s-2.6,290.6,35.75,1.65,1.77,1.3)
        xs=[35.6+21.4*sin((k/44-.5)*pi) for k in range(45)]
        ribbon('眼白 · 杏眼','视线',[(s*x,*lids(x)) for x in xs],1.32,10)
        dot('虹膜 · 蜜茶','焦糖',s*34.2-.28,259.98,11.56,11.91,2.23,lids)
        line('眼尾晕染','眼眶',[(46,254.4,.01),(53.5,258.1,2.2),(57,259,2.7),(60,258,.01)],1.07,s)
        line('上眼睑','墨',[(13.5,263.25,.02),(16.25,259.6,.77),(21,255.96,1.26),
          (27,253.05,1.64),(34,251.33,1.84),(41.5,251.19,2.14),(48.5,252.73,2.41),
          (54.4,256.1,2.63),(56.9,257.,2.16),(60.4,256.41,1.12),(64.05,254.21,.04)],3.3,s,52)
        line('外眼角','墨',[(54.5,255.4,.01),(56.8,258.92,1.83),(59,257.46,1.02),(62.8,255.07,.02)],3.52,s,15)
        # 眼尾小束睫毛，根部并入上睑。
        for i,coords in enumerate([
            [(51.6,253.9,.03),(55.4,253.7,1.19),(59,253.1,.73),(62.8,250.4,.01)],
            [(48,252.,.01),(51.8,251.4,1.04),(55.8,249.7,.64),(58.25,246.9,.005)],
            [(44.5,251.,.01),(48,250.0,.72),(51,248.2,.41),(52.7,245.4,.01)],
            [(41,250.7,.01),(44.5,249.5,.49),(47.15,246.2,.01)],
            [(19,255.9,.01),(23,253.1,.41),(25.3,252.8,.01)]
        ]):
            line('睫毛扇','墨',[(x,y+1.29,r) for x,y,r in coords],3.62,s,14)
        line('双眼皮','眼眶',[(14.8,257,.01),(21.5,250.75,.44),(30,247.7,.57),
            (39,246.9,.48),(47.7,248.35,.34),(53.9,251.1,.01)],1.56,s)
        line('眉骨投影','眼角余色',[(23,247,.01),(33,244.45,.24),(42,244.05,.28),(52,248.0,.01)],1.05,s)
        line('内眼角','眼角余色',[(13.65,263.1,.02),(15.6,263.8,.38),(20,265.7,.015)],2.64,s)
        rim=[]
        for x in xs:
            if x<31:continue
            r=cubic((x-31)/17)*cubic((58.4-x)/4)
            rim.append((s*x,lids(x)[1]-.53*r,lids(x)[1]+.72*r))
        ribbon('下睑弧线','眼尾',rim,3.02,2)
        for x,k in ((45,1.2),(48,2.05),(50.8,2.12),(53.2,1.86)):
            y=lids(x)[1]
            line('下睫 · 细尖','眼尾',[(x-.7,y+.05,.02),(x+.51,y+.34,.49),(x+k,y+1.85,.01)],3.28,s,10)
        line('卧蚕','眼角余色',[(25,270.5,.03),(32.4,271.75,.14),(42.3,271.38,.12),(48,270.4,.01)],1.21,s)
        line('眼下亮边','肤光',[(23,267.3,.02),(27,268.55,.26),(32.5,269.2,.38),(40.1,269.4,.01)],1.34,s)
        line('细眉','眉',[(12,234.4,.01),(17.1,232.39,1.09),(24.5,231.52,1.83),(34,230.5,1.72),
            (43,230.65,1.54),(50,232.92,1.17),(56,235.65,.62),(60,238.8,.005)],1.75,s)
        dot('小雀斑光','肤光',s*47,275.35,1.13,.68,1.39)
    dot('泪痣','眉',54.4,270.06,.68,.73,1.28)
    # 鼻梁和嘴角保留一点不对称，正脸与转头都能读出微笑。
    line('鼻尖下缘','鼻翼',[(-1.39,285.1,.02),(-.58,286.6,1.25),(.42,287.4,.45),(1.4,287.3,.02)],1.52)
    dot('鼻翼反光','肤光',2.1,285.5,.71,.51,1.62)
    line('鼻梁亮笔','肤光',[(-2.6,278.8,.01),(-1.92,280,1.86),(-1.26,281.9,.01)],1.32)
    line('下唇柔边','桃粉',[(-14.9,305.75,.01),(-9.5,307.8,1.97),(-.8,309.1,2.76),
                    (5.6,308.3,2.57),(11.6,306.45,1.72),(15.33,304.5,.01)],1.11)
    line('唇峰','唇缘',[(-14.7,305.65,.01),(-8,306.25,.75),(-3.7,305.92,1.07),(0,306.4,.58),
                    (4,305.7,1.04),(8,305.54,.8),(15.8,303.9,.01)],1.55)
    line('下唇蜜色','唇内',[(-13,305.9,.01),(-7,307.7,1.12),(0,308.65,1.58),
                     (6,307.57,1.49),(13.6,305.12,.04)],1.85)
    line('笑弧','唇色',[(-17.7,303.45,.04),(-16.3,304.33,.91),(-12.6,305.97,.76),
       (-7.6,306.68,.49),(-2.6,306.7,.39),(1.4,307.05,.43),(6.7,306.22,.61),
       (12.4,305.41,.59),(16.85,302.88,.82),(18.22,302.05,.12)],2.36)
    dot('嘴角 · 左','眼尾',-16.67,304.05,.7,.65,2.55)
    dot('嘴角 · 右','眼尾',17.7,302.42,.66,.62,2.56)
    dot('唇珠','唇亮',1.62,310.25,2.81,.51,2.34)

def frame_cheeks():
    # 单位同脸部横环。头骨与底发一起降低，眼眶与下颌不动。
    for part in list(w.face.objects)+list(w.hair.objects):
        crown=part.name.startswith('脸型')
        if not crown and w.hair.objects.get(part.name) is None:continue
        tail=any(g.name.startswith('Tail.') for g in part.vertex_groups)
        bow=part.name.startswith(('蝴蝶结','细飘带'))
        bang=part.name.startswith('额发')
        for v in part.data.vertices:
            y=1386-v.co.z*820
            x=v.co.x*820
            z=-v.co.y*820
            if tail:
                weight=1.-cubic((y-193)/103)
                v.co.x=v.co.x*(.942*weight+.915*(1-weight))+(1-weight)*(7 if x>0 else -7)/820
                v.co.z-=9.*weight/820
                continue
            if bow:
                v.co.x*=.942
                v.co.z-=(13.+(190.-y)*.105)/820
                continue
            # 发顶下降，过渡集中在眉骨以上，额前发束向两侧收。
            delta=(34.5+10.5*cubic((abs(x)-32.)/51.))*max(0.,(232.-y)/132.)**1.36
            v.co.z-=delta/820
            v.co.x*=1.-.092*cubic((260.-y)/106.)
            v.co.y*=1.-.12*cubic((252.-y)/80.)
            if not crown:
                if bang:
                    forehead=cubic((y-167.)/57.)
                    v.co.z+=forehead*(6.+6.8*exp(-((x+38)/28)**2)+2.4*exp(-((x-30)/22)**2))/820
                    v.co.x+=(x/32)*exp(-(x/45)**2)*forehead*7.5/820
                    v.co.y+=max(0.,z-90.)*.255/820
                    # 左右两束往外扇开。保留垂在分线下的小绺，不让所有发尖都在同一条线上。
                    key=part.name
                    fall=cubic((y-163.)/56.)
                    if key.endswith('.003'):
                        v.co.x-=fall*5.6/820
                        v.co.z-=fall*4.4/820
                    if key.endswith(('.008','.002')):
                        v.co.x+=fall*6.5/820
                    if key.endswith('.006'):
                        v.co.x-=fall*4.3/820
                        v.co.z-=fall*5./820
                if abs(x)>53 and y>228:
                    v.co.x*=1.-.042*cubic((y-228)/51)

def lengthen_face():
    """眼线到下巴从 80.5 增至 88.55，眼部、嘴唇本身的开合高度保持不变。"""
    w.scene['眼线到下巴比例']=1.10
    for part in w.face.objects:
        is_skin=part.name.startswith('脸型')
        if not is_skin and part.name.startswith(('颈','耳','金耳托','珍珠')):continue
        if is_skin:
            offset=part.data.attributes.new(name='面部纵向偏移',type='FLOAT_VECTOR',domain='POINT')
        for v in part.data.vertices:
            y=1386-v.co.z*820
            dy=(2.40*cubic((y-270)/11)+2.32*cubic((y-290)/12)
                +3.33*cubic((y-313)/26))
            v.co.z-=dy/820
            if is_skin:offset.data[v.index].vector=(dy,0.,0.)

def narrow_face():
    """收窄颅面横向轮廓，保留发顶高度、脸长与原有的骨骼枢轴。"""
    w.scene['脸宽比例']=.80
    for part in w.face.objects:
        skin=part.name.startswith('脸型')
        mode=part.data.materials[0]['类型']
        uv=None
        if skin or mode in (10,11):
            uv=part.data.attributes.get('面部纵向偏移')
            if uv is None:uv=part.data.attributes.new(name='面部纵向偏移',type='FLOAT_VECTOR',domain='POINT')
        for v in part.data.vertices:
            y=1386-v.co.z*820
            x=v.co.x
            if skin:
                # 颧弓至太阳穴收至八成。越接近下巴越少收窄，避免颏尖变尖。
                width=.80+.105*cubic((y-296.)/46.)
                v.co.x*=width
            elif part.name.startswith('颈'):
                v.co.x*=1.-.125*cubic((391.-y)/52.)
            elif part.name.startswith(('耳','金耳托','珍珠')):
                # 只平移耳饰，不把珍珠压椭圆。
                v.co.x-=(14.82 if x>0 else -14.82)/820
            elif y<279:
                v.co.x*=.835
                if y>242:
                    # 上下眼睑和虹膜一起调整，保留原有的目光方向。
                    dy=(259.98-y)*.093
                    v.co.z-=dy/820
                    if uv is not None:uv.data[v.index].vector.x=dy
            else:
                v.co.x*=.923 if y<298 else .885
            if uv is not None:uv.data[v.index].vector.y=(x-v.co.x)*820/.978

    for part in w.hair.objects:
        tail=any(g.name.startswith('Tail.') for g in part.vertex_groups)
        bow=part.name.startswith(('蝴蝶结','细飘带'))
        for v in part.data.vertices:
            y=1386-v.co.z*820
            x=v.co.x
            if tail or bow:
                # 发结贴近太阳穴，卷尾在肩膀附近保持原有宽度。
                turn=1.-cubic((y-212.)/197.)
                v.co.x-=(14.55 if x>0 else -14.55)*turn/820
            else:
                k=.156+.037*cubic((y-169.)/84.)
                v.co.x*=1.-k

def light_hair():
    """把头顶、鬓发、发结和马尾各自向头型收拢。面部和共用骨骼维持原位。"""
    w.scene['轻量发型']=True
    natural_width=w.scene.get('脸宽比例',1.)==1.
    for part in w.hair.objects:
        tail=any(g.name.startswith('Tail.') for g in part.vertex_groups)
        bow=part.name.startswith(('蝴蝶结','细飘带'))
        lining=natural_width and part.name.startswith(('底发','太阳穴'))
        for v in part.data.vertices:
            x,y,z=v.co.x*820,1386-v.co.z*820,-v.co.y*820
            side=1 if x>0 else -1
            if tail:
                # 缩小发束的横截面并沿肩后下垂。末端保留原来的高度和外翻。
                lower=cubic((y-330.)/172.)
                x=side*(68.+(abs(x)-79.)*(.59+.074*lower)+2.*lower)
                z=-28.+.65*(z+28.)-30.*cubic((y-235.)/165.)
                y+=6.*(1.-cubic((y-200.)/137.))
            elif bow:
                # 以绑发位置为中心，收小结翼、结心和垂带。
                x=side*(71.+(abs(x)-82.)*.68)
                y=209.+(y-203.)*.69
                z=20.+(z-24.)*.75
            else:
                # 单独收紧外轮廓，贴脸的鬓角保留原有的开口，避免遮住眉眼。
                at_top=1.-cubic((y-153.)/69.)
                outside=cubic((abs(x)-42.)/43.)
                closing=1.-cubic((y-215.)/58.)
                inset=.11*at_top+outside*(.084+.067*closing)
                if lining:
                    # 原脸宽下鬓角的底发需覆盖耳上头皮，向发顶、耳缘平滑过渡。
                    temple=cubic((abs(x)-39.)/34.)*cubic((y-157.)/37.)*cubic((263.-y)/30.)
                    inset*=1.-.92*temple
                x*=1.-inset
                y+=8.6*at_top
                if z>0:
                    z-=.32*max(0.,z-74.)+.035*at_top*z
                else:
                    z+=.54*max(0.,-z-92.)+.032*at_top*(-z)
                if part.name.startswith('耳后卷'):
                    x*=.937
                    y-=8.*cubic((y-260.)/58.)
                if part.name.startswith('额发'):
                    y-=2.8*cubic((y-185.)/44.)*cubic((abs(x)-11.)/38.)
            v.co=w.pos(x,y-18,z)
