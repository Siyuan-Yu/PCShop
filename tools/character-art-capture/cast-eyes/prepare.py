"""从已完成的温音源文件读取细分后的眼部和脸部，输出有部件名的共享模板。"""
import bpy, sys, os, json
from pathlib import Path
here=Path(__file__).resolve().parent
sys.path.insert(0,str(here.parent/'wenyin-blender'))
import export_wen
out=Path(os.environ['WEN_OUT'])
parts=[o for c in bpy.data.collections if c.name[:2] in ('01','02') for o in c.objects
       if o.type=='MESH' and not o.name.startswith(('蝴蝶结','细飘带')) and not any(g.name.startswith('Tail.') for g in o.vertex_groups)]
export_wen.emit(out/'template.meshbin',parts)
graph=bpy.context.evaluated_depsgraph_get()
records=[]
for part in parts:
    obj=part.evaluated_get(graph)
    mesh=obj.to_mesh()
    mesh.calc_loop_triangles()
    records.append([part.name,len(mesh.vertices),len(mesh.loop_triangles),part.data.materials[0].name])
    obj.to_mesh_clear()
(out/'parts.json').write_text(json.dumps(records,ensure_ascii=False),encoding='utf8')
