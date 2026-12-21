"""Bake the selectable hair meshes in the shipped player's rest-pose coordinate system."""
import io
import math
import struct
from functools import lru_cache
from pathlib import Path
import numpy as np
from scipy.interpolate import CubicSpline, PchipInterpolator, RegularGridInterpolator
from scipy.spatial import ConvexHull

ROOT = Path(__file__).resolve().parents[1] / 'Assets/Resources/Characters'
TAU = 2 * math.pi
VERTEX = np.dtype([('p','<f4',3),('n','<f4',3),('bones','u1',4),('w','<f4',4)])
SCALP_CENTER = np.array([0., 1.374, -.020])
SCULPT_RADII = np.array([.132, .147, .132])

@lru_cache(maxsize=1)
def scalp_radius():
    # Sample the shipped skin in bind pose. Exclude the ears and nose from the scalp envelope.
    with (ROOT/'PlayerB-PaintedCore.bytes').open('rb') as src:
        src.seek(8)
        paint, count, _ = struct.unpack('<BII', src.read(9))
        if paint != 0:
            raise ValueError('Expected the head skin as the first painted section')
        raw = np.frombuffer(src.read(count*68), np.uint8).reshape(count, 68)
    skin = raw[:, :12].copy().view('<f4')
    skin = skin[(np.abs(skin[:,0]) < .112) & (skin[:,2] < .102)]
    planes = ConvexHull((skin-SCALP_CENTER)/SCULPT_RADII).equations
    azimuth = np.linspace(0, TAU, 129)
    polar = np.linspace(0, math.pi, 81)
    a,p = np.meshgrid(azimuth,polar,indexing='ij')
    rays = np.stack((np.sin(p)*np.sin(a), np.cos(p), np.sin(p)*np.cos(a)),axis=-1)
    radius = np.empty(a.size)
    for start in range(0,a.size,256):
        directions = rays.reshape(-1,3)[start:start+256]
        facing = directions @ planes[:,:3].T
        radius[start:start+len(directions)] = np.min(-planes[:,3]/np.maximum(facing,1e-12),axis=1)
    return RegularGridInterpolator((azimuth,polar),radius.reshape(a.shape))

def fit_to_head(points, cover_scalp=False):
    local = (points-SCALP_CENTER)/SCULPT_RADII
    radius = np.linalg.norm(local,axis=-1)
    direction = local/np.maximum(radius[...,None],1e-9)
    angles = np.stack((np.arctan2(direction[...,0],direction[...,2]) % TAU,
                       np.arccos(np.clip(direction[...,1],-1,1))),axis=-1)
    # Map the original sculpting ellipsoid to the skin plus a thin layer of hair.
    # Apply the same displacement to locks and their roots to preserve their joins.
    skin = scalp_radius()(angles)
    fitted = radius + skin + .053 - 1
    if cover_scalp:
        # Long side panels can bend back into the skull below the temple.
        fitted = np.maximum(fitted, skin + .032)
    return SCALP_CENTER + direction * SCULPT_RADII * fitted[...,None]

def surface(points, outer_hint=None):
    points = fit_to_head(points, cover_scalp=outer_hint is not None)
    rings, sides, _ = points.shape
    faces = []
    for j in range(rings-1):
        for i in range(sides):
            a=j*sides+i; b=j*sides+(i+1)%sides
            faces.extend([(a,b,a+sides),(b,b+sides,a+sides)])
    p=points.reshape(-1,3); f=np.asarray(faces)
    tri=p[f]
    # Open tubes have no end faces. Determine winding about the local centreline.
    hint = (points-points.mean(axis=1,keepdims=True)) if outer_hint is None else outer_hint
    fn = np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0])
    if np.sum(fn*hint.reshape(-1,3)[f[:,0]]) < 0: f=f[:,::-1]
    n=np.zeros_like(p); tri=p[f]; fn=np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0])
    for i in range(3): np.add.at(n,f[:,i],fn)
    n/=np.maximum(1e-12,np.linalg.norm(n,axis=1)[:,None])
    return p,n,f

