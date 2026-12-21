"""陈志衡与温音的新版立绘造型。运行 python tools/sculpt_portrait_duo.py 烘焙这六个 PBM2 部件。"""
import numpy as np
from scipy.interpolate import CubicSpline, PchipInterpolator

import sculpt_character_samples as s
from sculpt_romance_npcs import rings, mesh_normals, IVORY

b = s.b
N = s.NO_SHELL
LIGHT = s.HAIR_LIGHT
BOW = s.BOW


def ellipse(n, power=1.0):
    angles = np.arange(n) * 2*np.pi/n
    ab = np.column_stack([np.cos(angles), np.sin(angles)])
    return np.sign(ab)*abs(ab)**power


def unit(v):
    return v/np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-10)


def band(out, material, bone, rows, power=1., n=20):
    """水平断面，行参数为高度、横向中心、纵深中心、半宽、半深。"""
    y, x, z, w, d = np.asarray(rows, float).T
    u, v = ellipse(n, power).T
    center = np.column_stack([x,y,z])
    points = np.tile(center[:,None,:], (1,n,1))
    points[:,:,0] += np.outer(w,u)
    points[:,:,2] += np.outer(d,v)
    out.append((material,bone,rings(points, center)))


def bead(out, material, bone, center, size, n=12):
    x,y,z = center
    w,h,d = size
    band(out, material|N, bone, [(y+h*np.sin(a),x,z,w*np.cos(a),d*np.cos(a))
                                for a in np.linspace(-1.52,1.52,8)], n=n)


def sweep(out, material, bone, path, guide=(0,0,1), n=10, steps=13, power=1.):
    """沿曲线铺收尖的椭圆截面。每个控制点给出中心和两个半径。"""
    strand = bone.startswith('tail') or (bone == 'head' and (material & ~N) in (b.HAIR, LIGHT))
    if strand:
        # 按弧长放样连续卷发，避免靠近发尾的急弯产生硬折线。
        path = np.asarray(path)
        knots = np.r_[0,np.cumsum(np.linalg.norm(np.diff(path[:,:3],axis=0),axis=1))]
        sample = np.linspace(0,knots[-1],40 if bone.startswith('tail') else steps)
        values = np.column_stack([CubicSpline(knots,path[:,:3],bc_type='natural')(sample),
                                  PchipInterpolator(knots,path[:,3:])(sample)])
    else:
        values = PchipInterpolator(np.arange(len(path)),path)(np.linspace(0,len(path)-1,steps))
    center = values[:,:3]
    tangent = unit(np.gradient(center, axis=0))
    wide = unit(np.cross(tangent,guide))
    deep = np.cross(wide,tangent)
    u,v = ellipse(n,power).T
    points = center[:,None,:] + (values[:,3:4]*wide)[:,None,:]*u[None,:,None]
    points += (values[:,4:5]*deep)[:,None,:]*v[None,:,None]
    mesh = rings(points,center)
    if strand:
        # 让颜色和细纹沿每一片发束弯曲，端盖沿用相邻一排的坐标。
        t = sample / knots[-1]
        uv = np.column_stack([np.tile(u,len(t)),points[:,:,1].ravel(),np.repeat(t,len(u))])
        uv = np.vstack((uv,[0,center[0,1],0],uv[:n],[0,center[-1,1],1],uv[-n:]))
        uv[:,2] += 2*(len(out)+1)
        mesh = (*mesh,uv)
    out.append((material,bone,mesh))


def line(out, mat, bone, path, r, **kwargs):
    sweep(out,mat|N,bone,[(*p,r,r) for p in path],n=7,**kwargs)


