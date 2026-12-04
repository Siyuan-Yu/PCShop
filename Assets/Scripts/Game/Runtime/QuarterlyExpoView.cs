using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Session;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.Runtime
{
    public sealed class ExpoPointMarker:MonoBehaviour {public string Zone;}
    public sealed class ExpoKolMarker:MonoBehaviour {public string PersonId;}
    public sealed partial class QuarterlyExpoView:MonoBehaviour
    {
        private Transform _empty,_live,_booth,_stage,_effects;
        private float _width,_depth,_syncAt,_animation;
        private string _layoutKey,_progressKey;
        private GameSession _session;
        private BrandExhibit _exhibit;
        private readonly GameObject[] _browsers=new GameObject[9];
        private readonly List<FigureMotion> _visitors=new();
        private readonly Dictionary<string,GameObject> _kols=new Dictionary<string,GameObject>();
        private readonly Dictionary<string,Text> _stockLabels=new Dictionary<string,Text>();
        private readonly Dictionary<string,GameObject[]> _stockBoxes=new Dictionary<string,GameObject[]>();
        private readonly Dictionary<string,int> _shownStock=new();
        private readonly Dictionary<string,GameObject> _eventProps=new Dictionary<string,GameObject>();
        private Text _banner,_dayLabel;
        private GameObject _highlight,_talkBubble;
        private float BoothDepth => (_exhibit?.Products?.Length ?? 0)>4 ? 9.3f : 7.1f;
        public bool Open {get;private set;}
        public int BuildVersion {get;private set;}
        public string FocusZone {get;private set;}="overview";
        public string EventEffect {get;private set;}
        public int VisibleVisitors=>_visitors.Count(p=>p.gameObject.activeSelf);
        public int VisibleKols=>_kols.Values.Count(p=>p.activeSelf);
        public GameObject LiveRoot=>_live?.gameObject;
        public void Initialize(float width,float depth)
        {
            _width=width;_depth=depth;
            _empty=Child(transform,"ExpoClosedHall");
            Prims.Box(_empty,"EmptyReception",new Vector3(0,.7f,2),new Vector3(5,1.4f,1.3f),Mats.Lit(ArtDirection.Sage));
            Label(_empty,"季度展会 · 非展期",new Vector3(0,2.7f,2),9,.7f,ArtDirection.Ink);
            _live=Child(transform,"QuarterlyExpoHall");_live.localPosition=Vector3.up*180f;_live.gameObject.SetActive(false);
            BuildMonthlyHall();
        }
        private static Transform Child(Transform parent,string name){var g=new GameObject(name).transform;g.SetParent(parent,false);return g;}
        private static Text Label(Transform parent,string text,Vector3 at,float width,float height,Color color)
            => Label(parent, () => GameText.Translate(text), at, width, height, color);
        private static Text Label(Transform parent,Func<string> copy,Vector3 at,float width,float height,Color color)
        {var root=Child(parent,"ExpoLabel");root.localPosition=at;Prims.SignText(root,copy,Vector3.zero,width,height,color);var t=root.GetComponentInChildren<Text>();t.raycastTarget=false;return t;}
        public Vector3 LocalPoint(string zone)
        {
            const string personPrefix = "person:";
            if (zone.StartsWith(personPrefix, StringComparison.Ordinal) &&
                _kols.TryGetValue(zone.Substring(personPrefix.Length), out var actor) && actor.activeSelf)
                return actor.transform.localPosition;
            if(zone=="overview") return new Vector3(0,3.1f,20);
            var point=QuarterlyExpoRules.Zone(zone=="aisle"?"talk":zone);
            return point==null ? new Vector3(0,FY,16) : new Vector3((float)point.X,zone=="stage"?FY+.48f:FY,(float)point.Z);
        }
        public Vector3 WorldPoint(string zone)=>_live.TransformPoint(LocalPoint(zone));
        public Vector3 PlayerPoint(string zone)
        {
            if(zone=="overview") zone="reception";
            Vector3 offset=zone=="stage"?new Vector3(-2,0,.45f):zone=="booth"?new Vector3(-3,0,.8f):zone=="reception"?new Vector3(-2,0,-1.6f):new Vector3(-1,0,-1);
            return _live.TransformPoint(LocalPoint(zone)+offset);
        }
        public float CameraSize(float aspect)=>FocusZone=="overview"?OverviewSize(aspect):FocusZone=="reception"||FocusZone.StartsWith("person:",StringComparison.Ordinal)?7.5f:10.5f;
        internal const float OverviewYaw=-12f, OverviewPitch=48f;
        public static float OverviewSize(float aspect)
        {
            // 把整馆外沿与高窗投影到镜头的水平、垂直方向，窄窗和超宽屏都保留四周余量。
            float yaw=Mathf.Abs(OverviewYaw)*Mathf.Deg2Rad, pitch=OverviewPitch*Mathf.Deg2Rad;
            float width=(CW*.5f+.6f)*Mathf.Cos(yaw)+(CD*.5f+.6f)*Mathf.Sin(yaw);
            float depth=(CW*.5f+.6f)*Mathf.Sin(yaw)+(CD*.5f+.6f)*Mathf.Cos(yaw);
            float height=depth*Mathf.Sin(pitch)+3.7f*Mathf.Cos(pitch);
            return 1.035f*Mathf.Max(height,width/Mathf.Max(.1f,aspect));
        }
        public void Focus(string zone){if(zone=="overview"||zone=="aisle"||QuarterlyExpoRules.Zone(zone)!=null) FocusZone=zone;}
        public bool FocusPerson(string id)
        {
            if (!_kols.TryGetValue(id, out var actor) || !actor.activeSelf) return false;
            FocusZone = "person:" + id;
            return true;
        }
        public void Sync(GameSession session,float dt,bool force=false)
        {
            bool changed=_session!=session;_session=session;
            if(changed){_layoutKey=null;_progressKey=null;}
            bool visible=session!=null&&session.CurrentPlace?.Id=="life_expo";
            bool monthly = SyncMonthlyHall(session, visible);
            Open=visible&&!monthly&&session.CityExpoOpen(false);
            _live.gameObject.SetActive(Open);_empty.gameObject.SetActive(!Open&&!monthly);
            if(!Open)return;
            _syncAt-=dt;
            if(force||changed||_syncAt<=0)
            {
                _syncAt=.25f;var e=session.ExpoAtVenue;_exhibit=e;
                var endorsers = e?.Day == session.Clock.Today.TotalDays ? session.ExpoEndorsers(e) : Array.Empty<string>();
                var presenters = (e?.KolIds ?? Array.Empty<string>()).Union(endorsers).ToArray();
                string key=(e?.Id??"public")+":"+(e?.Booth??-1)+":"+string.Join(",",e?.Products.Select(p=>p.ProductId)??Array.Empty<string>())+":"+string.Join(",",presenters)+":"+(e?.DesignerId??"")+":"+(e?.DesignerId!=null&&e.PosterReadyAt<=session.Clock.Now.TotalMinutes);
                if(changed||key!=_layoutKey){_layoutKey=key;Build(e, presenters, endorsers);_progressKey=null;FocusZone="overview";}
                string progress=MenuLocalization.Current+":"+(e?.Decision??-1)+":"+(e?.Heat??0)+":"+(e?.Trust??0)+":"+session.Clock.Today.TotalDays+":"+(e?.Attending==true)+":"+(e?.Finished==true)+":"+(e?.FlowVersion>0&&session.ExpoMomentIsOpen(e))+":"+string.Join(",",endorsers.Where(session.ExpoPersonArrived));
                if(progress!=_progressKey){_progressKey=progress;_shownStock.Clear();Refresh(e, endorsers);}
                RefreshStock(e);
                foreach(var pair in _kols)
                {
                    bool arrived = session.ExpoPersonArrived(pair.Key);
                    pair.Value.SetActive(arrived);
                    pair.Value.transform.Find("PresenterName").gameObject.SetActive(FocusZone=="person:"+pair.Key);
                    if (!arrived && FocusZone == "person:" + pair.Key) FocusZone = "overview";
                }
                SyncExpoDispatchLocations(session);
                RefreshScreenArtwork(e);
            }
            Animate(Mathf.Max(0,Mathf.Min(dt,.1f)));
        }
        private void Build(BrandExhibit e, string[] presenters, string[] endorsers)
        {
            BuildHall();
            _walkSources.RemoveRange(_permanentSources,_walkSources.Count-_permanentSources);
            foreach(var c in _live.Cast<Transform>().Where(c => c != _permanent).ToArray()){c.gameObject.SetActive(false);Kill.It(c.gameObject);}
            _shownStock.Clear();
            _visitors.Clear();_kols.Clear();_stockLabels.Clear();_stockBoxes.Clear();_eventProps.Clear();BuildVersion++;
            var cream=Mats.Lit(ArtDirection.Cream);
            string brand=e==null?"云帆季度品牌展":sessionBrandName(e.BrandId);
            BuildShowStage(brand);
            _booth=Child(_live,"PlayerBooth");_booth.localPosition=LocalPoint("booth");
            float boothWidth=10+(e?.Booth??0)*3;
            DressBooth(boothWidth);
            Label(_booth, () => e == null ? GameText.Translate("品牌体验区")
                : brand + " · " + GameText.Translate(GameSession.ExpoBoothName(e.Booth)),
                new Vector3(0,2.67f,BoothDepth*.5f-.39f),boothWidth*.55f,.57f,Color.white);
            if(e!=null)for(int n=0;n<e.Products.Length;n++)
            {
                var product=e.Products[n];var pod=Child(_booth,"ExhibitPod_"+product.ProductId);
                int columns=Math.Min(4,e.Products.Length);pod.localPosition=new Vector3((n%columns-(columns-1)*.5f)*(boothWidth-2)/columns,0,(e.Products.Length>4 ? -2.79f : -1.72f)+n/columns*2.40f);
                float podWidth=Mathf.Min(2.16f,(boothWidth-.9f)/columns-.24f);
                var plinth=new VenueMesh();
                plinth.Cushion(new Vector3(0,.135f,0),podWidth-.16f,.12f,1.66f,.045f,_metal);
                plinth.Cushion(new Vector3(0,.66f,0),podWidth,1.0f,1.78f,.065f,Mats.Lit(Hx("EEE8DC")));
                plinth.Cushion(new Vector3(0,1.20f,0),podWidth+.045f,.10f,1.84f,.05f,Mats.Lit(Hx("FFF9F1")));
                plinth.Build(pod,"IvoryDisplayPlinth");
                BlockWalk(pod,new Vector3(0,0,.23f),podWidth+.05f,2.3f);
                ZoneHit(pod,"ProductCounter",new Vector3(0,.66f,0),new Vector3(podWidth,1.17f,1.84f),"booth");
                var model=ExpoProductVisual.Build(pod,product.ProductId);model.transform.localPosition=Vector3.up*1.25f;model.transform.localScale=Vector3.one*1.18f;
                var productArt=WorldArtwork(pod,"ExhibitProductArt_"+product.ProductId,new Vector3(-.53f,.62f,-.904f),.65f,.65f);
                BrandShowcaseArt.ApplyProduct(productArt,product.ProductId);
                Label(pod,_session.BrandProductName(product.ProductId),new Vector3(.29f,.84f,-.906f),1.2f,.3f,ArtDirection.Ink);
                _stockLabels[product.ProductId]=Label(pod,"",new Vector3(.29f,.45f,-.907f),1.2f,.26f,ArtDirection.Clay);
                var boxes=new GameObject[4];for(int nbox=0;nbox<4;nbox++)boxes[nbox]=Prims.Box(pod,"ReservedCarton",new Vector3(.45f,.209f+nbox*.25f,1.15f),new Vector3(.48f,.25f,.42f),Mats.Lit(ArtDirection.Wood));_stockBoxes[product.ProductId]=boxes;
            }
            if(e?.DesignerId!=null&&e.PosterReadyAt<=_session.Clock.Now.TotalMinutes)
            {
                var poster=Child(_booth,"CommissionedPoster");poster.localPosition=new Vector3(-boothWidth/2+.6f,.074f,3.08f);
                BlockWalk(poster,Vector3.zero,1.55f,.45f);
                Prims.Box(poster,"PosterBoard",new Vector3(0,1.8f,0),new Vector3(1.5f,3,.14f),cream);
                Label(poster,brand,new Vector3(0,2.8f,-.09f),1.4f,.38f,ArtDirection.Ink);
                if(e.Products.Length>0){var motif=ExpoProductVisual.Build(poster,e.Products[0].ProductId);motif.transform.localPosition=new Vector3(0,1.35f,-.25f);motif.transform.localScale=Vector3.one*.8f;}
                Label(poster,"新品现场体验",new Vector3(0,.7f,-.10f),1.4f,.3f,ArtDirection.Clay);
            }
            ZoneHit(_live,"RegistrationCounter",LocalPoint("reception")+Vector3.up*.6f,new Vector3(4.4f,1.25f,1.5f),"reception");
            foreach(string zone in new[]{"talk","rival","rest","gate"})
                ZoneHit(_live,"Zone_"+zone,LocalPoint(zone),new Vector3(7,.07f,4),zone=="talk"?"aisle":zone);
            foreach(string id in presenters)
            {
                var host=Prims.FigureForPerson(_live,"SignedKol_"+id,CrowdView.PersonClothing(id),new Color(.92f,.76f,.61f),1.40f,id);host.AddComponent<ExpoKolMarker>().PersonId=id;
                CityNpcClothing.Apply(host,_session,id);var motion=host.GetComponent<FigureMotion>();motion.ActivityKind="expo";motion.PresentationAnimation=true;
                var badge=Child(host.transform,"PresenterName");
                badge.localRotation=Quaternion.Euler(0,180,0);
                Label(badge,_session.CityPerson(id).Name,new Vector3(0,2.78f,0),2.3f,.35f,ArtDirection.Ink);
                if(endorsers.Contains(id)) Label(badge,"品牌代言人",new Vector3(0,3.18f,0),2.6f,.36f,ArtDirection.Brass);
                badge.gameObject.SetActive(false);
                _kols[id]=host;
            }
            for(int n=0;n<24;n++)
            {
                var visitor=Prims.Figure(_live,"ExpoVisitor_"+n,CrowdView.PersonClothing("expo:"+n),new Color(.85f,.69f,.54f),1.19f+(n%3)*.095f);
                var motion=visitor.GetComponent<FigureMotion>();
                motion.PresentationAnimation=true;
                visitor.transform.localPosition=VisitorPosition(n,0);
                _visitors.Add(motion);
            }
            var front=Child(_live,"VisitorsAtPlayerBooth");
            for(int i=0;i<_browsers.Length;i++)
            {
                string seed="gallery:"+i;
                var guest=Prims.Figure(front,seed,CrowdView.PersonClothing(seed),Hx(i%3==0?"CFA68D":"E0BEA7"),1.12f+i%3*.075f);
                float x=i<7 ? (i-3)*1.28f : (i%2==0?-1:1)*(8.72f+i%3*.42f);
                float z=i<7 ? 6.9f+Mathf.Cos(i*1.8f)*.86f : 11.5f+(i-7)*1.83f;
                guest.transform.localPosition=new Vector3(x,FY+.025f,z);
                guest.transform.localRotation=Quaternion.Euler(0,i<7?(i%3-1)*15f:(x<0?52f:-57f),0);
                guest.GetComponent<FigureMotion>().PresentationAnimation=true;
                _browsers[i]=guest;
            }
            _fittedSources=_walkSources.Count;
            _walkEvent=null;
            _effects=Child(_live,"CurrentExpoEvent");
            foreach(string effect in new[]{"queue","question","interview","rival","fault","buyer","empty","camera","stock","performance"})_eventProps[effect]=BuildEventProp(effect);
            _highlight=Child(_live,"CurrentEventMarker").gameObject;
            var ring=new VenueMesh();
            ring.Arc(Vector3.zero,Vector3.right*1.07f,Vector3.forward*1.07f,0,360,28,.062f,Mats.Lit(Hx("D5AB61")));
            ring.Build(_highlight.transform,"FloorRing");
            var bubble=Child(_effects,"BuyerConversation");
            _talkBubble=bubble.gameObject;
            bubble.localPosition=LocalPoint("talk")+new Vector3(-3.55f,2.65f,1.7f);
            var sign=new VenueMesh();
            var paper=Mats.Lit(Hx("FFFAEB")); var ink=Mats.Lit(Hx("58646A"));
            sign.Cushion(Vector3.zero,.96f,.47f,.13f,.06f,paper);
            sign.Triangle(paper,new Vector3(-.26f,-.20f,-.05f),new Vector3(-.03f,-.20f,-.05f),new Vector3(-.23f,-.39f,-.05f));
            for(int i=-1;i<=1;i++) sign.Box(new Vector3(i*.19f,.015f,-.075f),.074f,.084f,.025f,ink);
            sign.Build(bubble,"Speech");
        }
        private string sessionBrandName(string id)=>_session.BrandBusiness.Brands.FirstOrDefault(b=>b.Id==id)?.Name??"品牌展台";
        private GameObject BuildEventProp(string effect)
        {
            var root=Child(_effects,"Event_"+effect);var ink=Mats.Lit(ArtDirection.Ink);var brass=Mats.Lit(ArtDirection.Brass);
            if(effect!="performance"&&effect!="empty"&&effect!="stock"&&effect!="queue")
            {
                var actor=Prims.Figure(root,effect=="interview"||effect=="camera"?"PressVisitor":effect=="fault"?"Technician":"TradeVisitor",effect=="fault"?ArtDirection.Clay:ArtDirection.Blue,new Color(.90f,.75f,.6f),1.05f);
                actor.transform.localPosition=new Vector3(-1,0,-.5f);actor.GetComponent<FigureMotion>().PresentationAnimation=true;actor.GetComponent<FigureMotion>().ActivityKind="expo";
                if(effect=="buyer")Prims.Box(actor.transform,"BuyersCase",new Vector3(.45f,.65f,0),new Vector3(.15f,.38f,.5f),ink);
            }
            if(effect=="camera"||effect=="interview")
            {
                for(int n=-1;n<=1;n++)Prims.Box(root,"TripodLeg",new Vector3(n*.25f,.6f,n==0?.25f:0),new Vector3(.06f,1.2f,.06f),ink);
                Prims.Box(root,"PressCamera",Vector3.up*1.4f,new Vector3(.6f,.45f,.4f),ink);
                Prims.Shape(PrimitiveType.Cylinder,root,"CameraLens",new Vector3(0,1.4f,-.3f),new Vector3(.3f,.2f,.3f),brass).transform.localRotation=Quaternion.Euler(90,0,0);
            }
            else if(effect=="fault")
            {Prims.Box(root,"SignPost",Vector3.up*.59f,new Vector3(.08f,1.18f,.08f),ink);Prims.Box(root,"SignFoot",Vector3.up*.055f,new Vector3(.52f,.11f,.37f),ink);Prims.Box(root,"FaultWarning",Vector3.up*1.5f,new Vector3(1.2f,.8f,.15f),Mats.Lit(ArtDirection.Clay));Label(root,"!",new Vector3(0,1.5f,-.09f),1,.6f,ArtDirection.Cream);Prims.Box(root,"RepairToolbox",new Vector3(.8f,.3f,0),new Vector3(.8f,.6f,.45f),brass);}
            else if(effect=="queue")
            {for(int n=0;n<4;n++){Prims.Box(root,"QueuePost",new Vector3(n*.9f,.55f,0),new Vector3(.08f,1.1f,.08f),brass);if(n<3)Prims.Box(root,"QueueRibbon",new Vector3(n*.9f+.45f,.9f,0),new Vector3(.9f,.07f,.05f),Mats.Lit(ArtDirection.Clay));}}
            else if(effect=="performance")
            {Prims.Box(root,"DemonstrationTable",Vector3.up*.55f,new Vector3(2,1.1f,1.1f),Mats.Lit(ArtDirection.Cream));if(_exhibit?.Products.Length>0){var demo=ExpoProductVisual.Build(root,_exhibit.Products[0].ProductId);demo.transform.localPosition=Vector3.up*1.1f;}}
            else if(effect=="stock")for(int n=0;n<3;n++)Prims.Box(root,"RemainingBoxes",new Vector3(n*.7f,.3f,0),new Vector3(.6f,.6f,.5f),Mats.Lit(ArtDirection.Wood));
            else {Prims.Box(root,"SignFoot",Vector3.up*.05f,new Vector3(.52f,.1f,.37f),ink);Prims.Box(root,"SignPost",Vector3.up*.69f,new Vector3(.07f,1.3f,.07f),ink);Prims.Box(root,"InteractionSign",Vector3.up*1.5f,new Vector3(1,.8f,.15f),brass);Label(root,effect=="question"?"?":effect=="buyer"?"采购洽谈":effect=="rival"?"同行促销":"演示预告",new Vector3(0,1.5f,-.1f),1,.5f,ArtDirection.Ink);}
            root.gameObject.SetActive(false);return root.gameObject;
        }
        private void Refresh(BrandExhibit e, string[] endorsers)
        {
            bool active = e?.Attending == true;
            bool eventOpen = active && e.Decision < GameSession.ExpoRoundCount(e)
                && (e.FlowVersion == 0 || _session.ExpoMomentIsOpen(e));
            EventEffect = eventOpen ? GameSession.ExpoRoundEffect(e) : null;
            string zone = eventOpen ? GameSession.ExpoRoundZone(e) : "reception";
            if(active&&e.FlowVersion==0)FocusZone=zone;
            _dayLabel.text=GameText.Format("第 {0} 天",_session.Clock.Today.TotalDays%90-74)+" · "+
                GameText.Translate(_session.BrandExpoTheme(_session.Clock.Today.TotalDays))+" · "+
                GameText.Translate(e?.Finished==true?"已闭展":active?_session.CurrentExpoMoment(e.Id)?.Title:"展品体验与品牌交流");
            _talkBubble.SetActive(eventOpen && (zone=="talk" || zone=="aisle"));
            _stageModerator.SetActive(eventOpen && zone=="stage");
            _highlight.SetActive(eventOpen);_highlight.transform.localPosition=LocalPoint(zone)+Vector3.up*.06f;
            foreach(var p in _eventProps)
            {
                p.Value.SetActive(eventOpen && !_talkBubble.activeSelf && p.Key==EventEffect);
                p.Value.transform.localPosition=zone=="booth"
                    ? LocalPoint(zone)+new Vector3(-2,.01f,-BoothDepth*.5f-.65f)
                    : LocalPoint(zone)+new Vector3(2,0,-1);
            }
            SyncEventFootprint(_talkBubble.activeSelf?null:EventEffect,zone);
            int audience=e?.Finished==true?6:Mathf.Clamp(16+(e?.Booth??0)*3+(e?.Heat??0)/8,16,24);if(EventEffect=="empty")audience=6;
            for(int n=0;n<_visitors.Count;n++)_visitors[n].gameObject.SetActive(n<audience);
            int browsing=audience<16?0:Mathf.Min(audience-7,_browsers.Length);
            for(int n=0;n<_browsers.Length;n++)_browsers[n].SetActive(n<browsing);
            var onStage = _kols.Keys.Where(id => endorsers.Contains(id)
                ? _session.ExpoEndorserOnStage(e, id) || (e.KolIds.Contains(id) && zone == "stage")
                : zone == "stage").ToArray();
            var atBooth = _kols.Keys.Except(onStage).ToArray();
            foreach (var pair in _kols)
            {
                int stageIndex = Array.IndexOf(onStage, pair.Key);
                bool stage = stageIndex >= 0;
                int index = stage ? stageIndex : Array.IndexOf(atBooth, pair.Key);
                int count = stage ? onStage.Length : atBooth.Length;
                int columns = Math.Min(7, count);
                float x = (index % columns - (columns - 1) * .5f) * 1.25f;
                float z = index / columns * 1.05f;
                pair.Value.transform.localPosition = stage
                    ? StagePresenterSpot(stageIndex)
                    : LocalPoint("booth") + new Vector3(x, .075f, 1.78f + z);
                pair.Value.transform.localRotation = Quaternion.Euler(0,180,0);
                pair.Value.GetComponent<FigureMotion>().ActivityKind=stage && stageIndex!=0?null:"expo";
            }
        }
        private Vector3 StagePresenterSpot(int index)
        {
            if(index<=0) return LocalPoint("stage")+new Vector3(1.28f,0,-1.12f);
            int wing=index-1;
            float x=(wing%2==0?-1:1)*(4.05f+wing/2%2*1.15f);
            return LocalPoint("stage")+new Vector3(x,0,-.32f+wing/4*.96f);
        }

        private void RefreshStock(BrandExhibit e)
        {
            if(e==null) return;
            foreach(var product in e.Products)
            {
                int remaining=product.Reserved-product.Sold;
                int stamp=e.StockReturned?~remaining:remaining;
                string label=e.StockReturned?"已退回 {0}":"余 {0} / {1}";
                if(_shownStock.TryGetValue(product.ProductId,out int previous) && stamp==previous) continue;
                _shownStock[product.ProductId]=stamp;
                _stockLabels[product.ProductId].text=GameText.Format(label,remaining,product.Reserved);
                for(int n=0;n<4;n++) _stockBoxes[product.ProductId][n].SetActive(!e.StockReturned && remaining>n*25);
            }
        }

        private void Animate(float dt)
        {
            _animation+=dt;
            for(int n=0;n<_visitors.Count;n++)
            {
                var v=_visitors[n];if(!v.gameObject.activeSelf)continue;
                Vector3 target=VisitorPosition(n,_animation);
                Vector3 delta=target-v.transform.localPosition;v.transform.localPosition=Vector3.MoveTowards(v.transform.localPosition,target,dt*2.4f);
                v.ActivityKind=EventEffect=="performance"?"expo":null;
                if(delta.sqrMagnitude>.02f)v.transform.localRotation=Quaternion.RotateTowards(v.transform.localRotation,Quaternion.LookRotation(delta.normalized),dt*200);
                else v.transform.localRotation=Quaternion.RotateTowards(v.transform.localRotation,Quaternion.Euler(0,VisitorYaw(n),0),dt*120);
            }
        }
        private static readonly float[] AudienceColumns={-4.8f,2.8f,-2.8f,4.8f,-3.8f,3.8f,5.8f};
        private float VisitorYaw(int n) => n%4>=2 ? (n%3-1)*8f : n%4==0 ? -30 : 45;

        private Vector3 VisitorPosition(int n,float time)
        {
            int row=n/4;
            // 观众在地面看发布，中央台阶及两侧绕行线路都留给玩家。
            if(n%4==3 && row%2==0)
            {
                float walk=Mathf.Sin(time*.18f+row)*1.45f;
                return new Vector3(-24.72f+row%3*.24f,FY,12.8f+row*2.42f+walk);
            }
            if(n%4>=2)
            {
                float x=AudienceColumns[row]+(n%4-2)*.18f;
                return new Vector3(x,FY,19.55f-(n%4-2)*1.04f+.14f*Mathf.Sin(n*3));
            }
            float travel=Mathf.Sin(time*.14f+n*1.17f);
            if(n%4==0)
            {
                float x=-25+row*4.9f+travel*1.65f;
                float z=x < -13 ? 1.2f+(x+28)*.30f : 5.7f;
                return new Vector3(x,FY,z-.62f+row%2*.48f);
            }
            float laneZ=7.6f+row*3.65f+travel*1.20f;
            return new Vector3(10.6f+.47f*(row%3),FY,laneZ);
        }

        public string Pick(Ray ray)
        {
            foreach(var hit in Physics.RaycastAll(ray,2000).OrderBy(h=>h.distance))
            {var p=hit.collider.GetComponentInParent<ExpoPointMarker>();if(p!=null&&p.transform.IsChildOf(_live))return p.Zone;}
            return null;
        }
    }
}
