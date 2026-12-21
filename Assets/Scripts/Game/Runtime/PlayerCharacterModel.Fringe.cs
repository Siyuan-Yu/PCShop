using System;
using System.Collections.Generic;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    internal sealed partial class PlayerCharacterModel
    {
        // 只在共享网格装配时处理。肩前与肩后的发绺各走一条连续曲线，发梢逐渐受上身约束。
        private static void DrapeHair(string id,int start,int count,List<Vector3> positions,List<BoneWeight> weights)
        {
            float end=2;
            float z=0;
            int tips=0;
            for(int i=start;i<start+count;i++)
            {
                var p=positions[i];
                end=Mathf.Min(end,p.y);
                if(p.y<1.23f){z+=p.z;tips++;}
            }
            if(end>=1.23f)return;
            bool front=tips>0 && z>.048f*tips;
            bool tied=id is "NpcHead-twintail" or "CreatorHair24" or "CreatorHair11" or "CreatorHair25"
                or "CreatorHair27" or "CreatorHair31" or "NpcHead-painted_sidepony" or "NpcHead-painted_sidepony_glasses";
            bool sideTail=tied || (id=="NpcHead-painted_date_badminton" && !front && end<1.10f);
            float drop=Ease(1.23f,1.19f,end);
            for(int i=start;i<start+count;i++)
            {
                var p=positions[i];
                var w=weights[i];
                if(p.y>=1.322f || w.weight0<.999f || w.boneIndex0 is not (2 or 15 or 16))continue;
                float curve=front ? Ease(1.287f,1.175f,p.y) : Ease(1.307f,1.165f,p.y)*drop;
                float hem=Ease(1.264f,1.10f,p.y);
                float depth=front?p.z:-p.z;
                float clearance=front ? .147f : sideTail ? .144f : .127f;
                // 软过渡保留发束的厚度。及肩直发越过肩头后逐渐靠近背部。
                float offset=Mathf.Max(0,clearance-depth);
                depth+=curve*(offset*(front ? .68f : .85f)+.007f);
                if(!front && !sideTail)p.x*=1-.11f*hem;
                if(front)
                {
                    // 辫子沿着锁骨回到胸前，笔与手臂从外侧经过。
                    float inward=Ease(1.291f,1.169f,p.y);
                    p.x*=1-(id=="CreatorHair30" ? .54f : .53f)*inward;
                }
                p.z=front?depth:-depth;
                float torso=Ease(1.306f,front ? 1.168f : 1.109f,p.y)*(sideTail ? .32f : .87f);
                if(sideTail && w.boneIndex0==2)
                {
                    float follow=Ease(1.322f,1.202f,p.y);
                    w.boneIndex0=p.x<0?15:16;
                    w.boneIndex2=2;
                    w.weight0=follow*(1-torso);
                    w.weight2=(1-follow)*(1-torso);
                    w.boneIndex1=1;w.weight1=torso;
                }
                else if(torso>0)
                {
                    w.boneIndex1=1;w.weight0=1-torso;w.weight1=torso;
                }
                if(torso>0 || sideTail)
                {
                    // 从头部比例过渡到躯干比例，补偿发尾因头部放大而产生的收缩。
                    p.x*=1+.13f*torso;
                    p.z*=1+.13f*torso;
                    p.y+=torso*((p.y-1.275f)*.16f-.010f);
                    weights[i]=w;
                }
                positions[i]=p;
            }
        }

        // 每个共享发型只取一次前缘高度。忽略后发与耳侧长发，记录额前 224 mm。
        private static Texture2D TraceHairline(List<Vector3> positions, List<int> hair, float offset)
        {
            const int size = 32;
            var line = new byte[size];
            Array.Fill(line, byte.MaxValue);
            foreach (int vertex in hair)
            {
                var p = positions[vertex];
                float x = Mathf.Abs(p.x);
                if (x >= .112f || p.y < 1.346f || p.z < .076f - 5.8f*x*x) continue;
                int i = Mathf.Clamp(Mathf.FloorToInt((p.x + .112f) * size / .224f),0,size-1);
                var h = (byte)Mathf.Clamp(Mathf.RoundToInt((p.y+offset-1.34f)*1500), 0, 255);
                if (h < line[i]) line[i] = h;
            }
            // 消除相邻顶点在投影中留下的窄缝，高度随距离向两边过渡。
            for (int i=1;i<size;i++) line[i]=(byte)Math.Min(line[i],line[i-1]+17);
            for (int i=size-2;i>=0;i--) line[i]=(byte)Math.Min(line[i],line[i+1]+17);
            var texture = new Texture2D(size,1,TextureFormat.R8,false,true)
                { name="额发投影",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear };
            texture.SetPixelData(line,0);
            texture.Apply(false,true);
            return texture;
        }

        // 将两个连续截面的相邻点缝成四边形，截面末端回到起点。
        private static void Stitch(List<int> indices, int ring, int j, int sides)
        {
            int v=ring+j, w=ring+(j+1)%sides;
            indices.Add(v);indices.Add(w);indices.Add(v+sides);
            indices.Add(w);indices.Add(w+sides);indices.Add(v+sides);
        }

        // 旧镜框的拼接缝在侧面会裂开。用连续截面沿圆角方框和镜腿扫出整条边。
        private static void AddSpectacles(List<Vector3> positions,List<Vector3> normals,
            List<Vector3> rest,List<Vector3> restNormals,List<Vector2> layers,
            List<BoneWeight> weights,List<bool> cloth,List<int> indices)
        {
            var bone=new BoneWeight{boneIndex0=2,weight0=1};
            void Tube(int steps,float radius,Func<float,Vector3> path)
            {
                const int sides=6;
                int start=positions.Count;
                for (int i=0;i<=steps;i++)
                {
                    float t=(float)i/steps;
                    Vector3 point=path(t);
                    Vector3 axis=(path(t+.001f)-path(t-.001f)).normalized;
                    Vector3 a=Vector3.Cross(axis,Mathf.Abs(axis.z)<.75f ? Vector3.forward : Vector3.up).normalized;
                    Vector3 b=Vector3.Cross(axis,a);
                    for (int j=0;j<sides;j++)
                    {
                        float angle=j*(Mathf.PI*2/sides);
                        Vector3 n=a*Mathf.Cos(angle)+b*Mathf.Sin(angle);
                        Vector3 p=(point+n*radius)*.001f;
                        positions.Add(p);rest.Add(p);normals.Add(n);restNormals.Add(n);
                        layers.Add(new Vector2(0,-1));weights.Add(bone);cloth.Add(false);
                        if (i==steps) continue;
                        Stitch(indices,start+i*sides,j,sides);
                    }
                }
            }
            Tube(10,2.05f,t=>new Vector3(24*t-12,1357+14*t*(1-t),114));
            for (int side=-1;side<=1;side+=2)
            {
                Tube(40,2.55f,t=>{
                    float angle=t*2*Mathf.PI;
                    float u=Mathf.Cos(angle), v=Mathf.Sin(angle);
                    float x=49+38*u*(1+.43f*v*v);
                    return new Vector3(side*x,1352+21*v*(1+.47f*u*u),114-.00165f*x*x);
                });
                Tube(13,2.3f,t=>new Vector3(side*(86+33*(1-Mathf.Pow(1-t,5))),1361-20*t*t,102-97*t));
            }
        }

        // 在共享网格装配时补几束额发。沿用头骨、原发色和原来的绘制批次。
        private static void AddFringe(string id,int variant,List<Vector3> positions,List<Vector3> normals,
            List<Vector3> rest,List<Vector3> restNormals,List<Vector2> layers,
            List<BoneWeight> weights,List<bool> cloth,Dictionary<Paint,List<int>> triangles)
        {
            if (!triangles.TryGetValue(Paint.Hair,out var indices)) return;
            bool player=id.StartsWith("CreatorHair",StringComparison.Ordinal);
            string portrait=null;
            int cut;
            if (player)
                cut=int.Parse(id.Substring("CreatorHair".Length));
            else if (id=="NpcHead-twintail") cut=24;
            else if (id=="NpcHead-baker") cut=37;
            else
            {
                if (!id.StartsWith("NpcHead-painted_",StringComparison.Ordinal)) return;
                string key=id.Substring("NpcHead-painted_".Length);
                if (key.EndsWith("_glasses",StringComparison.Ordinal)) key=key.Substring(0,key.Length-8);
                if (key.StartsWith("date_",StringComparison.Ordinal)) portrait=key.Substring(5);
                cut=key switch
                {
                    "crop" => 38, "young" => 40, "swept" or "spectacles" => 3,
                    "bob" => 7, "fringe" => 23, "curly" => 14, "waves" => 15,
                    "senior" => 36, "receding" => 39, "long" => 8, "sidepony" => 27,
                    "longfringe" or "long_ribbon" => 35, "curlymale" => 5,
                    "bun" or "bun_headband" => 10, "ponytail" => 26, "braid" => 30,
                    "tousled" or "tousled_headphones" => 17, "shortfemale" => 6,
                    // 制服帽由烘焙网格提供完整轮廓。
                    _ => -1
                };
            }
            if (cut<0 && portrait==null) return;

            // 三维弧线贴着头骨从发缝跨向发结。宽度沿头皮展开，厚度沿外法线收尖。
            void Sweep(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float width,float height)
            {
                const int steps=13,sides=8;
                int start=positions.Count;
                var bone=new BoneWeight{boneIndex0=2,weight0=1};
                for(int i=0;i<=steps;i++)
                {
                    float t=(float)i/steps, u=1-t;
                    Vector3 p=a*(u*u*u)+3*b*(t*u*u)+3*c*(t*t*u)+d*(t*t*t);
                    Vector3 axis=((b-a)*(u*u)+2*(c-b)*(u*t)+(d-c)*(t*t)).normalized;
                    if (player && cut==24) p=new Vector3(p.x*1.041f,p.y+11,p.z+3);
                    if (cut!=24 && d.y>=1370)
                    {
                        // 额角靠近鬓边的发梢逐渐贴回头骨，斜后方看不到悬在头皮外的空隙。
                        float fold=Mathf.SmoothStep(0,1,(t-.38f)*1.85f)*Mathf.Clamp01((Mathf.Abs(p.x)-53)/37);
                        p.x*=1-.094f*fold;
                        p.z-=(p.z+20)*.116f*fold;
                        p.y-=(p.y-1360)*.055f*fold;
                        if (player) p.z-=6*Mathf.SmoothStep(0,1,(t-.48f)*2);
                    }
                    Vector3 surface=p-new Vector3(0,1360,-21);
                    Vector3 side=Vector3.Cross(surface,axis).normalized;
                    Vector3 up=Vector3.Cross(axis,side);
                    float taper=.012f+Mathf.Pow(Mathf.Sin(Mathf.PI*Mathf.Clamp(t,.001f,.999f)),.68f)*(1.18f-.47f*t);
                    for(int j=0;j<sides;j++)
                    {
                        float angle=j*(Mathf.PI*2/sides);
                        float co=Mathf.Cos(angle),si=Mathf.Sin(angle);
                        Vector3 point=(p+taper*(side*(width*co)+up*(height*si)))*.001f;
                        Vector3 n=(side*(co*height)+up*(si*width)).normalized;
                        positions.Add(point);rest.Add(point);normals.Add(n);restNormals.Add(n);
                        layers.Add(Vector2.zero);
                        weights.Add(bone);cloth.Add(false);
                        if(i==steps) continue;
                        Stitch(indices,start+i*sides,j,sides);
                    }
                }
            }

            // 分缝位置和长度均以毫米表示。温音与玩家高双马尾共用同一套额发。
            void Part(float x, float edge, float lift=0, float volume=0)
            {
                int s=x>0?-1:1;
                Sweep(new(x,1490,17),new(x+s*12,1509+lift,79),new(29*s,edge-3,116+volume),new(89*s,edge,69),34,14);
                Sweep(new(x+s*2,1488,32),new(x+s*12,1463+lift,103+volume),new(-14*s,edge+10,112+volume),new(26*s,edge-9,95),21,9);
                Sweep(new(x+s*2,1490,24),new(-55*s,1492+lift,76),new(-72*s,edge+7,100),new(-110*s,edge-15,46),31,12);
                Sweep(new(x-s,1480,39),new(x+s*5,1466,88+volume),new(-46*s,edge+7,109+volume),new(-82*s,edge-6,74),24,9);
                Sweep(new(x+s*5,1497,20),new(29*s,1521+lift,46),new(102*s,1455,58),new(106*s,1414,22),27,8);
                Sweep(new(x-s*3,1494,15),new(-65*s,1514+lift,35),new(-96*s,1463,60),new(-113*s,1405,9),24,9);
            }

            void Temple(int side,int end)
            {
                Sweep(new(76*side,1450,23),new(125*side,1406,54),new(94*side,end+35,player ? 60 : 72),
                      new(106*side,end,player ? 38 : 52),15,8);
            }

            void Split(int x,int end)
            {
                for(int s=-1;s<=1;s+=2)
                {
                    // 分缝下面保留一层贴着额头的发根，侧转时不会从两层刘海间看到背景。
                    if (player)
                        Sweep(new(x*.5f,1467,38),new(26*s,1456,85),new(50*s,end+16,88),new(84*s,end-5,48),25,16);
                    Sweep(new(x,1493,20),new(x+33*s,1495,83),new(42*s,end+14,109),new(91*s,end+6*s,65),33,14);
                    Sweep(new(x+s*3,1496,13),new(54*s,1510,43),new(96*s,1453,60),new(108*s,end-12,14),25,10);
                    Sweep(new(x,1482,48),new(63*s,1481,79),new(98*s,1425,83),new(105*s,end-20,39),20,8);
                }
            }

            void Bangs(int offset,int end,int swing)
            {
                // 齐刘海沿眉弓铺开，两边略长，中间错开，露出眉峰。
                for(int i=-2;i<=2;i++)
                {
                    float x=i*36, depth=108-i*i*8;
                    float tip=end-2*i*i+3*(i%2)+2*Mathf.Sin(i*3.6f+offset);
                    Sweep(new(offset+x*.39f,1489-i*i*4,41),new(x*.76f-swing,1461,depth-21),
                          new(x-swing,tip+10,depth+7),new(x+7,tip,depth-18),i==0?29:26,10);
                }
            }

            void Crop(int x,int end,int spring)
            {
                int s=x>0?-1:1;
                Sweep(new(x,1499,5),new(x+s*24,1513+spring,33),new(79*s,1466+spring,77),new(103*s,end-4,32),26,11);
                Sweep(new(x,1488,38),new(x+4*s,1498+spring,96),new(41*s,end+5,118),new(80*s,end,67),34,12);
                Sweep(new(x,1492,29),new(-46*s,1492+spring,69),new(-78*s,end+30,97),new(-104*s,end-17,41),30,12);
                Sweep(new(x-6*s,1481,46),new(x-3*s,1465+spring,103),new(-10*s,end+4,114),new(28*s,end-9,95),20,10);
            }

            void Tousled(int x,int end,int curl)
            {
                int s=x>0?-1:1;
                Sweep(new(x,1487,28),new(-66*s,1504+curl,60),new(-92*s,end+31,87),new(-97*s,end-3,53),27,11);
                Sweep(new(x,1494,16),new(51*s,1516+curl,32),new(95*s,1460,53),new(103*s,end+3,16),24,11);
                Sweep(new(x,1491,33),new(60*s,1494+curl,80),new(41*s,end+13,109),new(88*s,end,65),30,13);
                Sweep(new(x,1482,51),new(-53*s,1466,96+curl),new(-30*s,end+13,107),new(-62*s,end-4,85),26,11);
                Sweep(new(x,1492,39),new(x+42*s,1471+curl,102),new(30*s,end+22,115),new(-13*s,end-9,92),28,12);
            }

            // 专属款按原来的偏分方向和饰物位置选择弧线，保留耳环、发夹和头带。
            if (portrait!=null)
            {
                switch (portrait)
                {
                    case "pixel":
                        Tousled(-25,1407,8);Temple(-1,1356);
                        Sweep(new(-45,1461,17),new(-66,1507,21),new(16,1526,47),new(36,1470,64),24,10);
                        break;
                    case "ivy":        Part(-45,1412,-6);break;
                    case "moto":       Crop(-48,1422,12);Temple(-1,1355);break;
                    case "street":     Tousled(26,1413,9);break;
                    case "kaiju":      Tousled(-20,1422,13);break;
                    case "streamer":   Tousled(12,1405,0);Temple(1,1344);break;
                    case "golfer":     Tousled(8,1415,4);break;
                    case "orchid":     Split(-11,1411);break;
                    case "racer":      Crop(-57,1408,3);Temple(-1,1350);break;
                    case "camera":     Crop(56,1410,0);Temple(1,1349);break;
                    case "driver":     Part(36,1421,-4);break;
                    case "student":    Bangs(-19,1405,13);Temple(1,1325);Temple(-1,1321);break;
                    case "wolf":       Bangs(-28,1405,-23);Temple(1,1308);break;
                    case "critic":     Part(28,1405,-3);Temple(-1,1339);break;
                    case "vinyl":      Part(38,1407,6);break;
                    case "badminton":  Part(24,1414,2);break;
                    case "ribbon":     Part(31,1408,-2);Temple(1,1337);break;
                    case "bonnet":     Bangs(33,1412,-19);break;
                    case "plush":      Part(-31,1416,0);break;
                    case "printbun":   Split(25,1410);break;
                    case "map":        Crop(29,1425,0);break;
                    case "twist":      Part(-34,1418,-3);break;
                    case "runner":
                        Sweep(new(-61,1462,5),new(-42,1524,21),new(27,1497,68),new(64,1452,60),20,9);
                        break;
                }
                return;
            }

            // 齐耳与及肩的居民发型将侧发沿颧骨收回，发尾留在下颌之外。
            if (!player && cut is 5 or 6 or 7 or 8 or 14 or 15 or 23 or 35)
            {
                for (int s=-1;s<=1;s+=2)
                {
                    int end=cut switch {5=>1272,6=>1260,7=>1256,14=>1250,8 or 15=>1250,_=>1249};
                    Sweep(new(74*s,1453,28),new(133*s,1427,17),new(141*s,1323,27),
                        new(105*s,end+4,28),26,10);
                    Sweep(new(90*s,1433,19),new(127*s,1400,59),new(118*s,1318,56),
                        new(98*s,end+23,44),18,8);
                }
            }
            // 常见店员发型。额高、露眉范围和鬓角长度随分缝变化，保留相同的脸型及配饰。
            if (variant!=0)
            {
                switch (cut)
                {
                    case 38:
                        if(variant==1) Crop(43,1421,0);
                        if(variant==2) Tousled(-19,1422,1);
                        if(variant==3)
                        {
                            Sweep(new(-45,1457,18),new(-56,1516,33),new(46,1529,77),new(83,1424,38),30,13);
                            Sweep(new(-62,1452,23),new(-40,1489,65),new(3,1439,105),new(81,1419,47),27,10);
                            Sweep(new(-59,1446,16),new(-28,1498,89),new(-19,1430,94),new(13,1421,87),17,9);
                        }
                        return;
                    case 3:
                        if(variant==1) Split(9,1415);
                        if(variant==2) {Part(53,1404,-4);Temple(-1,1351);}
                        if(variant==3) {Tousled(-40,1410,5);Temple(1,1344);}
                        return;
                    case 17:
                        if(variant==1) {Bangs(8,1404,-22);Temple(-1,1338);}
                        if(variant==2) {Crop(-51,1411,8);Temple(1,1347);}
                        if(variant==3) {Split(-17,1404);Temple(1,1342);}
                        return;
                    case 6: case 7: case 23: case 15:
                        if(variant==1) Part(-46,1405,1);
                        if(variant==2) {Bangs(12,1406,-19);Temple(1,1304);}
                        if(variant==3) {Split(18,1414);Temple(-1,1293);}
                        return;
                }
            }
            switch(cut)
            {
                case 0:  Crop(-20,1407,0);Temple(1,1354);break;
                case 2:  Tousled(11,1418,1);break;
                case 3:  Part(-42,1415,-3);break;
                case 4:  Split(0,1414);break;
                case 5:  Tousled(19,1411,8);Sweep(new(30,1481,37),new(5,1475,91),new(66,1412,106),new(30,1408,84),20,8);break;
                case 6:  Split(13,1402);Temple(1,1341);Temple(-1,1344);break;
                case 7:  Bangs(-16,1409,6);Temple(1,1316);Temple(-1,1316);break;
                case 8:  Part(21,1408);Temple(1,1317);Temple(-1,1323);break;
                case 9:  Part(25,1416,-4);break;
                case 10: Split(16,1419);Temple(-1,1356);break;
                case 11: Bangs(-14,1406,17);Temple(1,1345);Temple(-1,1348);break;
                case 14: Tousled(-15,1408,13);break;
                case 15: Part(31,1408,6,4);Temple(1,1303);Temple(-1,1312);break;
                case 16: Part(11,1407,-2);break;
                case 17: Tousled(21,1405,2);break;
                case 18: Bangs(-16,1407,-17);break;
                case 22:
                    Sweep(new(-75,1461,12),new(-48,1531,35),new(63,1510,64),new(102,1403,17),30,12);
                    Sweep(new(-62,1457,36),new(-53,1490,93),new(34,1418,115),new(96,1393,42),35,12);
                    Sweep(new(-68,1457,37),new(-47,1468,93),new(38,1401,115),new(72,1409,58),25,9);
                    break;
                case 23: Bangs(0,1404,0);break;
                case 24: Part(-24,1403);break;
                case 25: Part(-24,1409,-1);Temple(-1,1327);Temple(1,1327);break;
                case 26: Split(-25,1415);Temple(1,1346);break;
                case 27: Part(32,1410,2);Temple(-1,1325);break;
                case 28: Split(-18,1406);break;
                case 29: Part(17,1416,0);break;
                case 30: Part(26,1409,1);Temple(1,1310);break;
                case 31: Part(-25,1405,1);Temple(-1,1332);Temple(1,1338);break;
                case 34: Part(24,1410,3);break;
                case 35: Bangs(-9,1405,-5);break;
                case 36:
                    Sweep(new(49,1477,-6),new(23,1492,56),new(-16,1479,76),new(-47,1427,64),19,7);
                    Sweep(new(39,1479,5),new(18,1499,39),new(4,1471,61),new(-15,1450,65),14,7);
                    break;
                case 37: Crop(28,1430,1);break;
                case 39:
                    Sweep(new(59,1459,-7),new(38,1507,35),new(-39,1491,51),new(-81,1432,31),22,7);
                    break;
                case 40:
                    Bangs(-8,1413,19);Temple(1,1353);
                    break;
                case 38:
                    Sweep(new(40,1481,3),new(8,1514,56),new(-28,1468,91),new(-75,1433,53),24,9);
                    Sweep(new(22,1481,28),new(35,1475,81),new(12,1447,94),new(-19,1440,80),19,8);
                    Sweep(new(26,1481,19),new(75,1479,54),new(60,1446,77),new(91,1420,54),17,7);
                    break;
            }
        }
    }
}