def face(out, singer):
    """分别控制下颌宽度、下巴前缘和颧骨转折。截面按高度、中心与左右/前后半径排列。"""
    if singer:
        profile = [(1.213,0,.073,.007,.011), (1.221,0,.056,.024,.041),
                   (1.238,0,.036,.051,.069), (1.263,0,.018,.079,.093),
                   (1.294,0,.003,.095,.112), (1.321,0,-.003,.098,.116),
                   (1.352,0,-.006,.099,.121)]
    else:
        profile = [(1.205,0,.072,.009,.014), (1.213,0,.058,.024,.043),
                   (1.232,0,.036,.053,.073), (1.252,0,.019,.074,.095),
                   (1.301,0,.001,.094,.116), (1.326,0,-.003,.097,.117),
                   (1.354,0,-.006,.098,.122)]
    profile += [(1.379,0,-.008,.101,.119), (1.424,0,-.016,.088,.092),
                (1.461,0,-.026,.046,.048), (1.475,0,-.026,.009,.011)]

    def sculpt(p):
        x,y,z = np.moveaxis(p,-1,0)
        def mass(cx,cy,w,h):
            return np.exp(-((abs(x)-cx)/w)**2-((y-cy)/h)**2)
        eye = 1.323 if singer else 1.329
        lip = 1.256 if singer else 1.253
        nose = 1.288 if singer else 1.287
        # 眉弓、眼眶和颧骨各有转折。中央鼻梁逐渐抬起，在鼻尖下方收住。
        relief = .0026*mass(.041,eye+.019,.032,.013) - .0032*mass(.041,eye,.027,.015)
        relief += .0046*mass(.055,eye-.023,.027,.021)
        relief += (.008 if singer else .011)*mass(0,nose+.020,.012,.031)
        relief += (.0068 if singer else .0094)*mass(0,nose,.010,.0115)
        relief += .0012*mass(.008,nose-.001,.006,.006)
        # 唇峰、下唇、颏唇沟与颏部的明暗由实际曲面形成。
        relief += .0027*mass(.004,lip+.003,.014,.005) + .0026*mass(0,lip-.004,.015,.005)
        relief -= .0010*mass(0,lip-.011,.020,.006)
        relief += .0018*mass(0,lip-.025,.022,.011)
        q = p.copy()
        q[...,2] -= relief*np.clip((z-.044)/.038,0,1)
        # 眼眶处取较平缓的横截面，让远侧眼角在转头时仍有空间。
        skull = b.loft(q,profile,2.03 + .28*np.exp(-((y-eye)/.041)**2))
        # 耳廓略向后倾，耳窝朝向前外侧。
        ear = b.ellipsoid(b.mirror_x(p),(.098,1.308,.014),(.014,.026,.014),15)
        bowl = b.ellipsoid(b.mirror_x(p),(.108,1.309,.026),(.008,.016,.008),15)
        ear = -b.mix_surface(-ear,bowl,.004)
        return b.mix_surface(skull,ear,.008)

    s.add(out,b.SKIN,'head',sculpt,((-.121,.121),(1.186,1.49),(-.14,.155)),.0024,7600)
    for side in (-1,1):
        if singer:
            bead(out,IVORY,'head',(side*.103,1.287,.025),(.009,.010,.009))
            continue
        # 细半框。上框与鼻托稍厚，下框逐渐变细，两侧镜腿藏进鬓角。
        t = np.linspace(0,2*np.pi,57)
        u,v = np.cos(t),np.sin(t)
        xx = .0445+.0375*np.sign(u)*abs(u)**.46
        yy = 1.331+.020*np.sign(v)*abs(v)**.54+.003*u
        rim = .00105+.00115*np.clip(v+.38,0,1)
        sweep(out,b.EYE|N,'head',[(side*x,y,.127-4.70*x*x,w,w)
                                  for x,y,w in zip(xx,yy,rim)],steps=len(t),n=8)
        line(out,b.EYE,'head',[(side*.081,1.339,.096),(side*.098,1.337,.068),
                               (side*.104,1.332,.012),(side*.104,1.318,-.012)],.0025,guide=(0,1,0))
        bead(out,IVORY,'head',(side*.081,1.340,.098),(.0017,.0016,.0011),8)
    if not singer:
        line(out,b.EYE,'head',[(-.009,1.336,.127),(0,1.339,.130),(.009,1.336,.127)],.0025)


