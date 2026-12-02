using System.Collections.Generic;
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
        private readonly bool _usesOutdoorDistrictShading;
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
        private float _lastQuarterYaw;
        private float _lastTownWeight = -1;
        private float _lastQuarterWeight = -1;
        private float _lastMinute = -1;
        private bool _lastInterior, _lastRain, _lastOldRoom;
        private int _lastInteriorDistrict = -1;
        private static readonly Color[] InteriorBackdrops =
        {
            ArtDirection.Hex("2B2825"), ArtDirection.Hex("2C2A28"),
            ArtDirection.Hex("2B2B27"), ArtDirection.Hex("2A2B2C")
        };
        private int _lastGlowCount = -1, _lastLampCount = -1;

        internal static Color InteriorBackdrop(int district = 0) =>
            InteriorBackdrops[Mathf.Clamp(district, 0, InteriorBackdrops.Length - 1)];

        public DayNightLighting(Camera cam, Light sun, Volume volume, List<Light> lamps, StreetWorldBuilder world = null)
        {
            _cam = cam;
            _cameraData = cam.GetUniversalAdditionalCameraData();
            _usesPostProcessing = _cameraData.renderPostProcessing;
            _usesOutdoorDistrictShading = world?.SetOutdoorDistrictShaderBounds() == true;
            if (!_usesOutdoorDistrictShading) Shader.SetGlobalVector(StreetWorldBuilder.OutdoorDistrictFade, Vector4.zero);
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
            split.shadows.Override(_usesOutdoorDistrictShading ? new Color(.48f,.50f,.52f) : new Color(.44f,.48f,.55f));
            split.highlights.Override(_usesOutdoorDistrictShading ? Color.gray : new Color(.54f,.52f,.47f));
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
        public void Apply(float minuteOfDay, bool interior, bool raining = false, float quarterWeight = 0f, float quarterYaw = 0f, Vector3 quarterCenter = default, float townWeight = 0, float roomYaw = 0, bool oldRoom = false, int interiorDistrict = 0)
        {
            float night = NightFactor(minuteOfDay);
            _lampNight = night;
            _lampsIndoors = interior;
            Shader.SetGlobalFloat("_OldTownNightFactor", night);
            Shader.SetGlobalFloat("_CityRain", raining ? 1 : 0);
            float districtDay = interior ? 0 : Mathf.Clamp01(townWeight) * (1 - night);
            Shader.SetGlobalFloat("_DistrictDaylight", districtDay);
            Shader.SetGlobalFloat("_DistrictLandscape", interior ? 0 : Mathf.Clamp01(townWeight));
            float ungradedDaylight = interior ? 0f : Mathf.Clamp01(quarterWeight) * (1f - night);
            Shader.SetGlobalVector("_OldQuarterFigureZone", new Vector4(quarterCenter.x,quarterCenter.z,ungradedDaylight,0));
            // A wide view can show several districts at once. Keep the camera's grade
            // independent of the player and let outdoor surfaces pick their own pigment.
            float cameraGrade = _usesOutdoorDistrictShading ? 1f : 1f - ungradedDaylight;
            _volume.weight = interior ? 0f : _baseVolumeWeight * cameraGrade;
            _cameraData.renderPostProcessing = !interior && _usesPostProcessing && cameraGrade > .001f;
            // These time ranges have identical Blend and NightFactor results. Avoid
            // re-uploading every emissive material and ambient probe every game minute.
            float lightingMinute = minuteOfDay >= 480 && minuteOfDay <= 1020 ? 600
                : minuteOfDay < 300 || minuteOfDay >= 1200 ? 0 : minuteOfDay;
            if (Mathf.Abs(lightingMinute - _lastMinute) < 0.5f && interior == _lastInterior
                && Mathf.Abs(quarterYaw - _lastQuarterYaw) < .01f
                && (!interior || interiorDistrict == _lastInteriorDistrict) && oldRoom==_lastOldRoom && Mathf.Abs(roomYaw-_lastRoomYaw)<.01f && Mathf.Abs(townWeight - _lastTownWeight) < .012f && Mathf.Abs(quarterWeight - _lastQuarterWeight) < .012f && raining == _lastRain
                && _lastGlowCount == Mats.NightGlow.Count && _lastLampCount == _lamps.Count) return;
            _lastRoomYaw=roomYaw;_lastOldRoom=oldRoom;
            _lastMinute = lightingMinute;
            _lastQuarterYaw = quarterYaw;
            _lastQuarterWeight = quarterWeight;
            _lastTownWeight = townWeight;
            _lastInterior = interior;
            _lastInteriorDistrict = interiorDistrict;
            _lastRain = raining;
            _lastGlowCount = Mats.NightGlow.Count;
            _lastLampCount = _lamps.Count;

            var (a, b, t) = Blend(minuteOfDay);
            float daylightBlend = districtDay;
            if (_usesOutdoorDistrictShading && !interior)
                daylightBlend = a == _day ? (b == _day ? 1f : 1f - t) : b == _day ? t : 0f;

            _cam.backgroundColor = interior ? InteriorBackdrop(interiorDistrict)
                : Color.Lerp(a.SkyColor, b.SkyColor, t);
            if (!interior && raining) _cam.backgroundColor *= new Color(.84f, .9f, .95f, 1);
            Color ambient=interior?Color.Lerp(new Color(.68f,.68f,.67f),new Color(.45f,.45f,.47f),night):Color.Lerp(a.AmbientColor,b.AmbientColor,t);
            Color openSky = _usesOutdoorDistrictShading ? new Color(.70f,.75f,.81f) : new Color(.75f,.81f,.89f);
            ambient = Color.Lerp(ambient, openSky, daylightBlend * (raining ? .63f : 1f));
            if (interior && oldRoom) ambient*=new Color(.94f,.92f,.88f);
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
            if (!_usesOutdoorDistrictShading && quarterWeight > 0 && !interior)
                _sun.transform.rotation = Quaternion.Slerp(_sun.transform.rotation,
                    Quaternion.Euler(38f,quarterYaw-48f,0),quarterWeight*(1f-night));
            _sun.shadowStrength = interior ? Mathf.Lerp(.62f,.34f,night) : Mathf.Lerp(.74f,.64f,night);
            _skyFill.color=new Color(.76f,.86f,1f);_skyFill.intensity=interior?Mathf.Lerp(.40f,.22f,night):Mathf.Lerp(.42f,.26f,night);
            _bounceFill.color=new Color(1f,.92f,.78f);_bounceFill.intensity=interior?.24f:Mathf.Lerp(.35f,.12f,night);
            if(interior && oldRoom){_skyFill.intensity*=.88f;_bounceFill.intensity*=.84f;}
            if (daylightBlend > 0)
            {
                _sun.transform.rotation = Quaternion.Slerp(_sun.transform.rotation, TownDaylightRotation, daylightBlend);
                _sun.color = Color.Lerp(_sun.color, new Color(1,.99f,.97f), daylightBlend);
                _sun.intensity = Mathf.Lerp(_sun.intensity, _usesOutdoorDistrictShading ? 1.65f : 1.76f, daylightBlend);
                _sun.shadowStrength = Mathf.Lerp(_sun.shadowStrength, .83f, daylightBlend);
                _skyFill.intensity = Mathf.Lerp(_skyFill.intensity, .45f, daylightBlend);
                _bounceFill.color = Color.Lerp(_bounceFill.color, new Color(.92f,.96f,1f), daylightBlend);
                _bounceFill.intensity = Mathf.Lerp(_bounceFill.intensity, .30f, daylightBlend);
            }
            if (raining)
            {
                _sun.intensity *= .55f;
                _sun.shadowStrength *= .5f;
                _bounceFill.intensity *= .7f;
            }

            _bloom.intensity.Override(Mathf.Lerp(a.BloomIntensity, b.BloomIntensity, t));
            _bloom.threshold.Override(Mathf.Lerp(a.BloomThreshold, b.BloomThreshold, t));
            _grade.postExposure.Override(Mathf.Lerp(a.Exposure, b.Exposure, t) + (_usesOutdoorDistrictShading ? .16f : .32f) * daylightBlend);
            _grade.saturation.Override(Mathf.Lerp(a.Saturation, b.Saturation, t) + (interior ? 0 : (1-night)*(_usesOutdoorDistrictShading ? 3 : 5)));
            _grade.contrast.Override(Mathf.Lerp(a.Contrast, b.Contrast, t) - (_usesOutdoorDistrictShading ? 6 : 9) * daylightBlend);
            _vignette.intensity.Override(Mathf.Lerp(a.Vignette, b.Vignette, t));
            _grain.intensity.Override(Mathf.Lerp(a.FilmGrain, b.FilmGrain, t));

            float glow = Mathf.Lerp(0.08f, 1f, night);
            foreach (var (mat, baseEmission, daylight) in Mats.NightGlow)
            {
                if (mat != null) mat.SetColor("_EmissionColor", baseEmission * Mathf.Max(glow,daylight));
            }
            foreach (Light l in _lamps)
            {
                if (l != null) l.intensity = night * 1.8f;
            }
        }
    }
}
