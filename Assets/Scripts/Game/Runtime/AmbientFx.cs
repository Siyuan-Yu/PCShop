using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PCShopSell.Game.Runtime
{
    /// <summary>
    /// 场景氛围粒子的统一入口（和 CityRainView 同一套思路：世界空间、无光照、跟着镜头走）。
    /// 全部粒子共用 6 个 ParticleSystem，总上限约 660 个粒子，不用软粒子、拖尾、后处理，WebGL 也能跑：
    ///   持续型（跟着镜头）：室内灰尘、街道落叶与纸屑；
    ///   点发型（谁要谁调）：蒸汽、烟、彩纸、闪光。
    /// 调用方只管 AmbientFx.Steam(...) 之类的静态方法，没有实例（编辑器测试、菜单）时什么也不做。
    /// </summary>
    public sealed class AmbientFx : MonoBehaviour
    {
        public static AmbientFx Instance { get; private set; }

        /// <summary>审计 / 截图用：编辑器非运行状态下 unscaledDeltaTime 恒为 0，用它代替。</summary>
        public static float DebugDelta;
        private static float Delta => DebugDelta > 0 ? DebugDelta : Time.unscaledDeltaTime;

        private static readonly int NightId = Shader.PropertyToID("_OldTownNightFactor");
        private static readonly Color[] ConfettiColors =
        {
            new Color(.72f, .51f, .16f), new Color(.44f, .62f, .45f), new Color(.70f, .23f, .20f),
            new Color(.96f, .92f, .84f), new Color(.36f, .52f, .72f)
        };

        private Camera _camera;
        private StreetWorldBuilder _city;
        private bool _petalPalette;
        private ParticleSystem.MinMaxGradient _autumnPalette;
        private float _quality = 1;
        private bool _paused;
        private ParticleSystem _dust, _leaves, _snow, _steam, _smoke, _confetti, _sparkle;
        private readonly List<ParticleSystem> _all = new List<ParticleSystem>();
        private readonly List<Object> _owned = new List<Object>();
        private Vector3 _dustAt = new Vector3(1e6f, 0, 0), _leavesAt = new Vector3(1e6f, 0, 0), _snowAt = new Vector3(1e6f, 0, 0);

        public void Initialize(Camera camera, StreetWorldBuilder city = null)
        {
            Instance = this;
            _camera = camera;
            _city = city;
            _quality = Application.platform == RuntimePlatform.WebGLPlayer ? .6f : 1f;
            var soft = MakeTexture(SoftDot, "Ambient soft dot");
            var leaf = MakeTexture(LeafShape, "Ambient leaf");
            var square = MakeTexture(Square, "Ambient paper");
            var star = MakeTexture(StarShape, "Ambient spark");

            _dust = Make("IndoorDust", soft, 160, ParticleSystemRenderMode.Billboard, auto: true);
            var main = _dust.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 11f);
            main.startSpeed = 0;
            main.startSize = new ParticleSystem.MinMaxCurve(.05f, .11f);
            FadeInOut(_dust, .22f);
            var noise = _dust.noise;
            noise.enabled = true;
            noise.strength = .28f;
            noise.frequency = .35f;
            noise.scrollSpeed = .12f;
            noise.damping = true;
            noise.quality = ParticleSystemNoiseQuality.Low;
            Box(_dust);

            _leaves = Make("StreetLeaves", leaf, 60, ParticleSystemRenderMode.HorizontalBillboard, auto: true);
            main = _leaves.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 9f);
            main.startSpeed = 0;
            main.startSize = new ParticleSystem.MinMaxCurve(.23f, .39f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            _autumnPalette=LeafPalette();
            main.startColor = _autumnPalette;
            FadeInOut(_leaves, .12f);
            var drift = _leaves.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;
            drift.x = new ParticleSystem.MinMaxCurve(.6f, 1.6f);
            drift.y = new ParticleSystem.MinMaxCurve(-.14f, -.05f);
            drift.z = new ParticleSystem.MinMaxCurve(-.3f, .7f);
            var spin = _leaves.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-2f, 2f);
            Box(_leaves);

            _snow = Make("Snow", soft, 120, ParticleSystemRenderMode.Billboard, auto: true);
            main = _snow.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 4.2f);
            main.startSpeed = 0;
            main.startSize = new ParticleSystem.MinMaxCurve(.24f, .42f);
            main.startColor = new Color(1f, 1f, 1f, .95f);
            FadeInOut(_snow, .12f);
            var fall = _snow.velocityOverLifetime;
            fall.enabled = true;
            fall.space = ParticleSystemSimulationSpace.World;
            fall.x = new ParticleSystem.MinMaxCurve(-.3f, .5f);
            fall.y = new ParticleSystem.MinMaxCurve(-1.5f, -1.0f);
            fall.z = new ParticleSystem.MinMaxCurve(-.2f, .3f);
            var sway = _snow.noise;
            sway.enabled = true;
            sway.strength = .35f;
            sway.frequency = .5f;
            sway.quality = ParticleSystemNoiseQuality.Low;
            Box(_snow);

            _steam = Make("Steam", soft, 120, ParticleSystemRenderMode.Billboard, auto: false);
            Puffs(_steam, .5f, 1.9f);
            _smoke = Make("Smoke", soft, 60, ParticleSystemRenderMode.Billboard, auto: false);
            Puffs(_smoke, .6f, 2.3f);

            _confetti = Make("Confetti", square, 200, ParticleSystemRenderMode.Billboard, auto: false);
            main = _confetti.main;
            main.gravityModifier = .35f;
            FadeOut(_confetti, .7f);
            var tumble = _confetti.rotationOverLifetime;
            tumble.enabled = true;
            tumble.z = new ParticleSystem.MinMaxCurve(-7f, 7f);

            _sparkle = Make("Sparkle", star, 60, ParticleSystemRenderMode.Billboard, auto: false);
            var shrink = _sparkle.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0));
        }

        // ---------- 调用方用的点发型接口 ----------

        /// <summary>白色蒸汽。perSecond 是每秒粒子数，每帧调用一次即可（内部按帧时间折算）。</summary>
        public static void Steam(Vector3 world, float perSecond) => Instance?.EmitPuffs(Instance._steam, world, perSecond,
            new Color(.95f, .97f, 1f, .30f), .09f, .17f, .30f, .5f, .02f);

        /// <summary>灰黑色的烟（糊锅、排气）。</summary>
        public static void Smoke(Vector3 world, float perSecond) => Instance?.EmitPuffs(Instance._smoke, world, perSecond,
            new Color(.30f, .30f, .32f, .42f), .11f, .21f, .42f, .7f, .03f);

        /// <summary>车尾淡灰色的尾气（出租车行驶中）。</summary>
        public static void Exhaust(Vector3 world, float perSecond) => Instance?.EmitPuffs(Instance._smoke, world, perSecond,
            new Color(.62f, .63f, .65f, .22f), .07f, .14f, .12f, .28f, .03f);

        internal static void SprayMist(Vector3 origin, Vector3 direction)
        {
            var source = Instance;
            if (source == null || source._paused) return;
            int count = Mathf.RoundToInt(12 * source._quality);
            for (int i = 0; i < count; i++)
            {
                var particle = new ParticleSystem.EmitParams
                {
                    position = origin,
                    velocity = direction * Random.Range(.85f, 1.55f) + Random.insideUnitSphere * .33f,
                    startSize = Random.Range(.055f, .102f),
                    startLifetime = Random.Range(.20f, .44f),
                    startColor = new Color(.80f, .94f, .98f, .6f)
                };
                source._steam.Emit(particle, 1);
            }
        }

        /// <summary>一次性的彩纸喷发（开业、扩建、进球）。</summary>
        public static void Confetti(Vector3 world, int count = 26) => Instance?.EmitConfetti(world, count);

        /// <summary>一次性的小星星（成交、收银）。</summary>
        public static void Sparkle(Vector3 world, int count = 7) => Instance?.EmitSparkle(world, count);

        // ---------- 每帧同步 ----------

        /// <param name="room">在室内房间（店、家、串门）。</param>
        /// <param name="sheltered">室内但镜头仍在街景里（场馆里面）。</param>
        /// <param name="floor">房间地面范围；有的话灰尘铺满整间屋、不飘到墙外。</param>
        /// <param name="snowing">会飘雪的冬日，只在室外显示。</param>
        /// <param name="autumn">秋天可在干燥的室外显示落叶。</param>
        public void Sync(bool room, bool sheltered, bool raining, Bounds? floor, bool snowing, bool autumn, bool spring = false)
        {
            float night = Shader.GetGlobalFloat(NightId);
            bool indoor = room || sheltered;
            bool snow = !indoor && !raining && snowing;
            bool leaves = autumn && !indoor && !raining && !snow && night < .85f;

            var focus = Focus(indoor ? 1.1f : 0f, out float span);
            var dust = new Color(1f, .96f, .86f, Mathf.Lerp(.55f, .22f, night));
            if (indoor && floor.HasValue)
            {
                var b = floor.Value;
                var size = new Vector3(Mathf.Max(1f, b.size.x - .5f), 2.4f, Mathf.Max(1f, b.size.z - .5f));
                float motes = Mathf.Clamp(size.x * size.z * 1.6f, 40f, 150f);
                Zone(_dust, ref _dustAt, true, new Vector3(b.center.x, 1.2f, b.center.z), size, motes / 9f, dust);
            }
            else if (indoor)
                Zone(_dust, ref _dustAt, true, focus, new Vector3(Mathf.Clamp(span * .5f, 4f, 8f), 2.4f, Mathf.Clamp(span * .42f, 3.5f, 7f)),
                    Mathf.Clamp(span * .9f, 8f, 16f), dust);
            else Zone(_dust, ref _dustAt, false, focus, Vector3.one, 0, Color.clear);

            bool petals=spring && !indoor && !raining && night<.85f && _city?.NearBlossoms(focus)==true;
            if (leaves || petals)
            {
                if (_petalPalette!=petals)
                {
                    _petalPalette=petals;
                    var particles=_leaves.main;
                    particles.startColor=petals ? new ParticleSystem.MinMaxGradient(new Color(.99f,.74f,.81f),new Color(1f,.94f,.88f)) : _autumnPalette;
                    particles.startSize=petals ? new ParticleSystem.MinMaxCurve(.10f,.19f) : new ParticleSystem.MinMaxCurve(.23f,.39f);
                }
                float side=petals ? 9f : Mathf.Clamp(span,12f,30f);
                float height=petals ? 2.4f : .85f;
                float rate=Mathf.Lerp(4f,1.5f,night)*(petals?.55f:1f);
                Zone(_leaves, ref _leavesAt, true, focus+Vector3.up*height, new Vector3(side,1.4f,side),rate,Color.white);
            }
            else Zone(_leaves, ref _leavesAt, false, focus, Vector3.one, 0, Color.clear);

            if (snow)
            {
                float side = Mathf.Clamp(span, 12f, 30f);
                Zone(_snow, ref _snowAt, true, focus + Vector3.up * 3.5f, new Vector3(side, 5f, side), Mathf.Clamp(side * side * .035f, 12f, 36f), Color.white);
            }
            else Zone(_snow, ref _snowAt, false, focus, Vector3.one, 0, Color.clear);
        }

        /// <summary>审计用：把所有粒子系统往前推进 seconds 秒（编辑器非运行状态下不会自己走）。</summary>
        public void Advance(float seconds)
        {
            foreach (var system in _all)
                if (system != null) system.Simulate(seconds, false, false, true);
        }

        public int LeafCount => _leaves != null ? _leaves.particleCount : 0;
        public int DustCount => _dust != null ? _dust.particleCount : 0;
        public int SnowCount => _snow != null ? _snow.particleCount : 0;

        /// <summary>审计用：落叶里有多少粒子落在镜头可视范围内。</summary>
        public int LeavesInView()
        {
            if (_leaves == null || _camera == null) return 0;
            var particles = new ParticleSystem.Particle[_leaves.particleCount];
            int n = _leaves.GetParticles(particles), seen = 0;
            for (int i = 0; i < n; i++)
            {
                var v = _camera.WorldToViewportPoint(particles[i].position);
                if (v.z > 0 && v.x > 0 && v.x < 1 && v.y > 0 && v.y < 1) seen++;
            }
            return seen;
        }

        public int ParticleCount()
        {
            int total = 0;
            foreach (var system in _all) if (system != null) total += system.particleCount;
            return total;
        }

        public void SetPaused(bool paused)
        {
            if (_paused == paused) return;
            _paused = paused;
            foreach (var system in _all)
            {
                if (system == null) continue;
                var main = system.main;
                main.simulationSpeed = paused ? 0f : 1f;
            }
        }

        // ---------- 内部 ----------

        private void Zone(ParticleSystem system, ref Vector3 placed, bool on, Vector3 center, Vector3 size, float rate, Color color)
        {
            if (!on)
            {
                if (system.isEmitting || system.particleCount > 0) system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                placed = new Vector3(1e6f, 0, 0);
                return;
            }
            bool far = (center - placed).sqrMagnitude > 14f * 14f;
            system.transform.position = center;
            var shape = system.shape;
            shape.scale = size;
            var emission = system.emission;
            emission.rateOverTime = rate * _quality;
            var main = system.main;
            main.maxParticles = Mathf.RoundToInt((system == _dust ? 160 : system == _snow ? 120 : 60) * _quality);
            if (system == _dust) main.startColor = color;
            if (far || !system.isEmitting)
            {
                // 刚进屋 / 镜头突然跳走：先铺满一屋子灰，不要从空气里一粒一粒冒。
                system.Simulate(main.startLifetime.constantMax * .7f, false, true, true);
                system.Play(false);
                placed = center;
            }
        }

        /// <summary>镜头中心落在 y = height 平面上的位置，以及可视范围的跨度。</summary>
        private Vector3 Focus(float height, out float span)
        {
            var t = _camera.transform;
            Vector3 forward = t.forward;
            Vector3 point;
            float distance;
            if (forward.y < -.05f)
            {
                distance = (t.position.y - height) / -forward.y;
                point = t.position + forward * distance;
            }
            else
            {
                distance = 12f;
                point = t.position + forward * distance;
                point.y = height;
            }
            float halfHeight = _camera.orthographic ? _camera.orthographicSize
                : Mathf.Max(1f, distance) * Mathf.Tan(_camera.fieldOfView * Mathf.Deg2Rad * .5f);
            span = Mathf.Min(60f, halfHeight * 2f * Mathf.Max(1f, _camera.aspect));
            point.y = height;
            return point;
        }

        private void EmitPuffs(ParticleSystem system, Vector3 world, float perSecond, Color color,
            float sizeMin, float sizeMax, float riseMin, float riseMax, float spread)
        {
            if (_paused || perSecond <= 0) return;
            float wanted = perSecond * _quality * Delta;
            int count = (int)wanted;
            if (Random.value < wanted - count) count++;
            for (int i = 0; i < count; i++)
            {
                var emit = new ParticleSystem.EmitParams
                {
                    position = world + new Vector3(Random.Range(-spread, spread), 0, Random.Range(-spread, spread)),
                    velocity = new Vector3(Random.Range(-.05f, .05f), Random.Range(riseMin, riseMax), Random.Range(-.05f, .05f)),
                    startSize = Random.Range(sizeMin, sizeMax),
                    startLifetime = Random.Range(1.3f, 1.9f) * (system == _smoke ? 1.25f : 1f),
                    startColor = color,
                    rotation = Random.Range(0f, 360f)
                };
                system.Emit(emit, 1);
            }
        }

        private void EmitConfetti(Vector3 world, int count)
        {
            count = Mathf.Clamp(Mathf.RoundToInt(count * _quality), 1, 80);
            for (int i = 0; i < count; i++)
            {
                var emit = new ParticleSystem.EmitParams
                {
                    position = world + new Vector3(Random.Range(-.15f, .15f), 0, Random.Range(-.15f, .15f)),
                    velocity = new Vector3(Random.Range(-1.5f, 1.5f), Random.Range(2.6f, 3.8f), Random.Range(-1.5f, 1.5f)),
                    startSize = Random.Range(.09f, .15f),
                    startLifetime = Random.Range(1.7f, 2.5f),
                    startColor = ConfettiColors[Random.Range(0, ConfettiColors.Length)],
                    rotation = Random.Range(0f, 360f)
                };
                _confetti.Emit(emit, 1);
            }
        }

        private void EmitSparkle(Vector3 world, int count)
        {
            count = Mathf.Clamp(Mathf.RoundToInt(count * _quality), 1, 16);
            for (int i = 0; i < count; i++)
            {
                var emit = new ParticleSystem.EmitParams
                {
                    position = world + Random.insideUnitSphere * .32f,
                    velocity = new Vector3(0, Random.Range(.35f, .8f), 0),
                    startSize = Random.Range(.13f, .24f),
                    startLifetime = Random.Range(.55f, .9f),
                    startColor = new Color(1f, .93f, .72f, .95f),
                    rotation = Random.Range(0f, 90f)
                };
                _sparkle.Emit(emit, 1);
            }
        }

        private ParticleSystem Make(string name, Texture2D texture, int max, ParticleSystemRenderMode mode, bool auto)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.loop = true;
            main.playOnAwake = false;
            main.useUnscaledTime = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.RoundToInt(max * _quality);
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.startColor = Color.white;
            var emission = system.emission;
            emission.enabled = auto;
            var shape = system.shape;
            shape.enabled = false;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = mode;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortMode = ParticleSystemSortMode.None;
            var shader = Resources.Load<Shader>("Shaders/AmbientParticle");
            var material = shader != null
                ? new Material(shader) { name = "Ambient " + name }
                : new Material(Mats.Unlit(new Color(1, 1, 1, .99f))) { name = "Ambient " + name };
            material.SetTexture("_BaseMap", texture);
            material.mainTexture = texture;
            renderer.sharedMaterial = material;
            _owned.Add(material);
            _all.Add(system);
            return system;
        }

        private static void Box(ParticleSystem system)
        {
            var shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.rotation = Vector3.zero;
        }

        private static void Puffs(ParticleSystem system, float from, float to)
        {
            var grow = system.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, from, 1, to));
            FadeInOut(system, .25f);
            var swirl = system.noise;
            swirl.enabled = true;
            swirl.strength = .10f;
            swirl.frequency = .8f;
            swirl.quality = ParticleSystemNoiseQuality.Low;
        }

        private static void FadeInOut(ParticleSystem system, float edge)
        {
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, edge), new GradientAlphaKey(1, 1 - edge), new GradientAlphaKey(0, 1) });
            fade.color = gradient;
        }

        private static void FadeOut(ParticleSystem system, float from)
        {
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, from), new GradientAlphaKey(0, 1) });
            fade.color = gradient;
        }

        private static ParticleSystem.MinMaxGradient LeafPalette()
        {
            var gradient = new Gradient { mode = GradientMode.Fixed };
            gradient.SetKeys(new[]
            {
                new GradientColorKey(new Color(.75f, .48f, .16f), .25f), new GradientColorKey(new Color(.70f, .54f, .27f), .5f),
                new GradientColorKey(new Color(.72f, .32f, .12f), .75f), new GradientColorKey(new Color(.52f, .33f, .20f), 1f)
            }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
            var palette = new ParticleSystem.MinMaxGradient(gradient) { mode = ParticleSystemGradientMode.RandomColor };
            return palette;
        }

        private Texture2D MakeTexture(System.Func<int, int, Color32> pixel, string name)
        {
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
            {
                name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++) pixels[y * size + x] = pixel(x, y);
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            _owned.Add(texture);
            return texture;
        }

        private static Color32 White(float alpha) => new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha) * 255));

        private static Color32 SoftDot(int x, int y)
        {
            float dx = (x + .5f) / 16f - 1, dy = (y + .5f) / 16f - 1;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            return White(Mathf.Pow(1 - Mathf.Clamp01(r), 1.4f));
        }

        private static Color32 LeafShape(int x, int y)
        {
            // 斜放的尖椭圆
            float u = ((x + .5f) / 16f - 1) * .8f, v = ((y + .5f) / 16f - 1);
            float along = (u + v) * .7071f, across = (u - v) * .7071f;
            float outline = Mathf.Abs(along) <= 1 ? 1 - Mathf.Abs(across) / (.64f * (1 - along * along) + .02f) : -1;
            return White(outline * 6f);
        }

        private static Color32 Square(int x, int y)
        {
            float dx = Mathf.Abs((x + .5f) / 16f - 1), dy = Mathf.Abs((y + .5f) / 16f - 1);
            return White((1 - Mathf.Max(dx, dy)) * 14f);
        }

        private static Color32 StarShape(int x, int y)
        {
            float dx = Mathf.Abs((x + .5f) / 16f - 1), dy = Mathf.Abs((y + .5f) / 16f - 1);
            float arms = Mathf.Min(dx, dy) * 7f + Mathf.Max(dx, dy);
            return White((1 - arms) * 2.2f);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            foreach (var item in _owned) Kill.It(item);
        }
    }
}