def hair(out,singer):
    cap=s.sculpted_cap('singer' if singer else 'player')
    # 抬高额前发际线，并用斜向的短发片衔接头顶。
    if not singer:
        p = cap[0]
        p[:,1] += .035*np.clip((p[:,2]-.045)/.033,0,1)*np.clip((1.46-p[:,1])/.066,0,1)
        cap[1][:] = mesh_normals(p,cap[2])
    out.append((b.HAIR,'head',cap))

    def lock(rows, light=False, sign=1, guide=(0,0,1), bone='head'):
        sweep(out,(LIGHT if light else b.HAIR)|N,bone,
              [(sign*x,y,z,r,d*(.83 if bone=='head' else .95)) for x,y,z,r,d in rows],
              guide,n=10,steps=20,power=1.26)

    # 前额发片以毫米记控制点。薄片跨过发际线，外层发梢顺势挑开。
    def fringe(*points, light=False, sign=1):
        lock(np.array(points,float)*.001,light,sign)
    if singer:
        fringe((-18,1480,0,7,9),(17,1479,37,32,23),(72,1451,67,31,25),
               (101,1403,52,21,16),(121,1381,32,.7,.6))
        fringe((-22,1479,2,6,10),(-63,1465,33,35,30),(-113,1414,59,23,21),
               (-124,1385,41,.6,.8),light=True)
        fringe((-15,1472,-5,18,21),(19,1451,79,46,32),(49,1395,103,42,25),
               (86,1356,78,21,19),(119,1361,57,.6,.8))
        fringe((-18,1478,-15,19,20),(-54,1441,73,41,29),(-73,1381,92,34,21),
               (-100,1332,68,14,13),(-121,1323,48,.5,.5))
        fringe((-14,1472,42,5,9),(22,1454,94,26,12),(61,1415,107,23,16),
               (92,1384,90,11,7),(112,1386,68,.5,.6))
        fringe((-28,1466,29,11,16),(3,1423,101,32,21),(10,1384,118,25,16),
               (32,1353,115,11,7),(55,1349,101,.5,.5),light=True)
        fringe((-22,1462,23,14,17),(-27,1419,102,21,16),(-20,1378,116,18,12),
               (-6,1350,117,8,5),(11,1338,112,.3,.6))
        fringe((-19,1445,76,5,6),(-46,1400,115,13,9),(-49,1367,109,8,6),(-33,1343,110,.3,.3),light=True)
        fringe((1,1450,80,4,5),(43,1412,122,15,9),(69,1376,113,12,7),
               (95,1361,100,5,4),(120,1366,82,.3,.3),light=True)
        fringe((6,1445,87,3,5),(3,1395,130,7,4),(-3,1356,122,3.5,3),(-15,1343,116,.5,.5))
        fringe((-36,1440,84,6,6),(-73,1396,113,12,7),(-80,1357,96,7,4),
               (-94,1340,87,.4,.4),light=True)
    else:
        # 陈志衡发旋在右侧，额前留出不对称的三角形开口。
        fringe((-38,1479,-12,20,29),(16,1477,62,44,41),(65,1441,95,34,31),
               (112,1416,82,28,24),(153,1432,46,1,1))
        fringe((-27,1474,6,18,20),(-78,1449,74,36,28),(-93,1399,87,31,25),
               (-119,1360,70,16,13),(-154,1357,38,.7,.8))
        fringe((-35,1461,28,10,15),(-4,1445,98,32,24),(32,1399,112,31,21),
               (73,1381,102,18,12),(114,1390,80,.6,.6),light=True)
        fringe((-32,1484,34,8,6),(-53,1450,102,13,11),(-66,1399,121,7,6),
               (-54,1372,119,3,3),(-39,1365,109,.5,.4),light=True)
        fringe((-27,1453,67,10,11),(-9,1422,106,16,16),(0,1382,122,11,9),
               (-12,1359,118,5,4),(-29,1350,115,.4,.4))
        fringe((-30,1459,58,8,12),(-59,1415,111,17,13),(-67,1379,108,9,6),
               (-89,1360,94,.4,.4),light=True)
        fringe((12,1477,64,8,12),(29,1434,121,22,13),(74,1389,119,14,9),
               (121,1394,86,.4,.4))
        fringe((20,1449,87,5,8),(48,1410,126,12,8),(77,1360,105,10,6),
               (115,1352,84,.5,.5),light=True)
        fringe((-19,1458,55,6,7),(8,1413,118,9,6),(14,1377,120,4,3),(5,1355,114,.3,.3),light=True)
        fringe((8,1467,71,5,6),(50,1445,116,14,10),(112,1419,105,11,6),
               (144,1426,84,4,3),(161,1447,53,.4,.4),light=True)
        fringe((-59,1469,24,7,7),(-20,1500,63,22,16),(25,1510,66,15,9),
               (78,1493,45,8,6),(95,1473,31,.7,.7),light=True)
        fringe((-10,1486,39,3,5),(58,1501,67,12,7),(106,1476,56,13,10),
               (145,1479,28,.7,.7))
        fringe((-49,1475,9,3,4),(-12,1517,43,5,4),(39,1521,41,3,2),(59,1510,33,.4,.4))
        fringe((-12,1460,30,8,15),(-77,1465,43,27,25),(-127,1420,36,31,24),
               (-158,1414,30,13,9),(-168,1437,20,.6,.6),light=True)
    for sign in (-1,1):
        fringe((55,1465,-15,23,24),(107,1412,18,34,44),(112,1347,49,19,19),
               (99,1296,57,.4,.4),sign=sign)
        fringe((86,1439,-44,26,34),(128,1379,-24,27,41),(129,1343,-5,19,29),
               (157,1332,-25,.5,.5),sign=sign)
        fringe((108,1382,-60,21,26),(119,1327,-59,34,27),(112,1269,-53,17,22),
               (127,1254,-41,.7,.7),sign=sign)
        fringe((61,1452,48,5,6),(114,1431,75,14,9),(135,1403,65,12,7),(153,1405,34,.5,.5),sign=sign)
        fringe((89,1452,0,7,10),(133,1411,54,18,17),(146,1381,41,10,7),
               (162,1375,19,.5,.5),light=True,sign=sign)
        if singer:
            fringe((74,1374,-82,16,14),(113,1326,-48,33,35),(102,1272,-26,34,30),
                   (69,1235,-22,19,23),(34,1236,-18,.7,.7),sign=sign)
            fringe((72,1421,50,7,7),(98,1368,78,16,13),(99,1317,65,10,8),
                   (90,1284,65,5,4),(98,1260,72,.5,.6),sign=sign)
            fringe((81,1434,41,13,12),(117,1381,64,22,21),(116,1339,71,14,12),
                   (98,1295,63,8,6),(105,1269,56,.5,.5),light=True,sign=sign)
            fringe((80,1398,75,4,4),(86,1352,89,6,5),(90,1301,73,4,3),
                   (80,1274,78,.4,.4),sign=sign)
        else:
            fringe((72,1456,-25,24,23),(117,1387,-56,38,39),(130,1345,-66,18,23),
                   (168,1322,-54,.5,.7),sign=sign)
            fringe((84,1362,-75,27,28),(113,1298,-70,28,24),(117,1256,-62,12,15),
                   (142,1248,-50,.5,.7),light=True,sign=sign)
            fringe((79,1378,51,6,9),(109,1351,55,9,7),(111,1319,41,5,4),
                   (104,1304,32,.4,.7),sign=sign)
        # 后脑也按发旋分组，在斜俯视镜头下能读到从顶到颈的流向。
        for i in range(3):
            x = .015+.033*i
            lock([(.015*sign,1.469,-.022,.012,.022),(x*.52*sign+.018,1.443,-.119+i*.012,.041,.030),
                  (x+.015,1.366,-.143+i*.013,.036,.029),(x*1.22-.006,1.298,-.126+i*.012,.032,.022),
                  (x+.014,1.242+i*.015+(.021 if singer else 0),-.092,.002,.002)],i==1,sign)
        if not singer:
            lock([(.075,1.414,.058,.025,.017),(.112,1.369,.073,.021,.023),
                  (.142,1.349,.05,.012,.015),(.166,1.356,.037,.001,.001)],False,sign)
            continue
        lock([(.018,1.441,-.095,.018,.013),(.077,1.424,-.139,.020,.014),
              (.133,1.382,-.078,.028,.027),(.152,1.36,-.044,.012,.015)],True,sign)
        # 发结留在头骨，左右马尾各自随原摆动骨骼转动。
        for dy,dx in ((.057,.058),(-.047,.064)):
            sweep(out,BOW|N,'head',[(sign*.142,1.389,.012,.010,.010),
                                    (sign*(.142+dx*.72),1.389+dy*.72,.008,.028,.016),
                                    (sign*(.142+dx),1.389+dy,-.008,.023,.011)],power=.75)
        bead(out,BOW,'head',(sign*.148,1.390,.029),(.018,.018,.014))
        bone = 'tailL' if sign<0 else 'tailR'
        # 用不同相位的外卷勾出马尾轮廓，发束在同一骨骼上交错。
        def curl(*rows, light=False):
            curve = np.array(rows,float)*.001
            t = np.linspace(0,1,len(curve))
            curve[:,0] += sign*.014*np.sin(7*t)*t
            curve[:,1] -= sign*.009*t
            lock(curve,light,sign,bone=bone)
        curl((135,1400,-15,23,29),(202,1336,-46,53,50),(213,1268,-64,57,44),
             (184,1167,-79,51,44),(224,1072,-118,56,50),(202,993,-129,44,37),
             (226,924,-121,31,30),(189,874,-110,13,14),(162,880,-107,.5,.6))
        curl((150,1378,-27,9,13),(189,1323,0,32,21),(188,1255,-16,34,20),
             (219,1176,-55,31,18),(211,1124,-50,24,19),(176,1022,-94,33,21),
             (195,965,-90,18,12),(230,943,-86,8,6),(243,958,-80,.6,.6),light=True)
        curl((150,1371,-65,12,15),(213,1312,-96,41,31),(200,1220,-101,38,33),
             (244,1146,-101,31,28),(258,1073,-107,32,23),(229,993,-148,27,24),
             (270,931,-128,18,13),(294,944,-101,.7,.7))
        curl((160,1376,-22,7,6),(234,1317,-39,19,12),(248,1253,-45,18,10),
             (213,1178,-4,14,9),(183,1111,-44,20,10),(201,1060,-74,14,10),
             (237,1038,-66,.7,.6),light=True)
        curl((143,1367,-28,4,5),(167,1275,-6,12,7),(134,1219,-26,12,7),
             (145,1162,-32,9,5),(174,1120,-47,.4,.5),light=True)
        curl((198,1310,-44,8,9),(267,1231,-79,11,7),(242,1142,-82,7,5),
             (263,1073,-60,7,5),(255,1021,-69,.5,.5))
        curl((195,1081,-97,8,8),(221,1009,-80,20,11),(241,955,-76,20,12),
             (218,889,-59,12,9),(231,860,-55,.5,.6),light=True)


