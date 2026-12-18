"""Cast eye study. Build one head per catalog key with aligned socket, lid, globe & iris surfaces."""
import os, math, json, csv, random, struct, sys
from pathlib import Path
from functools import lru_cache
from math import pi, sin, cos
import numpy as np

here=Path(__file__).resolve().parent
work=Path(os.environ['WEN_OUT'])
V=np.dtype([('p','<f4',3),('n','<f4',3),('b','u1',4),('w','<f4',4),('lit','u1',3),('shade','u1',3),('mode','u1'),('ao','u1'),('uv','<f4',2)])
scale=np.array([-820.,-820.,820.])
origin=np.array([0.,1386.,0.])

def read(path):
    data=path.read_bytes()
    fmt,n,m=struct.unpack_from('<4sII',data)
    assert fmt==b'WEN2' and len(data)==12+60*n+4*m
    return np.frombuffer(data,V,n,12),np.frombuffer(data,'<u4',m,12+60*n).reshape(-1,3)

def table():
    with open(here/'造型表.tsv',encoding='utf-8-sig') as f:
        return list(csv.reader(f,delimiter='\t'))[1:]

def rgb(s):
    return np.frombuffer(bytes.fromhex(s),'u1').astype(float)

def smooth(x):
    t=x.clip(0.,1.)
    return t*t*(3-2*t)

def unit(p):
    return p/np.maximum(1.e-9,np.linalg.norm(p,axis=-1,keepdims=True))

@lru_cache(None)
def loft(m,k):
    i=np.arange((m-1)*k,dtype=np.int32)
    j=np.where((i+1)%k==0,i-k+1,i+1)
    return np.stack([i,j,i+k,j,j+k,i+k],1).reshape(-1,3)

def sections(points,steps):
    p=np.array(points,float)
    p=np.vstack([2*p[0]-p[1],p,2*p[-1]-p[-2]])
    a,b,c,d=p[:-3,None],p[1:-2,None],p[2:-1,None],p[3:,None]
    t=np.arange(steps)[None,:,None]/steps
    q=b+.5*t*(c-a+t*(2*a-5*b+4*c-d+t*(3*(b-c)+d-a)))
    return np.vstack([q.reshape(-1,5),p[-2]])

