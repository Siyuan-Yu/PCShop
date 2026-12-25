using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;

namespace PCShopSell.Game
{
    public sealed partial class GameController
    {
        internal RenderTexture PhotographSportVenue(Place place, bool ring)
        {
            if (place == null || World == null || Cam == null || !World.Places.TryGetValue(place.Id, out var venue) || venue == null) return null;
            // 烘焙地图的场地可能尚未加载，Unity 已销毁的对象也要走无预览的票面。
            var room = venue.VenueInterior != null ? venue.VenueInterior : venue.Root;
            if (room == null) return null;
            var ground = room.transform;
            var stall = ring && venue.Root != null ? venue.Root.transform.Find("RingTossStall") : null;
            var capture = new GameObject("VenueOverviewCamera").AddComponent<Camera>();
            var frame = RenderTexture.GetTemporary(1600, 900, 24);
            RingTossStage ringPreview = null;
            try
            {
                capture.CopyFrom(Cam);
                capture.enabled = false;
                capture.targetTexture = frame;
                capture.aspect = 16f / 9;
                capture.cullingMask &= ~((1 << 5) | (1 << ShopBeacon.StreetPropertyEffectLayer));
                if (stall != null)
                {
                    capture.orthographic = false;
                    ringPreview = new RingTossStage(stall, capture, null, null);
                    ringPreview.Frame(0, 0, 0, false);
                }
                else
                {
                    var middle = ground.TransformPoint(new Vector3(0, .6f, (float)place.Depth * .5f));
                    var angle = ground.rotation * Quaternion.Euler(40, 24, 0);
                    capture.orthographic = true;
                    capture.orthographicSize = Mathf.Max(8.8f, (float)place.Depth * .53f);
                    capture.transform.SetPositionAndRotation(middle - angle * Vector3.forward * 60, angle);
                }
                capture.Render();
                return frame;
            }
            catch
            {
                RenderTexture.ReleaseTemporary(frame);
                throw;
            }
            finally
            {
                capture.targetTexture = null;
                ringPreview?.Dispose();
                Kill.It(capture.gameObject);
            }
        }

        private Transform _rangeFriend;
        private Transform _rangePennant;
        private Transform _rangeClub;
        private FigureMotion _golfer;
        private bool _friendFollowingShot;

