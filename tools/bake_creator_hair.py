"""Bake the selectable hair meshes in the shipped player's rest-pose coordinate system."""
import io
import math
import struct
from pathlib import Path
import numpy as np
from scipy.interpolate import PchipInterpolator

ROOT = Path(__file__).resolve().parents[1] / 'Assets/Resources/Characters'
TAU = 2 * math.pi
VERTEX = np.dtype([('p','<f4',3),('n','<f4',3),('bones','u1',4),('w','<f4',4)])

def surface(points):
    rings, sides, _ = points.shape
    faces = []
    for j in range(rings-1):
        for i in range(sides):
            a=j*sides+i; b=j*sides+(i+1)%sides
            faces.extend([(a,b,a+sides),(b,b+sides,a+sides)])
    p=points.reshape(-1,3); f=np.asarray(faces)
    tri=p[f]
    if np.sum(tri[:,0]*np.cross(tri[:,1],tri[:,2]))<0: f=f[:,::-1]
    n=np.zeros_like(p); tri=p[f]; fn=np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0])
    for i in range(3): np.add.at(n,f[:,i],fn)
    n/=np.maximum(1e-12,np.linalg.norm(n,axis=1)[:,None])
    return p,n,f

def cap(style):
    a=np.arange(64)*TAU/64; x=np.sin(a); front=np.cos(a)
    t=np.linspace(.004,1,25)[:,None]
    edge=1.73-.65*front
    # Fringe and nape are one continuous sculpted surface.
    if style in (6,7,8,25,35):edge+=.10*(1-front)
    if style in (2,17,18,20):edge+=.11*np.cos(9*a)+.06*np.cos(15*a)
    if style in (3,5,16,22):edge+=.30*x*front
    if style in (4,23,35):edge+=.13*front
    if style in (9,10,24,26,27,28,29,32,33,34):edge-=.17*front
    phi=t*edge
    rx,ry,rz=.132,.147,.132
    if style==1:rx,ry,rz=.125,.135,.121
    if style==4:edge+=.23*np.exp(-((np.abs(x)-.36)/.24)**2)*np.maximum(front,0)-.10*np.maximum(front,0)**12
    if style==22:edge+=.31*np.maximum(-x,0)-.28*np.maximum(x,0)
    if style==23:edge=1.47+.08*(1-front)
    if style==12:edge=1.95-.79*front
    phi=t*edge
    if style==12:rx,ry,rz=.203,.206,.166
    if style in (7,8,15,34,35):rx+=.010;rz+=.008
    y=1.374+ry*np.cos(phi)
    if style==13:y=np.minimum(1.55,1.375+.22*np.cos(phi))
    p=np.stack([rx*np.sin(phi)*x,y,-.020+rz*np.sin(phi)*front],axis=2)
    down={6:.035,7:.075,8:.165,15:.13,16:.044,17:.065,18:.13,23:.022,29:.095,34:.16,35:.16}.get(style,0)
    if down:
        p[:,:,1]-=down*t**4*np.clip((.85-front)*1.7,0,1)
        p[:,:,0]+=(.014 if style in (15,16,17) else .004)*x*t**4
    if style in (12,14,5):
        bump=(.010 if style==12 else .005)*np.sin(10*a+3*phi)*np.sin(8*phi)*np.sin(phi)
        p[:,:,0]+=x*bump;p[:,:,2]+=front*bump
    return surface(p)

def lock(path, widths, depth=1):
    path=np.array(path,float); widths=np.array(widths)
    u=np.linspace(0,len(path)-1,max(14,len(path)*5))
    centers=PchipInterpolator(np.arange(len(path)),path,axis=0)(u)
    r=np.interp(u,np.arange(len(path)),widths)
    tangent=np.gradient(centers,axis=0);tangent/=np.maximum(1e-9,np.linalg.norm(tangent,axis=1)[:,None])
    axis=np.tile([0.,0.,1.],(len(u),1))
    axis[np.abs(tangent[:,2])>.93]=[0.,1.,0.]
    side=np.cross(axis,tangent);side/=np.linalg.norm(side,axis=1)[:,None];other=np.cross(tangent,side)
    a=np.arange(16)*TAU/16
    return surface(centers[:,None,:]+r[:,None,None]*(np.cos(a)[None,:,None]*side[:,None,:]+depth*np.sin(a)[None,:,None]*other[:,None,:]))