def build(row,base,parts):
    key,label,age,sex,cut,attrs,hair,skin,accent,source=row
    rng=random.Random(key)
    U=rng.uniform
    f=set(attrs.split(','))
    male=sex=='M'
    old=int(age)>=56
    child=int(age)<17
    man=male and not child
    laugh=key in {'res_grandpa','res_baker','keeper_phone2','racer_0'}
    closed=key in {'res_grandpa','res_baker','keeper_phone2'}
    if 'glasses' in source:f.add('glasses')
    if 'worker' in source or 'officer' in source:hair='3B3131'
    hair=rgb(hair)*[1.19,1.14,1.13]+[10,6,6]
    hair*=U(.92,1.06)
    skin=rgb(skin)
    accent=rgb(accent)
    ink=hair*.47+[9,6,8]
    pieces=[]
    def add(group,v,t):
        pieces.append((group,v,t))
    def tube(group,points,color,mode=0,k=10,steps=4,guide=(0,0,1)):
        # Parallel sections along a curved spine. The forward axis sets the flattened side.
        s=sections(points,steps)
        p=s[:,:3]
        w=np.maximum(.04,s[:,3:4,None])
        h=np.maximum(.04,s[:,4:5,None])
        tangent=unit(np.gradient(p,axis=0))
        a=unit(np.cross(tangent,guide))
        for j in range(len(a)):
            if np.dot(a[j],a[j])<.5:a[j]=a[j-1] if j else [1,0,0]
            if j and np.dot(a[j],a[j-1])<0:a[j]*=-1
        b=unit(np.cross(tangent,a))
        theta=2*pi*np.arange(k)/k
        x=a[:,None]*np.cos(theta)[None,:,None]
        y=b[:,None]*np.sin(theta)[None,:,None]
        pos=p[:,None]+x*w+y*h
        norm=unit(x/w+y/h)
        v=np.zeros(len(p)*k,V)
        v['p']=(pos.reshape(-1,3)-origin)/scale
        v['n']=norm.reshape(-1,3)*[-1,-1,1]
        v['b'][:,0]=2
        v['w'][:,0]=1
        v['lit']=np.clip(color,0,255)
        v['shade']=np.clip(np.multiply(color,[.51,.47,.5])+[5,4,7],0,255)
        v['mode']=mode
        v['ao']=255
        if mode==3:
            v['uv'][:,0]=np.tile(np.cos(theta),len(p))
            v['uv'][:,1]=np.repeat(np.cumsum(np.linalg.norm(np.gradient(p,axis=0),axis=1))/85,k)
            v['ao']=np.repeat(np.interp(np.linspace(0,1,len(p)),[0,.29,.83,1],[105,245,255,203]),k)
        add(group,v,loft(len(p),k))
    def bulb(group,x,y,z,w,h,d,color,mode=0):
        tube(group,[(x,y-h*cos(a),z,w*sin(a),d*sin(a)) for a in np.linspace(0,pi,13)],color,mode,16,1)
    def lock(pts,tone=1,guide=(0,0,1),group='后发'):
        tube(group,pts,hair*tone,3,12,5,guide)

    # Warp the eye socket, globe, cornea, rim and liner in the same local coordinates.
    v,t=base
    v=v.copy()
    p=v['p']*scale+origin
    x,y,z=p.T.copy()
    r=np.abs(x)
    side=np.sign(x)
    front=smooth((z-12)/23)
    orbit=smooth((r-1)/10)*smooth((75-r)/16)*smooth((34-np.abs(y-260))/20)*front
    eyeH=U(.67,.84) if man else U(.78,1.065)
    if old:eyeH=U(.43,.61)
    if child:eyeH=1.065
    if closed:eyeH=.157 if key=='res_grandpa' else .205
    eyeW=U(.85,.985) if man else U(.871,1.045)
    cant=U(-.088,.072)+(.073 if old else -.05 if 'solemn' in f else 0)
    gap=U(-1.75,1.82)
    jaw=U(.061,.113) if man else U(-.041,.092)
    chin=U(3,7) if man else U(-4.,5.)
    if child:chin=-7
    smile=U(-.3,1.3)+(3.1 if 'grin' in f else -4.2 if 'solemn' in f else 0)
    mouth=front*smooth((27-abs(y-310))/13)*smooth((48-r)/24)
    lower=smooth((y-280)/57)*smooth((392-y)/38)
    factor=U(.98,1.04) if man else U(.95,1.01)
    p[:,0]=(x+side*((r-34)*(eyeW-1)+gap)*orbit+x*lower*jaw*smooth((z+32)/92)+
            x*mouth*(.19 if 'grin' in f else .064 if man else U(-.07,.07)))*factor
    p[:,1]+=((y-260)*(eyeH-1)+(r-34)*cant)*orbit+lower*chin*smooth((z+34)/90)-mouth*smile*(np.minimum(r/20,1.12))**1.6
    if closed:
        p[:,1]+=orbit*((r-34)**2*.012-3.25)
    nose=np.exp(-((r/10)**2+((y-285)/18)**2))*front
    p[:,2]+=nose*(U(.5,2.45) if man else U(-1.6,1.25))+lower*front*(3 if man else -1)
    # Counter-warp auxiliary painting coordinates only, never iris UVs.
    mask=(v['mode']==12)|(v['mode']==11)
    v['uv'][mask,0]+=p[mask,1]-y[mask]
    v['uv'][mask,1]-=(p[mask,0]-x[mask])/.978
    v['p']=(p-origin)/scale
    # Brow mass, nose, lips, iris pigment and age.
    brow=U(1.14,1.47) if man else U(.92,1.36)
    iris=rgb(rng.choice(['925234','784535','89503F','71443B','965832','875137','624340']))
    browAngle=U(-.045,.086)+(-.065 if 'solemn' in f else .03)
    tint=(skin-rgb('F4B080'))*.68+([-5,-9,-9] if man else [0,0,0])
    flip=rng.choice([-1,1])
    keep=cut in ('bob','long','waves','braid','bun','ponytail','twins','fringe')
    bangLength=U(-.03,.155) if cut=='fringe' else U(-.22,.015)
    skew=U(-13,17)
    for i,(name,sl,tri) in enumerate(parts):
        if laugh and 21<=i<=27:continue
        if i==1 and key!='player_default':continue
        if i in (6,7,8,14,15,16) and 'pearl' not in f:continue
        if i>=116 and not keep:continue
        if 'cap' in f and i>=75:
            v['p'][sl,1]=np.minimum(v['p'][sl,1],(1386.-199)/820)
        if i in (94,95,96,113,114,115) and male:continue
        if male and name.startswith(('睫毛扇','下睫','小雀斑','泪痣','卧蚕','唇珠','唇峰','眼尾晕染','眼下亮','外眼角','下唇蜜色')):continue
        if i==74 and 'freckles' not in f:continue
        u=v[sl]
        if i>=75:
            group='前发' if i>=116 else '发顶'
            col=hair*(float(u['lit'][0,0])/144)
            u['lit']=np.clip(col,0,255)
            u['shade']=np.clip(col*[.48,.45,.49]+[5,4,6],0,255)
            if i>=116:
                wt=smooth((y[sl]-160)/65)
                u['p'][:,1]-=wt*(y[sl]-165)*bangLength/820
                u['p'][:,0]-=skew*wt*smooth((82-r[sl])/33)/820
                u['p'][:,2]+=wt*max(0,bangLength)*22/820
                if flip<0:
                    u['p'][:,0]*=-1
                    u['n'][:,0]*=-1
                    tri=tri[:,::-1]
        else:
            group='脸与耳' if i<18 else '五官'
            if 28<=i<=35:
                group=('眼球','虹膜','上睑','下睑')[i%4]+('.L' if i<32 else '.R')
            if i in (9,17):
                group='眉'
                u['lit']=np.clip(hair*(.59 if old else .76)+[8,4,4],0,255)
                u['p'][:,1]-=((y[sl]-235)*(brow-1)+(r[sl]-35)*browAngle+(5 if man else 0))/820
                u['p'][:,2]+=.0015
            elif i in (29,33):u['lit']=iris
            elif i in (0,2,3,4,5,10,11,12,13,30,31,34,35):
                for field in ['lit','shade']:u[field]=np.clip(u[field]+tint,0,255)
            elif male and 21<=i<=27:
                u['lit']=np.clip(u['lit']*[.87,.88,.85]+[0,12,8],0,255)
            if i in (0,2,10):
                # Remove the baked fringe and pearl drop AO from the shared base.
                exposed=np.maximum(smooth((244-y[sl])/21)*smooth((z[sl]-5)/35),
                                   smooth((r[sl]-57)/14)*smooth((y[sl]-254)/22))
                u['ao']=u['ao']+(255.-u['ao'])*exposed*.93
            if i in (0,30,31,34,35) and male:
                smooth_ao=smooth((r[sl]-38)/14)*smooth((74-r[sl])/10)*smooth((y[sl]-245)/14)
                u['ao']=u['ao']+(255.-u['ao'])*smooth_ao*.98
                lift=np.exp(-((r[sl]-49)/21)**2-((y[sl]-271)/17)**2)*front[sl]
                u['lit']=np.clip(u['lit']+lift[:,None]*[-4,16,11],0,255)
            if i in (29,33):
                u['uv'][:,1]*=max(.63,eyeH/eyeW)
            if closed and i in (28,32):
                # Narrow laughing eyes show a warm occlusion line below the lashes.
                u['lit']=[103,60,43]
                u['shade']=[79,41,29]
            if closed and i in (29,33):u['uv'][:,1]*=.4
            if i in (37,56) and male:
                rr=r[sl]
                u['p'][:,0]+=np.sign(x[sl])*np.maximum(rr-54,0)*.82/820
                u['p'][:,2]+=np.maximum(rr-54,0)*.91/820
                u['lit']=[75,40,34]
            if i>=36:group=('睫毛.L' if i<55 else '睫毛.R')
        add(group,u,tri)

    # Underlayer closes the exposed base of the skull below the cut.
    for s in [-1,1]:
        lock([(s*41,222,-51,17,10),(s*45,269,-55,27,26),(s*46,294,-44,24,20),
              (s*42,315,-24,11,9),(s*39,319,-20,.5,.3)],.69,(s,0,-1))
    # Short cuts: forelock arcs from the part to hairline, with separate tip silhouettes.
    if not keep and 'cap' not in f:
        part={'quiff':28,'crop':0,'part':32,'feather':18,'toss':15,'soft':6,'pixie':38}[cut]+U(-9,9)
        if cut=='pixie':flip=1
        if cut=='feather':part=U(5,35)
        cropStyle=random.Random('crop.'+key).choice(['buzz','rake','short'])
        if key in ('life_chef','keeper_phone2'):cropStyle='buzz'
        if key in ('res_cook','life_maker'):cropStyle='rake'
        for j in range(11):
            q=(j-5)/5
            sweep=1 if q*76<part else -1
            tip={'quiff':210,'crop':218,'part':223,'feather':191,'toss':236,'soft':230,'pixie':229}[cut]
            end=tip+U(-12,9)+abs(q)*4
            xx=71*q
            root=part*.45+xx*.55
            if cut=='crop':
                root=xx*.92
                if cropStyle=='buzz':end-=20
                if cropStyle=='rake':end-=7
                if cropStyle=='short':end+=6
            wave=U(0,16) if cut in ('toss','soft') else 3
            puff=U(-4,7)+(11 if cut in ('quiff','feather','pixie') else 0)
            w=U(10,16) if cut!='crop' else U(8,11)
            push=21 if cut=='pixie' else 13 if cut in ('quiff','part','feather') else 5
            zz=1-.5*q*q
            if cut=='crop' and cropStyle=='rake':
                sweep=flip
                push=U(12,26)
                puff=U(-3,6)
            if cut=='crop' and cropStyle=='buzz':
                lock([(flip*root,169+q*q*14,16,6,6),(flip*xx*.91,159+q*q*24,47*zz,11,11),
                    (flip*xx,171+q*q*18,69*zz,11,9),(flip*(xx+U(-9,8)),end+3,76*zz,1,1)],U(.83,1.07),group='前发')
                continue
            lock([(flip*root,162+q*q*13,14,5,5),
                  (flip*(root*.68+xx*.32+sweep*wave),153-puff+q*q*27,49*zz,w*.89,9),
                  (flip*(root*.33+xx*.67+sweep*(wave-push*.38)),178-puff*.64+q*q*15,76*zz,w,11),
                  (flip*(xx+sweep*(wave*.55+5)),end-20,91*zz,w*.67,8),
                  (flip*(xx-sweep*(push+U(-5,7))),end,87*zz,.07,.08)],U(.83,1.09),group='前发')
        for s in [-1,1]:
            for j in range(4 if cut in ('pixie','toss','feather') else 2):
                z=49-j*24
                lock([(s*49,166,z*.55,8,8),(s*80,188,z,12,10),(s*88,211+j*4,z-7,10,8),
                      (s*U(91,101),233+j*7+U(-17,5),z-36,.12,.12)],U(.82,1.08),(s,0,.28))
        if cut in ('pixie','toss','part','soft'):
            for s in [-1,1]:
                lock([(69*s,206,-17,6,5),(79*s,244,-32,12,9),(75*s,276,-43,11,8),(89*s,293,-60,.1,.1)],.88,(s,0,.2))
            for j in range(3):
                m=flip*(1 if j!=1 else -1)
                lock([(m*(-12+j*8),153,20,4,4),(m*21,139-j*3,23,6,4),(m*43,136+j*3,35,2,3),
                      (m*U(46,61),127+j*7,49,.1,.08)],1.02)
        if cut in ('toss','feather','part','pixie','quiff'):
            if cut=='part' and key!='player_default':
                flip=1 if random.Random(key+'-part').random()>.45 else -1
            # Long, overlapping side sweeps break up the repeated hairline.
            sign=flip
            def sweep(points,tone):
                lock([(sign*x0,y0,z0,w,h) for x0,y0,z0,w,h in points],tone,group='前发')
            for j in range(4):
                lift=U(-6,6)
                if cut in ('toss','pixie'):lift+=8
                if cut in ('quiff','feather'):lift-=12 if cut=='feather' else 5
                sweep([(28,156,35,6,6),(3-j*7,151+j*8,69,13,10),(-30-j*6,176+j*9+lift,86-j*4,15,9),
                       (-64-j*3,187+j*11+lift,67-j*5,10,8),(-94,177+j*11+lift,34,.1,.1)],U(.89,1.12))
            sweep([(19,153,39,7,5),(42,160,62,13,9),(63,183,65,13,10),(80,197,53,9,6),(96,189,36,.1,.1)],1.01)
            if cut=='feather':
                for j in range(3):
                    offset=U(-16,11)
                    sweep([(23+offset,170,59,4,3),(29+offset,150-j*4,56,12,10),
                        (21+offset,141-j*4,31,12,10),(offset-6,143-j*3,14,8,6),
                        (-28+offset,139-j*3,-6,.1,.1)],1.03)
            if cut in ('toss','pixie'):
                sweep([(19,160,50,4,5),(10,179,89,12,9),(-19,206,98,12,8),(-50,223,82,8,6),(-77,212,65,.1,.1)],1.08)
                sweep([(22,150,50,4,4),(14,169,86,6,5),(-9,202,99,6,6),(-16,226,93,3,4),(-9,240,95,.1,.1)],1.09)
    if cut in ('long','fringe','waves','bob','pixie'):
        length={'long':464,'fringe':395,'waves':438,'bob':324,'pixie':298}[cut]+U(-25,18)
        for j in range(13):
            a=(j-6)*pi/12
            h=sin(a)
            b=cos(a)
            end=length+U(-13,16)-(18 if h>.8 else 0)
            curve=U(-8,9) if cut=='waves' else U(-3,4)
            fall=max(0,end-320)
            pts=[]
            for k,(y0,rad,w,d) in enumerate([(177,50,9,9),(222,81,17,17),(260,87,17,17),
                    (265+(end-265)*.35,86+curve,18,17),(265+(end-265)*.72,81-curve,17,14),(end,71+curve,.1,.1)]):
                sway=(14*sin(k*2.1+a*1.4) if cut=='waves' and k>2 else 0)
                pts.append((h*rad+sway,y0,-b*(rad+6)-14-max(0,(k-2)/3)*fall*.27,w,d))
            lock(pts,U(.68,1.03),(h,0,-b))
        for s in [-1,1]:
            end=length-13+U(-15,7)
            lock([(60*s,188,46,7,6),(80*s,224,36,12,9),(80*s,264,40,8,7),
                  (s*87,(end+255)/2,36,5,5),(s*68,min(368,end),48,.1,.1)],1.07,(s,0,.6))
    if keep and cut in ('fringe','twins','long') and key not in ('life_designer','qiao'):
        for j in range(-4,5):
            xx=12*j
            zz=96-.0062*xx**2
            h=U(-6,6)
            lock([(xx*.54,164,52,5,4),(xx*.86,182,zz-12,12,9),(xx,213+h,zz,10,6),
                (xx+skew*.72,229+h,zz-1,6,4),(xx+skew,235+h,zz-7,.12,.12)],U(.91,1.06),group='前发')
    if keep and (cut in ('waves','braid') or key in ('landlady','life_ning','qiao','life_designer','life_librarian')):
        for s in [-1,1]:
            for j in range(3):
                lock([(s*20,155,17,8,8),(s*56,170,64-j*10,16,12),(s*(83+3*j),210,49-j*14,15,14),
                    (s*88,252,35-j*19,15,15),(s*96,282,17-j*26,12,12),(s*82,308,5-j*24,8,7),
                    (s*66,301,24-j*21,.1,.1)],U(.86,1.06),(s,0,.4))
    if cut in ('ponytail','braid','twins','bun'):
        for s in ([-1,1] if cut=='twins' else [rng.choice([-1,1])]):
            xx=s*(84 if cut=='twins' else 13)
            zz=-43 if cut=='twins' else -90
            yy=176 if cut=='bun' else U(187,235)
            if cut=='bun':
                bulb('发髻',xx,yy,zz,49,43,46,hair*.82,3)
                for j in range(8):
                    a=pi*j/4
                    lock([(xx-38,yy,zz,6,6),(xx-22,yy+35*cos(a),zz+34*sin(a),15,10),
                        (xx+12,yy+37*cos(a-.45),zz+39*sin(a-.45),16,11),(xx+44,yy,zz,.1,.1)],U(.84,1.1),(0,cos(a),sin(a)))
            elif cut=='braid':
                for j in range(10):
                    bulb('辫子',xx+(-1)**j*8,yy+j*21,zz-12-j*4,26-j*1.4,23-j*.8,23-j,hair*U(.78,1.05),3)
                bulb('发饰',xx,yy+208,zz-52,15,8,16,accent)
            else:
                for j in range(8):
                    a=pi*j/4
                    lock([(xx,yy,zz,11,11),(xx+s*19+17*sin(a),yy+11,zz-32+16*cos(a),15,13),
                          (xx+s*27+21*sin(a),yy+71,zz-44+22*cos(a),15,13),
                          (xx+s*32+20*sin(a),yy+156,zz-51+24*cos(a),14,13),
                          (xx+s*31+26*sin(a),yy+U(193,259),zz-43+32*cos(a),.1,.1)],U(.75,1.08))
            bulb('发饰',xx,yy,zz,26,17,27,accent)
    if 'sidebraid' in f:
        for j in range(9):
            a=j*.152
            xx=39+55*sin(a)
            zz=82-54*(1-cos(a))
            yy=174+j*6.3
            for s in [-1,1]:
                lock([(xx-8,yy+s*4,zz+1,2,2),(xx-1,yy+s*4,zz+3,4,4),
                     (xx+6,yy+4,zz+1,3,3),(xx+10,yy+6,zz-3,.3,.4)],1.14 if s==1 else .78,group='侧编发')
    if 'glasses' in f:
        frame=rgb('473736') if not old else rgb('7A6051')
        power=.56 if key=='res_coder' else U(.59,1)
        for s in [-1,1]:
            pts=[]
            for a in np.linspace(0,2*pi,49):
                xx=35+28*np.sign(cos(a))*abs(cos(a))**power
                pts.append((s*xx,259+16*np.sign(sin(a))*abs(sin(a))**power,94-xx*.24,1.25,1.3))
            tube('镜框',pts,frame,0,9,1)
            tube('镜框',[(s*63,253,79,1.9,2),(s*69,253,77,2,2),(s*77,250,46,1.65,1.7),
                         (s*79,248,10,1.35,1.45),(s*78,263,-8,1.3,1.4)],frame,guide=(0,1,0))
            bulb('镜框',66*s,253,80,1.6,1,1,rgb('E7B46F'))
        tube('镜框',[(-9,257,94,1.55,1.55),(0,255,96,1.6,1.6),(9,257,94,1.55,1.55)],frame)
    if key=='life_creator':
        for a in np.arange(5)*2*pi/5:
            bulb('发饰',-75+10*cos(a),206+10*sin(a),71,7,8,7,rgb('F8E9C6'),7)
        bulb('发饰',-75,206,79,6,6,6,rgb('DEA350'))
    if 'cap' in f:
        c=rgb('E8B639' if 'worker' in source else '2C3A51' if 'officer' in source else '685545')
        bulb('帽子',0,181,-7,102,69,111,c)
        bulb('帽子',0,207,76,93,10,67,c*.79)
        bulb('帽子',0,176,103,12,13,4,accent)
    if 'phones' in f or 'band' in f:
        tube('发饰',[(100*cos(a),252-120*sin(a),-5,6,11) for a in np.linspace(0,pi,30)],ink if 'phones' in f else accent,0,12,2)
        if 'phones' in f:
            for s in [-1,1]:
                for i,col in enumerate([ink,accent,ink]):
                    bulb('耳机',s*(93+9*i),258,8,14-i*2,32-i*5,27-i*4,col)
    if f & {'pin','clip','bow'}:
        s=flip
        for j in range(2 if 'clip' in f else 1):
            tube('发饰',[(s*54,199+j*7,84,2.2,2.2),(s*69,208+j*7,77,2.3,2.3),(s*80,216+j*7,60,2.2,2.2)],accent)
        if 'bow' in f:
            if key=='life_designer':accent=rgb('AA3033')
            for j in (-1,1):bulb('发饰',s*86,209+16*j,62,23,17,15,accent*.78)
            bulb('发饰',s*84,209,73,9,9,9,accent)
    for s in [-1,1]:
        if 'ring' in f:
            tube('耳环',[(s*(84+6*cos(a)),299+15*sin(a),24+11*cos(a),1.7,1.8) for a in np.linspace(0,2*pi,28)],rgb('F3C777'),0,8,2,(s,0,-.5))
            bulb('耳环',s*79,283,18,5,5,7,rgb('DCA34E'))
        if 'flower' in f:
            for a in np.arange(5)*2*pi/5:
                bulb('耳环',s*(82+6*cos(a)),286+6*sin(a),23,4,4,4,rgb('FFEDCC'),7)
            bulb('耳环',s*79,284,22,3,3,3,rgb('D69C48'))
    if laugh or old or 'freckles' in f or 'stubble' in f:
        from scipy.interpolate import LinearNDInterpolator
        face=p[parts[0][1]]
        face=face[face[:,2]>20]
        sample=LinearNDInterpolator(face[:,:2],face[:,2])
        def surface(xx,yy,w):
            z=float(sample(xx,yy))
            assert 12<z<103, (key,xx,yy,z)
            return xx,yy,z+.24,w,w
        if laugh:
            # Curved inner lip and teeth follow the actual cheek surface in profile.
            width=22.8 if key!='racer_0' else 21.
            def smile_band(name,color,inner,depth):
                v=np.zeros(49*4,V)
                pts=[]
                faces=[]
                for j,u in enumerate(np.linspace(-1,1,49)):
                    envelope=(max(.002,1-u*u))**.86
                    top=305.5+chin*.46+2.7*envelope+u*(2.1 if key=='racer_0' else .75)
                    height=(11.2 if closed else 8.7)*envelope
                    if inner:
                        top+=1.18*envelope
                        height*=.55 if closed else .765
                    xx=u*width*(.90 if inner else 1.)
                    for k in range(4):
                        yy=top+height*k/3
                        pts.append([xx,yy,float(sample(xx,yy))+depth*min(1.,envelope*4.)])
                        if j and k:
                            i=j*4+k
                            faces.extend([(i-5,i-1,i),(i-5,i,i-4)])
                v['p']=(np.array(pts)-origin)/scale
                v['n'][:,2]=1
                v['b'][:,0]=2
                v['w'][:,0]=1
                v['lit']=rgb(color)
                v['shade']=rgb(color)
                v['mode']=2
                v['ao']=255
                add(name,v,np.array(faces))
            smile_band('笑弧','803D32',False,.5)
            smile_band('笑弧','FFE6C9',True,.82)
        for s in [-1,1]:
            if 'freckles' in f:
                for j in range(8):
                    xx,yy,zz,w,_=surface(s*U(28,53),U(275,286),U(.37,1.09))
                    bulb('雀斑',xx,yy,zz,w,w,.65,rgb('BB7550'),2)
            if old:
                for y0,x0,dx in [(207,0,26),(214,0,21),(270,23,26),(267,50,9),(302,24,6)]:
                    line=[surface(s*(x0+dx*a),y0+(11 if y0==302 else 1)*a+(2.0 if y0==270 else -1.5)*sin(a*pi),.05+.4*sin(a*pi)) for a in np.linspace(0,1,11)]
                    tube('笑纹',line,rgb('D49472'),2,6,1)
            if 'stubble' in f:
                for j in range(32):
                    xx=s*U(3,36)
                    yy=U(318,328)-abs(xx)*.26
                    tube('胡须',[surface(xx,yy,.61),surface(xx+.67,yy+2.6,.15)],ink,2,5,1)
    return pieces