def head(singer):
    out=[]
    face(out,singer)
    # 鬓角随颅骨收窄，刘海与前移的额头保留原有间隙。
    locks=[]
    hair(locks,singer)
    scale = np.array([.940 if singer else .899,1.,1.025])
    for _,_,mesh in locks:
        v,n,_ = mesh[:3]
        v[:] *= scale
        v[:,1] += .005 if singer else .006
        n[:] = unit(n/scale)
    return out + locks

def blouse(out):
    # 腰线接百褶裙，领口和胸前的深色育克独立包在上衣外。
    band(out,b.TOP,'torso',[
        (.667,0,0,.143,.094),(.702,0,0,.146,.096),(.72,0,0,.152,.099),
        (.780,0,0,.133,.098),(.87,0,0,.143,.101),(.956,0,0,.159,.111),
        (1.004,0,0,.159,.106),(1.060,0,0,.139,.094),
        (1.098,0,0,.088,.068),(1.114,0,0,.052,.051)],.83,32)
    band(out,b.TRIM|N,'torso',[
        (1.005,0,.001,.158,.108),(1.022,0,0,.158,.109),
        (1.067,0,0,.139,.095),(1.105,0,0,.088,.068),
        (1.107,0,0,.055,.056),(1.132,0,0,.056,.056)],.83,32)
    for sign in (-1,1):
        # 连续起伏的肩部荷叶边，内外两层夹一圈暗边。
        for mat,dx,dz,r in [(b.TRIM,.009,-.004,.018),(b.TOP,0,.004,.018)]:
            rows=[]
            for t in np.linspace(0,1,18):
                wave=np.sin(t*5*np.pi)
                x = .082+.051*t+.005*wave+dx
                rows.append((sign*x,1.086-.138*t,.073+.029*t+.007*wave+dz,r,.009))
            sweep(out,mat|N,'torso',rows,n=8,steps=25,power=.67)
        sweep(out,BOW|N,'torso',[(0,1.061,.127,.010,.009),(sign*.044,1.071,.122,.022,.018),
                                  (sign*.077,1.079,.103,.034,.017)],power=.67)
        sweep(out,BOW|N,'torso',[(sign*.009,1.055,.125,.009,.006),
                                  (sign*.026,1.013,.123,.014,.006),
                                  (sign*.047,.976,.120,.017,.004)],power=.64)
        # 领口弧边
        for x in (.018,.045,.072,.099):
            bead(out,b.TRIM,'torso',(sign*x,1.008+x*.067,.104-.96*x*x),(.018,.012,.006))
    # 领结扣从胸前育克延至胸针背面。
    bead(out,BOW|N,'torso',(0,1.061,.119),(.023,.022,.024))
    bead(out,b.TIE,'torso',(0,1.061,.143),(.022,.024,.009))
    bead(out,b.TOP,'torso',(0,1.061,.149),(.015,.017,.006))
    bead(out,IVORY,'torso',(.005,1.067,.155),(.004,.004,.002))
    line(out,b.TRIM,'torso',[(0,.705,.097),(0,.846,.102),(0,.95,.111),(0,1.012,.108)],.0016)
    for y,z in [(.760,.101),(.824,.103),(.888,.106),(.950,.114)]:
        bead(out,b.TRIM,'torso',(0,y,z),(.009,.010,.005))