        private void BuildGolfRange(Transform root, Material white)
        {
            var turf = DistrictFinishes.Tile("venueFairway", new Vector2(12, 25), new Color(.69f, .76f, .64f));
            var stripe = DistrictFinishes.Tile("venueFairway", new Vector2(10, 1.6f), new Color(.64f, .72f, .59f));
            var steel = Mats.Lit(ArtDirection.Hex("768478"));
            var sign = Mats.Lit(ArtDirection.Hex("385346"));
            Prims.Box(root, "GolfDrivingRange", new Vector3(0, -.15f, 95), new Vector3(110, .3f, 220), turf);
            for (int i = 0; i < 10; i++)
                Prims.Box(root, "MownStrip", new Vector3(0, .003f, 2 + i * 21), new Vector3(106, .012f, 10.5f), stripe);
            for (int z = 20; z <= 180; z += 20)
                Prims.Box(root, "DistanceLine", new Vector3(0, .02f, z), new Vector3(80, .03f, .12f), white);
            for (int i = 1; i <= 3; i++)
            {
                var center = new Vector3(-8 - i * 2, .84f, i * 50);
                Prims.Box(root, "DistanceBoard", center, new Vector3(3.4f, 1.65f, .16f), sign);
                Prims.SignText(root, (i * 50) + " m", center + new Vector3(0, .03f, -.12f), 2.8f, .69f, ArtDirection.Cream);
            }
            var mat = DistrictFinishes.Tile("venueFairway", new Vector2(2,2), new Color(.43f,.64f,.54f));
            for (int i = -1; i <= 1; i++)
            {
                var bay = Vector3.right * (i * 4.1f);
                Prims.Box(root, "TeeMat", bay + new Vector3(0,.04f,-.9f), new Vector3(3.2f,.09f,3.4f),mat);
                Prims.Box(root,"MatTrim",bay + new Vector3(0,.092f,.68f),new Vector3(3.05f,.01f,.046f),white);
                Prims.Box(root,"BallTray",bay + new Vector3(1.27f,.126f,-.12f),new Vector3(.48f,.088f,.85f),sign);
                for (int j=0; j<8; j++)
                    Prims.Shape(PrimitiveType.Sphere,root,"RangeBall",bay+new Vector3(1.17f+.19f*(j%2),.24f,-.39f+.18f*(j/2)),Vector3.one*.14f,white);
                Prims.Box(root, "BayDivider", new Vector3(i * 4.1f - 1.75f, .48f, -1), new Vector3(.07f, .89f, 2.9f), steel);
            }
            foreach (int side in new[] { -1, 1 })
            {
                for (int i = 0; i < 12; i++)
                    PaintedWoodland.Plant(root, new Vector3(side * (48 + i % 3 * 2.4f), 0, 5 + i * 16),
                        9 + i % 5, 0, 90 + i * 3 + side, true, 2);
                for (int i = 0; i <= 4; i++)
                    Prims.Box(root, "SafetyPost", new Vector3(side * 40, 4, 5 + 42 * i), new Vector3(.13f, 8, .13f), steel);
                Prims.Box(root, "SafetyCable", new Vector3(side * 40, 8, 89), new Vector3(.06f, .06f, 168), steel);
                var sand = Prims.Shape(PrimitiveType.Cylinder, root, "Bunker", new Vector3(side * 13, .028f, 75 + side * 13),
                    new Vector3(14, .045f, 7), DistrictFinishes.Tile("venueSand", Vector2.one));
                sand.transform.localRotation = Quaternion.Euler(0, 22 * side, 0);
            }
            for (int i=0; i<15; i++)
                PaintedWoodland.Plant(root,new Vector3(7*i-49,0,198-i%4),10+i*7%6,0,163+i,true,2);
            _onsiteTarget = new GameObject("GolfTarget").transform;
            _onsiteTarget.SetParent(root, false);
            Prims.Shape(PrimitiveType.Cylinder, _onsiteTarget, "TargetCircle", new Vector3(0, .03f, 0), new Vector3(16, .04f, 16),
                DistrictFinishes.Tile("venueFairway", new Vector2(3, 3), new Color(.80f, .94f, .65f)));
            Prims.Box(_onsiteTarget, "FlagPole", new Vector3(0, 2, 0), new Vector3(.2f, 4, .2f), white);
            _rangePennant = new GameObject("Windsock").transform;
            _rangePennant.SetParent(_onsiteTarget,false);
            _rangePennant.localPosition = new Vector3(0,3.5f,0);
            Prims.Box(_rangePennant,"Flag",Vector3.right,new Vector3(2,1,.1f),Mats.Lit(ArtDirection.Clay));
            Prims.Box(_rangePennant,"Hem",new Vector3(1.76f,0,0),new Vector3(.13f,.99f,.115f),white);
            _rangeFriend=null;
            _friendFollowingShot=false;
            if (Session.RunningCityActivity is CityActivity outing)
                foreach (var participant in outing.Participants)
                {
                    if (participant.Phase!=CityParticipantPhase.Participating ||
                        Session.CityPerson(participant.PersonId) is not { } resident) continue;
                    var friend=CrowdView.CityPersonFigure(root,resident.Name,participant.PersonId,resident.RecruitAppearance);
                    _rangeFriend=friend.transform;
                    _rangeFriend.localPosition=new Vector3(4.3f,.09f,.28f);
                    _rangeFriend.localRotation=Quaternion.Euler(0,-108,0);
                    friend.GetComponent<FigureMotion>().LocomotionEnabled=false;
                    break;
                }
            _onsiteBall = Prims.Shape(PrimitiveType.Sphere, root, "LiveGolfBall", Vector3.zero, Vector3.one * .15f, white).transform;
            var player = Prims.Figure(root, "PlayerGolfing", ArtDirection.Clay, ArtDirection.Cream, 1, FigureAppearance.Player);
            Prims.Dress(player, Session.EquippedOutfit);
            _onsitePlayer = player.transform;
            _golfer = player.GetComponent<FigureMotion>();
            _golfer.LocomotionEnabled = false;
            _rangeClub = new GameObject("GolfGrip").transform;
            _rangeClub.SetParent(root,false);
            Prims.Box(_rangeClub,"GolfClub",Vector3.down*.425f,new Vector3(.029f,.85f,.029f),steel);
            Prims.Box(_rangeClub,"Handle",Vector3.zero,new Vector3(.046f,.26f,.046f),sign);
            Prims.Box(_rangeClub,"ClubHead",new Vector3(0,-.85f,0),new Vector3(.19f,.085f,.10f),steel);
            _onsiteCamera.orthographic = false;
            _onsiteCamera.fieldOfView = 51;
            _onsiteCamera.backgroundColor = new Color(.72f, .79f, .80f);
        }

