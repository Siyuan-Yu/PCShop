"""Read saved Blender data blocks and audit the eye components, scale and mesh counts."""
import bpy,os,sys,csv
from pathlib import Path
from collections import Counter
sys.path.insert(0,str(Path(__file__).resolve().parent))
from cast import work,table
dest=Path(os.environ['CAST_MODELS'])
bpy.ops.wm.read_factory_settings(use_empty=True)
with open(work/'记录.tsv',encoding='utf-8-sig') as f:
    report={a[0]:a[1:] for a in list(csv.reader(f,delimiter='\t'))[1:]}
count=0
for row in table():
    key=row[0]
    with bpy.data.libraries.load(str(dest/(key+'.blend')),link=False) as (src,dst):
        dst.objects=src.objects
    objs={o.name:o for o in dst.objects}
    assert all(o.data.attributes.get('flow') and o.data.color_attributes.get('lit') for o in objs.values())
    assert sum(len(o.data.polygons) for o in objs.values())==int(report[key][2]),key
    for suffix in ['.L','.R']:
        globe,iris,up,down=[objs[g+suffix] for g in ('眼球','虹膜','上睑','下睑')]
        assert iris.parent==globe and iris.location.length<1e-6
        assert all(o.data.vertices[:] for o in (globe,iris,up,down))
        assert len({o.data for o in (globe,iris,up,down)})==4
        assert len(globe.data.vertices)==2242 and len(globe.data.polygons)==4480
        edges=Counter(e for p in globe.data.polygons for e in p.edge_keys)
        assert set(edges.values())=={2},key
        count+=1
    bpy.data.batch_remove(ids=list(objs.values())+list(bpy.data.meshes))
print('CAST_CHECK_DONE',count,'closed globes')
