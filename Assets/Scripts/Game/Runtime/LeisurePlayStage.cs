using System.Collections.Generic;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace PCShopSell.Game.Runtime
{
    // An isolated close-up of the same fittings and figures used in the venue.
    internal sealed class LeisurePlayStage
    {
        internal const float Aspect = 1000f / 740f;
        private static readonly Color[] PachinkoColors =
        {
            ArtDirection.Hex("DB976F"), ArtDirection.Hex("E7E8EA"),
            ArtDirection.Hex("E7C05D"), ArtDirection.Hex("C8A5EB")
        };

        public static Color PachinkoBeadColor(int tier) => PachinkoColors[tier];

        private const int Layer = 28;
        private readonly Transform root;
        private readonly Camera camera;
        private readonly Transform nozzle;
        private readonly Transform[] bars;
        private readonly List<MeshRenderer> balls = new();
        private readonly Vector3[] seats;
        private readonly Material[] beadMaterials;
        private double renderedBoardTime = double.NaN, renderedAim = double.NaN;
        internal RenderTexture Texture { get; }

        internal LeisurePlayStage(Place place, LeisurePlay play, string outfit)
        {
            root = new GameObject("休闲玩法特写").transform;
            root.position = new Vector3(7050, 0, 7000);
            var pin = play.Pachinko;
            if (pin != null)
            {
                LeisureRoomArt.BuildMachineStage(root, place, pin);
                var metal = VenueMesh.Finish("steel", "C9BAA3");
                nozzle = Rod("发射口", metal);
                bars = new Transform[pin.Board.BarCount];
                for (int i = 0; i < bars.Length; i++) bars[i] = Rod("活动导板", metal);
                beadMaterials = new Material[GameSession.PachinkoTiers.Length];
                for (int i = 0; i < beadMaterials.Length; i++)
                    beadMaterials[i] = Mats.Lit(PachinkoBeadColor(i), .42f, .16f);
            }
            else
            {
                seats = ArrangeSeats(play.Poker.Players.Length);
                LeisureRoomArt.BuildCardStage(root, place, play.Poker, outfit, seats);
            }
            var key = new GameObject("特写补光").AddComponent<Light>();
            key.transform.SetParent(root, false);
            key.transform.localRotation = Quaternion.Euler(44,22,0);
            key.type = LightType.Directional;
            key.color = new Color(1,.96f,.90f);
            key.intensity = .85f;
            foreach (var child in root.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = Layer;
            foreach (var light in root.GetComponentsInChildren<Light>()) light.cullingMask = 1 << Layer;
            camera = new GameObject("特写相机").AddComponent<Camera>();
            camera.enabled = false;
            camera.transform.SetParent(root, false);
            camera.orthographic = true;
            camera.orthographicSize = pin != null ? 1.29f : 2.55f;
            camera.transform.localRotation = Quaternion.Euler(pin != null ? 7 : 49, pin != null ? 6 : 0, 0);
            Vector3 target = pin != null ? new Vector3((pin.Machine-1)*2.6f, 1.72f, 6.42f) : Vector3.up * .85f;
            camera.transform.localPosition = target - camera.transform.forward * 12;
            camera.nearClipPlane = pin != null ? 10.9f : .05f;
            camera.farClipPlane = 22;
            camera.cullingMask = 1 << Layer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = ArtDirection.Wood;
            Texture = new RenderTexture(1000,740,24) { name="休闲玩法画面", antiAliasing=1 };
            Texture.Create();
            camera.targetTexture = Texture;
            camera.aspect = Aspect;
            if (pin == null) RenderCardRoom(key);
        }

        // The cellar is lit independently of the street. Take its still once; the live
        // stacks, cards and actions are drawn above it throughout this table visit.
        private void RenderCardRoom(Light roomKey)
        {
            var exteriorLights = new List<Light>();
            var previousMode = RenderSettings.ambientMode;
            var previousLight = RenderSettings.ambientLight;
            var previousProbe = RenderSettings.ambientProbe;
            bool previousFog = RenderSettings.fog;
            try
            {
                foreach (var light in Object.FindObjectsOfType<Light>())
                    if (light != roomKey && light.type == LightType.Directional && light.enabled)
                    {
                        exteriorLights.Add(light);
                        light.enabled = false;
                    }
                RenderSettings.fog = false;
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(.68f,.65f,.61f);
                camera.Render();
            }
            finally
            {
                RenderSettings.ambientMode = previousMode;
                RenderSettings.ambientLight = previousLight;
                RenderSettings.ambientProbe = previousProbe;
                RenderSettings.fog = previousFog;
                foreach (var light in exteriorLights) light.enabled = true;
            }
            root.gameObject.SetActive(false);
        }

        private Transform Rod(string name, Material material) =>
            Prims.Shape(PrimitiveType.Cube, root, name, Vector3.zero, Vector3.one, material).transform;

        internal static Vector3 BoardPoint(int machine, double x, double y) =>
            new Vector3((machine-1)*2.6f + ((float)x-.5f)*1.77f, 1.77f + (.5f-(float)y)*1.35f, 6.285f);

        internal Vector2 Project(Vector3 local) => camera.WorldToViewportPoint(root.TransformPoint(local));

        internal static Vector3 FaceTable(Vector3 seat) => Mathf.Abs(seat.z) > 1
            ? Vector3.back * Mathf.Sign(seat.z) : Vector3.left * Mathf.Sign(seat.x);

        internal Vector2 SeatLabel(int index) => Project(seats[index] + Vector3.up * (seats[index].z < -1 ? .12f : 1.72f));
        internal Vector2 Hand(int index) => Project(seats[index] + FaceTable(seats[index]) * .67f + Vector3.up * 1.09f);

        private static Vector3[] ArrangeSeats(int count)
        {
            int[] positions = count switch
            {
                4 => new[] { 0,2,4,6 }, 5 => new[] { 0,2,3,5,6 }, 6 => new[] { 0,2,3,4,5,6 },
                7 => new[] { 0,1,2,3,5,6,7 }, _ => new[] { 0,1,2,3,4,5,6,7 }
            };
            float side = count == 4 ? 1.74f : 2.31f;
            Vector3[] spots = { new(0,0,-1.36f), new(-1.29f,0,-1.36f), new(-side,0,0), new(-1.29f,0,1.36f),
                new(0,0,1.36f), new(1.29f,0,1.36f), new(side,0,0), new(1.29f,0,-1.36f) };
            return System.Array.ConvertAll(positions, i => spots[i]);
        }

        internal void Draw(PachinkoPlay play)
        {
            if (renderedBoardTime == play.BoardTime && renderedAim == play.Aim) return;
            renderedBoardTime = play.BoardTime;
            renderedAim = play.Aim;
            Vector3 P(double x, double y) => BoardPoint(play.Machine, x, y) + Vector3.back * .027f;
            SetRod(nozzle, P(PachinkoBoard.OutletX, PachinkoBoard.OutletY), P(play.LaunchX, play.LaunchY), .056f);
            for (int i = 0; i < bars.Length; i++)
            {
                var b = play.Board.Bar(i, play.BoardTime);
                SetRod(bars[i], P(b.X1,b.Y1), P(b.X2,b.Y2), .027f);
            }
            for (int i = 0; i < play.Balls.Count; i++)
            {
                var ball = play.Balls[i];
                if (i == balls.Count)
                {
                    var obj = Prims.Shape(PrimitiveType.Sphere, root, "弹珠", Vector3.zero, Vector3.one * .036f, beadMaterials[ball.Tier]);
                    obj.layer = Layer;
                    balls.Add(obj.GetComponent<MeshRenderer>());
                }
                balls[i].enabled = true;
                balls[i].sharedMaterial = beadMaterials[ball.Tier];
                balls[i].transform.localPosition = P(ball.X, ball.Y) + Vector3.back * .012f;
            }
            for (int i = play.Balls.Count; i < balls.Count; i++) balls[i].enabled = false;
            camera.Render();
        }

        private static void SetRod(Transform rod, Vector3 from, Vector3 to, float width)
        {
            rod.localPosition = (from + to) * .5f;
            rod.localRotation = Quaternion.FromToRotation(Vector3.right, to - from);
            rod.localScale = new Vector3(Vector3.Distance(from, to), width, width);
        }

        internal void Dispose()
        {
            root.gameObject.SetActive(false);
            camera.targetTexture = null;
            Texture.Release();
            Kill.It(Texture);
            Kill.It(root.gameObject);
        }
    }
}
