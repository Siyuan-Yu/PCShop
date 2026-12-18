"""温音 • 独立造型。用 Blender 4.5 后台运行。原 PBM2 只读。"""
import bpy, bmesh, struct, os, math, sys
from pathlib import Path
from mathutils import Vector
from math import sin,cos,sqrt,pi,exp


ROOT=Path(__file__).resolve().parents[3]
OUT=Path(os.environ.get('WEN_OUT',ROOT/'work'/'wenyin-blender'/'base'))
OUT.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sys.path.insert(0,str(Path(__file__).resolve().parent))
C=bpy.context
scene=C.scene
C.preferences.filepaths.save_version=0
def group(name):
    obj=bpy.data.collections.new(name)
    scene.collection.children.link(obj)
    return obj
rigs=group('00 • 共用骨架')
old=group('90 • 原模型对照（默认隐藏）')
face=group('01 • 头颈与五官')
hair=group('02 • 发束和发结')
blouse=group('03 • 衬衫与配件')
bottom=group('04 • 裙装和鞋袜')
hands=group('05 • 手部')
parts=[]
# 控制点使用立绘坐标，横向以中线为零，纵向以鞋底为 1368，第三轴朝人脸前方。
scale=820
def pos(x,y,z):return Vector((x/scale,-z/scale,(1368-y)/scale))
def fromU(p):return Vector((-p[0],-p[2],p[1]))

def sat(v):return max(0,min(1,v))
def cubic(x):
    t=sat(x)
    return t*t*(3-2*t)
def lin(rows,y):
    k=next((i for i in range(1,len(rows)) if rows[i][0]>=y),len(rows)-1)
    a,b=rows[k-1],rows[k]
    t=sat((y-a[0])/(b[0]-a[0]))
    return tuple(s*(1-t)+v*t for s,v in zip(a[1:],b[1:]))
joints=[('Pelvis',None,(0,.755,0),(0,.855,0)),('Torso',0,(0,.755,0),(0,1.275,.015)),
        ('Head',1,(0,1.275,.015),(0,1.53,.015))]
for s,tag in [(-1,'L'),(1,'R')]:
    k=len(joints)
    a,b,c=(s*.133824,1.165,.00384),(s*.189720,.896,.01056),(s*.22936,.705,.024)
    joints.extend([('Arm.'+tag,1,a,b),('Elbow.'+tag,k,b,c),('Hand.'+tag,k+1,c,(s*.24,.603,.035))])
for s,tag in [(-1,'L'),(1,'R')]:
    k=len(joints)
    a,b,c=(s*.09064,.755,0),(s*.09064,.4125,0),(s*.09064,.07,0)
    joints.extend([('Hip.'+tag,0,a,b),('Knee.'+tag,k,b,c),('Foot.'+tag,k+1,c,(s*.09064,.04,.13))])
for s,tag in [(-1,'L'),(1,'R')]:
    joints.append(('Tail.'+tag,2,(s*.151,1.375,-.065),(s*.196,1.035,-.124)))
joints.append(('Hem',0,(0,.755,0),(0,.518,0)))
arm=bpy.data.armatures.new('青湾居民 · 18 骨')
rig=bpy.data.objects.new('温音 · 动画骨架',arm)
rigs.objects.link(rig)
C.view_layer.objects.active=rig
rig.select_set(True)
bpy.ops.object.mode_set(mode='EDIT')
for name,parent,start,end in joints:
    bone=arm.edit_bones.new(name)
    bone.head,bone.tail=fromU(start),fromU(end)
    if parent is not None:bone.parent=arm.edit_bones[joints[parent][0]]
bpy.ops.object.mode_set(mode='OBJECT')
rig.select_set(False)
arm.display_type='STICK'
# 每个材质有独立日光色与暗面色。Blender 使用实体模式显示日光色。
swatches={}
def tint(mat,base,shade,mode=0):
    def unpack(h):return tuple(int(h[i:i+2],16) for i in (0,2,4))
    a,b=unpack(base),unpack(shade)
    surf=bpy.data.materials.new(mat)
    surf.diffuse_color=tuple((x/255)**2.2 for x in a)+(1,)
    surf.roughness=.91
    surf['阴影']=shade;surf['类型']=mode
    swatches[mat]=(surf,a,b,mode)
