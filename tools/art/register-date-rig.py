"""Copy selected original artwork unchanged; measure numeric elbow registration for runtime rigs."""
import json, pathlib, shutil, sys, uuid
sys.path.insert(0, str(pathlib.Path('work/date-motion-tools').resolve()))
import cv2
import numpy as np
from PIL import Image

root=pathlib.Path('Assets/Resources/EventCg/DateRig')
root.mkdir(parents=True,exist_ok=True)
def point(p): return dict(x=round(float(p[0]),2),y=round(float(p[1]),2))
def endpoint(a,top=False,forearm=False):
    mask=(a[:,:,3]>240).astype('uint8')
    count,labels,stats,centers=cv2.connectedComponentsWithStats(mask)
    if count<2: raise ValueError('missing opaque artwork')
    chosen=1+int(np.argmax(stats[1:,cv2.CC_STAT_AREA])); yy,xx=np.where(labels==chosen)
    if forearm:
        keep=xx<a.shape[1]*.45
        yy,xx=yy[keep],xx[keep]
    edge=np.percentile(yy,3 if top else 97)
    selected=(yy<=edge) if top else (yy>=edge)
    return np.array([np.mean(xx[selected]),np.mean(yy[selected])])*512/a.shape[0]
def meta(path):
    target=pathlib.Path(str(path)+'.meta')
    if target.exists(): return
    target.write_text('fileFormatVersion: 2\nguid: '+uuid.uuid4().hex+'\nTextureImporter:\n  textureType: 0\n  textureShape: 1\n  npotScale: 0\n  alphaUsage: 1\n  alphaIsTransparency: 1\n  mipmaps:\n    enableMipMap: 0\n',encoding='utf8')

def eye_rect(opened,closed,left):
    opened=cv2.resize(opened,(512,512)); closed=cv2.resize(closed,(512,512))
    delta=np.abs(opened[:,:,:3].astype('float32')-closed[:,:,:3]).mean(axis=2)
    x0,x1,y0,y1=(150,280,220,325) if left else (280,405,195,310)
    rows=cv2.GaussianBlur(delta[y0:y1,x0:x1].mean(axis=1).reshape(-1,1),(1,9),0)[:,0]
    cy=int(np.argmax(rows))+y0
    columns=cv2.GaussianBlur(delta[cy-8:cy+15,x0:x1].mean(axis=0).reshape(-1,1),(1,9),0)[:,0]
    cx=int(np.argmax(columns))+x0
    # Keep the patch local to the lids even if hair has been repainted elsewhere.
    return dict(x=cx-55,y=cy+8-32,width=110,height=64)

rows=json.loads(pathlib.Path(sys.argv[1]).read_text(encoding='utf8'))
for row in rows:
    src=pathlib.Path(row['final']); data=np.array(Image.open(src).convert('RGBA'))
    h,w=data.shape[:2]
    def cell(i): return data[round(i//4*h/2):round((i//4+1)*h/2),round(i%4*w/4):round((i%4+1)*w/4)]
    upper=cell(3); arm=cell(4)
    bodyNeck=[256,70]; bodyShoulder=[105,90]
    profile=dict(headPivot=point([280,450]),bodyNeck=point(bodyNeck),bodyShoulder=point(bodyShoulder),
        upperPivot=point(endpoint(upper,True)),upperEnd=point(endpoint(upper)),forearmPivot=point(endpoint(arm,forearm=True)),
        secondForearmPivot=point(endpoint(cell(5),forearm=True)),
        headScale=.8,armScale=.65,framingScale=1.28,leftEye=eye_rect(cell(1),cell(2),True),rightEye=eye_rect(cell(1),cell(2),False),
        shoulderAngles=point([-4,-18]),elbowAngles=point([4,10]),secondShoulderAngles=point([-5,-13]),secondElbowAngles=point([3,12]),
        gestureStart=2.1,gestureEnd=4.7,headTilt=-.9)
    person=row.get('person',row['id'])
    profile['neckBehindCollar']=person in {'life_ming','life_ning','life_curator','life_creator','resident_zhaoyu','keeper_agent','ake','res_coder','racer_3','life_golfer'}
    if person in {'lin','resident_jiyun','res_student','res_coder'}:
        profile.update(shoulderAngles=point([-8,-20]),elbowAngles=point([8,20]),secondShoulderAngles=point([-6,-15]),secondElbowAngles=point([6,15]))
    elif person in {'life_ming','resident_zengyu','life_coach'}:
        profile.update(shoulderAngles=point([-4,-13]),elbowAngles=point([4,13]),secondShoulderAngles=point([-3,-15]),secondElbowAngles=point([3,15]),gestureEnd=5.1)
    elif person=='resident_ningxi':
        profile.update(shoulderAngles=point([-10,7]),elbowAngles=point([0,16]),secondShoulderAngles=point([7,-12]),secondElbowAngles=point([16,3]),gestureEnd=5.2)
    elif person in {'momo','racer_0','life_curator','keeper_agent'}:
        profile.update(shoulderAngles=point([-4,-17]),elbowAngles=point([4,12]),secondShoulderAngles=point([-4,-23]),secondElbowAngles=point([4,15]),headTilt=.8)
    elif person in {'qiao','life_designer','resident_dengyue'}:
        profile.update(shoulderAngles=point([-5,-11]),elbowAngles=point([4,13]),secondShoulderAngles=point([-4,-16]),secondElbowAngles=point([4,12]),gestureStart=2.4)
    if row.get('person',row['id'])=='resident_ningxi':
        profile['leftEye']=dict(x=190,y=220,width=110,height=60)
        profile['rightEye']=dict(x=305,y=247,width=110,height=60)
    if person=='life_ming':
        profile['leftEye']=dict(x=145,y=254,width=110,height=56)
        profile['rightEye']=dict(x=265,y=237,width=110,height=56)
    profile.update(row.get('profile',{}))
    target=root/(row['id']+'_puppet.png'); shutil.copyfile(src,target); meta(target)
    config=root/(row.get('person',row['id'])+'_rig.json')
    if not row.get('variant'): config.write_text(json.dumps(profile,ensure_ascii=False,indent=2),encoding='utf8')
    print(json.dumps(dict(id=row['id'],upperPivot=profile['upperPivot'],upperEnd=profile['upperEnd'],forearmPivot=profile['forearmPivot'])))
