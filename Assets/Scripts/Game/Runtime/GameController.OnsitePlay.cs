using System;
using System.IO;
using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;

namespace PCShopSell.Game
{
    public sealed partial class GameController
    {
        private GameObject _onsiteScene;
        private Camera _onsiteCamera;
        private RenderTexture _onsiteTexture;
        private FootballPenaltyView _footballPenaltyView;
        private Transform _onsiteBall,_onsiteTarget,_onsiteDefender,_onsiteCup,_onsitePlayer;
        private FigureMotion _onsiteShooterMotion;
        private GameObject _parkedBasketball;
        private LineRenderer _onsiteAim,_onsiteTrail;
        private string _onsiteSceneKey;
        private GameSession _onsiteSceneSession;
        private const float BasketballCameraShoulder = .72f, BasketballCameraHeight = 2f, BasketballCameraDistance = 6.5f;
        private float _basketballViewYaw, _basketballViewPitch;
        private Vector2 _basketballStartingView;
        public RenderTexture OnsiteTexture=>_onsiteTexture;
        public string OnsitePhotoPath(string file)=>Path.Combine(Application.persistentDataPath,"Photos",Path.GetFileName(file));
        public void HideOnsiteScene()
        {
            if (_onsiteScene != null) _onsiteScene.SetActive(false);
            _footballPenaltyView?.Close();
            _footballPenaltyView = null;
        }

        public void TurnOnsiteBasketballView(float yaw, float pitch)
        {
            _basketballViewYaw = Mathf.Repeat(_basketballViewYaw + yaw, 360f);
            _basketballViewPitch = Mathf.Clamp(_basketballViewPitch + pitch, -55f, 55f);
        }

        private void InitializeOnsiteBasketballView(OnsitePlayState shot)
        {
            var rim = new Vector2((float)shot.TargetX, (float)shot.TargetZ);
            float rimDistance = rim.magnitude;
            float shoulder = Mathf.Asin(Mathf.Clamp01(BasketballCameraShoulder / rimDistance));
            float yaw = (Mathf.Atan2(rim.x, rim.y) - shoulder) * Mathf.Rad2Deg;
            float distance = rimDistance * Mathf.Cos(shoulder) + BasketballCameraDistance;
            float pitch = -Mathf.Atan2((float)OnsitePlayState.BasketballRimHeight - BasketballCameraHeight, distance) * Mathf.Rad2Deg;
            _basketballStartingView = new Vector2(yaw, pitch);
            ResetOnsiteBasketballView();
        }

        public void ResetOnsiteBasketballView()
        {
            _basketballViewYaw = _basketballStartingView.x;
            _basketballViewPitch = _basketballStartingView.y;
        }

        public bool MoveOnsiteBasketball(Vector2 movement)
        {
            var step = Quaternion.Euler(0, _basketballViewYaw, 0) * new Vector3(movement.x, 0, movement.y);
            return Session.MoveOnsiteBasketball(step.x, step.z);
        }

        private (Vector3 Position, Quaternion Rotation) BasketballCameraPose(OnsitePlayState shot)
        {
            var player = new Vector3((float)shot.BasketballPlayerX, BasketballCameraHeight, (float)shot.BasketballOriginZ);
            var shoulder = new Vector3(BasketballCameraShoulder, 0, -BasketballCameraDistance);
            var position = player + Quaternion.Euler(0, _basketballViewYaw, 0) * shoulder;
            return (position, Quaternion.Euler(_basketballViewPitch, _basketballViewYaw, 0));
        }

        public void AimOnsiteBasketballFromView(OnsitePlayState shot)
        {
            var (position, rotation) = BasketballCameraPose(shot);
            var forward = rotation * Vector3.forward;
            float angle = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            float heightOffset = 0;
            if (forward.z > .05f)
            {
                // Translate the center ray from the shoulder camera to the ball's release point.
                float depth = (float)OnsitePlayState.BasketballRimDepth - position.z;
                var target = position + forward * (depth / forward.z);
                angle = Mathf.Atan2(target.x - (float)shot.BasketballPlayerX, (float)shot.TargetZ) * Mathf.Rad2Deg;
                heightOffset = target.y - (float)OnsitePlayState.BasketballRimHeight;
            }
            Session.AimOnsiteBasketball(angle, heightOffset);
        }

