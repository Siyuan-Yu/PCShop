using UnityEngine;
using Act = PCShopSell.Core.Session.GameSession.ParkPlay;
using Kind = PCShopSell.Core.Session.GameSession.WalkGame;
using Rule = PCShopSell.Core.Session.GameSession.OutingRule;

namespace PCShopSell.Game.UI
{
    public sealed partial class WalkPlayGraphic
    {
        private MarketArtLayer _trailProps;
        private Color32 _sun;
        private float _unfold;
        private static readonly Rect KingfisherFlight=new(15,632,397,368), KingfisherRest=new(446,703,312,297);

        internal void SetTrailArt(bool evening,bool rain)
        {
            _sun=evening ? new Color32(170,181,216,255) : rain ? new Color32(225,237,248,255) : new Color32(255,255,255,255);
            if (_act is Act.Fan or Act.Slate or Act.Perch)
                MarketArtLayer.Create(transform.parent,"outing_trail",DrawPicnic,1152);
            if (Game is not (Kind.Bird or Kind.Pass or Kind.Plane) && _act is not (Act.Fan or Act.Slate or Act.Perch)) return;
            _trailProps=MarketArtLayer.Create(transform.parent,"outing_park",DrawTrailProps,1152);
            transform.SetAsLastSibling();
            _unfold=Done ? 1 : .075f;
        }

        private void TickTrail(float dt)
        {
            if (_act==Act.Fan)
            {
                float desired=Mathf.Max(.075f,(_step-1)/Mathf.Max(1f,_steps-1));
                _unfold=Mathf.MoveTowards(_unfold,desired,dt*2.3f);
            }
            _trailProps.SetVerticesDirty();
        }

        private void DrawPicnic(MarketArtLayer layer)
        {
            if (_act==Act.Perch)
            {
                // Feet meet the bare tip, also in the mirrored return visit.
                layer.Print(new Rect(0,0,1536,506),Desk+new Vector2(362*Flip,-31),675*Flip,222,0,_sun);
                return;
            }
            layer.Print(new Rect(0,525,1536,499),new Vector2(576,192),1160,443,0,_sun);
        }

        private void DrawTrailProps(MarketArtLayer layer)
        {
            if (_act==Act.Fan) { DrawSilk(layer); return; }
            if (_act==Act.Slate) { DrawClapper(layer); return; }
            if (_act==Act.Perch)
            {
                BirdSprite(layer,Desk+Mark,Flip,Done || Perched);
                return;
            }
            if (Game==Kind.Bird)
            {
                float side=_rule==Rule.Flock || Mathf.Cos(_time*.91f+_seed*.17f*.91f)>=0 ? 1 : -1;
                if (_rule==Rule.Flock) BirdSprite(layer,_other,-1,false);
                BirdSprite(layer,_target,side,false);
            }
            else if (Game==Kind.Plane)
                layer.Print(new Rect(786,722,383,238),_target,94,58,_bank*Mathf.Rad2Deg,_sun);
            else if (Game==Kind.Pass)
            {
                float r=Mathf.Lerp(28,13,(_target.y-112)/234);
                layer.Print(new Rect(1191,672,331,329),_target+Vector2.up*(r*.65f),r*2.2f,r*2.2f,-_spin*Mathf.Rad2Deg,_sun);
            }
        }

        private void BirdSprite(MarketArtLayer layer,Vector2 p,float side,bool perched)
        {
            if (perched)
                layer.Print(KingfisherRest,p+Vector2.up*3,76*side,73,0,_sun);
            else
                layer.Print(KingfisherFlight,p,85*side,78,side*(6+Mathf.Sin(_time*9+p.x*.01f)*6),_sun);
        }

        private void DrawClapper(MarketArtLayer layer)
        {
            var pivot=Desk+new Vector2(-146,40);
            var v=Offset(Done?0:(1-Beat)*.235f,1,1);
            var n=Vector2.Perpendicular(v);
            var board = new Rect(1036,248,484,331);
            layer.Print(board,pivot+new Vector2(150,-123),324,217,0,new Color32(54,25,14,108));
            layer.Print(board,pivot+new Vector2(146,-118),322,215,0,_sun);
            var a=pivot-v*23-n*19;
            var b=a+n*43;
            var c=b+v*323;
            var d=a+v*323;
            Vector2 ul=new(1027,201), ll=new(1045,265), ur=new(1497,74), lr=new(1515,146);
            layer.Triangle(a,b,c,ll,ul,ur,_sun);
            layer.Triangle(a,c,d,ll,ur,lr,_sun);
            layer.Print(new Rect(1057,207,33,33),pivot,22,22,0,_sun);
        }

        // Each fold has two faces. The fan opens around its brass pin while
        // the ink on the silk follows the same ribs as the pointer targets.
        private void DrawSilk(MarketArtLayer layer)
        {
            Vector2 root=Desk+new Vector2(0,-102), pin=new(512,594);
            const int segments=40;
            for(int i=0;i<segments;i++)
            {
                void Rib(int j,out Vector2 pixel,out Vector2 p)
                {
                    float u=j/(float)segments;
                    var src=Offset(2.73f-2.32f*u,1,1);
                    float radius=Mathf.Min(588,505/Mathf.Abs(src.x));
                    pixel=pin+new Vector2(src.x,-src.y)*radius;
                    p=root+Offset(2.73f-2.32f*u*_unfold,radius,radius)*.387f;
                }
                Rib(i,out var ua,out var a);
                Rib(i+1,out var ub,out var b);
                var offset=new Vector2(5,-6);
                layer.Triangle(root+offset,a+offset,b+offset,pin,ua,ub,new Color32(86,42,15,116));
                var tint=Color32.Lerp(_sun,new Color32(177,118,72,255),i%2==0 ? 0 : .46f*(1-_unfold));
                layer.Triangle(root,a,b,pin,ua,ub,tint);
            }
            layer.Print(new Rect(483,565,59,60),root,26,26,0,_sun);
        }

        private void DrawFanGuide()
        {
            var root=new Vector2(0,-102);
            var knot=root+new Vector2(7*Mathf.Sin(_time*3),-24);
            Line(root+Vector2.down*10,knot,3,Red);
            Token(knot,6,Pine);
            for(int j=-2;j<=2;j++) Line(knot+Vector2.down*6,knot+new Vector2(3*j+Pulse,-29),3,Red);
            if (Done) return;
            for(int i=Count+1;i<_steps;i++)
            {
                var tip=_path[i];
                Oval(tip,5,5,new Color32(97,55,23,166));
                Oval(tip,3,3,Ivory);
            }
        }
    }
}