def cap(style):
    curls=style in (5,14)
    sides=96
    a=np.arange(sides)*TAU/sides; x=np.sin(a); front=np.cos(a)
    t=np.linspace(.004,1,43 if curls or style==12 else 25)[:,None]
    edge=1.73-.65*front
    # Fringe and nape are one continuous sculpted surface.
    if style in (6,7,8,25,35):edge+=.10*(1-front)
    if style in (2,17,18,20):edge+=.061*np.cos(7*a)+.029*np.cos(11*a)
    if style in (0,3,16,22):edge+=(.12 if style==0 else .22)*x*front
    if curls:edge+=.045*np.cos(a*8+1.7)+.09*np.maximum(front,0)
    if style in (4,23,35):edge+=.13*front
    if style in (9,10,24,26,27,28,29,32,33,34):edge-=.17*front
    rx,ry,rz=.132,.147,.132
    if style==1:rx,ry,rz=SCULPT_RADII*.977
    if style==4:edge+=.095*np.exp(-((np.abs(x)-.36)/.24)**2)*np.maximum(front,0)-.10*np.maximum(front,0)**12
    if style==22:edge+=.22*np.maximum(x,0)-.50*np.maximum(-x,0)
    if style==23:edge=1.29+.26*(1-front)  # 留出眉峰，额前另有分束。
    if style==12:edge=1.98-.71*front
    # A shallow central dip, tapered temple points and a recess over each ear.
    angle = np.minimum(a, TAU-a)
    edge += (.055*np.exp(-(angle/.29)**2) + .24*np.exp(-((angle-1.13)/.19)**2)
             - .14*np.exp(-((angle-1.55)/.20)**2))
    if style in (9,10,11,24,25,26,27,28,30,31,32,33):
        # Sweep away from a part and resolve into a narrow lock in front of the ear.
        edge += (.12*np.sin(2*a+.5) + .042*np.sin(7*a-.8))*np.maximum(front,0)
        edge += .15*np.exp(-((angle-1.17)/.13)**2)
    phi=t*edge
    if style==12:rx,ry,rz=.196,.197,.177
    if style in (7,8,15,34,35):rx+=.006;rz+=.006
    if style in (18,29):rx+=.010
    if style in (0,2,3,4,9,10,11,22,25,26,27,28,30,31):rz+=.004
    if style==5:rx+=.006;ry+=.003;rz+=.006
    if style==14:rx+=.013;ry+=.011;rz+=.008
    y=1.374+ry*np.cos(phi)
    if style==13:
        # 平顶的顶部与两侧用圆角过渡。
        high=1.375+.188*np.cos(phi)
        y=.5*(high+1.538-np.hypot(high-1.538,.011))
    p=np.stack([rx*np.sin(phi)*x,y,-.020+rz*np.sin(phi)*front],axis=2)
    down={6:.026,7:.067,8:.170,14:.073,15:.162,16:.058,17:.081,18:.142,23:.018,29:.109,34:.15,35:.177}.get(style,0)
    if down:
        hem = .92 + .049*np.cos(7*a+.4) + .037*np.sin(5*a)
        p[:,:,1]-=down*hem*t**4*np.clip((.85-front)*1.7,0,1)
        p[:,:,0]+=(.012 if style in (15,16,17) else .004)*x*t**4
        if style in (15,16):
            phase=42*(p[:,:,1]-1.28)+1.8*front
            p[:,:,0]+=x*(.013*np.cos(phase)+.004*np.sin(phase*2))*t**3
            p[:,:,2]+=.012*front*np.cos(phase)*t**3
    if style in (6,7,8,15,16,17,18,29,34,35):
        # 长度越过耳朵后逐渐内收，保留发梢的小幅错落。
        end=np.clip((1.34-p[:,:,1])/.145,0,1)
        p[:,:,0]-=end*x*(.014+.005*np.cos(a*6.0))
        p[:,:,2]+=end*.006*np.cos(a*7.0)
    if style==12:
        # 密卷的高低错开，头顶合拢，卷团之间没有独立球体的描边。
        bump=(.010*np.cos(13*a+1.7*np.cos(7*phi))+.007*np.sin(12*phi+.6*np.sin(7*a))
              +.004*np.cos(19*a+10*phi))*np.minimum(1,phi*2.6)
        p+=bump[:,:,None]*np.stack([np.sin(phi)*x,np.cos(phi),np.sin(phi)*front],axis=2)
    if curls:
        # 连续卷发。起伏沿头皮传播，在发顶合拢，发际处逐渐并回发帽。
        count=10 if style==5 else 14
        wave=phi*(6 if style==5 else 9)+.65*np.sin(5*a+phi)
        rolls=np.cos(count*a+2.0*wave+.6*np.sin(4*a))*.5+.5
        ridge=(.5+.5*np.sin(2*wave+.85*np.cos(count*a)))**.65
        ripple=(.007+.009*rolls+.008*ridge)*np.minimum(1,phi*2.5)*(1-t**6)
        if style==5:ripple*=.81
        else:
            # 耳侧留出两层弧度，避免长卷发下摆鼓成一圈。
            fall=np.clip((1.39-p[:,:,1])/.14,0,1)
            p[:,:,0]+=x*fall*(.010*np.sin((p[:,:,1]-1.235)*70+front*4)-.008)
        p+=ripple[:,:,None]*np.stack([np.sin(phi)*x,np.cos(phi),np.sin(phi)*front],axis=2)
    # Bring the cut edge into the scalp at the roots. Leave hanging lengths loose.
    root = SCALP_CENTER + SCULPT_RADII * np.stack(
        [np.sin(phi[-1])*x, np.cos(phi[-1]), np.sin(phi[-1])*front],axis=-1)
    rooted = 1-np.clip((.85-front)*1.7,0,1) if down else np.ones_like(front)
    mix = rooted[None,:,None] * t[:,:,None]**5
    line = SCALP_CENTER + (root-SCALP_CENTER)*.963
    p += mix * (line-p[-1])[None,:,:]
    # 头顶跟随各款分缝起伏。两侧刘海用与居民共用的额发弧线衔接。
    part={0:-.021,2:.012,3:-.040,6:.013,7:-.012,8:.028,9:.025,10:.012,
          11:-.012,15:.032,16:.011,17:.023,18:-.018,22:-.048,25:-.022,
          26:-.023,27:.030,28:-.018,29:.017,30:.024,31:-.029,34:.022,35:-.012}.get(style,0)
    if style not in (1,5,12,13,14,19,20,21,32,33):
        top=np.clip((p[:,:,1]-1.345)/.158,0,1)
        axis=p[:,:,0]-part+.16*p[:,:,2]
        rise=.007-.008*np.exp(-(axis/.017)**2)+.003*np.cos(axis*81+17*p[:,:,2])
        p[:,:,1]+=top**3*rise
        flow=.0026*np.sin(10*a+2.5*phi)*np.sin(phi)**2
        p[:,:,0]+=x*flow
        p[:,:,2]+=front*flow
    if style in (11,30,31):
        # 辫根与发帽相接，抚平耳后的空隙。
        around=np.clip(-front,0,1)*t**5
        p[:,:,1]-=.016*around
        p[:,:,0]+=x*.008*around
    if style in (6,7,8,14,15,16,17,18,29,34,35):
        ear=np.exp(-((p[:,:,1]-1.33)/.060)**2-((p[:,:,2]-.004)/.063)**2)
        p[:,:,0]+=.020*x*ear
        # 发尾折回内侧，避免从侧面看到一整片深色的背面描边。
        inner=p[[-1,-2,-4,-7]].copy()
        inner[:,:,0]*=.91
        inner[:,:,2]=-.020+(inner[:,:,2]+.020)*.90
        inner[:,:,1]+=.003
        p=np.concatenate([p,inner])
    else:
        # 沿头皮收边，避免发际与轮廓线之间透出背景。
        rim=SCALP_CENTER+(p[-1]-SCALP_CENTER)*.93
        p=np.concatenate([p,rim[None,:,:]])
    return surface(p,p-SCALP_CENTER)

