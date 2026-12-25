using UnityEngine;
using Act = PCShopSell.Core.Session.GameSession.ParkPlay;

namespace PCShopSell.Game.UI
{
    public sealed partial class WalkPlayGraphic
    {
        private void DrawViewfinder()
        {
            for (int i=-1; i<=1; i+=2)
                for (int j=-1; j<=1; j+=2)
                {
                    var p = new Vector2(i*247,j*140);
                    Line(p,p-Vector2.right*37*i,5,Ivory);
                    Line(p,p-Vector2.up*37*j,5,Ivory);
                }
            Oval(new Vector2(-209,111),8,8,Pulse>0 ? Red : Gold);
        }

        // Rectangles on market_trinkets, in atlas pixels (including a transparent
        // gutter to keep thermal highlights and the edges of the wood intact).
        private static readonly Rect[] Cottages = {
            new(37,33,311,323), new(391,35,310,324), new(744,21,321,339), new(1112,37,309,322)
        };
        private static readonly Rect ButtonArt=new(50,392,289,295), Cotton=new(434,392,219,296),
            Tire=new(754,389,299,305), Bulb=new(1176,379,174,317), Duck=new(40,745,312,287),
            Key=new(405,765,286,253), Projector=new(742,721,313,311), Cog=new(1113,730,303,301);
        private MarketArtLayer _objects, _material;
        private float _lastRub;
        private float _settle, _travel;
        private readonly float[] _lamps=new float[6];
        private float Rise => Done ? Mathf.SmoothStep(0,1,_settle*2.8f) : 0;
        private float MotionTime => _time + _settle;
        private float Flicker => .5f+.5f*Mathf.Sin(MotionTime*5);
        private float Lift => .5f+.5f*Mathf.Cos(MotionTime*3.9f);

        // Rebuilding the price list or a conversation must not undo a stitch.
        internal sealed class BenchState
        {
            internal string Activity;
            internal Act Item;
            internal bool Encore, Playing, Keys;
            internal float Focus;
            internal int Step, Bits;
            internal bool[] Rubbed;
            internal Vector2 Pointer;
        }
        private BenchState _bench;
        internal void SetWorkbench(BenchState state,string activity)
        {
            OnBench=true;
            _bench=state;
            if (!Done && state.Activity==activity && state.Item==_act && state.Encore==_encore)
            {
                _step=state.Step;
                _bits=state.Bits;
                _pointer=state.Pointer;
                _playing=state.Playing;
                _focus=state.Focus;
                _keys=state.Keys;
                if (_act==Act.Rubbing) _rubbed=state.Rubbed;
            }
            state.Activity=activity;
            state.Item=_act;
            state.Encore=_encore;
            RememberBench();
            _settle = Done ? 3.4f : 0;
            _travel = _step;
            for (int i=0;i<6;i++) _lamps[i]=(_bits & (1<<i))==0 ? 0 : 1;
            if (_act is Act.Map or Act.Button or Act.Lamp or Act.Rubbing)
                _material=MarketArtLayer.Create(transform.parent,"market_materials",PrintSurface);
            if (_act!=Act.Rubbing)
                _objects=MarketArtLayer.Create(transform.parent,"market_trinkets",PrintObjects);
            transform.SetAsLastSibling();
        }
        private void RememberBench()
        {
            _bench.Step=_step;
            _bench.Bits=_bits;
            _bench.Rubbed=_rubbed;
            _bench.Pointer=_pointer;
            _bench.Focus=_focus;
            _bench.Playing=_playing;
            _bench.Keys=_keys;
        }
        private void TickBench(float dt)
        {
            if (Done) _settle+=dt;
            if (_act==Act.Rubbing && (_bench.Step!=_step || Done && _settle<=.5f))
            {
                _lastRub=MotionTime;
                _material.SetVerticesDirty();
            }
            RememberBench();
            _travel=Mathf.MoveTowards(_travel,_step,dt*(_act==Act.Windup ? 15 : 7));
            for(int i=0;i<6;i++)
                _lamps[i]=Mathf.MoveTowards(_lamps[i],(_bits & (1<<i))==0 ? 0 : 1,dt*5);
            if (_act is Act.Windup or Act.Lens or Act.Wheel) _objects.SetVerticesDirty();
        }
        private void PrintSurface(MarketArtLayer sheet)
        {
            var c=Vector2.zero;
            switch(_act)
            {
                case Act.Map: sheet.Place(new Rect(11,84,808,342),c,579,286,-1.6f); break;
                case Act.Button: sheet.Place(new Rect(841,83,819,347),c,559,269,2.1f); break;
                case Act.Lamp: sheet.Place(new Rect(19,512,797,359),new Vector2(-12,0),495,228); break;
                case Act.Rubbing:
                    sheet.Place(new Rect(851,513,803,359),c,558,257,-1);
                    sheet.PaperVeil(_rubbed,DustWidth,DustHeight,1-Rise);
                    break;
            }
        }

