using System.Collections.Generic;
using PCShopSell.Core.Session;
using PCShopSell.Game.Procedural;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PCShopSell.Game.Runtime
{
    /// <summary>
    /// 按游戏时间在白天 / 黄昏 / 夜晚三套外观之间插值：太阳、环境光、雾、后处理、夜间发光材质和路灯。
    /// </summary>
    public sealed class DayNightLighting
    {
        internal static readonly Quaternion TownDaylightRotation =
            Quaternion.Euler(0,158,0) * Quaternion.LookRotation(new Vector3(-1.20f,-.92f,.54f));
        private readonly CityLookProfile _day = CityLookProfile.Day();
        private readonly CityLookProfile _dusk = CityLookProfile.Dusk();
        private readonly CityLookProfile _night = CityLookProfile.Night();

        private readonly Camera _cam;
        private readonly UniversalAdditionalCameraData _cameraData;
        private readonly bool _usesPostProcessing;
        private readonly Volume _volume;
        private readonly float _baseVolumeWeight;
        private readonly Light _sun;
        private readonly Light _skyFill, _bounceFill;
        private readonly List<Light> _lamps;
        private readonly Bloom _bloom;
        private readonly ColorAdjustments _grade;
        private readonly Vignette _vignette;
        private readonly FilmGrain _grain;
        private float _lastRoomYaw;
        private static readonly int SeasonId = Shader.PropertyToID("_CitySeason");
        private Material _forestBrush;
        private RenderTexture _forestAtlas;
        private Texture2D _forestSource;
        private Vector4 _forestSeason;
        private Vector4 _season;
        private int _seasonIndex = -2;
        private float _lastMinute = -1;
        private bool _lastInterior, _lastRain, _lastOldRoom, _lastPitch;
        private int _lastInteriorDistrict = -1;
        private static readonly Color[] InteriorBackdrops =
        {
            ArtDirection.Hex("2B2825"), ArtDirection.Hex("2C2A28"),
            ArtDirection.Hex("2B2B27"), ArtDirection.Hex("2A2B2C")
        };
        private int _lastGlowCount = -1, _lastLampCount = -1;

        internal static Color InteriorBackdrop(int district = 0) =>
            InteriorBackdrops[Mathf.Clamp(district, 0, InteriorBackdrops.Length - 1)];

        // 着色器全局纹理并不保证资源常驻。场景清理后若绑定丢失，进城时恢复。
        private static void BindSeasonTextures()
        {
            Shader.SetGlobalTexture("_CitySeasonCrowns", Resources.Load<Texture2D>("OldTown/Surfaces/seasonCrowns"));
            Shader.SetGlobalTexture("_CityWinterBoughs", Resources.Load<Texture2D>("OldTown/Surfaces/winterBoughs"));
            Shader.SetGlobalTexture("_CityPlanting", Resources.Load<Texture2D>("OldTown/Surfaces/seasonPlanting"));
        }

        public DayNightLighting(Camera cam, Light sun, Volume volume, List<Light> lamps)
        {
            BindSeasonTextures();
            _cam = cam;
            _cameraData = cam.GetUniversalAdditionalCameraData();
            _usesPostProcessing = _cameraData.renderPostProcessing;
            _volume = volume;
            _baseVolumeWeight = volume.weight;
            _sun = sun;
            RenderSettings.sun = sun;
            Light Fill(string name,Vector3 angle)
            {
                var go=new GameObject(name);go.transform.SetParent(sun.transform.parent,false);
                go.transform.rotation=Quaternion.Euler(angle);var light=go.AddComponent<Light>();
                light.type=LightType.Directional;light.shadows=LightShadows.None;light.renderMode=LightRenderMode.ForcePixel;return light;
            }
            _skyFill=Fill("Cool diffuse skylight",new Vector3(48,145,0));
            _bounceFill=Fill("Soft reflected daylight",new Vector3(65,35,0));
            _lamps = lamps;

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _bloom = profile.Add<Bloom>(true);
            _bloom.scatter.Override(0.7f);
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var split=profile.Add<SplitToning>(true);
            split.shadows.Override(new Color(.48f,.50f,.52f));
            split.highlights.Override(Color.gray);
            split.balance.Override(-8);
            _grade = profile.Add<ColorAdjustments>(true);
            _vignette = profile.Add<Vignette>(true);
            _vignette.smoothness.Override(0.5f);
            _grain = profile.Add<FilmGrain>(true);
            _grain.type.Override(FilmGrainLookup.Thin1);
            volume.isGlobal = true;
            volume.sharedProfile = profile;

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.skybox = null;
            RenderSettings.fogMode = FogMode.Linear;
        }

        private void UpdateForestAtlas()
        {
            if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) return;
            if (_forestAtlas!=null && _forestAtlas.IsCreated() && _forestSeason==_season) return;
            if (_forestAtlas==null)
            {
                _forestSource=Resources.Load<Texture2D>("OldTown/Surfaces/summerGroves");
                _forestBrush=new Material(Resources.Load<Shader>("Shaders/SeasonForestAtlas"));
                _forestAtlas=new RenderTexture(2048,1024,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB)
                {
                    name="四季远林树冠",useMipMap=true,autoGenerateMips=true,
                    filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp
                };
            }
            var active=RenderTexture.active;
            bool srgb=GL.sRGBWrite;
            try
            {
                GL.sRGBWrite=_forestAtlas.sRGB;
                Graphics.Blit(_forestSource,_forestAtlas,_forestBrush);
            }
            finally { GL.sRGBWrite=srgb;RenderTexture.active=active; }
            _forestSeason=_season;
            Shader.SetGlobalTexture("_CityForestAtlas",_forestAtlas);
            Shader.SetGlobalFloat("_CityForestReady",1);
        }

        internal void ReleaseSeasonAtlas()
        {
            if(_forestAtlas==null)return;
            Shader.SetGlobalFloat("_CityForestReady",0);
            Shader.SetGlobalTexture("_CityForestAtlas",null);
            _forestAtlas.Release();
            Object.Destroy(_forestAtlas);
            Object.Destroy(_forestBrush);
            _forestAtlas=null;
            _forestBrush=null;
        }

        /// <summary>0 = 白天，1 = 黄昏，2 = 夜晚；返回 (a, b, t)。</summary>
        private (CityLookProfile a, CityLookProfile b, float t) Blend(float minute)
        {
            float h = minute / 60f;
            if (h < 5f) return (_night, _night, 0);
            if (h < 6.5f) return (_night, _dusk, Mathf.InverseLerp(5f, 6.5f, h));
            if (h < 8f) return (_dusk, _day, Mathf.InverseLerp(6.5f, 8f, h));
            if (h < 17f) return (_day, _day, 0);
            if (h < 18.5f) return (_day, _dusk, Mathf.InverseLerp(17f, 18.5f, h));
            if (h < 20f) return (_dusk, _night, Mathf.InverseLerp(18.5f, 20f, h));
            return (_night, _night, 0);
        }

        /// <summary>夜间系数 0~1（路灯、招牌亮度）。</summary>
        public static float NightFactor(float minute)
        {
            float h = minute / 60f;
            if (h < 5.5f || h >= 19.5f) return 1;
            if (h < 7.5f) return 1 - Mathf.InverseLerp(5.5f, 7.5f, h);
            if (h >= 17.5f) return Mathf.InverseLerp(17.5f, 19.5f, h);
            return 0;
        }

        private float _lampNight, _nextBreath;
        private bool _lampsIndoors;

        /// <summary>
        /// 夜里的路灯轻轻“呼吸”（亮度 ±6%，每盏相位不同），个别灯偶尔闪一下。
        /// 只动真正的灯光，不动共享的发光材质（窗户、招牌共用同一批，动了会变成整座城一起明暗）。
        /// 0.1 秒更新一次，白天、室内不做事。
        /// </summary>
        public void Breathe(float time)
        {
            if (_lampNight < .6f || _lampsIndoors || time < _nextBreath) return;
            _nextBreath = time + .1f;
            float baseline = _lampNight * 1.8f;
            for (int i = 0; i < _lamps.Count; i++)
            {
                var lamp = _lamps[i];
                if (lamp == null) continue;
                int id = lamp.GetInstanceID() & 1023;
                float level = 1f + .06f * Mathf.Sin(time * .9f + id * .0614f);
                if (id % 37 == 0 && Mathf.PerlinNoise(time * 7f, id) > .78f) level *= .55f;
                lamp.intensity = baseline * level;
            }
        }

        private LightShadows? _sunShadows;

        /// <summary>编辑模式（俯视图）：关掉太阳阴影，墙的长影子不会盖住房间；退出时恢复。</summary>
        public void SetEditView(bool on)
        {
            if (on)
            {
                if (_sunShadows == null) _sunShadows = _sun.shadows;
                _sun.shadows = LightShadows.None;
            }
            else if (_sunShadows != null)
            {
                _sun.shadows = _sunShadows.Value;
                _sunShadows = null;
            }
        }

        /// <param name="interior">在店里时用暖色室内光。</param>
        public void Apply(float minuteOfDay, bool interior, bool raining = false, float roomYaw = 0, bool oldRoom = false, int interiorDistrict = 0, long absoluteMinute = 0, bool onPitch = false)
        {
            int seasonIndex = interior ? -1 : CityWeather.SeasonIndex(absoluteMinute);
            bool seasonChanged = _seasonIndex != seasonIndex;
            if (seasonChanged)
            {
                _seasonIndex = seasonIndex;
                _season = Vector4.zero;
                if (!interior) _season[seasonIndex] = 1f;
                Shader.SetGlobalVector(SeasonId, _season);
            }
            if (!interior && (Shader.GetGlobalTexture("_CitySeasonCrowns") == null ||
                Shader.GetGlobalTexture("_CityWinterBoughs") == null || Shader.GetGlobalTexture("_CityPlanting") == null))
            {
                BindSeasonTextures();
                _forestSeason = Vector4.zero;
            }
            if (!interior && (seasonChanged || _forestSeason != _season || _forestAtlas!=null && !_forestAtlas.IsCreated()))
                UpdateForestAtlas();
            float night = NightFactor(minuteOfDay);
            _lampNight = night;
            _lampsIndoors = interior;
            Shader.SetGlobalFloat("_OldTownNightFactor", night);
            Shader.SetGlobalFloat("_CityRain", raining ? 1 : 0);
            Shader.SetGlobalFloat("_CityOutdoorDaylight",interior ? 0 : 1-night);
            _volume.weight = interior ? 0 : _baseVolumeWeight;
            _cameraData.renderPostProcessing = !interior && _usesPostProcessing;
            // These time ranges have identical Blend and NightFactor results. Avoid
            // re-uploading every emissive material and ambient probe every game minute.
            float lightingMinute = minuteOfDay >= 480 && minuteOfDay <= 1020 ? 600
                : minuteOfDay < 300 || minuteOfDay >= 1200 ? 0 : minuteOfDay;
            if (!seasonChanged && onPitch == _lastPitch && Mathf.Abs(lightingMinute - _lastMinute) < 0.5f && interior == _lastInterior
                && (!interior || interiorDistrict == _lastInteriorDistrict) && oldRoom==_lastOldRoom && Mathf.Abs(roomYaw-_lastRoomYaw)<.01f && raining == _lastRain
                && _lastGlowCount == Mats.NightGlow.Count && _lastLampCount == _lamps.Count) return;
            _lastRoomYaw=roomYaw;_lastOldRoom=oldRoom;
            _lastMinute = lightingMinute;
            _lastPitch = onPitch;
            _lastInterior = interior;
            _lastInteriorDistrict = interiorDistrict;
            _lastRain = raining;
            _lastGlowCount = Mats.NightGlow.Count;
            _lastLampCount = _lamps.Count;

            var (a, b, t) = Blend(minuteOfDay);
            float daylightBlend = 0;
            if (!interior)
                daylightBlend = a == _day ? (b == _day ? 1f : 1f - t) : b == _day ? t : 0f;

            _cam.backgroundColor = interior ? InteriorBackdrop(interiorDistrict)
                : Color.Lerp(a.SkyColor, b.SkyColor, t);
            if (!interior && raining) _cam.backgroundColor *= new Color(.84f, .9f, .95f, 1);
            Color ambient=interior?Color.Lerp(new Color(.68f,.68f,.67f),new Color(.45f,.45f,.47f),night):Color.Lerp(a.AmbientColor,b.AmbientColor,t);
            Color openSky = new Color(.70f,.75f,.81f);
            ambient = Color.Lerp(ambient, openSky, daylightBlend * (raining ? .63f : 1f));
            if (interior && oldRoom) ambient*=new Color(.94f,.92f,.88f);
            float seasonLight = 1 - night;
            ambient *= Color.Lerp(Color.white, new Color(1 + .10f*_season.z - .12f*_season.w,
                1 - .06f*_season.z - .08f*_season.w, 1 - .20f*_season.z + .04f*_season.w), seasonLight);
            float stadium = onPitch ? 1 - daylightBlend : 0f;
            ambient = Color.Lerp(ambient, new Color(.53f, .59f, .68f), stadium);
            RenderSettings.ambientLight=ambient;
            RenderSettings.ambientSkyColor=ambient;
            RenderSettings.ambientEquatorColor=ambient*.83f;
            RenderSettings.ambientGroundColor=ambient*.52f;
            // Runtime procedural world has no baked light probes: explicitly supply diffuse sky fill.
            var skyProbe=new SphericalHarmonicsL2();
            skyProbe.AddAmbientLight(ambient * .8f);
            RenderSettings.ambientProbe=skyProbe;
            RenderSettings.fog = !interior && (a.Fog || b.Fog);
            RenderSettings.fogColor = Color.Lerp(a.FogColor, b.FogColor, t);
            RenderSettings.fogStartDistance = 160f;
            RenderSettings.fogEndDistance = 420f;

            _sun.color = interior ? new Color(1f, 0.93f, 0.82f) : Color.Lerp(a.SunColor, b.SunColor, t);
            _sun.intensity = interior ? Mathf.Lerp(.94f,.23f,night) : Mathf.Lerp(a.SunIntensity, b.SunIntensity, t);
            _sun.transform.rotation = Quaternion.Euler(interior ? new Vector3(39f, 217f+roomYaw, 0) : Vector3.Lerp(a.SunEuler, b.SunEuler, t));
            _sun.shadowStrength = interior ? Mathf.Lerp(.62f,.34f,night) : Mathf.Lerp(.74f,.64f,night);
            _skyFill.color=new Color(.76f,.86f,1f);_skyFill.intensity=interior?Mathf.Lerp(.40f,.22f,night):Mathf.Lerp(.42f,.26f,night);
            _bounceFill.color=new Color(1f,.92f,.78f);_bounceFill.intensity=interior?.24f:Mathf.Lerp(.35f,.12f,night);
            if(interior && oldRoom){_skyFill.intensity*=.88f;_bounceFill.intensity*=.84f;}
            if (daylightBlend > 0)
            {
                _sun.transform.rotation = Quaternion.Slerp(_sun.transform.rotation, TownDaylightRotation, daylightBlend);
                _sun.color = Color.Lerp(_sun.color, new Color(1,.99f,.97f), daylightBlend);
                _sun.intensity = Mathf.Lerp(_sun.intensity, 1.65f, daylightBlend);
                _sun.shadowStrength = Mathf.Lerp(_sun.shadowStrength, .83f, daylightBlend);
                _skyFill.intensity = Mathf.Lerp(_skyFill.intensity, .45f, daylightBlend);
                _bounceFill.color = Color.Lerp(_bounceFill.color, new Color(.92f,.96f,1f), daylightBlend);
                _bounceFill.intensity = Mathf.Lerp(_bounceFill.intensity, .30f, daylightBlend);
            }
            if (!interior)
            {
                var tint = new Color(1f, .965f, .902f) * _season.x + new Color(1f,.945f,.824f) * _season.y
                    + new Color(1f,.831f,.604f) * _season.z + new Color(.847f,.871f,.902f) * _season.w;
                _sun.color *= Color.Lerp(Color.white, tint, seasonLight);
                var angle = _sun.transform.eulerAngles;
                angle.x += (12f*_season.y - 9f*_season.z - 15f*_season.w)*seasonLight;
                _sun.transform.rotation = Quaternion.Euler(angle);
                _sun.intensity *= 1 + seasonLight*(.08f*_season.y - .32f*_season.w);
                _sun.shadowStrength *= 1 - seasonLight*(.13f*_season.x + .72f*_season.w);
                _grade.colorFilter.Override(Color.Lerp(Color.white, new Color(1f,
                    1f-.045f*_season.z-.025f*_season.w,1f-.16f*_season.z+.025f*_season.w),seasonLight));
                // Keep the fog light enough for a high aerial camera to see the city.
                float haze = seasonLight*(.10f*_season.x + .36f*_season.z + _season.w);
                if (haze > 0)
                {
                    RenderSettings.fog = true;
                    RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor,
                        Color.Lerp(new Color(.81f,.70f,.56f),new Color(.57f,.62f,.69f),_season.w),haze);
                    RenderSettings.fogStartDistance = Mathf.Lerp(3200,210,haze);
                    RenderSettings.fogEndDistance = Mathf.Lerp(10000,3100,haze);
                }
            }
            if (raining)
            {
                _sun.intensity *= .55f;
                _sun.shadowStrength *= .5f;
                _bounceFill.intensity *= .7f;
            }

            if (stadium > 0)
            {
                // 仅比赛画面使用高位冷白灯，保留真实夜间环境与场边灯光。
                _sun.transform.rotation = Quaternion.Slerp(_sun.transform.rotation, Quaternion.Euler(67, -25, 0), stadium);
                _sun.color = Color.Lerp(_sun.color, new Color(.92f, .97f, 1), stadium);
                _sun.intensity = Mathf.Lerp(_sun.intensity, 1.45f, stadium);
                _sun.shadowStrength = Mathf.Lerp(_sun.shadowStrength, .55f, stadium);
                _skyFill.intensity = Mathf.Lerp(_skyFill.intensity, .47f, stadium);
                _bounceFill.intensity = Mathf.Lerp(_bounceFill.intensity, .28f, stadium);
            }

            _bloom.intensity.Override(Mathf.Lerp(a.BloomIntensity, b.BloomIntensity, t));
            _bloom.threshold.Override(Mathf.Lerp(a.BloomThreshold, b.BloomThreshold, t));
            float seasonalExposure = Vector4.Dot(_season,new Vector4(.34f,-.035f,.18f,.39f))*seasonLight;
            _grade.postExposure.Override(Mathf.Lerp(a.Exposure, b.Exposure, t) + seasonalExposure + .16f * daylightBlend);
            _grade.saturation.Override(Mathf.Lerp(a.Saturation, b.Saturation, t) - 30f*_season.w*seasonLight + (interior ? 0 : (1-night)*3));
            _grade.contrast.Override(Mathf.Lerp(a.Contrast, b.Contrast, t) - (16f*_season.w+6f*_season.x)*seasonLight - 6 * daylightBlend);
            _vignette.intensity.Override(Mathf.Lerp(a.Vignette, b.Vignette, t));
            _grain.intensity.Override(Mathf.Lerp(a.FilmGrain, b.FilmGrain, t));

            float glow = Mathf.Lerp(0.08f, 1f, night);
            foreach (var (mat, baseEmission, daylight, winterDaylight) in Mats.NightGlow)
            {
                if (mat == null) continue;
                float windowGlow = Mathf.Lerp(daylight, Mathf.Max(daylight,winterDaylight), _season.w);
                mat.SetColor("_EmissionColor", baseEmission * Mathf.Max(glow,windowGlow));
            }
            foreach (Light l in _lamps)
            {
                if (l != null) l.intensity = night * 1.8f;
            }
        }
    }
}