def lock(path, widths, depth=1):
    path=np.array(path,float); widths=np.array(widths)
    u=np.linspace(0,len(path)-1,max(18,len(path)*4))
    centers=CubicSpline(np.arange(len(path)),path,bc_type='natural')(u)
    r=PchipInterpolator(np.arange(len(path)),widths)(u)
    tangent=np.gradient(centers,axis=0);tangent/=np.maximum(1e-9,np.linalg.norm(tangent,axis=1)[:,None])
    # 沿路径平行移动截面，弯到脑后时不翻转。
    side=np.empty_like(tangent)
    v=np.eye(3)[np.argmin(abs(tangent[0]))]
    for i,axis in enumerate(tangent):
        v=v-axis*np.dot(v,axis)
        v/=max(np.linalg.norm(v),1e-8)
        side[i]=v
    other=np.cross(tangent,side)
    a=np.arange(14)*TAU/14
    return surface(centers[:,None,:]+r[:,None,None]*(np.cos(a)[None,:,None]*side[:,None,:]+depth*np.sin(a)[None,:,None]*other[:,None,:]))

def ball(center,scale):
    a=np.arange(20)*TAU/20;t=np.linspace(.002,math.pi-.002,14)[:,None]
    return surface(np.stack([np.sin(t)*np.cos(a),np.cos(t)*np.ones_like(a),np.sin(t)*np.sin(a)],2)*scale+center)

