using System;
using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Core.Common;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;

namespace PCShopSell.Game
{
    public sealed partial class GameController
    {
        private string _cityExitIntent;
        private PachinkoRoomView _pachinkoRoom;
        public bool InPachinkoRoom => Session?.CurrentPlace?.Id == CityLifeCatalog.PachinkoVenue;

        private PachinkoRoomView SyncPachinkoRoom()
        {
            if (!InPachinkoRoom)
            {
                ClearPachinkoRoom();
                return null;
            }
            if (_pachinkoRoom == null && World != null && World.Places.TryGetValue(CityLifeCatalog.PachinkoVenue, out var venue))
                _pachinkoRoom = new PachinkoRoomView(venue, Session.LiveLeisure?.Pachinko?.Machine);
            return _pachinkoRoom;
        }

        private void ClearPachinkoRoom()
        {
            _pachinkoRoom?.Dispose();
            _pachinkoRoom = null;
        }

        private bool TryPachinkoCounterWorker(PachinkoRoomView room, out CityPersonState worker, out Vector3 world)
        {
            worker = null;
            world = default;
            if (_crowd == null) return false;
            const float talkReach = 2.1f;
            float best = room.NearCounter ? float.PositiveInfinity : talkReach * talkReach;
            foreach (var person in Session.PeopleInPlace(CityLifeCatalog.PachinkoVenue))
            {
                if (!_crowd.TryLeisureReception(Session, person, out var position)) continue;
                var offset = room.OwnerWorld - position;
                float distance = offset.x * offset.x + offset.z * offset.z;
                if (distance >= best) continue;
                best = distance;
                worker = person;
                world = position + Vector3.up * 1.8f;
            }
            return worker != null;
        }

        private void InteractPachinkoRoom()
        {
            var room = SyncPachinkoRoom();
            if (room == null) return;
            if (room.TryNearbyMachine(out int machine, out _)) Ui.OpenPachinkoMachine(machine);
            else if (room.NearDoor) LeaveCurrentPlace();
            else if (room.NearCounter && Session.IsOwnedVenue(Session.CurrentPlace)) Ui.OpenVenueManagement(Session.CurrentPlace);
            else if (TryPachinkoCounterWorker(room, out var worker, out _)) Ui.OpenCityPerson(worker.PersonId);
            else if (room.NearCounter) Ui.Toast("柜台暂时没有店员。");
            else Ui.Toast("走近店员、机台或门口，再按 F。");
        }

        private bool TryGetPachinkoInteract(out Vector3 world, out string label)
        {
            var room = SyncPachinkoRoom();
            world = default;
            label = null;
            if (room == null) return false;
            if (room.TryNearbyMachine(out int machine, out world))
            {
                label = Ui.PachinkoCabinetHint(machine);
                return true;
            }
            if (room.NearDoor)
            {
                world = room.DoorWorld;
                label = "返回街上";
                return true;
            }
            if (room.NearCounter && Session.IsOwnedVenue(Session.CurrentPlace))
            {
                world = room.CounterWorld;
                label = "场馆管理";
                return true;
            }
            if (!TryPachinkoCounterWorker(room, out var worker, out world)) return false;
            label = "和" + Session.CityPerson(worker.PersonId).Name + "交谈";
            return true;
        }

        private SaveData _cityRealProgress;
        private int _cityRealSaveSlot;
        private string _cityRealCampaignId;
        private int? _pendingDistrictReveal, _districtRevealTier;
        private bool DistrictRevealActive => _districtRevealTier.HasValue;
        private const float DistrictRevealDeparture = .8f, DistrictOverviewArrival = 5.8f;
        private const float DistrictRevealPushIn = 7.4f, DistrictLandmarkArrival = 10f, DistrictRevealEnd = 13f;
        private const float DistrictOverviewYaw = 45f, DistrictOverviewPitch = 60f, DistrictLandmarkPitch = 43f;
        private float _districtRevealTime, _districtRestoreZoom, _districtStartZoom;
        private Vector2 _districtRestoreAngles, _districtStartAngles;
        private Vector3 _districtStartFocus, _districtLandmark;
        private Bounds _districtRevealBounds;
        private float _districtLandmarkZoom, _districtLandmarkYaw;

        private void QueueDistrictReveal(int tier)
        {
            _pendingDistrictReveal = tier;
            if (WorldCuesAllowed) SoundFx.Play(Sfx.LevelUp);
        }