def ball(center,scale):
    a=np.arange(20)*TAU/20;t=np.linspace(.002,math.pi-.002,14)[:,None]
    return surface(np.stack([np.sin(t)*np.cos(a),np.cos(t)*np.ones_like(a),np.sin(t)*np.sin(a)],2)*scale+center)

def shape(k):
    meshes=[cap(k)]
    def strand(path,widths,depth=.85):meshes.append(lock(path,widths,depth))
    def bead(p,r):meshes.append(ball(p,r))
    if k in (2,3,4,16,17,18,22,35):
        signs=[1] if k==22 else [-1,1]
        for side in signs:
            if k==35:
                strand([(side*.074,1.477,.052),(side*.105,1.418,.073),(side*.105,1.307,.070)], [.018,.033,.032])
            else:
                for j in range(3 if k!=2 else 5):
                    f=(j+1)/6
                    start=(side*.01*f,1.505,-.025+f*.070)
                    mid=(side*(.055+f*.039),1.488-j*.008,.065+f*.020)
                    end=(side*(.094+f*.023),1.403-j*.009+(0.032 if k==2 else 0),.048-j*.009)
                    strand([start,mid,end],[.012,.029,.001])
    if k in (5,12,14,15):
        rings=3 if k!=15 else 1
        for j in range(rings):
            for i in range(12):
                a=TAU*(i+.42*j)/12; phi=.40+.47*j
                if k==12:
                    # The thick crown is continuous; keep soft coil clusters embedded in its surface.
                    phi=.37+.39*j
                    x=.179*math.sin(phi)*math.sin(a); z=-.020+.145*math.sin(phi)*math.cos(a)
                    y=1.374+.179*math.cos(phi)
                    bead([x,y,z],[.034,.032,.034])
                    continue
                radius=(.177 if k==12 else .132)*math.sin(phi)
                x=radius*math.sin(a);z=-.022+radius*math.cos(a)
                y=1.374+(.189 if k==12 else .139)*math.cos(phi)
                if k in (5,14):
                    z=-.023+.108*math.sin(phi)*math.cos(a)
                    y+=.009
                    if k==14 and j==2 and math.cos(a)<.55:
                        for down in range(1,4):
                            bead([x*(1+.018*down),y-.029*down,z+.008*math.sin(down*2)],[.032,.032,.030])
                if k==15:
                    if math.cos(a)>.55:continue
                    strand([(x*2.2,y-.03,z*2),(x*2.65,1.385,z*2.3),(x*2.1,1.318,z*2.5),(x*2.55,1.25,z*2.2),(x*2.2,1.195,z*2.1)],[.008,.036,.028,.035,.006])
                else:
                    r=.037 if k==12 else .030
                    bead([x,y,z],[r,r*(1.15 if k==14 else .9),r])
    if k in (9,11,24,25,26,27,30,31):
        both=k in (11,24,25,31)
        for side in ([-1,1] if both else [1]):
            high=k in (24,26); x0=(.105 if both or k==27 else .025)*side
            y0=1.46 if high else 1.335;z0=-.070 if both or k==27 else -.132
            x1=side*(.177 if both or k in (27,30) else .089)
            path=[(x0,y0,z0),(x1,y0+(.03 if high else -.025),z0-.038),(x1*1.12,y0-.085,z0-.034),(x1*1.05,y0-.170,z0+.013),(x1*1.08,y0-.209,z0+.027)]
            if k in (11,30,31):
                for j in range(6):
                    u=j/5;x=x0*(1-u)+x1*u;y=y0-.20*u;z=z0+.113*u
                    if k==30:
                        x=side*(.100+.042*math.sin(.6+2*u));z=-.045+.145*u
                    if k==31: bead([x,y,z],[.041-.014*u,.037-.009*u,.031])
                    else:
                        for d in [-1,1]:bead([x+d*.014,y+d*.012,z],[.029-.009*u,.031,.024])
            else:strand(path,[.025,.046,.052,.036,.005])
    if k in (10,28,29):
        for sign in ([-1,1] if k==28 else [0]):
            bead([sign*.113,1.492 if sign else 1.524,-.055],[.057,.057,.052])
    if k==19:
        for j in range(6):
            z=-.12+j*.042
            strand([(0,1.44,z),(0,1.53,z),(0,1.574+.018*math.sin(j*.64),z-.013)],[.034,.029,.002])
    if k==20:
        for ring,count in [(0,1),(.6,8),(1.03,13)]:
            for i in range(count):
                a=TAU*i/count; vec=np.array([math.sin(ring)*math.sin(a),math.cos(ring),math.sin(ring)*math.cos(a)])
                c=np.array([0.,1.375,-.017]);strand([c+vec*.115,c+vec*.153,c+vec*.199],[.027,.030,.001])
    if k==21:strand([(0,1.466,-.09),(0,1.514,-.031),(0,1.526,.048),(0,1.511,.080)],[.038,.071,.063,.022])
    if k==17:
        for side in [-1,1]:
            for j in range(3):
                strand([(side*.101,1.42,-.062+j*.026),(side*(.127+j*.003),1.347,-.052+j*.022),(side*(.143+j*.004),1.282+j*.015,-.055+j*.022)],[.019,.026,.002])
    if k==32:
        for j in range(32):
            a=TAU*j/32;bead([.124*math.sin(a),1.452+.011*math.sin(2*a),-.018+.110*math.cos(a)],[.024,.021,.021])
    if k==33:
        for x in np.linspace(-.095,.095,7):
            path=[(x,1.38+.124*math.sqrt(max(.08,1-(x/.132)**2))*math.sin(a),-.02+.133*math.cos(a)) for a in np.linspace(.57,2.93,14)]
            strand(path,[.010]*14)
    if k==34:
        for sign in [-1,1]:strand([(sign*.113,1.432,.045),(sign*.125,1.41,-.035),(sign*.061,1.405,-.13),(0,1.398,-.152)],[.014,.022,.018,.01])
    return meshes