        private Vector2 DuckSeat
        {
            get
            {
                float run=Mathf.SmoothStep(0,1,Mathf.Clamp01((_settle-.26f)/1.7f));
                return new Vector2(24+run*179,15+Mathf.Abs(Mathf.Sin(_settle*13))*8*Mathf.Sin(run*Mathf.PI));
            }
        }
        private float KeyAngle => -Flip*Mathf.Clamp(_travel-1,0,12)*30+Flip*720*Mathf.SmoothStep(0,1,Mathf.Clamp01((_settle-.19f)/1.65f));
        private Vector2 Projected => new(88,24);
        private float DoubleImage => Done ? 0 : Mathf.Clamp(Error*.38f,-61,61);
        private static Vector2 RoofOffset(int i) => new(0,(i*17)%6);
        private void PrintObjects(MarketArtLayer sheet)
        {
            var z=Vector2.zero;
            switch(_act)
            {
                case Act.Windows:
                    if (_encore)
                        for(int i=0;i<8;i++)
                            sheet.Place(Cottages[(i+1)%4],new Vector2((i-3.5f)*48,6+(i%2)*4),48,50,0,.5f);
                    for(int i=0;i<6;i++)
                        sheet.Place(Cottages[i%4],Cell(i)+RoofOffset(i),74,85,0,1.3f);
                    break;
                case Act.Button:
                    sheet.Place(ButtonArt,z,221,221,0,1.1f);
                    sheet.Place(Cotton,new Vector2(-190,2),88,121,12);
                    break;
                case Act.Map:
                    for(int i=0;i<_steps;i++)
                        sheet.Place(Cottages[i%4],_path[i]+Vector2.up*11,54,57,0,.65f);
                    break;
                case Act.Wheel:
                    sheet.Place(Tire,z,277,281,0,1.5f);
                    sheet.Place(Cog,new Vector2(-210,37),96,96,-_travel*6);
                    sheet.Place(Cog,new Vector2(-182,-29),60,60,_travel*9);
                    sheet.Place(Key,new Vector2(204,-26),82,74,-22);
                    break;
                case Act.Windup:
                    sheet.Place(Cog,new Vector2(-232,19),94,94,KeyAngle*.47f);
                    sheet.Place(Cog,new Vector2(-197,-40),55,55,-KeyAngle*.82f);
                    sheet.Place(Duck,DuckSeat,213,198,Mathf.Sin(_settle*14)*2.6f*Rise);
                    float t=KeyAngle*Mathf.Deg2Rad;
                    var axle=DuckSeat+new Vector2(-24,-15);
                    sheet.Place(Key,axle+new Vector2(-Mathf.Sin(t),Mathf.Cos(t))*31,76,67,KeyAngle);
                    break;
                case Act.Lamp:
                    sheet.Place(Bulb,new Vector2(281,33),95,173,-173);
                    break;
                case Act.Lens:
                    var center=Projected;
                    sheet.Place(Projector,new Vector2(-204,1),161,160,-2);
                    for(int i=0;i<3;i++)
                    {
                        var p=center+new Vector2((i-1)*78,i==1 ? 7 : 0);
                        var art=Cottages[i+(_encore ? 1 : 0)];
                        sheet.Place(art,p,84,90,0,.6f);
                        if (Mathf.Abs(DoubleImage)>.4f)
                            sheet.Print(art,p+Vector2.right*DoubleImage,84,90,0,new Color32(135,231,228,149));
                    }
                    break;
            }
        }

        private void Glow(Vector2 p,float radius,Color32 tint)
        {
            if (radius<=0) return;
            for(int i=1;i<=10;i++)
            {
                float r=radius*i/10f;
                Oval(p,r,r,new Color32(tint.r,tint.g,tint.b,(byte)(tint.a*(11-i)/55)),36);
            }
        }
        private void Glint(Vector2 p,float r)
        {
            if (r<.5f) return;
            Glow(p,1.8f*r,new Color32(255,205,99,105));
            var h=Vector2.right*r;
            var v=Vector2.up*r;
            Tri(p-h,p+v*.18f,p-v*.18f,Paper); Tri(p+h,p+v*.18f,p-v*.18f,Paper);
            Tri(p-v*1.3f,p+h*.2f,p-h*.2f,Paper); Tri(p+v*1.3f,p+h*.2f,p-h*.2f,Paper);
        }
        private void Guide(Vector2 at,float radius)
        {
            float r=radius+Lift*3;
            Glow(at,r*1.36f,new Color32(254,180,42,99));
            Ring(at,r,r,6,Ink); Ring(at,r,r,3.5f,Gold);
            Glint(at+Offset(MotionTime*2.5f,r,r),7);
        }

