"""温音的眼部试作。头部局部坐标与 portrait_face 的正脸造型共用。"""
from math import sin,cos,pi,sqrt
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform
import wenyin as w
from portrait_face import lids
from wenyin import cubic

# 眼球是完整的封闭椭球。用靠近鼻侧的球心适应外眼角向后的距离。
CX,CY,CZ=29.3,260.,53.75
RX,RY,RZ=29.1,25.5,21.8
IRIS_X,IRIS_Y=11.56,11.91
SCALE=.978

def point(x,y,z):
    return w.pos(SCALE*x,y-18.,z)

def sclera(x,y):
    return CZ+RZ*sqrt(max(0.,1.-((abs(x)-CX)/RX)**2-((y-CY)/RY)**2))

def iris_radius(x,y):
    cx=34.2*(1. if x>0 else -1.)-.28
    return ((x-cx)/IRIS_X)**2+((y-259.98)/IRIS_Y)**2

def cornea(x,y):
    t=iris_radius(x,y)
    return sclera(x,y)+(.24+.89*(1.-t) if t<1. else 0.)

def globe(s,tag):
    # 经纬面共用极点，原点在球心。虹膜以球心为父级，可在 Blender 中独立转动眼球。
    center=point(s*CX,CY,CZ)
    n,m=64,36
    vertices=[point(s*CX,CY,CZ+RZ)-center]
    faces=[]
    for j in range(1,m):
        a=pi*j/m
        for i in range(n):
            b=2*pi*i/n
            vertices.append(point(s*CX+RX*sin(a)*cos(b),CY+RY*sin(a)*sin(b),CZ+RZ*cos(a))-center)
    end=len(vertices)
    vertices.append(point(s*CX,CY,CZ-RZ)-center)
    for i in range(n):
        p=1+i;q=1+(i+1)%n
        faces.append((0,q,p))
        for j in range(m-2):
            faces.append((p,q,q+n,p+n))
            p+=n;q+=n
        faces.append((p,q,end))
    eye=w.make('眼球 · 巩膜.'+tag,vertices,faces,'视线',2,0)
    eye.location=center
    # 虹膜是完整圆顶，不沿睑裂预裁切。露出的范围由上下眼睑的实际深度决定。
    cx=s*34.2-.28
    vertices=[];faces=[];uv=[]
    def sample(u,v):
        x=cx+u*IRIS_X;y=259.98+v*IRIS_Y
        z=sclera(x,y)+.24+.89*(1.-u*u-v*v)
        vertices.append(point(x,y,z)-center)
        uv.append((u,v,0.))
    sample(0.,0.)
    for j in range(1,11):
        for i in range(n):
            b=-2*pi*i/n
            sample(j*.1*cos(b),j*.1*sin(b))
            p=1+(j-1)*n+i;q=1+(j-1)*n+(i+1)%n
            faces.append((0,p,q) if j==1 else (p-n,p,q,q-n))
    iris=w.make('虹膜 · 蜜茶.'+tag,vertices,faces,'独立虹膜',2,0,False)
    iris.parent=eye
    attr=iris.data.attributes.new(name='虹膜坐标',type='FLOAT_VECTOR',domain='POINT')
    for rec,val in zip(attr.data,uv):rec.vector=val
    return eye,iris

def projected(objects,transfer=False):
    # 按实际导出时的一层细分采样，保留鼻梁、眉弓的原曲率。
    w.C.view_layer.update()
    graph=w.C.evaluated_depsgraph_get()
    points=[];polys=[];normals=[];offsets=[]
    for obj in objects:
        source=obj.evaluated_get(graph)
        data=source.to_mesh()
        offset=len(points)
        for vert in data.vertices:
            p=source.matrix_world@vert.co
            points.append((p.x*820/SCALE,1386.-p.z*820,-p.y*820))
        data.calc_loop_triangles()
        polys.extend(tuple(offset+i for i in tri.vertices) for tri in data.loop_triangles)
        if transfer:
            normals.extend(vert.normal.copy() for vert in data.vertices)
            shift=data.attributes.get('面部纵向偏移')
            if shift:offsets.extend(r.vector.copy() for r in shift.data)
            else:offsets.extend(Vector() for v in data.vertices)
        source.to_mesh_clear()
    tree=BVHTree.FromPolygons(points,polys,all_triangles=True)
    def depth(x,y,detail=False):
        p,_,index,_=tree.ray_cast(Vector((x,y,150.)),Vector((0,0,-1)),160.)
        if p is None:raise ValueError(f'眼部超出面部范围 {x}, {y}')
        if detail:
            a,b,c=polys[index]
            def sample(vec):
                return barycentric_transform(p,Vector(points[a]),Vector(points[b]),Vector(points[c]),vec[a],vec[b],vec[c])
            return p.z,sample(normals).normalized(),sample(offsets)
        return p.z
    return depth

def recess(skull):
    original=skull.data.attributes.new(name='眼眶原位',type='FLOAT_VECTOR',domain='POINT')
    for vert in skull.data.vertices:
        p=vert.co
        original.data[vert.index].vector=p
        x,y=abs(p.x*820/SCALE),1386.-p.z*820
        if -p.y*820<29.:continue
        r=sqrt(((x-35.6)/30.)**2+((y-260.5)/18.4)**2)
        p.y+=14.*cubic((.97-r)/.36)/820
    skull.data.update()