        private void PoseGolfer(Transform root, OnsitePlayState shot)
        {
            // Match the backswing to the live meter, then follow through as the ball leaves.
            float swing = shot.Phase == "charging" ? (float)shot.Power : 0;
            if (shot.Phase == "flight")
            {
                float time = (float)shot.Flight;
                swing = Mathf.SmoothStep((float)shot.Power,0,time/.065f)
                    - Mathf.SmoothStep(0,1,(time-.065f)/.25f) * Mathf.SmoothStep(1,0,(time-.56f)/.5f);
            }
            var turn = Quaternion.Euler(0,(float)shot.Angle,0);
            var tee = new Vector3(0,.16f,.24f);
            _onsitePlayer.localPosition = tee + turn * new Vector3(-.68f,-.07f,0);
            _onsitePlayer.localRotation = turn * Quaternion.Euler(0,90+40*swing,0);
            var grip = tee + turn * new Vector3(-.25f,.8f+.29f*swing*swing,-.12f-.34f*swing);
            _rangeClub.localPosition = grip;
            _rangeClub.localRotation = turn * Quaternion.Euler(112*swing,0,17);
            _golfer.SetTwoHandReach(root.TransformPoint(grip),1,.24f,.038f);
        }

        internal Vector2 GolfFlagPoint() => _onsiteCamera.WorldToViewportPoint(_rangePennant.position);

        internal (Vector2 ball, Vector2 flag) GolfLandingPoints()
            => (_onsiteCamera.WorldToViewportPoint(_onsiteBall.position),
                _onsiteCamera.WorldToViewportPoint(_onsiteTarget.position));

        private void FrameGolfShot(Transform root, OnsitePlayState shot)
        {
            PoseGolfer(root,shot);
            if (_rangePennant!=null)
            {
                float wind=(float)GameSession.GolfPracticeTarget(shot.Round).wind;
                float flutter=Time.unscaledTime*(3+Mathf.Abs(wind));
                _rangePennant.localRotation=Quaternion.Euler(0,(wind<0?180:0)+12*Mathf.Sin(flutter),-6+4*Mathf.Cos(flutter*1.7f));
            }
            if (_rangeFriend!=null)
            {
                bool watch=shot.Phase is "flight" or "result";
                float follow = shot.Phase == "flight" ? Mathf.Clamp01((float)shot.Flight/.38f) : watch ? 1 : 0;
                _rangeFriend.localRotation = Quaternion.Euler(0, Mathf.SmoothStep(-108,-12,follow), 0);
                if (watch && !_friendFollowingShot) _rangeFriend.GetComponent<FigureMotion>().PlayInteraction(FigureInteraction.Look);
                _friendFollowingShot=watch;
            }
            if (shot.Phase is "ready" or "charging") _onsiteBall.localPosition = new Vector3(0, .16f, .24f);
            // Leave the lower strip free for the power meter, including the club at address.
            Vector3 eye = new Vector3(2.8f, 3.3f, -7.35f);
            Vector3 look = new Vector3(-.2f, -.68f, 19);
            if (shot.Phase is "flight" or "result")
            {
                // Frame both the flag and the actual landing point, including a very short shot.
                var landing = new Vector3((float)shot.LandingX, 0, (float)shot.LandingZ);
                var center = Vector3.Lerp(landing, _onsiteTarget.localPosition, .5f);
                float scale = Mathf.Max(1, Vector3.Distance(landing, _onsiteTarget.localPosition) / 42f);
                float blend = shot.Phase == "result" ? 1 : Mathf.SmoothStep(0, 1, ((float)shot.Flight - .65f) / 1.2f);
                eye = Vector3.Lerp(eye, center + new Vector3(19, 30, -26) * scale, blend);
                look = Vector3.Lerp(look, center, blend);
            }
            _onsiteCamera.transform.localPosition = eye;
            _onsiteCamera.transform.LookAt(root.TransformPoint(look));
        }
    }
}