tint('肤','ffca9c','e59373',1)
tint('指','ffc596','df8b69')
tint('鼻','ea895c','d57456',2)
tint('唇','c65944','a14638',2)
tint('耳','f49970','d07155',2)
tint('墨','402126','321922',2)
tint('眉','602f27','472121',2)
tint('白','fff5e6','f8dfc6',2)
tint('眸','81402f','522723',2)
tint('琥珀','be6b3f','9e492b',2)
tint('发','994c33','652f26',3)
tint('栗','91432d','632c25',3)
tint('内发','733326','4a2523',3)
tint('亮发','ba6040','9b4b30',2)
tint('发带','34272e','201c28')
tint('领','3a2930','241c25')
tint('红','bb5749','873635')
tint('袖','c15a50','923d40')
tint('滚边','923839','752735')
tint('纽','493036','2d1d28')
tint('金','ffc255','ae652c')
tint('宝石','cb3523','8e2424')
tint('裙','623e37','482d2d')
tint('里褶','452928','352024')
tint('袜','442e2d','34212a')
tint('鞋','472b25','2a1b20')
tint('鞋边','2e1d20','201822')
tint('鞋光','8b5443','63362e')
def make(name,verts,polys,mat,binding,sub=1,closed=True,standard=True):
    data=bpy.data.meshes.new(name)
    data.from_pydata(verts,[],polys)
    data.update()
    if closed and standard:
        bm=bmesh.new();bm.from_mesh(data)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bm.to_mesh(data);bm.free()
    obj=bpy.data.objects.new(name,data)
    where.objects.link(obj)
    obj.data.materials.append(swatches[mat][0])
    for poly in data.polygons:poly.use_smooth=True
    if sub:
        mod=obj.modifiers.new('柔化轮廓','SUBSURF')
        mod.levels=mod.render_levels=sub
    vg={}
    if type(binding)==int:binding=[{binding:1}]*len(verts)
    for i,weights in enumerate(binding):
        for k,w in weights.items():
            if w<.00001:continue
            if k not in vg:vg[k]=obj.vertex_groups.new(name=joints[k][0])
            vg[k].add([i],w,'REPLACE')
    mod=obj.modifiers.new('共用骨骼','ARMATURE')
    mod.object=rig
    obj.parent=rig
    if standard:parts.append(obj)
    return obj

def original(which):
    src=ROOT/'Assets'/'Resources'/'Characters'/('PlayerB-Npc'+which+'.bytes')
    with src.open('rb') as h:
        assert h.read(4)==b'PBM2'
        total=struct.unpack('<I',h.read(4))[0]
        for j in range(total):
            code,n,ic=struct.unpack('<BII',h.read(9))
            vv=[];weights=[]
            for a in range(n):
                row=struct.unpack('<6f4B4f6f',h.read(68))
                vv.append(fromU(row[:3]))
                weights.append({k:w for k,w in zip(row[6:10],row[10:14]) if w>.00001})
            tris=[(a,c,b) for a,b,c in struct.iter_unpack('<3H',h.read(ic*2))]
            mat=['肤','发','眉','墨','唇','红','领','裙','袜','鞋','白','金','墨','栗','发带','白'][code&63]
            make(which+'_'+str(j),vv,tris,mat,weights,0,False,False)
where=old
for name in ('Head-twintail','Top-singer','Bottom-singer'):original(name)
old.hide_viewport=True;old.hide_render=True
# 横截面放样以及曲线发束
def grid(name,rows,mat,b,sub=1,cap=True):
    n=len(rows[0]);count=len(rows)
    v=[pos(*p) for loop in rows for p in loop]
    f=[(j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i) for j in range(count-1) for i in range(n)]
    if cap:f.extend([tuple(reversed(range(n))),tuple(range(len(v)-n,len(v)))])
    if not cap:f=[tuple(reversed(q)) for q in f]
    weights=[b(*p) for loop in rows for p in loop] if callable(b) else b
    return make(name,v,f,mat,weights,sub,cap)
def oval(name,mat,b,profile,n=20,power=1,sub=1,warp=None):
    def signed(u):return math.copysign(abs(u)**power,u)
    rows=[]
    for y,x,z,rx,rz in profile:
        row=[]
        for j in range(n):
            a=j*2*pi/n
            p=(x+rx*signed(sin(a)),y,z+rz*signed(cos(a)))
            row.append(warp(*p,a) if warp else p)
        rows.append(row)
    return grid(name,rows,mat,b,sub)