        private void DrawWorkbench()
        {
            switch(_act)
            {
                case Act.Windows: DrawPaperTown(); break;
                case Act.Button: DrawStitches(); break;
                case Act.Wheel: DrawWheel(); break;
                case Act.Windup: DrawClockwork(); break;
                case Act.Lamp: DrawCircuit(); break;
                case Act.Rubbing: DrawImprint(); break;
                case Act.Map: DrawItinerary(); break;
                case Act.Lens: DrawProjection(); break;
            }
            // Light caught in the dust drifting under the lamp.
            for(int i=0;i<11;i++)
            {
                float t=MotionTime*.27f+i*.37f;
                float a=Mathf.Sin(Mathf.PI*Mathf.Repeat(t,1));
                Oval(new Vector2(-285+i*19+10*Mathf.Sin(i*6+t),43+102*Mathf.Repeat(t,1)),
                    1.5f*a,1.5f*a,new Color32(255,244,187,(byte)(175*a)),7);
            }
            if (Done && _settle<1.55f)
                for(int i=0;i<8;i++)
                {
                    float t=Mathf.Clamp01((_settle-.085f*i)*1.28f);
                    Glint(new Vector2(i*47-163,67+26*Mathf.Sin(i*9)+t*39),8*Mathf.Sin(t*Mathf.PI));
                }
        }
        private void DrawPaperTown()
        {
            if (_encore && Done)
            {
                // The row behind the puzzle is the old street. It lights up in reply.
                for(int i=0;i<8;i++)
                {
                    float t=Mathf.SmoothStep(0,1,(_settle-.09f*i)*4);
                    var p=new Vector2((i-3.5f)*48,1+(i%2)*3);
                    Glow(p,23*t,new Color32(255,172,46,(byte)(142*t)));
                    Box(p,11,10,new Color32(255,206,92,(byte)(244*t)));
                }
            }
            // A sample garland hangs above the models. Match the lights, left to right.
            for(int i=0;i<32;i++)
            {
                Vector2 Wire(int j) => new((j-16)*14,94+23*Mathf.Pow((j-16)/16f,2));
                Line(Wire(i),Wire(i+1),3,Ink);
                if (i is 0 or 31)
                {
                    var end=Wire(i==0 ? 0 : 32);
                    Oval(end+Vector2.down*3,10,9,new Color32(74,35,14,121));
                    Token(end,8,Sand);
                    Line(end-new Vector2(4,2),end+new Vector2(4,2),2,Coffee);
                    Oval(end+new Vector2(-3,3),2,2,Paper);
                }
            }
            for(int i=0;i<6;i++)
            {
                Vector2 b=new(Cell(i).x,74+23*Mathf.Pow(Cell(i).x/224,2));
                bool on=(WindowGoal & (1<<i))!=0;
                Line(b,b+Vector2.up*21,3,Ink);
                Tile(b+Vector2.up*12,16,12,3,Coffee);
                Token(b,12,on ? Gold : Night);
                if (on) { Glow(b,30,new Color32(255,196,77,183)); Oval(b,6,7,Ivory); }
                Oval(b+new Vector2(-4,4),3,3,Ivory);
                var house=Cell(i)+RoofOffset(i);
                var p=house+new Vector2(i%4==0 ? 1 : 0,i%4<2 ? -10 : -17);
                float v=_lamps[i];
                if (v<=0) continue;
                Glow(p,45*v,new Color32(252,160,45,(byte)(140*v)));
                var pane=new Color32(255,192,66,(byte)(247*v));
                float h=i%4<2 ? 11 : 8;
                for(int u=-1;u<=1;u+=2)
                    for(int j=-1;j<=1;j+=2)
                    {
                        var q=p+new Vector2(u*7,j*h*.55f);
                        Box(q,11.5f,h-1,pane);
                        Box(q+Vector2.down*1.3f,9,h*.42f,new Color32(255,231,156,(byte)(226*v)));
                    }
                Glow(p,19,new Color32(255,166,47,(byte)(153*v)));
                if (Done)
                {
                    float t=Mathf.Clamp01((_settle-.08f*i)*2);
                    Glint(house+Vector2.up*(39+19*t),10*Mathf.Sin(t*Mathf.PI));
                }
            }
        }
        private void Thread(Vector2 a,Vector2 b,float bow,Color32 thread)
        {
            var normal=Vector2.Perpendicular(b-a).normalized;
            var prev=a;
            for(int j=1;j<=14;j++)
            {
                float f=j/14f;
                var p=Vector2.Lerp(a,b,f)+normal*(4*bow*f*(1-f));
                Line(prev+Vector2.down*2,p+Vector2.down*2,5,new Color32(71,30,16,135));
                Line(prev,p,4,thread);
                Line(prev+Vector2.up,p+Vector2.up,1.6f,Ivory);
                prev=p;
            }
        }
        private void DrawStitches()
        {
            Thread(new Vector2(-159,12),new Vector2(-109,-13),-15,Linen);
            foreach(var eye in _path)
            {
                Oval(eye+Vector2.down*2,14,14,new Color32(247,159,97,222));
                Token(eye,11,Coffee);
                Oval(eye,9,9,new Color32(44,24,26,255));
            }
            // Keep the thread in both holes as it pulls tight. A fast drag can
            // finish more than one stitch between two rendered frames.
            for(int i=1;i<_step;i+=2)
                Thread(_path[i-1],_path[i],-12*(1-Mathf.Clamp01(_travel-i)),Linen);
            var end = Done ? new Vector2(183,-44) : new Vector2(166+Lift*5,-17);
            if (!Done)
            {
                var point=_path[Count];
                var last=_step%2==1 ? _path[_step-1] : point;
                if (_step%2==1)
                {
                    float t=Mathf.Clamp01((_travel-_step+1)*1.6f);
                    Thread(last,Vector2.Lerp(last,point,.12f+.84f*t),-12*t,Linen);
                }
                Guide(point,19);
                end=point+new Vector2(43,40+8*Lift);
                if(_step%2==1) end+=Vector2.right*8;
            }
            else Glint(new Vector2(-64,59),4+5*Flicker);
            var tip=end-new Vector2(39,38);
            Thread(end,new Vector2(193,55),-18,Sand);
            Line(tip,end,5,Ink); Line(tip,end,2.5f,Paper);
            Oval(end,5,5,Ink); Oval(end,3,3,Linen);
        }
        private void DrawWheel()
        {
            for(int i=0;i<_steps;i++)
            {
                var p=_path[i];
                float t=Mathf.Clamp01(_travel-i);
                Oval(p+Vector2.down*2,19,19,Ink);
                Oval(p,16,16,t>=1?Moss:Sand,6);
                Oval(p+Vector2.up,13,13,t>=1?Pine:Linen,6);
                var d=Offset(t*4.7f+.6f,8,8);
                Line(p-d,p+d,4,Coffee);
                if (t>=1) TickMark(p);
                if (t>0 && t<1)
                {
                    var axis=Offset(1.1f-t*1.4f,77,77);
                    Line(p,p+axis,15,Ink); Line(p,p+axis,10,Linen);
                    Oval(p+axis,12,12,Coffee); Oval(p+axis,8,8,Ivory);
                }
            }
            if(!Done) Guide(_path[Count],24);
            else Glint(Offset(1.3f+Rise*.46f,71,71),13*Rise);
        }
        private void DrawClockwork()
        {
            if (Done)
            {
                if (_settle<2.1f)
                    for(int i=0;i<4;i++)
                    {
                        var p=DuckSeat+new Vector2(-112-i*6,-17*i+5*Mathf.Sin(MotionTime*9+i));
                        Line(p,p-Vector2.right*(11+7*Flicker),3,Linen);
                    }
                return;
            }
            for(int i=0;i<12;i++)
            {
                var p=_path[i];
                Token(p,5,i<_step?Mint:Linen);
                if (i<_step-1) Line(p,_path[i+1],3,Gold);
            }
            Guide(_path[Count],15);
            var d=Offset(-Count*Flip*Mathf.PI/6,1,1)*Flip;
            var tip=_path[Count]+d*25;
            Tri(tip,tip-d*9+Vector2.Perpendicular(d)*6,tip-d*9-Vector2.Perpendicular(d)*6,Ivory);
        }
        private void DrawCircuit()
        {
            Box(Vector2.left*10,447,16,new Color32(53,54,31,255));
            Box(Vector2.left*10,446,8,Sand);
            float live=1;
            for(int i=0;i<5;i++)
            {
                var p=Cell(i);
                float t=Mathf.SmoothStep(0,1,_lamps[i]);
                live=Mathf.Min(t,live);
                if (live>.95f) Box(p,79,7,Gold);
                Token(p,34,new Color32(75,60,36,255));
                Token(p,30,new Color32(36,52,43,255));
                var v=Offset((1-t)*1.5708f,30,30);
                Line(p-v,p+v,18,Coffee); Line(p-v,p+v,14,live>.94f ? Gold : Sand);
                Line(p-v+Vector2.up*2,p+v+Vector2.up*2,3,Linen);
                Token(p,7,Sand); Line(p-v*.14f,p+v*.14f,2,Coffee);
                if (t<1) Ring(p,32,32,2.8f,Gold);
            }
            Line(new Vector2(188,0),new Vector2(247,0),6,Coffee);
            Line(new Vector2(246,0),new Vector2(272,-41),6,Coffee);
            if (!Done) return;
            var bulb=new Vector2(284,66);
            float size=Rise*(78+Flicker*9);
            Glow(bulb,size*1.74f,new Color32(255,176,35,112));
            Glow(bulb,size,new Color32(255,192,56,246));
            Glow(bulb,31*Rise,new Color32(255,247,179,252));
            Glint(bulb,16*Rise);
            for(int i=0;i<3;i++)
                Glow(new Vector2(-212+439*Mathf.Repeat(_settle*1.1f+i/3f,1),0),11,Ivory);
        }
        private void DrawItinerary()
        {
            for(int i=0;i<_steps;i++)
            {
                var p=_path[i];
                if (i>0 && i<_step)
                {
                    var a=_path[i-1];
                    var d=Vector2.Lerp(a,p,Mathf.Clamp01(_travel-i));
                    Line(a,d,5,Coffee);Line(a,d,3,Red);
                }
                Token(p,8,i<_step?Red:Ivory);
                Oval(p+new Vector2(-2,2),3,3,Paper);
                if(i==_step) Guide(p,16);
            }
            if (Done) Glint(_path[_steps-1]+Vector2.up*28,10);
        }
        private void DrawProjection()
        {
            var from=new Vector2(-127,-13);
            for(int i=0;i<5;i++)
            {
                var top=Projected+new Vector2(133+i*4,84+i*4);
                var bottom=Projected+new Vector2(133+i*4,-68-i*4);
                Tri(from,top,bottom,new Color32(255,237,166,(byte)(12+2*Flicker)));
            }
            Glow(from,47,new Color32(255,227,132,199));
            if(Done)
            {
                var cat=Projected+new Vector2(-1,55);
                var back=cat+new Vector2(7,-9);
                Oval(back,9,6,Ink);
                var tail=back+new Vector2(16,5+2*Flicker);
                Line(back,tail,4,Ink);
                Line(tail,tail+new Vector2(-2,8),4,Ink);
                Tri(cat+new Vector2(-8,0),cat+new Vector2(-7,12),cat,Ink);
                Tri(cat+new Vector2(8,0),cat+new Vector2(7,12),cat,Ink);
                Oval(cat,9,7,Ink);
                Oval(cat+Vector2.right*3,1.3f,1.6f,Gold); Oval(cat-Vector2.right*3,1.3f,1.6f,Gold);
            }
            Tile(Vector2.down*97,453,34,12,Coffee);
            Box(Vector2.down*96,420,5,Sand);
            Box(new Vector2(AlignX,-96),34,8,Mint);
            var pos=new Vector2(Mathf.Clamp(_pointer.x,-211,211),-96);
            Token(pos,14,Gold);Ring(pos,10,10,2,Ivory);
            if (_focus>0) Ring(pos,20,20,4,Ivory,_focus);
        }
        private void DrawImprint()
        {
            if (Done)
            {
                if (_encore)
                {
                    var center = new Vector2(-2,0);
                    Oval(center,15,8,Red);
                    Tri(center+new Vector2(10,0),center+new Vector2(22,9),center+new Vector2(22,-9),Red);
                    Oval(center+new Vector2(-8,1),2,2,Linen);
                }
                return;
            }
            if (!_playing) Guide(new Vector2(-94,27),24);
            else if (MotionTime-_lastRub>1.1f)
            {
                int next=System.Array.IndexOf(_rubbed,false);
                if (next>=0) Guide(Grain(next),16);
            }
            else
            {
                float t=Mathf.Clamp01((MotionTime-_lastRub)*2);
                var dust=new Color32(143,69,36,(byte)(171*(1-t)));
                for(int i=0;i<11;i++)
                {
                    var p=_pointer+Offset(i*2.4f+MotionTime,37+t*14,39+t*12);
                    Oval(p,1+i%3,1+i%2,dust,7);
                }
            }
        }
    }
}