def jacket(out):
    # 开襟在正面留出一块深色圆领内搭；用环面坐标贴合宽度变化。
    cols = 44
    levels = [(.636,.183,.121),(.649,.184,.121),(.693,.181,.115),
              (.760,.179,.111),(.868,.177,.114),(.953,.181,.116),
              (1.011,.184,.114),(1.059,.162,.107),(1.086,.126,.092),
              (1.105,.085,.065),(1.12,.065,.058)]
    band(out,b.CREAM,'torso',[(.644,0,0,.147,.096),(.90,0,0,.152,.108),
                             (1.00,0,0,.151,.107),(1.078,0,0,.10,.082),
                             (1.112,0,0,.062,.058),(1.120,0,0,.053,.054)],n=28)
    centers, verts = [],[]
    for y,w,d in levels:
        angle = np.linspace(.255+abs(y-.82)*.35,2*np.pi-.255-abs(y-.82)*.35,cols)
        u,v = np.sin(angle),np.cos(angle)
        centers.append([0,y,0])
        verts.append(np.stack([w*np.sign(u)*abs(u)**.86,np.full(cols,y),d*np.sign(v)*abs(v)**.86],axis=1))
    # 正反两层在开襟相接，衣摆和两条门襟都保留厚度。
    verts = np.asarray(verts)
    thickness = np.array([.926,1,.906])
    points = np.concatenate([verts,verts[:,::-1,:]*thickness],axis=1)
    out.append((b.TOP,'torso',rings(points,np.array(centers))))
    # 后领与肩部过肩线。开襟正面由两片尖角翻领收口。
    band(out,b.TOP|N,'torso',[(1.078,0,-.028,.091,.069),
                              (1.105,0,-.028,.084,.069),(1.128,0,-.026,.067,.051)],n=28)
    line(out,b.TRIM,'torso',[(x,.971,-.119+.98*x*x) for x in np.linspace(-.153,.153,12)],.0028)
    for sign in (-1,1):
        line(out,b.TRIM,'torso',[(sign*row[0,0],row[0,1],row[0,2]+.001) for row in verts],.004)
        # 胸袋缝线、翻盖与铜扣。
        for mat,y0,y1,z in [(b.TRIM,.847,.943,.101),(b.TOP,.853,.936,.105),(b.TOP,.925,.962,.113)]:
            sweep(out,mat|N,'torso',[(sign*.077,y0+(y1-y0)*.5,z+.005,(y1-y0)*.45,.005),
                                      (sign*.116,y0+(y1-y0)*.5-.004,z,(y1-y0)*.55,.009),
                                      (sign*.156,y0+(y1-y0)*.5,z-.025,(y1-y0)*.45,.006)],
                  power=.4,steps=8)
        bead(out,b.TIE,'torso',(sign*.116,.942,.123),(.009,.009,.005))
        s.patch(out,b.TOP|N,'torso',[(sign*x,y) for x,y in [
            (.019,1.105),(.047,1.130),(.132,1.085),(.137,1.005),(.068,1.042)]],
            lambda y:np.interp(y,[1.01,1.05,1.10,1.13],[.115,.104,.079,.028]),.009,.004,980)
        line(out,b.TRIM,'torso',[(sign*.134,1.008,.127),(sign*.070,1.044,.117),
                                (sign*.027,1.100,.091)],.0028)
        bead(out,b.TIE,'torso',(sign*.114,1.043,.116),(.006,.006,.004))
        sweep(out,b.EYE|N,'torso',[(sign*.061,1.097,.044,.010,.004),
                                    (sign*.043,1.045,.097,.010,.004),
                                    (sign*.038,.973,.115,.010,.004),
                                    (sign*.008,.883,.122,.010,.004)],power=.58)
        # 斜插袋沿侧腰延伸，开口靠近袖口。
        seam = [(.168,.706,.057),(.148,.750,.080),(.121,.797,.099),(.109,.812,.104)]
        sweep(out,b.TRIM|N,'torso',[(sign*x,y,z,.011,.005) for x,y,z in seam],power=.6)
        line(out,b.TOP,'torso',[(sign*(x-.005),y-.003,z+.004) for x,y,z in seam],.004)
    for mat,x,z,w,h in [(b.EYE,0,.125,.035,.052),(IVORY,0,.131,.029,.045),
                        (b.TIE,0,.135,.011,.009)]:
        y=.879 if mat==b.TIE else .829
        band(out,mat|N,'torso',[(y-h,x,z,w,.004),(y+h,x,z,w,.004)],.30,16)
    # 工牌上的色条、头像和印字线。
    for x,y,w,h,mat in [(0,.861,.026,.004,b.TOP),(0,.838,.012,.011,b.EYE),
                        (0,.814,.019,.002,b.EYE),(0,.805,.014,.0015,b.EYE)]:
        band(out,mat|N,'torso',[(y-h,x,.136,w,.001),(y+h,x,.136,w,.001)],.30,10)