        private bool BeginDistrictReveal(int tier)
        {
            var places = City.Places.Where(p => Session.DistrictTierOf(p) == tier).ToArray();
            if (places.Length == 0) return false;

            _districtRevealBounds = new Bounds(World.NodeWorld(places[0].NodeId), Vector3.zero);
            foreach (var place in places)
            {
                bool hasVisual = World.Places.TryGetValue(place.Id, out var visual);
                var entrance = hasVisual ? visual.Entrance : World.NodeWorld(place.NodeId);
                var center = hasVisual ? visual.LabelPos : entrance + Vector3.up * 4f;
                float width = Mathf.Max(6f, (float)Math.Max(place.Width, place.Depth) * 1.45f);
                _districtRevealBounds.Encapsulate(entrance);
                _districtRevealBounds.Encapsulate(new Bounds(center, new Vector3(width, 8f, width)));
            }
            string agencyId = City.AgencyDistrictFor(places[0].StreetId)?.agencyId
                ?? places.FirstOrDefault(p => p.Kind == PlaceKind.Agency)?.Id;
            string landmarkId = tier switch { 2 => "life_park", 3 => "home_tier3", _ => agencyId };
            _districtLandmark = _districtRevealBounds.center;
            _districtLandmarkZoom = 22f;
            _districtLandmarkYaw = DistrictOverviewYaw;
            if (landmarkId != null && World.Places.TryGetValue(landmarkId, out var landmark)
                || agencyId != null && World.Places.TryGetValue(agencyId, out landmark))
            {
                var building = landmark.BuildingBounds();
                _districtLandmark = building.center;
                _districtLandmarkZoom = Mathf.Max(15f, Mathf.Max(building.size.x, building.size.z) * .9f);
                float front = landmark.Root.transform.eulerAngles.y;
                float left = front - 40f, right = front + 40f;
                _districtLandmarkYaw = Mathf.Abs(Mathf.DeltaAngle(DistrictOverviewYaw, left)) <=
                    Mathf.Abs(Mathf.DeltaAngle(DistrictOverviewYaw, right)) ? left : right;
            }

            _districtStartFocus = _rig.Focus;
            _districtStartZoom = Cam.orthographicSize;
            Vector3 angles = Cam.transform.eulerAngles;
            _districtStartAngles = new Vector2(angles.y, angles.x);
            _districtRestoreAngles = new Vector2(CameraRig.Yaw, CameraRig.Pitch);
            _districtRestoreZoom = _rig.Size;
            _districtRevealTime = 0;
            _districtRevealTier = tier;
            Session.Time.Hold();
            Session.SetSteer(0, 0);
            Ui.CloseAllWindows();
            Ui.BeginDistrictReveal(DistrictUnlockTitle(tier));
            return true;
        }