def save(row,pieces):
    verts=[]
    indices=[]
    record=[]
    offset=0
    for group,v,t in pieces:
        verts.append(v)
        indices.append(t+offset)
        record.append([group,len(v),len(t)])
        offset+=len(v)
    v=np.concatenate(verts)
    t=np.concatenate(indices).astype('<u4')
    assert np.isfinite(v['p']).all() and t.max()<len(v)
    p=v['p']*scale+origin
    assert (p.min(0)>[-152,70,-240]).all() and (p.max(0)<[152,550,155]).all(), (row[0],p.min(0),p.max(0))
    path=work/row[0]
    path.with_suffix('.json').write_text(json.dumps(record,ensure_ascii=False),encoding='utf8')
    with path.with_suffix('.meshbin').open('wb') as f:
        f.write(struct.pack('<4sII',b'WEN2',len(v),t.size))
        v.tofile(f)
        t.tofile(f)

def generate(ids):
    base=read(work/'template.meshbin')
    a=b=0
    parts=[]
    for name,n,m,mat in json.loads((work/'parts.json').read_text(encoding='utf8')):
        t=base[1][b:b+m].astype(np.int32)-a
        assert 0<=t.min() and t.max()<n
        parts.append((name,slice(a,a+n),t))
        a+=n
        b+=m
    assert (a,b)==tuple(map(len,base))
    rows=[r for r in table() if not ids or r[0] in ids]
    assert not set(ids)-{r[0] for r in rows}
    for row in rows:save(row,build(row,base,parts))
    (work/'shots.txt').write_text(''.join(r[0]+'\n' for r in rows),encoding='utf8')
    print(len(rows),'heads generated')

if __name__=='__main__':generate(sys.argv[1:])