def encode(meshes):
    buf=io.BytesIO();buf.write(b'PBM1'+struct.pack('<I',len(meshes)))
    for p,n,f in meshes:
        vertices=np.zeros(len(p),VERTEX);vertices['p']=p;vertices['n']=n
        vertices['bones'][:,0]=2;vertices['w'][:,0]=1
        buf.write(struct.pack('<BII',1,len(p),f.size));buf.write(vertices.tobytes());buf.write(f.astype('<u2').tobytes())
    return buf.getvalue()

def original():
    with (ROOT/'PlayerB-PaintedCore.bytes').open('rb') as f:
        f.read(8)
        for _ in range(2):
            mat,v,i=struct.unpack('<BII',f.read(9))
            data=f.read(v*68);indices=f.read(i*2)
        assert mat==1
        raw=np.frombuffer(data,dtype=np.uint8).reshape(v,68)
        return b'PBM1'+struct.pack('<IBII',1,1,v,i)+raw[:,:44].copy().tobytes()+indices

if __name__=='__main__':
    with (ROOT/'PlayerHairstyles.bytes').open('wb') as out:
        out.write(b'AHR1'+struct.pack('<I',36))
        for k in range(36):
            asset=original() if k==0 else encode(shape(k))
            out.write(struct.pack('<I',len(asset)));out.write(asset)