def shape(k):
    meshes=[cap(k)]
    def strand(path,widths,depth=.85):meshes.append(lock(path,widths,depth))
    def bead(p,r):meshes.append(ball(p,r))
    if k in (6,7,8,15,16,17,18,29,34,35):
        for side in (-1,1):
            if k==35:
                strand([(side*.076,1.472,.049),(side*.105,1.421,.069),(side*.109,1.341,.066),
                        (side*.107,1.301,.060),(side*.106,1.294,.060)], [.009,.024,.020,.017,.004])
            elif k in (15,16,17,18):
                end={15:1.158,16:1.279,17:1.243,18:1.175}[k]
                flip=.152 if k in (16,17) else .107
                strand([(side*.085,1.439,.020),(side*.116,1.384,.040),(side*.123,1.321,.015),
                        (side*.135,end+.041,-.017),(side*flip,end,-.035)],[.008,.022,.021,.017,.001])
            else:
                end={6:1.286,7:1.248,8:1.177,29:1.225,34:1.167}[k]
                strand([(side*.076,1.453,.022),(side*.116,1.395,.026),(side*.130,1.330,.010),
                        (side*.121,end+.038,-.003),(side*.091,end,-.005)],[.004,.020,.026,.019,.002])
    if k in (9,25,26,27):
        # 高低马尾各用不同的发结高度与弯曲路线。侧马尾沿一侧肩线垂下。
        if k==26:
            path=[(0,1.425,-.102),(.014,1.449,-.165),(.025,1.411,-.206),
                  (.020,1.321,-.217),(-.012,1.235,-.206),(.006,1.166,-.176)]
        elif k==27:
            path=[(.083,1.377,-.056),(.130,1.366,-.095),(.161,1.316,-.089),
                  (.160,1.245,-.076),(.185,1.181,-.056),(.161,1.126,-.050)]
        else:
            path=[(0,1.313,-.111),(.008,1.302,-.154),(.018,1.253,-.172),
                  (.006,1.176,-.195),(-.012,1.110,-.186),(.012,1.068,-.153)]
        for side in ([-1,1] if k==25 else [1]):
            if k==25:
                path=[(side*.077,1.331,-.073),(side*.110,1.317,-.093),(side*.138,1.267,-.118),
                      (side*.125,1.205,-.139),(side*.146,1.154,-.124),(side*.122,1.111,-.103)]
            strand(path,[.015,.026,.037,.034,.027,.003],.91)
    if k in (11,30,31):
        for side in ([1] if k==30 else [-1,1]):
            def braid(t):
                # 双辫自然垂到肩后。单辫从耳下绕到肩线外侧，再顺衣领回收。
                if k==30:
                    x=np.interp(t,[0,.24,.45,.63,.9,1.16],[.101,.145,.161,.144,.108,.095])
                    z=np.interp(t,[0,.16,.32,.47,.61,.78,1,1.16],[-.060,-.018,.043,.090,.119,.142,.152,.149])
                else:
                    x=.096+.075*np.sin(.06+np.minimum(t,1.17)*2.04)
                    z=-.083-.087*np.sin(t*1.38)
                return np.stack([side*x,1.312-(.267 if k==30 else .228)*t,z],axis=-1)
            if k==31:
                t=np.linspace(0,1,5)
                strand(braid(t),[.019,.017,.016,.014,.009])
                for p,r in zip(braid(t),np.linspace(.035,.023,5)):bead(p,[r*.89,r*1.14,r*1.07])
            else:
                # 两股绕轴换位，截面随发尾收细。
                t=np.linspace(0,1,32)
                for d in [-1,1]:
                    path=braid(t);angle=6*np.pi*t
                    path[:,0]+=d*(.011-.004*t)*np.sin(angle)
                    path[:,2]+=d*(.011-.004*t)*np.cos(angle)
                    strand(path,.018-.008*t,.95)
                strand(braid(np.array([.95,1.,1.08,1.155])),[.010,.015,.017,.001])
    if k in (10,28,29):
        for sign in ([-1,1] if k==28 else [0]):
            mid=[sign*.104,1.478 if sign else (1.507 if k==10 else 1.470),-.055 if sign else -.094]
            r=.048 if sign else .053
            bead(mid,[r,r*.91,r*.97])
            a=np.linspace(-1.9,4.2,15)
            path=np.stack([r*.88*np.sin(a),.021*np.cos(a+.4),r*.88*np.cos(a)],axis=1)+mid
            strand(path,np.full(len(a),.011))
    if k==19:
        # 发脊向后梳，根部连为一体。
        strand([(0,1.452,.057),(0,1.509,.019),(0,1.543,-.032),(0,1.508,-.107),
                (0,1.407,-.155)],[.015,.033,.036,.033,.002])
        for j in range(5):
            z=.058-j*.039
            strand([(0,1.450,z),(0,1.522,z-.009),(.006,1.562+.024*math.sin(.67*j),z-.052)],
                   [.023,.026,.001])
    if k==20:
        for ring,count in [(.15,3),(.58,8),(.97,12)]:
            for i in range(count):
                a=TAU*(i+.47*ring)/count
                vec=np.array([math.sin(ring)*math.sin(a),math.cos(ring),math.sin(ring)*math.cos(a)])
                c=np.array([0.,1.374,-.017])
                strand([c+vec*.108,c+vec*.141,c+vec*(.17+.007*math.sin(i*4))+[.005,.016,-.025]],
                       [.016,.024,.001])
    if k==21:
        strand([(-.080,1.446,.031),(-.057,1.492,.055),(-.009,1.508,.062),(.057,1.497,.046),
                (.101,1.431,.014)],[.009,.032,.044,.033,.006])
        strand([(-.081,1.429,.044),(-.053,1.481,.074),(-.004,1.495,.088),(.048,1.494,.076),
                (.086,1.456,.048)],[.002,.019,.022,.016,.002])
        strand([(-.077,1.457,-.006),(-.023,1.514,.008),(.030,1.516,.005),(.100,1.423,-.010)],
               [.004,.023,.023,.004])
    if k==32:
        a=np.linspace(-math.pi,math.pi,81)
        for side in [-1,1]:
            r=1+.042*side*np.sin(10*a)
            path=np.stack([.116*r*np.sin(a),1.452+.009*side*np.cos(10*a)+.012*np.cos(a),
                           -.021+.110*r*np.cos(a)],axis=1)
            strand(path,np.full(len(a),.014))
    if k==33:
        for x in np.linspace(-.092,.092,7):
            section=math.sqrt(1-(x/.132)**2)
            path=[(x+.002*np.sin(a*22),1.374+.148*section*math.sin(a),-.02+.133*section*math.cos(a))
                  for a in np.linspace(.48,2.93,24)]
            strand(path,[.002]+[.009]*22+[.002])
    if k==34:
        for sign in [-1,1]:
            strand([(sign*.113,1.432,.045),(sign*.125,1.41,-.035),(sign*.061,1.405,-.13),
                    (0,1.398,-.152)],[.010,.018,.015,.009])
    return meshes

