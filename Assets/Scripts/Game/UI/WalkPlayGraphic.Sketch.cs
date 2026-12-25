using UnityEngine;
using Act = PCShopSell.Core.Session.GameSession.ParkPlay;

namespace PCShopSell.Game.UI
{
    public sealed partial class WalkPlayGraphic
    {
        private static readonly Color32 Linen=new(248,231,193,255), Sand=new(212,175,122,255),
            Moss=new(75,132,114,255), Mint=new(156,197,160,255), Red=new(186,81,56,255),
            Blue=new(59,106,137,255), Lake=new(124,180,186,255), Gold=new(255,194,66,255),
            Coffee=new(97,66,47,255), Night=new(46,67,74,255), Ivory=new(255,246,218,255);
        private static Color32 Paint(int i) => i switch { 0 => Red, 1 => Blue, _ => Pine };
        private float Pulse => 3*Mathf.Sin(_time*6);
        private void Box(Vector2 p, float w, float h, Color32 c)
        {
            var side = Vector2.right*w*.5f;
            Line(p-side,p+side,h,c);
        }
        private void Tile(Vector2 p, float w, float h, float r, Color32 c)
        {
            Box(p,w-2*r,h,c); Box(p,w,h-2*r,c);
            for(int i=-1;i<=1;i+=2) for(int j=-1;j<=1;j+=2)
                Oval(p+new Vector2(i*(w*.5f-r),j*(h*.5f-r)),r,r,c,12);
        }
        private void Token(Vector2 p,float radius,Color32 fill)
        {
            Oval(p,radius+2,radius+2,Ink,28); Oval(p,radius,radius,fill,28);
        }
        private void MarkHere(Vector2 p,float size)
        {
            Ring(p,size+Pulse,size+Pulse,8,Ink);
            Ring(p,size+Pulse,size+Pulse,5,Gold);
        }
        private void TickMark(Vector2 p)
        {
            Line(p+new Vector2(-9,1),p+new Vector2(-2,-6),5,Ivory);
            Line(p+new Vector2(-3,-6),p+new Vector2(10,7),5,Ivory);
        }
        private void DrawPersonal()
        {
            var origin=_origin;
            _origin+=Desk*_scale;
            if (_act == Act.Slate) DrawViewfinder();
            if (OnBench) DrawWorkbench();
            else if (Route) DrawRoute();
            else if (Tap) DrawTiming();
            else if (Track) DrawTracking();
            else DrawPieces();
            if (_keys && !Tap && !Track && !Done)
            {
                Ring(_pointer,15,15,6,Ink); Ring(_pointer,15,15,3,Paper);
                Oval(_pointer,3,3,Ink);
            }
            if (Done && !OnBench)
            {
                var p=new Vector2(224,115+Reaction*6);
                Token(p,19,Ivory); Oval(p,16,16,Pine); TickMark(p);
            }
            _origin=origin;
        }
        private void House(Vector2 p, bool lit,float s=1)
        {
            Box(p,46*s,51*s,Ink); Box(p,41*s,47*s,lit?Sand:Moss);
            Vector2 A(float x,float y)=>p+new Vector2(x,y)*s;
            Tri(A(-31,22),A(0,49),A(31,22),Ink);
            Tri(A(-25,24),A(0,45),A(25,24),Red);
            Box(p,28*s,31*s,Ink);Box(p,22*s,26*s,lit?Gold:Night);
            Box(p,2*s,26*s,Coffee);Box(p,22*s,2*s,Coffee);
        }
        private void PlayerPiece(Vector2 p,Color32 body,float r)
        {
            Oval(p+Vector2.down*6,r+2,r,Ink);
            Token(p,r,body);Ring(p,r*.7f,r*.7f,2,Ivory);
        }
        private void DrawRoute()
        {
            var z=Vector2.zero;
            bool connect=true;
            switch(_act)
            {
                case Act.PassBoard:
                    Box(z,3,208,Ivory); Ring(z,46,46,3,Ivory);
                    for (int i=-1;i<=1;i+=2)
                    {
                        Box(new Vector2(i*216,0),3,209,Ivory);
                        Box(new Vector2(0,i*104),435,3,Ivory);
                        PlayerPiece(new Vector2(Flip*i*136,4),Red,18);
                    }
                    PlayerPiece(new Vector2(-21*Flip,61),Red,18);
                    foreach(var a in _path) PlayerPiece(a,Blue,18);
                    break;
                case Act.Map:
                    for (int i=-3;i<=3;i++)
                        Line(new Vector2(48*i-49,-119),new Vector2(48*i+43,119),3,Sand);
                    for(int i=-2;i<=2;i++) Box(Vector2.up*(48*i),454,3,Sand);
                    for(int i=0;i<38;i++)
                    {
                        Vector2 River(int j)=>new((j*12-228)*Flip,35*Mathf.Sin(j*.24f)-11);
                        Line(River(i),River(i+1),34,Lake);
                        Line(River(i),River(i+1),2,Ivory);
                    }
                    for(int i=0;i<_path.Length;i++) House(_path[i],i<_step,.72f);
                    break;
                case Act.Wheel:
                case Act.Button:
                    bool tire = _act==Act.Wheel;
                    Token(z,122,tire?Ink:Red);
                    Ring(z,109,109,tire?18:7,tire?Coffee:Sand);
                    Token(z,91,tire?Lake:Clay);
                    if(tire)
                    {
                        for(int i=0;i<24;i++)
                            Line(Offset(i*.2618f,102,102),Offset(i*.2618f+.10f,118,118),6,Ink);
                        for(int i=0;i<4;i++)
                        {
                            var dir=Offset(i*1.571f,1,1);
                            Line(dir*24,dir*82,29,Blue);
                        }
                        Token(z,23,Night); Token(z,13,Sand);
                    }
                    foreach(var p in _path)
                    {
                        int i=System.Array.IndexOf(_path,p);
                        if(tire)
                        {
                            Oval(p,20,20,Ink,6); Oval(p,17,17,i<_step ? Pine : Ivory,6);
                            if(i<_step) TickMark(p);else Line(p-Vector2.one*8,p+Vector2.one*8,5,Ink);
                        }
                        else { Token(p,17,Sand); Oval(p,13,13,Coffee); }
                    }
                    connect=!tire;
                    break;
                case Act.Choir:
                    for (int i=0;i<6;i++)
                    {
                        var p=new Vector2((i%3-1)*151,i<3?57:-59);
                        var ready=System.Array.IndexOf(_path,p);
                        Tile(p+Vector2.down*18,76,42,13,Paint(i%3));
                        Token(p+Vector2.up*15,28,Coffee);
                        Oval(p+Vector2.up*9,25,22,Sand);
                        foreach(int j in new[]{-1,1})
                            Oval(p+new Vector2(j*9,12),2.6f,3,Ink);
                        Oval(p+Vector2.up*3,4,ready>=0&&ready<_step?7:1,Ink);
                        Box(p+Vector2.down*29,56,26,Ivory); Box(p+Vector2.down*29,2,26,Sand);
                    }
                    connect=false;
                    break;
                case Act.Fan:
                    DrawFanGuide();
                    connect=false;
                    break;
                case Act.Windup:
                    connect=false;
                    Ring(z,87,87,9,Sand);
                    for(int i=1;i<_step;i++) Line(_path[i-1],_path[i],8,Pine);
                    for(int i=0;i<12;i++)
                    {
                        var pin=_path[i];
                        Token(pin,4,i<_step?Mint:Coffee);
                        if(i==_step) Tri(pin+Vector2.up*3,pin+new Vector2(-9,6),pin+new Vector2(-7,-5),Gold);
                    }
                    if(_encore)
                    {
                        for(int k=0;k<3;k++)
                        {
                            var ticket=new Vector2(-176+18*k,55-39*k);
                            Tile(ticket,64,34,5,k==1?Pine:Red);
                            Box(ticket,47,3,Sand);
                            Box(ticket+Vector2.down*7,24,2,Sand);
                        }
                    }
                    var duck=new Vector2(Done?143-143*_flash:0,Done?5*Mathf.Sin(_flash*24):0);
                    Oval(duck+Vector2.down*27,48,6,Sand);
                    Token(duck+new Vector2(-24,-18),10,Ink);Token(duck+new Vector2(24,-18),10,Ink);
                    Oval(duck,44,22,Ink);Oval(duck,41,20,Gold);Oval(duck,24,13,Red);
                    Token(duck+new Vector2(27,26),19,Gold);
                    Tri(duck+new Vector2(42,28),duck+new Vector2(59,19),duck+new Vector2(42,15),Red);
                    Oval(duck+new Vector2(32,30),3,3,Ink);
                    if(!Done)
                    {
                        var key=_path[Mathf.Max(0,_step-1)];
                        Line(z,key,6,Coffee);
                        Token(key,9,Gold);
                    }
                    break;
            }
            if(connect)
                for(int i=1;i<_step;i++)
                {
                    var a=_path[i-1];var b=_path[i];
                    if(_act==Act.Button && i==2) continue;
                    Line(a,b,9,Ink);Line(a,b,5,_act==Act.Map?Red:Ivory);
                }
            if(!Done)
            {
                var now=_path[Count];
                if(_step>0 && _act!=Act.Choir)
                    for(int i=1;i<8;i++) Oval(Vector2.Lerp(_path[_step-1],now,i/8f),3,3,Gold);
                MarkHere(now,_act switch {Act.Windup=>16,Act.Fan=>15,Act.Choir=>47,_=>29});
            }
            if(_act==Act.PassBoard) Token(_path[Mathf.Max(0,_step-1)],11,Ivory);
        }
        private void DrawTiming()
        {
            var z=Vector2.zero;
            switch(_act)
            {
                case Act.Drums:
                    for(int i=0;i<2;i++)
                    {
                        var p=Cell(i);
                        Tile(p+Vector2.down*21,151,119,24,Coffee);
                        for(int k=-2;k<=2;k++) Box(p+new Vector2(k*29,-47),6,51,Sand);
                        Oval(p,81,63,Ink);Oval(p,78,60,i==0?Red:Blue);Oval(p,68,52,Ivory);
                        for(int k=0;k<16;k++) Oval(p+Offset(k*.3927f,73,56),3,3,Gold);
                        if(!Done && i==DrumSide)
                        {
                            float r=25+44*(1-Beat);
                            Ring(p,r,r*.78f,7,OnBeat?Pine:Sand);
                            if(OnBeat) { Oval(p,17,13,Gold); MarkHere(p,22); }
                        }
                    }
                    break;
                case Act.Putt:
                    var edge=new Vector2(156,24);
                    Oval(z+Vector2.up*17,212,69,Mint,42);
                    Oval(edge,21,8,Night);
                    Line(edge,edge+Vector2.up*84,4,Coffee);
                    Tri(edge+new Vector2(1,83),edge+new Vector2(1,48),edge+new Vector2(53,73),Red);
                    float t=Done ? 1-_flash : 0;
                    Vector2 Roll(float f)=>Vector2.Lerp(new Vector2(-157,6),edge,f)+Vector2.up*19*Mathf.Sin(Mathf.PI*f);
                    for(int j=1;j<13;j++) Oval(Roll(j/13f),3,3,Ivory);
                    Token(Roll(t),13-8*t,Ivory);
                    Tile(new Vector2(0,-83),392,17,8,Ink);
                    Box(new Vector2(Flag,-83),86,13,Gold);
                    Token(new Vector2(Power,-83),9,Ivory);
                    break;
                case Act.Float:
                    Box(Vector2.down*56,495,114,Lake);
                    for(int i=0;i<16;i++)
                        Box(new Vector2(-214+i*28,-26-49*(i%2)+7*Mathf.Sin(_time+i)),36,3,Ivory);
                    float y=Done ? 74 : 69-Dip*95;
                    var bob = new Vector2(6*Mathf.Sin(_time*2),y);
                    Line(new Vector2(-139,128),bob,2,Coffee);
                    Tile(bob+Vector2.down*24,12,54,5,Red);
                    Oval(bob+Vector2.down*56,14,24,Ink);
                    Oval(bob+Vector2.down*56,11,21,Ivory);
                    Box(bob+Vector2.down*55,20,7,Red);
                    if(y<0) Box(Vector2.down*51,107,101,Lake);
                    for(int k=0;k<3;k++) Ring(z,49+25*k+Pulse,9+6*k,3,OnBeat?Gold:Ivory);
                    var fish=new Vector2(Done?0:75*Mathf.Sin(_time),Done?28:-68);
                    Oval(fish,37,16,Blue);
                    Tri(fish+new Vector2(25,0),fish+new Vector2(56,19),fish+new Vector2(55,-17),Blue);
                    Oval(fish-new Vector2(20,-4),4,4,Ivory);
                    break;
                case Act.Slate:
                    var hinge = new Vector2(-146,40);
                    var dir=Offset((1-Beat)*.235f,1,1);
                    if (OnBeat && !Done) Ring(hinge+dir*294,20,20,4,Gold);
                    break;
            }
        }

