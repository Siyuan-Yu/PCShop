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
            for (int i = -1; i <= 1; i++)
            {
                Prims.Box(root, "TeeMat", new Vector3(i * 4.1f, .04f, -.9f), new Vector3(3.2f, .09f, 3.4f), stripe);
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
            _onsiteTarget = new GameObject("GolfTarget").transform;
            _onsiteTarget.SetParent(root, false);
            Prims.Shape(PrimitiveType.Cylinder, _onsiteTarget, "TargetCircle", new Vector3(0, .03f, 0), new Vector3(16, .04f, 16),
                DistrictFinishes.Tile("venueFairway", new Vector2(3, 3), new Color(.80f, .94f, .65f)));
            Prims.Box(_onsiteTarget, "FlagPole", new Vector3(0, 2, 0), new Vector3(.2f, 4, .2f), white);
            Prims.Box(_onsiteTarget, "Flag", new Vector3(1, 3.5f, 0), new Vector3(2, 1, .1f), Mats.Lit(ArtDirection.Clay));
            _onsiteBall = Prims.Shape(PrimitiveType.Sphere, root, "LiveGolfBall", Vector3.zero, Vector3.one * .15f, white).transform;
            var player = Prims.Figure(root, "PlayerGolfing", ArtDirection.Clay, ArtDirection.Cream, 1, FigureAppearance.Player);
            Prims.Dress(player, Session.EquippedOutfit);
            _onsitePlayer = player.transform;
            player.GetComponent<FigureMotion>().LocomotionEnabled = false;
            var shaft = Prims.Box(_onsitePlayer, "GolfClub", new Vector3(.34f, .58f, .26f), new Vector3(.03f, 1.05f, .03f), steel);
            shaft.transform.localRotation = Quaternion.Euler(-18, 0, 16);
            Prims.Box(_onsitePlayer, "ClubHead", new Vector3(.48f, .10f, .44f), new Vector3(.19f, .08f, .10f), steel);
            _onsiteCamera.orthographic = false;
            _onsiteCamera.fieldOfView = 51;
            _onsiteCamera.backgroundColor = new Color(.72f, .79f, .80f);
        }

        private void FrameGolfShot(Transform root, OnsitePlayState shot)
        {
            if (shot.Phase is "ready" or "charging") _onsiteBall.localPosition = new Vector3(0, .16f, .24f);
            Vector3 eye = new Vector3(2.8f, 3.3f, -6.6f);
            Vector3 look = new Vector3(-.2f, 1.1f, 19);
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