def top(singer):
    out=[]
    s.skin(out)
    # 从耳下向锁骨略微放宽，留出衣领与下颌之间的空间。
    neck,normals,_=out[0][2]
    scale=np.array([.84 if singer else .92,1.,.91])
    neck[:] *= scale
    normals[:] = unit(normals/scale)
    (blouse if singer else jacket)(out)
    for sign in (-1,1):
        def sleeve(rows,mat=b.TOP):
            band(out,mat,'sleeve',[(y,sign*x,z,r,r*.97) for y,x,z,r in rows],.90,18)
        sleeve([(.68,.233,.012,.042),(.705,.231,.012,.056),(.734,.229,.01,.066 if singer else .060),
                (.766,.224,.01,.070 if singer else .064),(.790,.217,.011,.061 if singer else .059),
                (.805,.215,.012,.064 if singer else .063),(.816,.216,.007,.058),(.831,.212,.007,.067),(.849,.21,.006,.060),
                (.866,.208,.006,.064),(.899,.203,.007,.058),(.919,.20,.007,.060),
                (1.00,.185,.003,.067 if singer else .064),(1.04,.17,.001,.066),
                (1.063,.160,0,.059),(1.078,.140,0,.043),(1.082,.126,0,.032),
                (1.086,.105,0,.022),(1.089,.078,0,.009)])
        # 肘弯不做成水平圆环，袖褶沿内外侧错开。
        v,normals,tri = out[-1][2][:3]
        bend = np.exp(-((v[:,1]-.818)/.081)**2)
        v[:,1] += bend*(.20*(np.abs(v[:,0])-.209)+.21*v[:,2]*sign)
        normals[:] = mesh_normals(v,tri)
        if singer:
            sleeve([(.644,.243,.017,.049),(.653,.242,.017,.050),(.68,.236,.01,.035),
                    (.699,.231,.011,.047)],b.TOP)
            sleeve([(.677,.237,.013,.039),(.689,.235,.012,.045)],b.TRIM|N)
        else:
            sleeve([(.650,.242,.018,.051),(.653,.242,.018,.053),(.708,.232,.012,.056),
                    (.711,.232,.012,.053)])
            bead(out,b.TIE,'sleeve',(sign*.256,.681,.061),(.009,.009,.005))
    return out