def eyelid(s,tag,upper,skin,socket):
    # 睑缘先包进球面，再卷向睫毛根部，越过皱褶后埋入眉弓和颧颊。
    n=60
    steps=(0.,.036,.088,.16,.245,.34,.45,.56,.69,.8,.9,1.)
    verts=[];faces=[];rest=[];normals=[];shifts=[];weights=[]
    for i in range(n+1):
        a=pi*i/n;u=-cos(a);v=sin(a)
        x=35.6+21.4*u
        y=lids(x)[0 if upper else 1]
        destx=35.6+31.3*u
        desty=260.5-1.1*u+(-21.5 if upper else 19.5)*v
        z=cornea(s*x,y)
        depth=skin(s*x,y)
        thickness=.85+(1.05 if upper else .26)*v
        column=[(x,y,z-1.25),(x,y,z+.22)]
        for t in steps:
            xx=x+(destx-x)*t;yy=y+(desty-y)*t
            blend=cubic(t)
            base=skin(s*xx,yy)
            offset=(z+thickness-depth)*(1.-blend)
            fold=(.62 if upper else .25)*v*sin(2*pi*t)
            zz=base+offset+fold
            if ((abs(xx)-CX)/RX)**2+((yy-CY)/RY)**2<1.:
                zz=max(zz,cornea(s*xx,yy)+.51)
            # 仅在球体轮廓内限制深度。最外一圈嵌进已凹陷的眼眶，消除斜视时的缝隙。
            blend_out=cubic((t-.8)/.2)
            if blend_out:zz+=blend_out*(socket(s*xx,yy)-.46-zz)
            column.append((xx,yy,zz))
        count=len(column)
        for j,(xx,yy,zz) in enumerate(column):
            verts.append(point(s*xx,yy,zz))
            base,normal,shift=skin(s*xx,yy,True)
            rest.append(point(s*xx,yy,base))
            normals.append(normal)
            shifts.append(shift)
            weights.append(.49*(1.-cubic(steps[max(0,j-2)]/.65)))
            if i and j:
                k=len(verts)-1
                q=(k-count-1,k-1,k,k-count)
                faces.append(q if (s>0)==upper else q[::-1])
    label='上眼睑' if upper else '下眼睑'
    lid=w.make(label+' · 睑缘与眼皮.'+tag,verts,faces,'肤',2,0,False)
    for name,values in [('眼眶原位',rest),('眼眶法线',normals),('面部纵向偏移',shifts)]:
        attr=lid.data.attributes.new(name=name,type='FLOAT_VECTOR',domain='POINT')
        for record,value in zip(attr.data,values):record.vector=value
    weight=lid.data.attributes.new(name='睑缘权重',type='FLOAT',domain='POINT')
    for record,value in zip(weight.data,weights):record.value=value
    return lid

def makeup(record,depth):
    label,mat,pairs,layer,steps=record
    top=label in ('上眼睑','外眼角','睫毛扇')
    if label=='上眼睑':label='上睫 · 睑线'
    vv=[];ff=[]
    stride=steps+1
    for i,(x,ya,yb) in enumerate(pairs):
        for k in range(stride):
            t=k/steps
            y=ya+max(.002,yb-ya)*t
            z=depth(x,y)+.10+.078*layer
            if top:
                # 上睫略向前翘，下缘靠近眼球，保留正脸时的笔画宽度。
                if 14.2<abs(x)<57.:
                    z=max(z,depth(x,lids(abs(x))[0]-.24)+.15)
                z+=(1.-t)*.78*cubic((abs(x)-13.)/15.)*cubic((yb-ya)/2.6)
                if label=='睫毛扇':z+=.25
            vv.append(point(x,y,z))
            if i and k:
                j=len(vv)-1
                q=(j-stride-1,j-stride,j,j-1)
                ff.append(q if pairs[0][0]<pairs[-1][0] else q[::-1])
    if top:
        # 睫毛有背面与侧壁，斜看时不会变成离开眼皮的黑线。
        length=len(vv)
        for i,p in enumerate(vv[:length]):
            _,ya,yb=pairs[i//stride]
            vv.append(p+Vector((0,(.05+.46*cubic((yb-ya)/1.8))/820,0)))
        ff+= [tuple(k+length for k in reversed(q)) for q in ff]
        edge=list(range(stride))+list(range(2*stride-1,length,stride))
        edge+=list(range(length-2,length-stride-1,-1))+list(range(length-2*stride,0,-stride))
        ff.extend((p,q,q+length,p+length) for p,q in zip(edge,edge[1:]+edge[:1]))
    w.make(label,vv,ff,mat,2,0,top)

def build(skull,details):
    w.where=w.face
    w.scene['独立眼球与眼睑']=True
    w.tint('独立虹膜','a45431','341a18',13)
    skull.modifiers[0].levels=1
    skin=projected([skull],True)
    recess(skull)
    socket=projected([skull])
    surfaces=[skull]
    for s,tag in ((-1,'L'),(1,'R')):
        surfaces.extend(globe(s,tag))
        surfaces.extend(eyelid(s,tag,up,skin,socket) for up in (True,False))
    depth=projected(surfaces)
    for record in details:makeup(record,depth)