        private void OnDestroy()
        {
            _lighting?.ReleaseSeasonAtlas();
            _steamAchievements.Shutdown();
            ReleaseFiveAside();
            HideOnsiteScene();
            if (_onsiteScene != null) Kill.It(_onsiteScene);
            if (_onsiteTexture != null) { _onsiteTexture.Release(); Kill.It(_onsiteTexture); }
        }

        private void EnsureOnsiteTexture()
        {
            if (_onsiteTexture != null) return;
            _onsiteTexture = new RenderTexture(1600, 900, 24);
            _onsiteTexture.Create();
        }

        public void AimFootballPenalty(Vector2 viewport)
        {
            if (_footballPenaltyView != null && _footballPenaltyView.TryAim(viewport, out float x))
                Session.AimFootballPenalty(x);
        }

        private void RenderFootballPenalty(OnsitePlayState shot)
        {
            if (_footballPenaltyView == null)
            {
                if (World == null || Cam == null
                    || !World.Places.TryGetValue(CityLifeCatalog.PenaltyVenueId, out var venue)) return;
                EnsureOnsiteTexture();
                _footballPenaltyView = new FootballPenaltyView(venue, Session, Cam, _onsiteTexture);
            }
            _footballPenaltyView.Render(shot, Session.ManualAttemptsLeft > 0, Cam.backgroundColor);
        }
        private void OnsiteLayer(Transform t){t.gameObject.layer=28;foreach(Transform child in t)OnsiteLayer(child);}
        public void RenderOnsiteScene()
        {
            var s=Session?.CurrentOnsite;if(s==null)return;
            if (s.IsFootballPenalty) { RenderFootballPenalty(s); return; }
            string key = $"{s.ActivityId}:{s.Number}:{(s.Number == 76 ? s.Subject : 0)}";
            if (_onsiteScene == null || key != _onsiteSceneKey || _onsiteSceneSession != Session)
            {
                if(_onsiteScene!=null){_onsiteScene.SetActive(false);Kill.It(_onsiteScene);}_onsiteSceneKey=key;_onsiteBall=_onsiteTarget=_onsiteDefender=_onsiteCup=_onsitePlayer=null;_onsiteAim=_onsiteTrail=null;
                _onsiteSceneSession = Session;
                _onsiteShooterMotion = null;
                _parkedBasketball = null;
                _onsiteScene=new GameObject("OnsitePlayableScene");_onsiteScene.transform.position=new Vector3(6000,0,6000);var root=_onsiteScene.transform;
                EnsureOnsiteTexture();
                _onsiteCamera=new GameObject("OnsiteSceneCamera").AddComponent<Camera>();_onsiteCamera.transform.SetParent(root,false);_onsiteCamera.targetTexture=_onsiteTexture;
                _onsiteCamera.cullingMask=1<<28;_onsiteCamera.nearClipPlane=.05f;_onsiteCamera.farClipPlane=600;_onsiteCamera.clearFlags=CameraClearFlags.SolidColor;_onsiteCamera.backgroundColor=new Color(.18f,.28f,.32f);
                _onsiteCamera.enabled=false;
                var light=new GameObject("OnsiteKeyLight").AddComponent<Light>();light.transform.SetParent(root,false);light.type=LightType.Directional;light.intensity=1.2f;light.cullingMask=1<<28;light.transform.localRotation=Quaternion.Euler(55,-35,0);
                var wood=Mats.Lit(ArtDirection.Wood);var cream=Mats.Lit(ArtDirection.Cream);var sage=Mats.Lit(ArtDirection.Sage);var ink=Mats.Lit(ArtDirection.Ink);
                if(s.Number<=53)
                {
                    Prims.Box(root,"BarFloor",new Vector3(0,-.1f,1),new Vector3(14,.2f,10),wood);
                    Prims.Box(root,"BackWall",new Vector3(0,2.2f,5),new Vector3(14,4.4f,.3f),ink);
                    Prims.Box(root,"Counter",new Vector3(0,.65f,1),new Vector3(8,1.3f,1.6f),sage);
                    for(int i=0;i<9;i++)Prims.Shape(PrimitiveType.Cylinder,root,"IngredientBottle"+i,new Vector3(-3+i*.75f,1.75f,3.9f),new Vector3(.23f,.35f,.23f),i%3==0?cream:i%3==1?sage:wood);
                    _onsiteCup=Prims.Shape(PrimitiveType.Cylinder,root,"ActualDrink",new Vector3(0,1.5f,.8f),new Vector3(.45f,.25f,.45f),Mats.Lit(new Color(.6f,.3f,.35f))).transform;
                    var a = Session.RunningCityActivity;
                    Prims.SignText(root, Session.City.GetPlace(a.VenueId).Name, new Vector3(0,3.5f,4.7f), 7, .5f, ArtDirection.Cream);
                    for(int i=0;i<a.Participants.Length;i++)
                    {
                        var p = a.Participants[i];
                        var person = Session.CityPerson(p.PersonId);
                        var figure = Prims.FigureForPerson(root, person?.Name,
                            CrowdView.PersonClothing(p.PersonId), ArtDirection.Cream, 1, p.PersonId,
                            recruitAppearance: person?.RecruitAppearance ?? 0);
                        CityNpcClothing.Apply(figure, Session, p.PersonId);
                        figure.transform.localPosition=new Vector3(-2.5f+i*2.5f,0,2.5f);figure.GetComponent<FigureMotion>().LocomotionEnabled=false;
                        Prims.SignText(root,Session.CityPerson(p.PersonId)?.Name,new Vector3(-2.5f+i*2.5f,2.1f,2.5f),2.4f,.3f,ArtDirection.Cream);
                    }
                    _onsiteCamera.orthographic=true;_onsiteCamera.orthographicSize=4.4f;_onsiteCamera.transform.localPosition=new Vector3(6,7,-8);_onsiteCamera.transform.LookAt(root.TransformPoint(new Vector3(0,1.2f,1.5f)));
                }
                else if(s.Number<=56)
                {
                    var venue = World.Places[Session.RunningCityActivity.VenueId];
                    var court = (venue.VenueInterior ?? venue.Root).transform;
                    var rim = LeisureGrounds.HoopCenter((float)venue.Place.Depth);
                    var floor = new Vector3(0, .14f, rim.z - (float)OnsitePlayState.BasketballRimDepth);
                    root.SetPositionAndRotation(court.TransformPoint(floor), court.rotation);
                    root.localScale = new Vector3(1, (rim.y - floor.y) / (float)OnsitePlayState.BasketballRimHeight, 1);
                    _parkedBasketball = court.Find("Basketball")?.gameObject;
                    _onsiteBall = Prims.Shape(PrimitiveType.Sphere, root, "LiveBasketball", Vector3.zero,
                        Vector3.one * .42f, Mats.Lit(ArtDirection.Hex("F66A1B"))).transform;
                    LeisureGrounds.BallSeams(_onsiteBall, Mats.Lit(ArtDirection.Hex("493D34")));
                    light.enabled = false;
                    _onsiteCamera.cullingMask = (Cam.cullingMask | (1 << 28)) & ~(1 << ShopBeacon.StreetPropertyEffectLayer) & ~(1 << 5);
                    _onsiteCamera.clearFlags = Cam.clearFlags;
                    _onsiteCamera.farClipPlane = 240;
                    string opponentId = Session.RunningCityActivity.Participants.FirstOrDefault()?.PersonId;
                    var opponentPerson = Session.CityPerson(opponentId);
                    string opponentName = opponentPerson?.Name ?? "同行者";
                    var opponent = Prims.FigureForPerson(root, opponentName, opponentId == null ? ArtDirection.Sage : CrowdView.PersonClothing(opponentId),
                        ArtDirection.Cream, 1, opponentId, recruitAppearance: opponentPerson?.RecruitAppearance ?? 0);
                    if (opponentId != null) CityNpcClothing.Apply(opponent, Session, opponentId);
                    _onsiteDefender = opponent.transform;
                    opponent.GetComponent<FigureMotion>().LocomotionEnabled = false;
                    Prims.SignText(_onsiteDefender, opponentName, new Vector3(0, 2.2f, 0), 2.6f, .26f, ArtDirection.Cream);
                    _onsitePlayer=Prims.Figure(root,"PlayerShooting",ArtDirection.Clay,ArtDirection.Cream,1,FigureAppearance.Player).transform;
                    Prims.Dress(_onsitePlayer.gameObject, Session.EquippedOutfit);
                    _onsiteShooterMotion = _onsitePlayer.GetComponent<FigureMotion>();
                    _onsiteShooterMotion.LocomotionEnabled = true;
                    _onsiteShooterMotion.PresentationAnimation = true;
                    _onsiteCamera.orthographic = false;
                    _onsiteCamera.fieldOfView = 58;
                    _onsiteCamera.backgroundColor = ArtDirection.Hex("ADC9D1");
                    light.transform.localRotation = Quaternion.Euler(43, -32, 0);
                    InitializeOnsiteBasketballView(s);
                }
                else if(s.Number<=58)
                {
                    BuildGolfRange(root, cream);
                    light.intensity = .35f;
                }
                else
                {
                    Prims.Box(root,"ExhibitionPlinth",new Vector3(0,-.13f,0),new Vector3(2,.2f,2),wood);
                    ExpoProductVisual.Build(root,GameSession.OnsitePhotoSubjects[s.Subject]);
                    Prims.Box(root,"ExhibitBackdrop",new Vector3(0,1.5f,2),new Vector3(10,5,.1f),sage);
                    _onsiteCamera.orthographic=false;_onsiteCamera.fieldOfView=42;
                }
                if(s.Number is >= 57 and <= 58)
                {
                    LineRenderer Line(string name,Color color,float width){var go=new GameObject(name);go.transform.SetParent(root,false);var line=go.AddComponent<LineRenderer>();line.useWorldSpace=false;line.startWidth=line.endWidth=width;line.material=Mats.Unlit(color);return line;}
                    _onsiteAim=Line("AimDirection",ArtDirection.Cream,.3f);
                    _onsiteTrail=Line("BallFlightTrail",ArtDirection.Brass,.35f);
                }
                OnsiteLayer(root);
            }
            _onsiteScene.SetActive(true);var t=_onsiteScene.transform;
            bool basketball = s.IsBasketball;
            float origin = basketball ? (float)s.BasketballOriginZ : 0;
            float playerX = basketball ? (float)s.BasketballPlayerX : 0;
            if (basketball)
            {
                var (position, rotation) = BasketballCameraPose(s);
                _onsiteCamera.transform.localPosition = position;
                _onsiteCamera.transform.localRotation = rotation;
            }
            if(_onsiteBall!=null)_onsiteBall.localPosition=new Vector3(playerX+(float)s.BallX,(float)s.BallY,(float)s.BallZ+origin);
            if (_onsiteDefender != null)
            {
                bool showDefense = s.Number == 56 || s.Number == 54 && s.BasketballDrill;
                _onsiteDefender.gameObject.SetActive(showDefense);
                _onsiteDefender.localPosition = new Vector3((float)s.DefenderX, 0, 4.5f);
            }
            if(_onsiteTarget!=null)_onsiteTarget.localPosition=new Vector3((float)s.TargetX,0,(float)s.TargetZ);
            if(_onsiteCup!=null)
            {_onsiteCup.localPosition=new Vector3(0,s.Pending is "sip" or "taste"?1.9f:1.5f,.8f);_onsiteCup.localRotation=Quaternion.Euler(s.Pending is "sip" or "taste"?-25:0,0,0);}
            if(_onsitePlayer!=null)
            {
                _onsitePlayer.localPosition=new Vector3(-.55f,0,origin-.2f);
                if (_onsiteShooterMotion != null)
                {
                    float release = s.Phase == "flight" && !s.BasketballDrill ? Mathf.Clamp01(1 - (float)s.Flight / .32f) : 0;
                    float step = s.BasketballDrill ? (float)s.BallZ : 0;
                    var rotation = Quaternion.Euler(0, s.BasketballDrill ? 0 : (float)s.Angle, 0);
                    _onsitePlayer.localPosition = new Vector3(playerX, .22f * release, origin + step)
                        + rotation * new Vector3(-.38f, 0, -.2f);
                    _onsitePlayer.localRotation = rotation;
                    var reach = s.BasketballDrill ? _onsiteBall.localPosition : new Vector3(playerX, 1.5f + .45f * release, origin + .16f);
                    float reachWeight = s.Phase == "flight" && !s.BasketballDrill ? release : s.Phase == "result" ? 0 : 1;
                    _onsiteShooterMotion.SetReachPose(t.TransformPoint(reach), reachWeight, s.BasketballDrill ? .22f : 0, false);
                }
            }
            if (_onsiteAim != null && _onsiteTrail != null)
            {
                float power = s.Phase == "charging" ? (float)s.Power : .65f;
                float range = new[] { 100f, 180, 55 }[s.Mode] * power * power;
                bool showAim = s.Phase != "flight";
                _onsiteAim.positionCount = showAim ? 2 : 0;
                if (showAim)
                {
                    float yaw = (float)s.Angle * Mathf.Deg2Rad;
                    _onsiteAim.SetPosition(0, new Vector3(playerX, .08f, origin));
                    _onsiteAim.SetPosition(1, new Vector3(playerX + Mathf.Sin(yaw) * range + (float)s.Wind, .08f, origin + Mathf.Cos(yaw) * range));
                }
                _onsiteTrail.positionCount = s.Phase is ("flight" or "result") ? 32 : 0;
                double progress = s.Phase == "flight" ? Math.Min(1, s.Flight / 2.6) : 1;
                for (int i = 0; i < _onsiteTrail.positionCount; i++)
                {
                    double f = progress * i / 31;
                    float y = .2f + Mathf.Sin(Mathf.PI * (float)f) * Mathf.Max(3, (float)s.Distance * .2f);
                    _onsiteTrail.SetPosition(i, new Vector3((float)(s.LandingX * f), y, (float)(s.LandingZ * f)));
                }
            }
            if(s.Number==76)
            {
                float yaw=(float)s.PhotoYaw*Mathf.Deg2Rad,pitch=(float)s.PhotoPitch*Mathf.Deg2Rad,d=(float)s.PhotoDistance;
                _onsiteCamera.transform.localPosition=new Vector3(Mathf.Sin(yaw)*Mathf.Cos(pitch)*d,.6f+Mathf.Sin(pitch)*d,-Mathf.Cos(yaw)*Mathf.Cos(pitch)*d);
                _onsiteCamera.transform.LookAt(t.TransformPoint(new Vector3((float)s.PhotoOffset,.6f,0)));
                _onsiteCamera.backgroundColor=Color.Lerp(new Color(.06f,.07f,.08f),new Color(.5f,.6f,.65f),(float)s.Exposure/2);
                t.Find("OnsiteKeyLight").GetComponent<Light>().intensity=.5f+(float)s.Exposure*.8f;
            }
            if (s.Number is 57 or 58) FrameGolfShot(t, s);
            bool hideLooseBall = _parkedBasketball != null && _parkedBasketball.activeSelf;
            if (hideLooseBall) _parkedBasketball.SetActive(false);
            try { _onsiteCamera.Render(); }
            finally { if (hideLooseBall) _parkedBasketball.SetActive(true); }
        }

        public bool CaptureOnsitePhoto()
        {
            if(Session?.CurrentOnsite?.Number!=76)return false;
            string file="photo-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,6)+".png";
            Texture2D frame=null;var previous=RenderTexture.active;
            try
            {
                RenderOnsiteScene();RenderTexture.active=_onsiteTexture;frame=new Texture2D(_onsiteTexture.width,_onsiteTexture.height,TextureFormat.RGB24,false);
                frame.ReadPixels(new Rect(0,0,frame.width,frame.height),0,0);frame.Apply();string path=OnsitePhotoPath(file);Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllBytes(path,frame.EncodeToPNG());
                if(Session.RecordOnsitePhoto(file,frame.width,frame.height))
                {
                    SoundFx.Play(Sfx.CameraShutter);
                    return true;
                }
                File.Delete(path);return false;
            }
            catch(Exception ex){Debug.LogWarning("Photo capture failed: "+ex.Message);return false;}
            finally {RenderTexture.active=previous;if(frame!=null)Kill.It(frame);}
        }
    }
}