def gem(name,mat,b,x,y,z,rx,ry,rz,n=12,sub=1):
    points=[(y+ry*sin(a),x,z,rx*cos(a),rz*cos(a)) for a in (-1.52,-1.2,-.61,0,.61,1.2,1.52)]
    return oval(name,mat,b,points,n,sub=sub)
def lock(name,mat,b,ctrl,sub=2,n=10,guide=(0,0,1),power=1):
    mid=[Vector(p[:3]) for p in ctrl]
    rows=[]
    for i,(_,_,_,w,t) in enumerate(ctrl):
        tan=(mid[min(i+1,len(ctrl)-1)]-mid[max(i-1,0)]).normalized()
        u=tan.cross(Vector(guide)).normalized()
        v=u.cross(tan)
        row=[]
        for j in range(n):
            a=2*pi*j/n
            q=mid[i]+w*math.copysign(abs(cos(a))**power,cos(a))*u+t*math.copysign(abs(sin(a))**power,sin(a))*v
            row.append(tuple(q))
        rows.append(row)
    return grid(name,rows,mat,b,sub)
def cord(name,mat,b,path,r,sub=1):
    return lock(name,mat,b,[(*p,r,r) for p in path],sub,6)
def pair(k,j,t):return {k:1-t,j:t}

def classic():
    global where
    where=face
    # 颌尖、嘴唇、鼻底、眼眶和额头分别设置控制环。
    profile=[(129,11,-6,16),(144,54,-6,58),(178,80,-6,83),(214,86,-5,90),
             (237,85,-4,89),(251,82,-2,87),(263,80,-2,86),(274,79,0,85),
             (285,77,3,83),(297,73,9,76),(307,66,17,67),(318,55,29,54),
             (328,40,40,42),(337,26,53,27),(343,14,60,17),(345,5,62,9)]
    def shape(x,y):
        def bump(x0,y0,w,h):return exp(-((abs(x)-x0)/w)**2-((y-y0)/h)**2)
        return (5*bump(0,276,10,21)+6.7*bump(0,285,7,6)+2*bump(41,285,23,16)
                -2.3*bump(35,260,23,12)+1.4*bump(0,310,17,7)+1*bump(0,334,15,7))
    def pwr(y):return .90-.14*exp(-((y-264)/43)**2)
    def surface(x,y):
        r,d,t=lin(profile,y)
        k=pwr(y)
        return d+t*(max(.0,1-(abs(x)/r)**(2/k)))**(k*.5)+shape(x,y)
    loops=[]
    for y,r,d,t in profile:
        row=[]
        for j in range(64):
            a=j*2*pi/64
            # 额面密集采样，在鼻和嘴部留出中线。
            x=r*math.copysign(abs(sin(a))**1.06,sin(a))
            z=surface(x,y) if cos(a)>=0 else d-t*abs(cos(a))
            row.append((x,y,z))
        loops.append(row)
    skull=grid('面部 • 眼窝鼻梁下颌',loops,'肤',2,2)
    oval('颈与锁骨','指',lambda x,y,z:pair(1,2,cubic((368-y)/51)),[
       (298,0,-3,32,34),(327,0,1,32,34),(355,0,3,27,28),(375,0,3,28,29),(395,0,1,46,37),(413,0,-3,65,46)],24)
    # 表情由贴合曲面的独立几何片构成，坐标留在头骨局部空间。
    def ribbon(label,mat,pairs,z,steps=4):
        vv=[];ff=[]
        for x,y0,y1 in pairs:
            for k in range(steps+1):
                y=y0+(y1-y0)*k/steps
                vv.append(pos(x,y,surface(x,y)+z))
            if len(vv)>steps+1:
                t=len(vv)-2*(steps+1)
                for k in range(steps):
                    a=t+k
                    ff.append((a,a+1,a+steps+2,a+steps+1))
        if pairs[0][0]>pairs[-1][0]:ff=[tuple(reversed(q)) for q in ff]
        q=make(label,vv,ff,mat,2,0,False)
        # 沿曲面法线贴合表情片，保留约十分之一毫米的深度间隔。
        wrap=q.modifiers.new('贴合脸部','SHRINKWRAP')
        wrap.target=skull
        wrap.wrap_method='PROJECT';wrap.use_project_y=True
        wrap.use_positive_direction=True;wrap.use_negative_direction=True
        wrap.offset=z*.00050
        q.modifiers.move(1,0)
        return q
    def disc(label,mat,x,y,w,h,z,limit=None):
        pairs=[]
        for j in range(25):
            u=sin((j/24-.5)*pi)
            dx=x+w*u
            rad=h*sqrt(max(0,1-u*u))
            a,b=y-rad,y+rad
            if limit:
                top,low=limit(abs(dx))
                a=max(top,a);b=max(a,min(low,b))
            pairs.append((dx,a,b))
        ribbon(label,mat,pairs,z,12)
    def stroke(label,mat,ctrl,z,s=28):
        coords=[]
        for i in range(s+1):
            x=ctrl[0][0]+(ctrl[-1][0]-ctrl[0][0])*i/s
            y,w=lin(ctrl,x)
            coords.append((x,y-w,y+w))
        ribbon(label,mat,coords,z,2)
    def lids(x):
        t=(x-34)/23
        arc=max(0,1-t*t)**.67
        return 263.7-2.9*t-12.9*arc*(1-.14*t),263.7-2.9*t+9.4*arc
    for a in (-1,1):
        gem('耳廓','指',2,78*a,277,11,13,21,12)
        gem('耳窝','耳',2,80*a,276,20,6,13,5)
        gem('珍珠耳钉','白',2,81*a,295,23,9.5,10,9.5,16)
        gem('珍珠反光','白',2,81*a-3,292,31,2.7,2.8,1.5)
        ribbon('眼白','白',[(x*a,*lids(x)) for x in [11+i*46/32 for i in range(33)]],1.7,12)
        xx=a*33.6+.42
        disc('虹膜','眸',xx,262.9,12.8,13.1,2.69,lids)
        disc('虹膜底光','琥珀',xx,270,8.9,4.3,3.17,lids)
        disc('瞳孔','墨',xx,260.6,6.6,8.4,3.54,lids)
        disc('眼神光','白',xx-4.25,256.5,2.18,2.35,4.18,lids)
        edge=[]
        for j in range(37):
            x=10+53*j/36
            y0=lids(x)[0]
            mix=cubic((x-49)/9)
            y0=y0*(1-mix)+mix*(254.-(x-57)*.72)
            rad=(1.73+1.2*cubic((x-27)/20))*cubic((x-10)/12)*cubic((63-x)/9)
            edge.append((a*x,y0-1.47*rad,y0+.46*rad))
        ribbon('上睑','墨',edge,4.36,2)
        ribbon('眼尾','墨',[(a*x,lids(x)[1]-.46,lids(x)[1]+.49) for x in range(46,58)],3.82,2)
        ribbon('浅眉','眉',[(a*x,228.7+.014*(x-37)**2-1.94*(1-((x-34)/23)**2),
                         228.7+.014*(x-37)**2+1.57*(1-((x-34)/23)**2)) for x in range(11,58)],2.05)
    stroke('唇线','唇',[(-16,307,.3),(-13,309,.87),(-6,310.4,1.08),(1,310.8,.89),(7,310.3,.88),(12,308.8,1.08),(17,305,.28)],1.37)
    stroke('鼻尖','鼻',[(-3.2,287,.05),(-.6,285,3.0),(1.3,284.,4.4),(3.4,285,.05)],1.50)
    where=hair
    # 上半球和后脑。发际线在鬓角和耳后降低。
    rows=[]
    for i in range(14):
        row=[]
        for j in range(40):
            a=2*pi*j/40
            end=1.54+.94*cubic((.83-cos(a))/.99)
            u=.045+(end-.045)*i/13
            row.append((103*sin(a)*sin(u),226-115*cos(u),-8+111*cos(a)*sin(u)))
        rows.append(row)
    grid('发帽',rows,'栗',2,2)
    for a,tail in ((-1,16),(1,15)):
        def curl(label,mat,ctrl,b=2,n=10):
            return lock(label,mat,b,[(a*x,y,z,w,h) for x,y,z,w,h in ctrl],2,n)
        curl('后鬓','内发',[(37,142,-67,13,14),(82,193,-58,34,43),(86,253,-40,33,42),
                         (77,302,-33,27,29),(49,321,-35,18,23),(34,315,-29,1,3)])
        curl('鬓角','栗',[(27,129,19,17,24),(76,157,56,37,33),(92,209,41,27,34),(79,246,49,17,21),
                        (71,277,45,10,11),(63,283,46,.9,1)])
        # 两条马尾各自使用原骨骼。末端高度略有差异。
        dy=6*a
        curl('双马尾','发',[(99,195,-46,19,13),(119,212,-51,38,36),(152,245,-53,45,42),
             (162,301,-63,45,39),(136,360,-73,34,34),(122,395,-77,32,31),(151,431+dy,-79,34,27),
             (181,465+dy,-64,26,22),(175,503+dy,-49,20,16),(151,529+dy,-37,12,9),(136,519+dy,-35,.7,.8)],tail,14)
        curl('马尾内侧','栗',[(108,212,-63,12,22),(122,270,-79,33,28),(128,308,-83,29,30),
              (94,371,-97,18,21),(107,414,-101,15,16),(140,460,-88,8,10),(136,478,-76,1,1)],tail)
        # 双层黑色发结
        for up in (-1,1):
            lock('缎带','发带',2,[(a*97,197,6,7,7),(a*107,197+12*up,8,14,12),
                (a*122,197+31*up,7,27,14),(a*129,197+41*up,5,25,12),
                (a*131,197+44*up,3,21,10)],2,12,power=.63)
        gem('结心','领',2,99*a,198,15,12,12,11)
    bangs=[
    ('栗',[(-5,118,-16,18,21),(-41,127,28,38,33),(-88,166,36,34,38),(-99,212,20,21,31),(-87,244,19,2,3)]),
    ('发',[(10,132,19,12,13),(35,143,80,31,24),(59,173,84,28,22),(65,220,69,25,19),(75,241,61,13,9),(85,248,52,1,1)]),
    ('发',[(2,129,10,21,18),(-30,141,64,42,34),(-43,174,85,39,29),(-60,215,76,25,24),(-83,224,61,13,11),(-94,215,46,1,1)]),
    ('发',[(-6,118,11,8,13),(12,142,72,31,27),(21,190,102,25,20),(13,216,101,15,13),(5,227,99,7,7),(-7,237,90,.5,.9)]),
    ('发',[(0,128,28,10,19),(-16,142,81,28,22),(-22,185,102,28,17),(-41,218,100,19,13),(-58,230,81,10,8),(-75,224,60,.8,1)]),
    ('栗',[(12,126,21,8,13),(38,147,77,25,24),(46,182,100,17,14),(45,216,95,10,10),(54,234,82,.6,.8)])]
    bangs.append(('发',[(5,134,32,10,8),(1,152,95,14,14),(-4,195,119,11,9),(-13,224,108,6,5),(-27,231,99,.35,.52)]))
    for mat,c in bangs:lock('弧形刘海',mat,2,c,2,12)