def bottom(singer):
    out=[]
    if singer:
        out.append((b.PANTS|N,'skirt',s.pleated_skirt_mesh()))
        band(out,b.TRIM,'torso',[(.668,0,0,.153,.111),(.706,0,0,.151,.109)],.81,28)
    else:
        s.trousers(out)
        v = out[-1][2][0]
        v[:,1] = np.maximum(v[:,1],.111)
    for sign in (-1,1):
        x=.104*sign
        if singer:
            band(out,b.SOLE,'calf',[(.051,x,0,.042,.04),(.075,x,.009,.045,.051),(.108,x,0,.042,.041),(.16,x,0,.045,.044),(.258,x,0,.055,.052),
                                    (.36,x,0,.052,.051),(.464,x*.91,0,.054,.052),(.538,x*.83,0,.042,.043)])
        else:
            band(out,b.SOLE,'pants',[(.092,x,0,.061,.059),(.095,x,0,.064,.063),(.144,x,0,.066,.064),
                                     (.147,x,0,.061,.059)],.78)
        # 单鞋和运动鞋用不同的鞋楦。鞋带、压边、鞋底都跟随脚骨。
        band(out,(b.EYE if singer else IVORY),'shoe',[
            (.003,x,.042,.065,.108),(.012,x,.042,.069,.109),(.030,x,.042,.069,.108)],.76)
        band(out,b.SHOE,'shoe',[(.026,x,.042,.067,.105),(.045,x,.041,.068,.106),
                               (.057,x,.040,.064,.099),(.066,x,.026,.060,.071 if singer else .083),
                               (.073 if singer else .079,x,.002,.054,.055),(.075 if singer else .107,x,-.006,.048,.047)],.8)
        if singer:
            sweep(out,b.TRIM|N,'shoe',[(x+sign*t,.088-6*t*t,.058,.012,.008)
                                      for t in np.linspace(-.058,.058,6)],guide=(0,1,0))
            bead(out,b.TIE,'shoe',(x+sign*.046,.077,.061),(.011,.008,.011))
            bead(out,b.TRIM,'shoe',(x+sign*.046,.082,.062),(.007,.006,.007))
        else:
            for z,y in [(.05,.091),(.072,.084),(.092,.075)]:
                line(out,IVORY,'shoe',[(x+t,y-5*t*t,z) for t in [-.04,0,.04]],.004,guide=(0,1,0))
            for side in (-1,1):
                for z in (.017,.042):
                    sweep(out,b.SOLE|N,'shoe',[(x+side*.053,.075,z-.011,.008,.003),
                                               (x+side*.066,.054,z+.004,.008,.004),
                                               (x+side*.069,.028,z+.019,.008,.003)],guide=(1,0,0),steps=6)
    return out