        private bool UpdateDistrictReveal(float dt)
        {
            if (_pendingDistrictReveal is int pending)
            {
                // Give the player time to read the meeting's final reply before moving the camera.
                if (Ui.HasOpenConversation) return false;
                _pendingDistrictReveal = null;
                if (!BeginDistrictReveal(pending))
                {
                    Ui.CloseAllWindows();
                    ShowDistrictUnlocked(pending);
                    return true;
                }
            }
            if (_districtRevealTier is not int tier) return false;
            _districtRevealTime += dt;
            if (_districtRevealTime >= DistrictRevealEnd || _districtRevealTime > .35f && Input.GetKeyDown(KeyCode.Escape))
            {
                ResetDistrictReveal();
                ShowDistrictUnlocked(tier);
                return true;
            }

            float travel = Ease(DistrictRevealDeparture, DistrictOverviewArrival);
            float pushIn = Ease(DistrictRevealPushIn, DistrictLandmarkArrival);
            CameraRig.Yaw = Mathf.LerpAngle(Mathf.LerpAngle(_districtStartAngles.x, DistrictOverviewYaw, travel), _districtLandmarkYaw, pushIn);
            CameraRig.Pitch = Mathf.LerpAngle(Mathf.LerpAngle(_districtStartAngles.y, DistrictOverviewPitch, travel), DistrictLandmarkPitch, pushIn);
            var focus = Vector3.Lerp(Vector3.Lerp(_districtStartFocus, _districtRevealBounds.center, travel), _districtLandmark, pushIn);
            float aspect = Mathf.Max(.1f, Cam.aspect);
            float overviewZoom = DistrictOverviewZoom(aspect);
            float landmarkZoom = _districtLandmarkZoom / Mathf.Min(1f, aspect / 1.45f);
            _rig.Snap(focus, Mathf.Lerp(Mathf.Lerp(_districtStartZoom, overviewZoom, travel), landmarkZoom, pushIn));
            SyncViews(dt);
            Ui.SetDistrictRevealTitle(Ease(DistrictLandmarkArrival, DistrictLandmarkArrival + .6f));
            return true;

            float Ease(float start, float end) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, _districtRevealTime));
        }

        private float DistrictOverviewZoom(float aspect)
        {
            var rotation = Quaternion.Euler(DistrictOverviewPitch, DistrictOverviewYaw, 0f);
            var right = rotation * Vector3.right;
            var up = rotation * Vector3.up;
            var extents = _districtRevealBounds.extents;
            float halfWidth = Mathf.Abs(right.x) * extents.x + Mathf.Abs(right.z) * extents.z;
            float halfHeight = Mathf.Abs(up.x) * extents.x + Mathf.Abs(up.y) * extents.y + Mathf.Abs(up.z) * extents.z;
            return Mathf.Max(46f, Mathf.Max(halfWidth / aspect, halfHeight) * 1.12f + 5f);
        }

        private void ResetDistrictReveal()
        {
            _pendingDistrictReveal = null;
            if (!DistrictRevealActive) return;
            _districtRevealTier = null;
            Ui.EndDistrictReveal();
            Session.Time.Release();
            CameraRig.Yaw = _districtRestoreAngles.x;
            CameraRig.Pitch = _districtRestoreAngles.y;
            _rig.Snap(FocusPoint(_districtRestoreZoom), _districtRestoreZoom);
        }

        private static string DistrictUnlockTitle(int tier) =>
            GameText.Format("{0}已开放", GameText.Translate(GameSession.DistrictName(tier)));

        private void ShowDistrictUnlocked(int tier)
        {
            // An event already raised before the reveal remains pending behind the unlock notice.
            if (Session.PendingEvent is EventDef pending) OnEventRaised(pending);
            Ui.Popup(DistrictUnlockTitle(tier), GameText.Translate("现在可以去新片区逛街、看房和选店址。"));
        }

        private void RememberRealProgress()
        {
            if (Session == null || Session.IsCityLifeTest) return;
            _cityRealProgress = Session.CreateSave();
            _cityRealSaveSlot = ActiveSaveSlot;
            _cityRealCampaignId = _saveCampaignId;
        }
        private void OnCityPlaceEntered(PCShopSell.Core.World.Place place, string activityId)
        {
            if (place == null || Session.CurrentPlace != place) return;
            ShowEnteredPlace(place, activityId);
        }
        private void OnCityTravelRequested(CityTravelIntent intent)
        {
            if(intent==null)return;
            CancelCheckout();
            Session.CancelPlayerRestaurantWork();
            _pendingEnter=null;_cityExitIntent=null;Ui.CloseDock();
            if(Session.CurrentPlace?.Id==intent.TargetPlaceId){Session.ActivateCityTravel(intent.Id);return;}
            if(InRoom || InPachinkoRoom || InBarRoom)
            {
                Session.Time.SetPaused(false);
                _cityExitIntent=intent.Id;
                Interior?.CancelCityDoorWalk();ActiveResidence?.CancelBedWalk();
                _pachinkoRoom?.CancelDoorWalk();
                _barRoomWalk?.CancelDoorWalk();
                Ui.Toast("先走到门口，再沿城市路网前往；WASD可接管。 ");
            }
            else Session.ActivateCityTravel(intent.Id);
        }
        private void UpdateCityTravel(float dt)
        {
            if(_cityExitIntent==null)return;
            if(Session.CityIntent==null||Session.CityIntent.Id!=_cityExitIntent||Session.IsGameOver||Session.IsWorking)
            {
                _cityExitIntent=null;
                Interior?.CancelCityDoorWalk();
                ActiveResidence?.CancelBedWalk();
                _pachinkoRoom?.CancelDoorWalk();
                _barRoomWalk?.CancelDoorWalk();
                return;
            }
            if(!Session.Time.IsRunning||Ui.AnyModalOpen)return;
            float walkDt=IndoorWalkDelta(dt);
            int result = InInterior ? Interior.WalkToDoor(walkDt)
                : InHome || InVisit ? ActiveResidence.WalkToDoor(walkDt)
                : SyncBarRoomWalk()?.WalkToDoor(walkDt) ?? SyncPachinkoRoom()?.WalkToDoor(walkDt) ?? 1;
            if(result==0)return;
            string intent=_cityExitIntent;_cityExitIntent=null;
            if(result<0){Session.CancelCityTravel();Ui.Toast("出门路线被家具挡住了，请清出通道后重新前往。");return;}
            if(InInterior)Interior.StepBackInside();
            if(Session.CurrentPlace==Session.Home)Session.PrepareCityClothingDeparture(Session.CityOutdoorTemperature(Session.Clock.Now.TotalMinutes));
            Session.Leave();
            Session.ActivateCityTravel(intent);
        }
        public void StartCityLifePreset(string scenario)
        {
            if(Session==null||!Session.CanSave){Ui.Toast("请先处理当前事件，再进入独立测试档。");return;}
            RememberRealProgress();
            var next=GameSession.CreateCityLifePreset(City,scenario);
            StartSession(next);Ui.CloseAllWindows();
            Ui.Toast("城市生活测试档："+scenario+"。保存使用独立测试槽，可从验收面板返回原进度。");
        }
        public void LoadCityLifeTestPreset()
        {
            if(Session!=null&&!Session.CanSave){Ui.Toast("请先处理当前事件。");return;}
            var next=SaveStore.LoadCityLifeTest(City);
            if(next==null){Ui.Toast("没有可读取的测试档，原文件保留。");return;}
            RememberRealProgress();
            StartSession(next);Ui.CloseAllWindows();Ui.Toast("已读取独立城市生活测试档。");
        }
        public void ReturnFromCityLifePreset()
        {
            if(_cityRealProgress==null){Ui.Toast("没有本次会话的原进度快照，请从主菜单加载正式存档。");return;}
            var data=_cityRealProgress;_cityRealProgress=null;StartSession(GameSession.Load(City,data),_cityRealSaveSlot,_cityRealCampaignId);Ui.CloseAllWindows();
            Ui.Toast("已返回进入测试档前的原进度。");
        }
    }
}
