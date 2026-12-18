"""Archive each generated head as an independently editable Blender scene."""
import bpy, json, os, sys
from pathlib import Path
from mathutils import Quaternion
import numpy as np
sys.path.insert(0,str(Path(__file__).resolve().parent))
from cast import work,read,table

dest=Path(os.environ['CAST_MODELS'])
dest.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
for area in bpy.context.screen.areas:
    if area.type=='VIEW_3D':
        s=area.spaces.active
        s.clip_start=.001
        s.shading.type='SOLID'
        s.shading.color_type='VERTEX'
        s.overlay.show_overlays=False
        s.region_3d.view_location=(0,0,1.386)
        s.region_3d.view_rotation=Quaternion((.70710678,.70710678,0,0))
        s.region_3d.view_distance=.54
        s.region_3d.view_perspective='ORTHO'

def archive(row):
    key=row[0]
    v,t=read(work/(key+'.meshbin'))
    groups={}
    vo=to=0
    for group,n,m in json.loads((work/(key+'.json')).read_text(encoding='utf8')):
        src,tris,offset=groups.setdefault(group,([],[],0))
        src.append(v[vo:vo+n])
        tris.append((t[to:to+m,::-1]-vo)+offset)
        groups[group]=src,tris,offset+n
        vo+=n
        to+=m
    assert vo==len(v) and to==len(t)
    objs={}
    scene['角色']=row[1]
    scene['角色ID']=key
    scene['来源']='温音眼部试作 / 造型表.tsv'
    for g,(src,tris,n) in groups.items():
        a=np.concatenate(src)
        idx=np.concatenate(tris).astype(np.int32)
        assert idx.min()>=0 and idx.max()<n
        mesh=bpy.data.meshes.new(g)
        obj=bpy.data.objects.new(g,mesh)
        scene.collection.objects.link(obj)
        objs[g]=obj
        pos=a['p'][:,[0,2,1]]*[-1.,-1.,1.]
        # The globe and the iris share an origin, using the globe centre as pivot.
        pivot=(pos.max(0)+pos.min(0))*.5
        if g.startswith('虹膜'):
            obj.parent=objs['眼球'+g[-2:]]
            pivot=np.array(obj.parent.location)
        else:obj.location=pivot
        mesh.vertices.add(n)
        mesh.vertices.foreach_set('co',(pos-pivot).astype('f').ravel())
        mesh.loops.add(idx.size)
        mesh.loops.foreach_set('vertex_index',idx.ravel())
        mesh.polygons.add(len(idx))
        mesh.polygons.foreach_set('loop_start',np.arange(0,idx.size,3,dtype=np.int32))
        mesh.polygons.foreach_set('use_smooth',np.ones(len(idx),dtype=bool))
        mesh.update(calc_edges=True)
        for field in ['lit','shade']:
            rgba=np.ones((n,4),'f')
            rgba[:,:3]=a[field]/255.
            if field=='lit':rgba[:,3]=a['ao']/255.
            ca=mesh.color_attributes.new(name=field,type='BYTE_COLOR',domain='POINT')
            ca.data.foreach_set('color_srgb',rgba.ravel())
        mesh.color_attributes.active_color_index=0
        mesh.attributes.new('mode','INT','POINT').data.foreach_set('value',a['mode'].astype(np.int32))
        mesh.attributes.new('flow','FLOAT2','POINT').data.foreach_set('vector',a['uv'].copy().ravel())
        # Keep geometry editable. Facet smoothing in Blender is independent of Unity's lighting.
    assert all(g+s in objs for s in ('.L','.R') for g in ('眼球','虹膜','上睑','下睑'))
    bpy.context.view_layer.update()
    path=dest/(key+'.blend')
    assert bpy.ops.wm.save_as_mainfile(filepath=str(path),compress=True,copy=True,check_existing=False)=={'FINISHED'}
    bpy.data.batch_remove(ids=list(objs.values())+list(bpy.data.meshes))

ids=set((work/'shots.txt').read_text(encoding='utf8').splitlines())
for row in table():
    if row[0] in ids:archive(row)
print('CAST_LIBRARY_DONE',len(ids))