def wardrobe():
    global where
    where=blouse
    oval('上衣 • 收腰','红',1,[(369,0,0,31,32),(378,0,0,67,43),(393,0,0,107,56),(409,0,1,119,64),
        (445,0,6,120,71),(475,0,7,120,72),(504,0,4,112,71),(554,0,0,96,65),
        (576,0,2,98,66),(587,0,4,106,68),(598,0,3,99,63),(614,0,0,93,59)],28,.91,2)
    oval('黑色领座','领',1,[(361,0,1,30,31),(364,0,0,34,35),(372,0,0,43,45),(389,0,0,59,59),(407,0,0,35,62)],22,1,1)
    for s in (-1,1):
        lock('圆角衣领','领',1,[(s*.7,386,54,12,9),(s*16,390,54,20,9),(s*39,386,50,21,10),
                           (s*60,386,34,15,8),(s*65,383,22,3,5)],2,10,power=.64)
        lock('领结 • 结翼','发带',1,[(s*7,407,71,7,6),(s*21,414,74,14,10),(s*40,419,71,21,10),
                              (s*53,422,68,21,8),(s*56,425,65,17,6)],2,10,power=.58)
        lock('领结 • 垂带','领',1,[(s*4,410,70,6,3),(s*12,426,81,10,4),(s*18,446,84,12,4),
                              (s*25,464,88,12,3),(s*26,466,88,12,3)],1,8,power=.52)
    gem('胸针金托','金',1,0,405,85,14,19,8,16)
    gem('红宝石','宝石',1,0,405,90,10,14,6,16)
    gem('宝石反光','白',1,-2,400,96,2.8,3,1)
    for i,(y,z) in enumerate(((468,77.5),(507,71.0),(546,65.5),(582,68.5))):
        gem('圆扣','纽',1,0,y,z,5.5,5.6,4)
    def sleeve(a):
        shoulder=6 if a<0 else 3
        def bind(x,y,z):return pair(shoulder,shoulder+1,cubic((y-569)/111))
        oval('泡袖','袖',bind,[(y,a*x,z,r,d) for y,x,z,r,d in [
            (398,101,0,8,11),(405,108,0,27,37),(420,115,0,40,46),(440,120,2,44,47),
            (482,128,2,43,45),(544,141,5,40,39),(593,151,6,37,37),
            (617,155,9,39,39),(650,161,12,48,44),(676,166,13,49,44),
            (697,171,14,42,39),(704,173,14,37,32),(714,174,14,29,26)]],16,.91,2)
        oval('袖口黑边','领',shoulder+1,[(697,a*170,14,37,34),(699,a*171,14,38,35),(712,a*174,14,34,32),
                                       (715,a*175,14,34,31)],16,.95)
        oval('袖口','红',shoulder+1,[(706,a*173,15,33,31),(708,a*174,15,35,32),(734,a*178,17,35,32),
                                 (741,a*179,18,36,31),(742,a*180,18,35,31)],16,.86)
    for a in (-1,1):sleeve(a)
    where=hands
    for a in (-1,1):
        k=8 if a<0 else 5
        # 手腕、掌缘、拇指和自然分开的小指。手指沿小指方向依次收短。
        def handbind(x,y,z):return pair(k-1,k,cubic((y-745)/51))
        oval('手掌','指',handbind,[(y,x*a,z,r,d) for y,x,z,r,d in [
            (721,175,18,19,18),(742,181,19,21,19),(759,185,21,20,18),
            (782,187,24,21,17),(797,187,24,20,15),(802,187,23,17,12)]],16,.86,2)
        for j in range(4):
            x=171+10.0*j
            y=(830,838,835,825)[j]
            z=31-5.0*j
            oval('指尖','指',k,[(784,x*a,z,6,7.3),(796,(x+1)*a,z,6.8,8.2),(808,(x+.1)*a,z-.5,5.5,6.4),
                  (y-6,(x-3)*a,z-1.2,5,6),(y-1,(x-5)*a,z-2.5,4,4.5),(y,(x-5)*a,z-3,2,3)],10,.94,1)
        lock('拇指','指',handbind,[(a*176,760,28,10,11),(a*169,771,35,12,12),(a*162,784,41,10,9),
             (a*159,801,42,7,8),(a*159,810,40,6,6),(a*161,812,40,1,2)],2)

    # 将手腕、掌垫和手指合成连续表面，在 Blender 里柔化接缝后重新分配骨骼。
    def merge_hand(side):
        bpy.ops.object.select_all(action='DESELECT')
        graph=C.evaluated_depsgraph_get()
        subjects=[p for p in hands.objects if p.data.vertices[0].co.x*side>0]
        for p in subjects:
            parts.remove(p)
            ev=p.evaluated_get(graph)
            mesh=bpy.data.meshes.new_from_object(ev,preserve_all_data_layers=True,depsgraph=graph)
            p.modifiers.clear();p.data=mesh
            p.select_set(True)
        C.view_layer.objects.active=subjects[0]
        bpy.ops.object.join()
        p=C.active_object
        p.name='手部 · '+('左' if side>0 else '右')
        p.data.remesh_voxel_size=.00215
        p.data.remesh_voxel_adaptivity=0
        bpy.ops.object.voxel_remesh()
        p.vertex_groups.clear()
        k=8 if side<0 else 5
        wrist,hand=[p.vertex_groups.new(name=joints[idx][0]) for idx in (k-1,k)]
        for v in p.data.vertices:
            y=1368-v.co.z*scale
            t=cubic((y-745)/51)
            wrist.add([v.index],1-t,'REPLACE');hand.add([v.index],t,'REPLACE')
        for f in p.data.polygons:f.use_smooth=True
        p.data.materials.clear();p.data.materials.append(swatches['指'][0])
        mod=p.modifiers.new('掌指过渡','SMOOTH');mod.factor=.63;mod.iterations=6
        mod=p.modifiers.new('保留指缝','DECIMATE');mod.ratio=.34
        mod=p.modifiers.new('手腕','ARMATURE');mod.object=rig
        parts.append(p)
        p.select_set(False)
    for a in (-1,1):merge_hand(a)

    where=bottom
    oval('裙腰','领',1,[(592,0,1,101,68),(594,0,1,104,70),(611,0,0,108,71),(615,0,0,106,71)],32,.90)
    # 每条褶线有独立的脊线与内折线，让裙摆在不同朝向下保持清楚的体积。
    rings=[]
    for y,w,d,m in [(605,100,69,.16),(617,106,72,.26),(658,124,82,.51),(723,146,92,.80),
                    (823,160,105,.96),(882,169,114,1),(889,169,115,1),(891,166,113,1),(883,162,109,1),
                    (836,153,101,.9),(741,138,87,.8),(694,120,78,.55)]:
        loop=[]
        for j in range(16):
            for p,r in [(0,1.02),(.14,1.022),(.75,1.016),(.84,.931),(.93,.937)]:
                angle=(j+p-.375)*pi/8
                size=1+(r-1)*m
                loop.append((w*sin(angle)*size,y-m*8*sin(angle)**2,d*cos(angle)*size))
        rings.append(loop)
    def skirt_w(x,y,z):return pair(1,17,.63*cubic((y-620)/225))
    grid('百褶裙 • 外摆与内衬',rings,'裙',skirt_w,1,False)
    for a in (-1,1):
        k=12 if a<0 else 9
        def leg(x,y,z):
            if y<1180:return pair(k,k+1,cubic((y-981)/90))
            return pair(k+1,k+2,cubic((y-1267)/55))
        oval('连裤袜','袜',leg,[(y,a*x,z,w,d) for y,x,z,w,d in [
            (681,67,1,50,58),(756,70,1,62,62),(841,72,0,59,58),(887,73,1,55,55),(938,75,3,51,51),
            (993,75,5,42,43),(1023,74,7,37,38),(1047,75,2,38,39),(1110,76,-4,42,44),
            (1159,75,-4,39,40),(1216,74,1,31,32),(1263,74,2,26,26),(1306,74,6,28,27),(1338,74,7,29,27)]],18,.97,2)
        def shoe(name,mat,rows):
            oval(name,mat,k+2,[(y,x*a,z,w,d) for y,x,z,w,d in rows],22,.78)
        shoe('鞋底','鞋边',[(1348,75,37,51,89),(1350,75,37,51,91),(1364,75,37,52,90),
                        (1368,75,38,50,88),(1368,75,38,47,86)])
        shoe('玛丽珍鞋','鞋',[(1264,75,-14,29,24),(1272,75,-11,37,34),(1300,75,6,43,50),(1309,75,20,47,63),
                        (1315,75,49,49,78),(1324,75,47,51,82),(1338,75,40,52,88),
                        (1353,75,38,51,90),(1355,75,38,48,85)])
        lock('搭带','鞋边',k+2,[(a*x,y,z,8,6) for x,y,z in [(32,1322,59),(37,1302,54),
                  (53,1289,43),(74,1287,42),(98,1290,44),(115,1305,56),(118,1326,59)]],2,8)
        gem('搭扣','金',k+2,112*a,1302,64,7,8,5)
        gem('鞋面亮斑','鞋光',k+2,66*a,1331,126,15,3,2.6)

def save():
    # 保存带骨骼的非破坏源文件。导出时由 Blender 计算细分后的网格和权重。
    C.view_layer.update()
    for area in C.screen.areas:
        if area.type=='VIEW_3D':
            sp=area.spaces.active
            sp.overlay.show_overlays=False
            sp.shading.type='SOLID';sp.shading.light='FLAT';sp.shading.color_type='MATERIAL'
            sp.region_3d.view_location=(0,0,.76)
            sp.region_3d.view_distance=2.16
            sp.region_3d.view_perspective='ORTHO'
            sp.region_3d.view_rotation=Vector((.16,-1,.06)).to_track_quat('Z','Y')
    scene.unit_settings.system='METRIC'
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'WenYin.blend'),compress=True)

    from export_wen import emit
    emit(OUT/'WenYin.meshbin',parts)

if __name__=='__main__':
    classic()
    wardrobe()
    save()
