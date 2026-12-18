"""可从保存的 WenYin.blend 再次导出，保留应用在控制笼上的造型修改。"""
import bpy,struct,os
from pathlib import Path

def toU(p):return (-p[0],p[2],-p[1])
def occlusion(points,normals,faces,modes):
    """只在离线导出时计算接触阴影，排除面部贴片以免形成黑框。"""
    from mathutils.bvhtree import BVHTree
    from mathutils import Vector
    import math
    tree=BVHTree.FromPolygons(points,faces,all_triangles=True)
    directions=[]
    for j in range(36):
        z=(j+.5)/18.-1.
        t=math.sqrt(1-z*z)
        directions.append(Vector((math.cos(2.399963*j)*t,math.sin(2.399963*j)*t,z)))
    for p,n,mode in zip(points,normals,modes):
        if mode in (2,5,6,10,11,13):
            yield 255
            continue
        # 小范围的天空遮蔽，间隙贴近时更明显；降低面部鼻梁的自身遮蔽。
        origin=p+.001*n
        total=shade=0
        dist=.060 if mode in (1,9,12) else .047
        for d in directions:
            v=n.dot(d)
            if v<.04:continue
            weight=v*(1.+.48*d.z)
            total+=weight
            hit=tree.ray_cast(origin,d,dist)[3]
            if hit is not None:shade+=weight*(1.-hit/dist)**1.32
        yield round(255*(1.-shade/max(total,.001)))

def emit(path,parts):
    C=bpy.context
    arm=next(ob for ob in bpy.data.collections['00 • 共用骨架'].objects if ob.type=='ARMATURE')
    if len(arm.data.bones)!=18:raise ValueError('需要温音的 18 根骨骼')
    bone_order=['Pelvis','Torso','Head']
    for names in [('Arm','Elbow','Hand'),('Hip','Knee','Foot')]:
        for side in ('L','R'):bone_order.extend(name+'.'+side for name in names)
    bone_order+=['Tail.L','Tail.R','Hem']
    names={s:i for i,s in enumerate(bone_order)}
    if set(names)!=set(arm.data.bones.keys()):raise ValueError('原始骨骼名称已变更')
    arm.data.pose_position='REST'
    # 保留源文件的高细分预览，导出时只保留一层曲面细分。
    for part in parts:
        for mod in part.modifiers:
            if mod.type=='SUBSURF':
                mod.levels=min(1,mod.levels)
                if part.name.startswith(('珍珠反光','圆扣','鞋面亮斑','宝石反光','搭扣')):
                    mod.levels=0
    C.view_layer.update()
    graph=C.evaluated_depsgraph_get()
    vv=[];ii=[]
    detailed=C.scene.get('精修',False)
    points=[];normals=[];faces=[];modes=[]
    pack=struct.Struct('<6f4B4f8B2f' if detailed else '<6f4B4f8B')
    for part in parts:
        src=part.evaluated_get(graph)
        obj=src.to_mesh(preserve_all_data_layers=True,depsgraph=graph)
        obj.calc_loop_triangles()
        mat=obj.materials[0]
        mode=mat['类型']
        base=tuple(round(max(0,min(1,value))**(1/2.2)*255) for value in mat.diffuse_color[:3])
        shade=tuple(int(mat['阴影'][k:k+2],16) for k in (0,2,4))
        transform=arm.matrix_world.inverted() @ src.matrix_world
        normal=transform.to_3x3().inverted().transposed()
        lookup={g.index:names[g.name] for g in part.vertex_groups}
        offset=len(vv)
        flow=obj.attributes.get('面部纵向偏移' if mode in (9,10,11,12) else '发丝走向')
        if mode==13:flow=obj.attributes['虹膜坐标']
        # 眼皮和眼眶在接缝处互相嵌入。仅用连续的脸部表面计算环境遮蔽，
        # 实际输出保留眼球和睑缘的厚度，睑缘向眉弓和脸颊逐渐接回原法线。
        rest=obj.attributes.get('眼眶原位')
        lid=obj.attributes.get('眼眶法线')
        if rest and not lid:
            orbital_points=[v.co.copy() for v in obj.vertices]
            for v in obj.vertices:v.co=rest.data[v.index].vector
            obj.update()
            obj.calc_loop_triangles()
        if lid:weight=obj.attributes['睑缘权重']
        for vert in obj.vertices:
            groups=sorted([(g.weight,lookup[g.group]) for g in vert.groups if g.weight>0.00001],reverse=True)[:4]
            total=sum(w for w,k in groups)
            if total==0:raise ValueError(part.name)
            groups+=[(0,0)]*(4-len(groups))
            p=transform@vert.co
            n=(normal@vert.normal).normalized()
            rendered=p;lighting=n
            if lid:
                p=transform@rest.data[vert.index].vector
                n=(normal@lid.data[vert.index].vector).normalized()
                lighting=n.lerp(lighting,weight.data[vert.index].value).normalized()
            elif rest:
                rendered=transform@orbital_points[vert.index]
            extra=()
            if detailed:
                points.append(p);normals.append(n);modes.append(mode)
                extra=tuple(flow.data[vert.index].vector[:2]) if flow is not None else (0.,0.)
            vv.append(pack.pack(*toU(rendered),*toU(lighting),*(k for w,k in groups),
              *(w/total for w,k in groups),*base,*shade,mode,0,*extra))
        for tri in obj.loop_triangles:
            a,b,c=tri.vertices
            if detailed and not lid and mode not in (2,5,6,10,11,13):faces.append((a+offset,b+offset,c+offset))
            ii.append(struct.pack('<3I',a+offset,c+offset,b+offset))
        src.to_mesh_clear()
    if detailed:
        print('WEN_AMBIENT',len(points),len(faces),flush=True)
        for j,a in enumerate(occlusion(points,normals,faces,modes)):
            vv[j]=vv[j][:51]+bytes([a])+vv[j][52:]
    with path.open('wb') as file:
        file.write(struct.pack('<4sII',b'WEN2' if detailed else b'WEN1',len(vv),len(ii)*3))
        file.writelines(vv);file.writelines(ii)
    print('WEN_EXPORT',len(parts),len(vv),len(ii))

if __name__=='__main__':
    project=Path(__file__).resolve().parents[3]
    out=Path(os.environ.get('WEN_OUT',project/'work'/'wenyin-blender'/'from-source'))
    out.mkdir(exist_ok=True,parents=True)
    parts=[o for group in bpy.data.collections if group.name[:2] in ('01','02','03','04','05')
           for o in group.objects if o.type=='MESH']
    emit(out/'WenYin.meshbin',parts)
