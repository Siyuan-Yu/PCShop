using PCShopSell.Core.Session;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.Runtime
{
    // A live two-shot keeps the original venue, player squad and car in the season souvenir.
    internal sealed class ChampionshipFilm : MonoBehaviour
    {
        private Camera _camera;
        private SpriteRenderer _championCrest;
        private RenderTexture _frame;
        private FiveAsidePitch _pitch;
        private Transform _stage, _car, _cup, _driver;
        private MotorWheelMotion _carWheels;
        private float _time;
        private bool _ready;

        internal System.Action Finished;
        private GameObject _replayTrack;

        internal void Replay()
        {
            _time = 0;
            _carWheels?.ResetTracking();
            _ready = true;
            Draw();
        }

        internal void Hold() => _ready = false;
        internal RenderTexture Frame => _frame;

        internal void Begin(Camera source, Transform finish, SportSeason season, RawImage image)
        {
            _camera = new GameObject("ChampionshipCamera").AddComponent<Camera>();
            _camera.CopyFrom(source);
            _camera.enabled = false;
            _frame = RenderTexture.GetTemporary(1280, 720, 24);
            _camera.targetTexture = _frame;
            _camera.aspect = 16f / 9;
            _camera.cullingMask &= ~((1 << 5) | (1 << ShopBeacon.StreetPropertyEffectLayer));
            image.texture = _frame;
            _stage = new GameObject("ChampionshipStaging").transform;
            if (season.Football)
            {
                _pitch = new FiveAsidePitch(_stage, _camera, season.Squad);
                _stage.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            }
            else
            {
                if (finish == null || !finish.gameObject.activeInHierarchy)
                {
                    _replayTrack = new GameObject("ChampionshipReplayCircuit");
                    var track = _replayTrack.AddComponent<RaceTrackView>();
                    track.Build(RaceTracks.Get("race_3"), false);
                    track.transform.position += new Vector3(12000, 0, 12000);
                    finish = track.transform.Find("CircuitScenery/StartingGantry");
                }
                _stage.SetPositionAndRotation(finish.position, finish.rotation);
                var model = MotorCatalog.Get(season.LastCar);
                _car = MotorVisual.BuildDriven(_stage, model, MotorVisual.Paint(model.Id), out _carWheels);
                _driver = Prims.Figure(_stage,"领奖车手",ArtDirection.Clay,ArtDirection.Cream,1,FigureAppearance.Player).transform;
                _driver.localPosition = new Vector3(-1.65f,.23f,2);
                _driver.localRotation = Quaternion.Euler(0,218,0);
            }
            _cup = new GameObject("ChampionsCup").transform;
            _cup.SetParent(_stage,false);
            var gold = Mats.Lit(ArtDirection.Hex("E8B84D"));
            Prims.Shape(PrimitiveType.Cylinder,_cup,"Base",Vector3.zero,new Vector3(.25f,.045f,.25f),Mats.Lit(ArtDirection.Ink));
            Prims.Shape(PrimitiveType.Cylinder,_cup,"Stem",Vector3.up*.13f,new Vector3(.08f,.09f,.08f),gold);
            Prims.Shape(PrimitiveType.Sphere,_cup,"Cup",Vector3.up*.30f,new Vector3(.36f,.28f,.36f),gold);
            Prims.Shape(PrimitiveType.Cylinder,_cup,"Rim",Vector3.up*.41f,new Vector3(.39f,.022f,.39f),gold);
            foreach (int side in new[] {-1,1})
                Prims.Shape(PrimitiveType.Sphere,_cup,"Handle",new Vector3(.19f*side,.32f,0),new Vector3(.14f,.12f,.07f),gold);
            if (season.Football)
            {
                Prims.Box(_cup, "CupStand", new Vector3(0,-.33f,0), new Vector3(.46f,.57f,.46f), Mats.Lit(ArtDirection.Ink));
                var badge = new GameObject("冠军队徽");
                badge.transform.SetParent(_camera.transform, false);
                _championCrest = badge.AddComponent<SpriteRenderer>();
                _championCrest.sprite = LeagueCrests.Get(season.Crest(0));
                _championCrest.sortingOrder = 100;
            }
            Draw();
            _ready = true;
        }
        private void Update()
        {
            if (!_ready || _time >= 4) return;
            _time = Mathf.Min(4, _time + UnityEngine.Time.unscaledDeltaTime);
            Draw();
            if (_time >= 4) Finished?.Invoke();
        }
        private void Draw()
        {
            bool portrait = _time >= 1.6f;
            _cup.gameObject.SetActive(portrait);
            if (_pitch != null)
            {
                var field = _pitch.FrameChampions(_time);
                _cup.position = field.TransformPoint(new Vector3(0,.65f,-.85f));
            }
            else
            {
                _driver.gameObject.SetActive(portrait);
                _car.localPosition = new Vector3(0,.23f,portrait ? 2 : Mathf.Lerp(-9,2,_time/1.6f));
                _carWheels?.Advance(_car.localPosition, Vector3.forward);
                _cup.localPosition = _driver.localPosition + new Vector3(-.2f,1.7f,-.22f);
                if (portrait) _driver.GetComponent<FigureMotion>()?.SetReachPose(_cup.position,1,0,false);
                var target = _car.position + Vector3.up*.9f;
                _camera.orthographic = false; _camera.fieldOfView = portrait ? 36 : 48;
                _camera.transform.position = _stage.TransformPoint(portrait ? new Vector3(-6,2.65f,8.4f) : new Vector3(5,2.8f,7));
                _camera.transform.LookAt(target + (portrait ? -_stage.right*.8f : Vector3.zero));
            }
            if (_championCrest != null)
            {
                _championCrest.enabled = portrait;
                float depth = _camera.nearClipPlane + .25f;
                var anchor = _camera.ViewportToWorldPoint(new Vector3(.085f, .85f, depth));
                var top = _camera.ViewportToWorldPoint(new Vector3(.085f, 1f, depth));
                _championCrest.transform.position = anchor;
                _championCrest.transform.localScale = Vector3.one * Vector3.Distance(top, anchor);
            }
            _camera.Render();
        }
        private void OnDestroy()
        {
            if (_camera != null) _camera.targetTexture = null;
            _pitch?.Close();
            if (_replayTrack != null) { _replayTrack.SetActive(false); Kill.It(_replayTrack); }
            if (_stage != null) { _stage.gameObject.SetActive(false); Kill.It(_stage.gameObject); }
            if (_camera != null) Kill.It(_camera.gameObject);
            if (_frame != null) RenderTexture.ReleaseTemporary(_frame);
        }
    }
}