        private void Meter()
        {
            var p=Vector2.down*120;
            Tile(p,176,10,4,Sand);
            if(_focus>0) Box(p+Vector2.left*(85*(1-_focus)),170*_focus,8,Pine);
        }
        private void DrawTracking()
        {
            var z=Vector2.zero;
            switch(_act)
            {
                case Act.Keeper:
                    for(int i=0;i<=12;i++) Box(new Vector2(i*34-204,-20),2,168,Mint);
                    for(int i=0;i<=4;i++) Box(new Vector2(0,i*42-104),408,2,Mint);
                    foreach(float x in new[]{-207,207}) Box(new Vector2(x,-20),7,176,Ivory);
                    Box(new Vector2(0,67),420,7,Ivory);
                    var hand=new Vector2(Mathf.Clamp(_pointer.x,-186,186),-81);
                    for(int i=-1;i<=1;i+=2)
                    {
                        var palm=hand+Vector2.right*i*31;
                        Tile(palm,42,46,13,Ivory);
                        Tile(palm+new Vector2(-18*i,10),15,23,7,Ivory);
                        Box(palm+Vector2.down*19,38,11,Red);
                        for(int j=-1;j<=1;j++) Box(palm+new Vector2(j*9,16),2,14,Sand);
                    }
                    if(!Done) MarkHere(Mark,23);
                    var ball=Vector2.Lerp(Vector2.up*95,Mark,Done?1:Kick);
                    if(_encore) ball.x+=51*Mathf.Sin(Kick*Mathf.PI);
                    Token(ball,15+8*Kick,Ivory);Oval(ball,7,7,Ink,5);
                    break;
                case Act.Relay:
                    Ring(z,172,79,54,new Color32(119,54,28,110));
                    Ring(z,172,79,48,new Color32(193,88,51,165));
                    Ring(z,196,103,3,Ivory); Ring(z,148,55,3,Ivory);
                    for(int i=0;i<32;i++)
                    {
                        float theta=i*Mathf.PI/16;
                        Line(Offset(theta,172,79),Offset(theta+.092f,172,79),3,Ivory);
                    }
                    for(int i=1;i<8;i++) Oval(Offset((_time+_seed*.43f)*1.27f-i*.078f,172,79),9-i,9-i,Gold);
                    for(int i=0;i<4;i++) Line(Offset(i*Mathf.PI*.5f,141,49),Offset(i*Mathf.PI*.5f,202,109),4,Sand);
                    MarkHere(Mark,26);
                    var b=_pointer;
                    Line(b-new Vector2(11,19),b+new Vector2(11,19),16,Ink);
                    Line(b-new Vector2(11,19),b+new Vector2(11,19),11,Gold);
                    break;
                case Act.Breath:
                    for(int i=-2;i<=2;i++) Box(Vector2.up*(i*35),414,2,Sand);
                    for(int i=0;i<52;i++)
                    {
                        float t=_time+_seed*.43f+(i-26)*.047f;
                        Oval(new Vector2((i-26)*8,66*Mathf.Sin(t*1.6f)+18*Mathf.Cos(t*2.7f)),3,3,Moss);
                    }
                    MarkHere(Mark,32);
                    var flower=Vector2.up*_pointer.y;
                    for(int i=0;i<6;i++) Oval(flower+Offset(i*1.047f,15,15),10,10,Red);
                    Token(flower,9,Gold);
                    break;
                case Act.Perch:
                    for(int i=0;i<4;i++)
                    {
                        var d=new Vector2(i<2?1:-1,i%2==0?1:-1);
                        var c=_pointer+Vector2.Scale(d,new Vector2(62,49));
                        var shade=_focus>0?Pine:Ink;
                        Line(c,c-Vector2.right*d.x*21,5,shade);
                        Line(c,c-Vector2.up*d.y*21,5,shade);
                    }
                    break;
                case Act.Fader:
                    for(int i=-6;i<=6;i++)
                    {
                        Box(new Vector2(-78,i*16),i%2==0?51:29,3,Linen);
                        Box(new Vector2(99,i*16),65,11,Mathf.Abs(i*16-Mark.y)<38?Mint:Coffee);
                    }
                    Tile(new Vector2(0,Mark.y),110,76,8,Pine);
                    Box(z,10,224,Ink);
                    Tile(new Vector2(0,_pointer.y),81,29,6,Sand);
                    Box(new Vector2(0,_pointer.y),73,5,Ivory);
                    break;
                case Act.Lens:
                    Oval(z+Vector2.up*14,108,108,Linen,48);
                    Ring(z+Vector2.up*14,110,110,7,Sand);
                    for(int i=-1;i<=1;i+=2)
                    {
                        var p=new Vector2(i*Mathf.Clamp(Error*.24f,-53,53),-4);
                        var col=i<0 ? Red : Pine;
                        Box(p,80,66,col);
                        Tri(p+new Vector2(-61,30),p+new Vector2(61,30),p+new Vector2(0,79),col);
                        Box(p,33,34,Gold);Box(p,3,34,Coffee);
                        Box(p+new Vector2(31,48),17,28,col);
                        Oval(p+new Vector2(31,67),11,10,col);
                        for(int j=-1;j<=1;j+=2)
                        {
                            var ear=p+new Vector2(31+j*7,69);
                            Tri(ear-Vector2.right*4,ear+Vector2.right*4,ear+Vector2.up*14,col);
                            Oval(ear-Vector2.up*2,2,2,Ivory);
                        }
                    }
                    break;
                case Act.Tuner:
                    for(int i=-38;i<=38;i++)
                    {
                        var p=new Vector2(i*5,0);
                        float Wave(float k)=>8+29*Mathf.Pow(Mathf.Sin(k*.14f)*Mathf.Cos(k*.063f),2)+5*Mathf.Sin(k*.41f);
                        Box(p+Vector2.up*53,3,Wave(i)*2,Mint);
                        Box(p-Vector2.up*49,3,Wave(i-Error/5f)*2,Gold);
                    }
                    Box(z,409,2,Linen);
                    break;
            }
            if(_act is Act.Lens or Act.Tuner)
            {
                Box(Vector2.down*96,425,4,Sand);
                Token(new Vector2(Mathf.Clamp(_pointer.x,-212,212),-96),11,Gold);
            }
            if(_act!=Act.Keeper) Meter();
        }
        private void Fruit(Vector2 p,int i)
        {
            if(i==0)
            {
                Token(p,24,Red); Oval(p+new Vector2(-9,8),5,7,Linen);
                Line(p+Vector2.up*17,p+new Vector2(4,34),5,Coffee);
                Oval(p+new Vector2(13,30),11,5,Moss);
            }
            else if(i==1)
            {
                Token(p,24,Blue); Oval(p+new Vector2(-7,9),6,6,Lake);
                Oval(p+new Vector2(7,-4),9,9,Night,5);
            }
            else
            {
                Token(p,22,Moss);Oval(p+Vector2.up*15,16,17,Moss);
                Line(p+Vector2.up*25,p+new Vector2(-8,40),4,Coffee);
                Oval(p+new Vector2(8,36),10,5,Pine);
            }
        }