def encode(meshes):
    buf=io.BytesIO();buf.write(b'PBM1'+struct.pack('<I',len(meshes)))
    for p,n,f in meshes:
        vertices=np.zeros(len(p),VERTEX);vertices['p']=p;vertices['n']=n
        vertices['bones'][:,0]=2;vertices['w'][:,0]=1
        buf.write(struct.pack('<BII',1,len(p),f.size));buf.write(vertices.tobytes());buf.write(f.astype('<u2').tobytes())
    return buf.getvalue()

def high_twintails():
    """使用温音的头发和发结，按玩家头骨尺寸重新贴合，保留发尾的两根摆动骨。"""
    parts=[]
    with (ROOT/'PlayerB-NpcHead-twintail.bytes').open('rb') as stream:
        fmt,count=struct.unpack('<4sI',stream.read(8))
        if fmt!=b'PBM2':raise ValueError('温音头模格式不符')
        for _ in range(count):
            mat,n,ix=struct.unpack('<BII',stream.read(9))
            buf=stream.read(n*68);faces=stream.read(ix*2)
            if (mat&63) not in (1,14):continue
            vertices=np.frombuffer(buf,dtype=np.uint8).reshape(n,68).copy()
            positions=vertices[:,:12].view('<f4')
            positions[:,0]*=1.041
            positions[:,1]+=.011
            positions[:,2]+=.003
            parts.append(struct.pack('<BII',mat,n,ix)+vertices.tobytes()+faces)
    return struct.pack('<4sI',b'PBM2',len(parts))+b''.join(parts)

if __name__=='__main__':
    target=ROOT/'PlayerHairstyles.bytes'
    with io.BytesIO() as out:
        out.write(b'AHR1'+struct.pack('<I',36))
        for k in range(36):
            asset=high_twintails() if k==24 else encode(shape(k))
            out.write(struct.pack('<I',len(asset)));out.write(asset)
        target.write_bytes(out.getvalue())