def paint_shadows(sections):
    """只在烘焙时从 64 个方向估计局部遮蔽。分部件计算，抬手不会在衣身留下手臂的投影。"""
    from scipy.ndimage import maximum_filter
    rng = np.random.default_rng(1218)
    xyz = np.vstack([m[0] for _,_,m in sections])
    normals = unit(np.vstack([m[1] for _,_,m in sections]))
    # 将三角面按面积采样，避免大三角面在深度图里留下空洞。
    cloud = [xyz]
    for _,_,mesh in sections:
        v,_,f = mesh[:3]
        a,ab,ac = v[f[:,0]], v[f[:,1]]-v[f[:,0]], v[f[:,2]]-v[f[:,0]]
        area = np.linalg.norm(np.cross(ab,ac),axis=1)
        if area.sum() < 1e-8:
            continue
        k = rng.choice(len(f),size=int(area.sum()*95000),p=area/area.sum())
        uv = rng.random((len(k),2))
        uv[uv.sum(axis=1)>1] = 1-uv[uv.sum(axis=1)>1]
        cloud.append(a[k]+ab[k]*uv[:,:1]+ac[k]*uv[:,1:])
    points = np.vstack(cloud).astype(np.float32)
    shade = np.zeros(len(xyz))
    count = 64
    for i in range(count):
        y = (2*i+1)/count-1
        t = i*np.pi*(3-np.sqrt(5))
        axis = np.array([np.sqrt(1-y*y)*np.cos(t),y,np.sqrt(1-y*y)*np.sin(t)])
        side = unit(np.cross(axis,[0,1,0]))
        basis = np.array([side,np.cross(axis,side),axis],np.float32)
        u,v,z = np.einsum('ij,kj->ik',basis,points)
        ix = ((u-u.min())*380).astype(int)
        iy = ((v-v.min())*380).astype(int)
        depth = np.full((ix.max()+1,iy.max()+1),-10,np.float32)
        np.maximum.at(depth,(ix,iy),z)
        depth = maximum_filter(depth,size=3)
        incidence = np.maximum(np.einsum('ij,j->i',normals,axis),0)
        delta = depth[ix[:len(xyz)],iy[:len(xyz)]]-z[:len(xyz)]
        # 角度越平，越需避开本表面在相邻像素里的投影。
        hit = np.clip((delta*incidence-.0038)*340,0,1)
        shade += hit * incidence * np.clip(1.42-delta*7,0,1)
    shade = np.minimum(shade*4/count,.64)
    offset = 0
    for mat,_,mesh in sections:
        v,n,f = mesh[:3]
        a = shade[offset:offset+len(v)]
        offset += len(v)
        # 邻接平滑，避免少量探测方向在脸和头发上产生孤立的黑点。
        src,dest = f.ravel(),np.roll(f,1,axis=1).ravel()
        for _ in range(2):
            a = .48*a+.52*np.bincount(src,a[dest],len(v))/np.maximum(1,np.bincount(src,minlength=len(v)))
        if (mat & 63) in (b.EYE,b.BROW,IVORY,b.LIP):
            a *= .25
        elif (mat & 63)==b.SKIN:
            a *= .61
        # PBM2 的绘画坐标保留静态法线方向，长度 2..2.64 额外携带遮蔽。
        # proportion_mesh 会单独归一化用于蒙皮和光照的真实顶点法线。
        n[:] = unit(n)*(2+a[:,None])
    return sections


def part(group,singer):
    # 街景统一使用原款头部，服饰继续使用新版。head() 留作立绘试作的独立入口。
    if group == 'heads':
        if singer:
            return s.head_parts('singer')
        import sculpt_npc_population as population
        import sculpt_romance_npcs as romance
        return romance.head(population, 'pixel')
    build = {'tops':top,'bottoms':bottom}[group]
    return paint_shadows(build(singer))

def bake(singer):
    names=('twintail','singer','singer') if singer else ('painted_date_pixel','painted_date_pixel','painted_cuffed')
    for prefix,name in zip(('Head','Top','Bottom'),names):
        path=s.OUT/f'PlayerB-Npc{prefix}-{name}.bytes'
        sections=part(prefix.lower()+'s',singer)
        staged=path.with_suffix('.bytes.tmp')
        s.write_sample(staged,sections)
        staged.replace(path)


if __name__=='__main__':
    bake(False)
    bake(True)