        private void DrawPieces()
        {
            var z=Vector2.zero;
            switch(_act)
            {
                case Act.Windows:
                    for(int k=0;k<30;k++) Oval(new Vector2(k*15-217,29+k*19%75),1,1,Sand,6);
                    if(_encore)
                    {
                        for(int j=0;j<9;j++) House(new Vector2(j*50-200,12+j%3*5),j%3==0,.58f);
                    }
                    for(int i=0;i<6;i++)
                    {
                        var p=Cell(i);
                        var sample=p+Vector2.up*122;
                        Token(sample,15,(WindowGoal&1<<i)!=0?Gold:Night);
                        if((WindowGoal&1<<i)==0) Ring(sample,14,14,2,Sand);
                        House(p,(_bits&1<<i)!=0,1.25f);
                    }
                    break;
                case Act.Lamp:
                    Box(z,441,8,Sand);
                    bool live=true;
                    for(int i=0;i<5;i++)
                    {
                        var p=Cell(i);
                        bool across=(_bits&1<<i)!=0;
                        Token(p,34,Night);
                        live &= across;
                        var v=(across?Vector2.right:Vector2.up)*28;
                        Line(p-v,p+v,13,Coffee);
                        Line(p-v,p+v,8,live?Gold:Sand);
                        foreach(var point in new[]{p-v,p+v}) Token(point,6,live?Gold:Linen);
                        if(!across) Ring(p,31,31,3,Gold);
                    }
                    Box(Vector2.left*219,28,69,Coffee);
                    Box(Vector2.left*219,23,64,Red);
                    Box(new Vector2(-219,16),15,4,Ivory);Box(new Vector2(-219,16),4,15,Ivory);
                    Box(new Vector2(-219,-17),15,4,Ivory);
                    var bulb=new Vector2(213,0);
                    if(Done) for(int i=0;i<8;i++)
                        Line(bulb+Offset(i*.785f,24,24),bulb+Offset(i*.785f,34,34),4,Gold);
                    Token(bulb,20,Done?Gold:Mint);Box(bulb-Vector2.up*22,22,13,Ink);
                    break;
                case Act.Rubbing:
                    var clay=new Color32(144,71,48,255);
                    Ring(z,96,96,7,clay);Ring(z,105,105,3,clay);
                    for(int j=-1;j<=1;j+=2)
                    {
                        var f=new Vector2(0,38*j);
                        Oval(f,44,26,clay);
                        Tri(f+Vector2.right*27*j,f+new Vector2(63*j,26),f+new Vector2(63*j,-26),clay);
                        Oval(f-Vector2.right*23*j,6,6,Ivory);
                        for(int i=0;i<3;i++) Line(f+new Vector2(i*10*j,-13),f+new Vector2((i-1)*10*j,13),3,Sand);
                    }
                    if(_encore)
                    {
                        Oval(z,18,9,clay);
                        Tri(new Vector2(13,0),new Vector2(28,9),new Vector2(28,-9),clay);
                        Oval(Vector2.left*9,3,3,Ivory);
                    }
                    if(!Done) for(int i=0;i<_rubbed.Length;i++) if(!_rubbed[i])
                    {
                        var p=Grain(i);
                        Box(p,14,15,Sand);
                        var streak=new Vector2(i%4,3);
                        Line(p-streak,p+streak,2,new Color32(163,115,79,98));
                    }
                    if(_playing && !Done) { Tile(_pointer,55,34,8,Coffee);Box(_pointer,48,13,Red); }
                    break;
                case Act.Colours:
                    Tile(new Vector2(-158,0),96,116,13,Ivory);
                    Box(new Vector2(-158,0),70,90,Paint(ColourIndex));
                    for(int i=0;i<3;i++) Fruit(Cell(i),i);
                    break;
                case Act.Pairs:
                    for(int i=0;i<6;i++)
                    {
                        var p=Cell(i);
                        bool turned=(_bits&1<<i)!=0 || _shown==i || _wrong==i;
                        Tile(p,98,107,10,Coffee);
                        Tile(p,93,102,9,turned?Ivory:Pine);
                        if(turned) Fruit(p,_cards[i]);
                        else
                        {
                            Ring(p,28,28,3,Mint);
                            for(int j=0;j<4;j++) Oval(p+Offset(j*1.571f,13,13),9,9,Sand);
                        }
                    }
                    break;
                case Act.Lunch:
                    for(int i=0;i<3;i++)
                    {
                        var p=LunchBox(i);
                        Tile(p,130,115,18,Ink); Tile(p,124,109,15,Sand);
                        Tile(p,112,97,13,i<_step?Ivory:Linen);
                        if(i<_step) Rice(p,i);
                        else Motif(p,i,Coffee);
                    }
                    if(!Done) { Rice(_heldFood?_pointer:LunchStart,Count); if(!_heldFood) MarkHere(LunchStart,42); }
                    break;
                case Act.Echo:
                    for(int i=0;i<2;i++)
                    {
                        var p=Cell(i);
                        bool lit=EchoLight==i || _shine>0 && _step>0 && EchoIndex(_step-1)==i;
                        Tile(p+Vector2.down*6,146,120,23,Coffee);
                        Tile(p,141,115,20,lit?Gold:i==0?Red:Pine);
                        for(int k=-1;k<=1;k++) Box(p+Vector2.up*k*16,84,6,lit?Coffee:Sand);
                        if(lit) MarkHere(p,87);
                    }
                    break;
            }
        }
        private void Motif(Vector2 p,int i,Color32 c)
        {
            if (i==0) Ring(p,14,14,5,c);
            else if (i==1) Box(p,23,23,c);
            else Tri(p+Vector2.up*15,p+new Vector2(-16,-12),p+new Vector2(16,-12),c);
        }
        private void Rice(Vector2 p,int i)
        {
            Token(p,34,Pine);
            Oval(p,30,30,Ivory); Motif(p,i,Paint(i));
        }
    }
}
