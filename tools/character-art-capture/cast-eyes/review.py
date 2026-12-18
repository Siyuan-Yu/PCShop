"""Catalog and shot coverage for the character review page. No image retouching."""
import csv,json,os,sys
from pathlib import Path
from cast import table,work,here
root=here.parents[2]
res=root/'Assets/Resources'
out=Path(os.environ['CAST_PHOTOS']).parent
def profiles(name):
    return {r['id']:r for r in json.loads((res/'Characters'/name).read_text(encoding='utf-8-sig'))['profiles']}
def tsv(name):
    with open(work/name,encoding='utf-8-sig') as file:
        return {r[0]:r[1:] for r in list(csv.reader(file,delimiter='\t'))[1:]}
npc=profiles('NpcArtCatalog.json')
recruit=profiles('RecruitArtCatalog.json')
people=tsv('人口清单.tsv')
capture=tsv('记录.tsv')
rows=table()
ids={row[0] for row in rows}
assert len(ids)==len(rows) and ids==set(capture)
assert {k for k in ids if not k.startswith('crowd_') and k!='player_default'}==(set(npc)-{'life_singer'})|set(recruit)
assert set(people)-ids=={'life_singer'}
assert {p.stem for p in (out/'models').glob('*.blend')}==ids
entries=[]
with open(out/'清单.tsv','w',encoding='utf-8-sig',newline='') as f:
    writer=csv.writer(f,delimiter='\t')
    writer.writerow(['ID','姓名','组别','原头模','头部顶点','头部三角面','骨骼','身高倍率','模型','旧版','正面','45°','65°','90°'])
    for key,name,age,sex,cut,features,hair,skin,accent,source in rows:
        if key in people:
            assert name==people[key][0]
        group='居民' if key in people else '场景人物' if key in npc else '招聘' if key in recruit else '行人' if key.startswith('crowd_') else '捏脸样本'
        if group=='捏脸样本':name='捏脸样本'
        model='models/'+key+'.blend'
        shots=['shots/'+key+'-'+a+'.jpg' for a in ['old','0','45','65','90']]
        assert (out/model).stat().st_size>100000
        for path in shots:
            data=(out/path).read_bytes()
            assert data.startswith(b'\xff\xd8') and data.endswith(b'\xff\xd9'),path
        assert capture[key][0].endswith('NpcHead-'+source if key!='player_default' else 'PaintedCore'),key
        writer.writerow([key,name,group,*capture[key],model,*shots])
        entries.append(dict(key=key,name=name,group=group,portrait=(res/'PortraitsAnime'/(key+'.png')).exists(),features=features,tri=int(capture[key][2])))
print(len(entries),len(npc),len(recruit),len(people),min(r['tri'] for r in entries),max(r['tri'] for r in entries))
(out/'index.html').write_text((here/'viewer.html').read_text(encoding='utf8').replace('/*DATA*/[]',json.dumps(entries,ensure_ascii=False,separators=(',',':'))),encoding='utf8')
