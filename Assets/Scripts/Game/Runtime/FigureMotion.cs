using System.Collections.Generic;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    public enum FigureWorkAction { None, Cook, Plate, Serve, Clear, Assemble }
    internal enum FigureInteraction
    {
        None, Checkout, Register, Cash, Scan, Look, Take, PutBack, StockBox,
        PetFeed, PetWater, PetClean, Inspect, Repair, Paint, Greet, Type,
        DisinfectSpray, DisinfectWipe, Stocktake
    }

    /// <summary>Procedural poses for the miniature figures. Only the visual rig moves; gameplay roots stay on the ground.</summary>
    public sealed class FigureMotion : MonoBehaviour
    {
        private const float WalkCycleDistance = .88f;
        private const float WalkSupportFraction = .60f;
        private const float RunCycleDistance = 1.65f;
        private const float RunSupportFraction = .40f;
        private float _runBlend;
        private const float ChopstickReach = .18f;
        private static readonly Vector3 ChopstickGrip = new Vector3(0, -.033f, 0);
        private static readonly List<FigureMotion> Active = new List<FigureMotion>();
        private Transform _visual, _head;
        private bool _paintedSample;
        private PlayerCharacterModel _character;
        private Transform _hairTailL, _hairTailR;
        private Transform _garmentHem;
        private readonly Transform[] _hips = new Transform[2], _knees = new Transform[2], _feet = new Transform[2], _arms = new Transform[2], _hands = new Transform[2];
        private readonly Transform[] _elbows = new Transform[2];
        private Vector3 _previousPosition;
        private float _phase, _blend, _idleTime, _scale;
        private Vector3 _baseVisualScale;
        private float _baseScale, _quarterWeight;
        private bool _sampled, _locomotion = true;
        private bool _seated;
        private Transform _scooter;
        private float _furnitureSeatHeight, _furnitureSeatBlend;
        private (float progress, float surface, Vector3 braceHand, Vector3 standing, int braceArm)? _bedWakePose;
        private Vector3? _diningFoodPosition;
        private float _diningPhase;
        private GameObject _diningChopsticks;
        private Vector3? _drinkPosition;
        private GameObject _drinkCup;
        private int _refreshmentGuest;
        private Vector3 _reachTarget;
        private float _reachWeight, _reachCrouch;
        private bool _reachBoth;
        private float _handSpacing;
        private float _kickFollowThrough;
        private float _victoryRaise;

        internal void SetFootballVictory(float raise)
        {
            if (Mathf.Approximately(_victoryRaise, raise)) return;
            _victoryRaise = raise;
            ApplyPose();
        }
        private int _reachArm = 1;
        private FigureWorkAction _workAction;
        private GameObject _spatula, _screwdriver;
        private const float SpatulaReach = .445f;
        private static readonly Quaternion SpatulaInHand = Quaternion.Euler(135f, 0, 0);
        private static readonly Vector3 SpatulaGrip = SpatulaInHand * new Vector3(-.019f, .024f, .060f);
        private Vector3? _cookingPan;
        private float _cookAmount, _cookTime;
        private bool _cookingJointsPosed;

        internal void SetCookingPan(Vector3 pan) => _cookingPan = pan;
        private FigureInteraction _interaction;
        private Vector3? _interactionTarget;
        private float _interactionTime, _interactionDuration;
        private GameObject _interactionProp;
        private FigureInteraction _interactionPropKind;
        private GameObject _sprayBottle, _cleaningCloth, _stocktakeBoard, _stocktakePencil;
        private bool _sprayEmitted;
        private Transform _carriedItem;
        private GameObject _flyerInHand;
        private bool CanUseWorkPose => !InteractionPlaying && !_bedWakePose.HasValue && _scooter == null && !_seated
                && _furnitureSeatBlend <= 0 && _reachWeight <= 0 && _blend < .1f;
        internal bool InteractionPlaying => _interaction != FigureInteraction.None;
        internal bool InteractionContact => !InteractionPlaying || _interactionTime >= _interactionDuration * .55f;

        internal void HoldItem(Transform item) => _carriedItem = item;

        internal void EquipFlyers()
        {
            MakeFlyer(_hands[0], "FlyerStack", .032f);
            _flyerInHand = MakeFlyer(_hands[1], "HandoutFlyer", .006f);
            ApplyPose();

            GameObject MakeFlyer(Transform hand, string name, float thickness)
            {
                var paper = new GameObject(name);
                var grip = paper.transform;
                grip.SetParent(hand, false);
                grip.localPosition = new Vector3(0, -.086f, .037f);
                grip.localRotation = Quaternion.Euler(72f, 0, 0);

                Prims.Box(grip, "Paper", Vector3.zero, new Vector3(.185f, thickness, .265f), Mats.Lit(ArtDirection.Cream));
                float face = thickness * .5f + .0015f;
                Prims.Box(grip, "PrintedHeader", new Vector3(0, face, .077f),
                    new Vector3(.156f, .003f, .047f), Mats.Lit(ArtDirection.Blue));
                Prims.Box(grip, "PrintedIllustration", new Vector3(-.043f, face, -.026f),
                    new Vector3(.063f, .003f, .118f), Mats.Lit(ArtDirection.Clay));
                for (int i = 0; i < 3; i++)
                    Prims.Box(grip, "PrintedLine", new Vector3(.042f, face, .019f - i * .032f),
                        new Vector3(.056f, .003f, .010f), Mats.Lit(ArtDirection.Ink));
                return paper;
            }
        }

        private void ApplyFlyerPose()
        {
            const float cycleLength = 3.45f;
            float step = _idleTime / cycleLength;
            float phase = Mathf.Repeat(step, 1);
            float direction = Mathf.FloorToInt(step) % 2 == 0 ? 1 : -1;
            float pick = WakeEase(phase, .08f, .23f) - WakeEase(phase, .26f, .46f);
            float offer = WakeEase(phase, .26f, .50f) - WakeEase(phase, .72f, .96f);
            LeanAtHips(Quaternion.Euler(7 * pick + 5 * offer, 12 * offer * direction, 0));
            _head.localRotation = Quaternion.Euler(20 * pick, -15 * pick + 11 * offer * direction, 0);

            HoldPaper(0, new Vector3(-.17f, .94f, .20f), Quaternion.Euler(-68, -12, 0));
            Vector3 rightGrip = new Vector3(.235f, .78f, .09f)
                + pick * new Vector3(-.36f, .255f, .19f)
                + offer * new Vector3(.03f + .088f * direction, .265f, .33f);
            HoldPaper(1, rightGrip, Quaternion.Euler(-47 - 27 * pick - 15 * offer, 16 * offer * direction, -10 * offer));
            bool hasSheet = phase >= .23f && phase < .71f;
            if (_flyerInHand.activeSelf != hasSheet) _flyerInHand.SetActive(hasSheet);

            void HoldPaper(int side, Vector3 wrist, Quaternion grip)
            {
                AimLimb(_arms[side], _elbows[side], _hands[side], wrist,
                    new Vector3(side == 0 ? -.6f : .6f, -1, 0));
                _hands[side].localRotation = Quaternion.Inverse(_arms[side].localRotation * _elbows[side].localRotation) * grip;
            }
        }

        public string ActivityKind { get; set; }
        public int ActivityOption { get; set; } = -1;
        public FigureWorkAction WorkAction
        {
            get => _workAction;
            set
            {
                if (_workAction == value) return;
                if (value == FigureWorkAction.Cook && _cookAmount == 0) _cookTime = 0;
                // Switching directly from the stove to another job cancels the old reach.
                if (value != FigureWorkAction.Cook && value != FigureWorkAction.None) _cookAmount = _cookTime = 0;
                _workAction = value;
                if (value == FigureWorkAction.Cook && _spatula == null) _spatula = CreateWorkTool(true);
                if (value == FigureWorkAction.Assemble && _screwdriver == null) _screwdriver = CreateWorkTool(false);
                ApplyPose();
            }
        }
        public bool Seated
        {
            get=>_seated;
            set{if(_seated==value)return;_seated=value;if(_visual!=null)ApplyPose();}
        }

        public Transform Torso { get; private set; }
        internal FigureAppearance Appearance { get; private set; }
        public Transform ReachingHand => _hands[_reachArm];

        internal void SetFurnitureSeatPose(float height, float blend)
        {
            _furnitureSeatHeight = height;
            _furnitureSeatBlend = blend;
            ApplyPose();
        }

        internal void SetVenueSeatHeight(float height)
        {
            float blend = height > 0 ? 1f : 0f;
            if (_furnitureSeatHeight != height || _furnitureSeatBlend != blend)
                SetFurnitureSeatPose(height, blend);
        }

        internal void OfferSeatedHand(Vector3 target, float amount)
        {
            Vector3 resting = Torso.InverseTransformPoint(_hands[0].position);
            Vector3 wrist = Vector3.Lerp(resting, Torso.InverseTransformPoint(target), amount);
            AimLimb(_arms[0], _elbows[0], _hands[0], wrist, new Vector3(-1, -1, 0));
        }

        internal void PoseCoasterHands(Transform car, float seatX, float raised)
        {
            for (int arm = 0; arm < 2; arm++)
            {
                int side = arm == 0 ? -1 : 1;
                var bar = Torso.InverseTransformPoint(car.TransformPoint(new Vector3(seatX + side * .19f, .84f, .33f)));
                var up = _arms[arm].localPosition + new Vector3(side * .15f, .54f, .06f);
                AimLimb(_arms[arm], _elbows[arm], _hands[arm], Vector3.Lerp(bar, up, raised), new Vector3(side, 0, -.4f));
            }
        }

        internal void GripRidePole(Vector3 pole)
        {
            AimLimb(_arms[1], _elbows[1], _hands[1], Torso.InverseTransformPoint(pole), new Vector3(1, -1, 0));
        }

        internal Vector3 PoseRingThrow(float progress)
        {
            float lift = Mathf.Sin(Mathf.Clamp01(progress) * Mathf.PI);
            Vector3 wrist = _arms[1].localPosition + Vector3.Lerp(new Vector3(.04f, -.38f, .10f),
                new Vector3(.03f, .08f, .51f), lift);
            AimLimb(_arms[1], _elbows[1], _hands[1], wrist, new Vector3(1, -1, 0));
            return _hands[1].position;
        }

        internal static float WakeEase(float progress, float start, float end) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, progress));

        internal void SetBedWakePose(float progress, float surface, Vector3 braceHand, Vector3 standing, int braceArm)
        {
            _bedWakePose = (progress, surface, braceHand, standing, braceArm);
            ApplyPose();
        }

        internal void ClearBedWakePose()
        {
            if (!_bedWakePose.HasValue) return;
            _hands[_bedWakePose.Value.braceArm].localRotation = Quaternion.identity;
            _bedWakePose = null;
            _head.localRotation = Quaternion.identity;
            ApplyPose();
        }

        internal void SetDiningSeatPose(float height, Vector3? foodPosition, int guestId)
        {
            if (_furnitureSeatHeight == height && _furnitureSeatBlend == 1f && _diningFoodPosition == foodPosition) return;
            _diningFoodPosition = foodPosition;
            _diningPhase = Mathf.Repeat(guestId * .618034f, 1f);
            if (foodPosition.HasValue && _diningChopsticks == null)
            {
                _diningChopsticks = new GameObject("DiningChopsticks");
                _diningChopsticks.transform.SetParent(_hands[1], false);
                _diningChopsticks.transform.localPosition = ChopstickGrip;
                var wood = Mats.Lit(ArtDirection.Wood);
                foreach (float x in new[] { -.011f, .011f })
                    Prims.Box(_diningChopsticks.transform, "Chopstick", new Vector3(x, 0, ChopstickReach * .5f),
                        new Vector3(.009f, .009f, ChopstickReach), wood);
            }
            if (_diningChopsticks != null) _diningChopsticks.SetActive(foodPosition.HasValue);
            if (!foodPosition.HasValue) _hands[1].localRotation = Quaternion.identity;
            SetFurnitureSeatPose(height, 1f);
        }

        internal void SetVenueRefreshment(float height, Vector3? food, Vector3? drink, int guestId)
        {
            if (!food.HasValue && _diningFoodPosition.HasValue) SetDiningSeatPose(height, null, guestId);
            if (_drinkPosition != drink || _refreshmentGuest != guestId)
            {
                _drinkPosition = drink;
                _refreshmentGuest = guestId;
                if (drink.HasValue && _drinkCup == null)
                {
                    _drinkCup = new GameObject("BarDrink");
                    _drinkCup.transform.SetParent(transform, false);
                    Prims.Shape(PrimitiveType.Cylinder, _drinkCup.transform, "Glass",
                        Vector3.up * .082f, new Vector3(.154f, .082f, .154f), Mats.Lit(ArtDirection.Hex("BC8448")));
                    Prims.Shape(PrimitiveType.Cylinder, _drinkCup.transform, "Rim",
                        Vector3.up * .162f, new Vector3(.158f, .015f, .158f), Mats.Lit(ArtDirection.Hex("F6D494")));
                }
                if (_drinkCup != null) _drinkCup.SetActive(drink.HasValue);
                if (!drink.HasValue) _hands[1].localRotation = Quaternion.identity;
            }
            if (food.HasValue) SetDiningSeatPose(height, food, guestId);
            else SetVenueSeatHeight(height);
        }

        internal void SetScooterPose(Transform scooter)
        {
            if (ReferenceEquals(_scooter, scooter)) return;
            _scooter = scooter;
            if (scooter == null)
                foreach (var hand in _hands) hand.localRotation = Quaternion.identity;
            ResetMotion();
        }

        public float WalkBlend => _blend;
        public bool LocomotionEnabled
        {
            get => _locomotion;
            set { if (_locomotion == value) return; _locomotion = value; ResetMotion(); }
        }

        internal void Initialize(Transform visual, Transform torso, float scale, FigureAppearance appearance)
        {
            _visual = visual;
            Torso = torso;
            _head = torso.Find("Head");
            _character = GetComponent<PlayerCharacterModel>();
            _paintedSample = _character.PaintedSample;
            if (_paintedSample)
            {
                _hairTailL = _head.Find("HairTailL");
                _hairTailR = _head.Find("HairTailR");
                _garmentHem = visual.Find("GarmentHem");
            }
            _baseScale = _scale = scale;
            _baseVisualScale = visual.localScale;
            Appearance = appearance;
            for (int i = 0; i < 2; i++)
            {
                string side = i == 0 ? "L" : "R";
                _hips[i] = visual.Find("Hip" + side);
                _knees[i] = _hips[i].Find("Knee" + side);
                _feet[i] = _knees[i].Find("Foot" + side);
                _arms[i] = torso.Find("Shoulder" + side);
                _elbows[i] = _arms[i].Find("Elbow");
                _hands[i] = _elbows[i].Find("Hand");
            }
            if (!Active.Contains(this)) Active.Add(this); // Also register in edit-mode rendering.
            ResetMotion();
        }

        public void SetReachPose(Vector3 target, float weight, float crouch, bool leftHand)
        {
            _reachBoth = false;
            _reachTarget = target;
            _reachWeight = weight;
            _reachCrouch = crouch;
            _reachArm = leftHand ? 0 : 1;
            ApplyPose();
        }

        internal void SetFootballCatchPose(Vector3 target, float weight, float crouch)
            => SetTwoHandReach(target,weight,crouch,.12f);

        internal void SetTwoHandReach(Vector3 target, float weight, float crouch, float spacing)
        {
            _reachBoth = true;
            _handSpacing = spacing;
            _reachTarget = target;
            _reachWeight = weight;
            _reachCrouch = crouch;
            ApplyPose();
        }

        internal void ApplyFootballSlide(float remaining)
        {
            float amount = Mathf.Clamp01(Mathf.Min((1 - remaining) * 6, remaining * 6));
            Torso.localRotation = Quaternion.Euler(-32 * amount, 0, -18 * amount);
            Vector3 pelvis = Vector3.up * _hips[0].localPosition.y;
            Torso.localPosition = pelvis - Torso.localRotation * pelvis;
            _hips[0].localRotation = Quaternion.Euler(-88 * amount, 0, -8 * amount);
            _knees[0].localRotation = Quaternion.Euler(6 * amount, 0, 0);
            _hips[1].localRotation = Quaternion.Euler(-82 * amount, 0, 14 * amount);
            _knees[1].localRotation = Quaternion.Euler(52 * amount, 0, 0);
            _arms[0].localRotation = Quaternion.Euler(45 * amount, 0, -18 * amount);
            _arms[1].localRotation = Quaternion.Euler(-23 * amount, 0, 18 * amount);
            float ankle = Mathf.Min(_feet[0].position.y, _feet[1].position.y) - transform.position.y;
            _visual.localPosition += Vector3.up * ((.10f - ankle) * amount);
        }

        internal void SetKickPose(float followThrough)
        {
            if (Mathf.Approximately(_kickFollowThrough, followThrough)) return;
            _kickFollowThrough = followThrough;
            ApplyPose();
        }

        private GameObject CreateWorkTool(bool cooking)
        {
            var tool = new GameObject(cooking ? "CookingSpatula" : "AssemblyScrewdriver");
            tool.transform.SetParent(_hands[1], false);
            if (!cooking && _paintedSample) tool.transform.localScale = Vector3.one * .78f;
            var steel = Mats.Lit(new Color(.73f, .76f, .79f));
            if (cooking)
            {
                tool.transform.localPosition = SpatulaGrip;
                PropForms.Tube(tool.transform, "Handle", Vector3.back * .019f, Vector3.forward * .10f, .023f, Mats.Lit(ArtDirection.Wood));
                PropForms.Tube(tool.transform, "Shaft", Vector3.forward * .095f, Vector3.forward * (SpatulaReach - .035f), .012f, steel);
                Prims.Box(tool.transform, "Blade", Vector3.forward * SpatulaReach, new Vector3(.079f, .012f, .083f), steel);
            }
            else
            {
                Prims.Box(tool.transform, "Handle", new Vector3(0, -.02f, .04f), new Vector3(.075f, .075f, .12f),
                    Mats.Lit(new Color(.9f, .5f, .14f)));
                Prims.Box(tool.transform, "Bit", new Vector3(0, -.02f, -.07f), new Vector3(.033f, .033f, .13f), steel);
            }
            return tool;
        }

        public void ClearReachPose()
        {
            if (_reachWeight <= 0) return;
            _reachWeight = 0;
            ResetMotion();
        }

        internal bool PlayInteraction(FigureInteraction action, Vector3? target = null)
        {
            if (_visual == null || !isActiveAndEnabled || _scooter != null || _bedWakePose.HasValue
                || _seated || _furnitureSeatBlend > 0 || _reachWeight > 0) return false;
            if (_interaction == action && _interactionTarget == target) return true;
            StopInteraction();
            _interaction = action;
            _interactionTarget = target;
            _interactionTime = 0;
            _sprayEmitted = false;
            _interactionDuration = action switch
            {
                FigureInteraction.Look => .32f,
                FigureInteraction.Take or FigureInteraction.PutBack => .53f,
                FigureInteraction.Cash or FigureInteraction.Scan or FigureInteraction.Greet => .65f,
                FigureInteraction.Repair or FigureInteraction.Paint or FigureInteraction.Type => 1.08f,
                FigureInteraction.DisinfectWipe => 1.12f,
                FigureInteraction.Stocktake => 1.42f,
                _ => .88f
            };
            _previousPosition = transform.position;
            _sampled = true;
            return true;
        }

        internal void CancelInteraction(FigureInteraction action)
        {
            if (_interaction != action || !InteractionPlaying) return;
            StopInteraction();
            ApplyPose();
        }

        private void StopInteraction()
        {
            if (!InteractionPlaying) return;
            switch (_interaction)
            {
                case FigureInteraction.DisinfectSpray: _sprayBottle?.SetActive(false); break;
                case FigureInteraction.DisinfectWipe: _cleaningCloth?.SetActive(false); break;
                case FigureInteraction.Stocktake:
                    _stocktakeBoard?.SetActive(false);
                    _stocktakePencil?.SetActive(false);
                    break;
            }
            _interaction = FigureInteraction.None;
            _head.localRotation = Quaternion.identity;
            if (_interactionProp != null) _interactionProp.SetActive(false);
        }

        private void OnEnable() { if (!Active.Contains(this)) Active.Add(this); ResetMotion(); }
        private void OnDisable()
        {
            Active.Remove(this);
            _sampled = false;
            _cookAmount = _cookTime = 0;
            if (_spatula != null) _spatula.SetActive(false);
            if (_screwdriver != null) _screwdriver.SetActive(false);
            _cookingPan = null;
            StopInteraction();
        }
        private void OnDestroy() => Active.Remove(this);

        // Called after all world/interior movement, including the editor smoke simulation.
        public bool PresentationAnimation {get;set;}
        internal bool SportsLocomotion { get; set; }
        public static void AdvanceAll(float dt, bool animateIdle, Vector3? paintedStreet = null)
        {
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                var motion = Active[i];
                if (motion == null) { Active.RemoveAt(i); continue; }
                if (motion.SportsLocomotion) continue;
                if (!motion.isActiveAndEnabled) { motion.ResetMotion(); continue; }
                motion.ApplyStreetProportions(paintedStreet);
                motion.Advance(dt, animateIdle || motion.PresentationAnimation);
            }
        }

        private void ApplyStreetProportions(Vector3? center)
        {
            if (_visual == null) return;
            if (_paintedSample) return;
            float weight = 0;
            if (center.HasValue && !_seated && _scooter == null)
            {
                var delta = transform.position - center.Value;
                weight = Mathf.SmoothStep(1,0,Mathf.InverseLerp(22*22,36*36,delta.sqrMagnitude));
            }
            if (Mathf.Approximately(weight,_quarterWeight)) return;
            _quarterWeight = weight;
            // Readable heads and sleeves at street distance. Keep footsteps and
            // the stride solver on the same scale as the visible legs.
            float height = 1+.13f*weight;
            float width = 1+.18f*weight;
            _scale = _baseScale*height;
            _visual.localScale = Vector3.Scale(_baseVisualScale,new Vector3(width,height,width));
            _head.localScale = Vector3.one*(1+.16f*weight);
        }

        public void ResetMotion()
        {
            StopInteraction();
            _sampled = false;
            _victoryRaise = 0;
            _phase = _blend = _runBlend = 0;
            if (_visual != null) ApplyPose(-1);
        }

        public void Advance(float dt, bool animateIdle = true)
        {
            if (_visual == null || _scooter != null || dt <= 0) return;
            Vector3 position = transform.position;
            if (!_sampled)
            {
                _previousPosition = position;
                _sampled = true;
            }
            Vector3 delta = position - _previousPosition;
            delta.y = 0;
            _previousPosition = position;
            float distance = delta.magnitude;
            float scale = Mathf.Max(.1f, _scale * Mathf.Abs(transform.lossyScale.x));
            // Loading, entering a room and teleporting must never become a giant stride.
            if (distance > Mathf.Max(2f, dt * 18f) * scale)
            {
                StopInteraction();
                _blend = _phase = _runBlend = 0;
                ApplyPose(-1);
                return;
            }
            bool moving = _locomotion && distance > .0001f * scale;
            bool wasInteracting = InteractionPlaying;
            if (wasInteracting)
            {
                _interactionTime += dt;
                if (moving || _interactionTime >= _interactionDuration || _reachWeight > 0
                    || _seated || _furnitureSeatBlend > 0 || _bedWakePose.HasValue) StopInteraction();
            }
            if (!moving && !animateIdle && !wasInteracting) return;
            float blendDt = Mathf.Min(dt, .1f);
            _blend = Mathf.MoveTowards(_blend, moving ? 1 : 0, blendDt * (moving ? 9f : 5f));
            if (SportsLocomotion)
            {
                float run = moving ? Mathf.InverseLerp(1.2f, 3.6f, distance / (dt * scale)) : 0;
                _runBlend = Mathf.MoveTowards(_runBlend, run, blendDt * 8f);
            }
            if (moving)
            {
                // Distance-driven steps, capped only for accelerated simulation to keep limbs readable.
                float stride = Mathf.Lerp(WalkCycleDistance, RunCycleDistance, _runBlend);
                float maxCadence = Mathf.Lerp(3.2f, 4.4f, _runBlend);
                float cycles = Mathf.Min(distance / (stride * scale), dt * maxCadence);
                _phase = Mathf.Repeat(_phase + cycles, 1f);
            }
            if (animateIdle)
            {
                _idleTime += blendDt;
                bool cooking = _workAction == FigureWorkAction.Cook && !moving && CanUseWorkPose;
                _cookAmount = Mathf.MoveTowards(_cookAmount, cooking ? 1f : 0f, blendDt * (cooking ? 3f : 4f));
                if (cooking) _cookTime += blendDt;
            }
            ApplyPose(blendDt);
        }

        private Transform _patrolLamp;
        internal Quaternion PatrolFacing { get; set; } = Quaternion.identity;

        internal Transform EquipPatrolLamp()
        {
            _patrolLamp = new GameObject("PatrolFlashlight").transform;
            _patrolLamp.SetParent(_hands[1], false);
            _patrolLamp.localPosition = new Vector3(.012f, -.043f, .055f);
            var metal = Mats.Lit(new Color(.24f, .27f, .30f), .48f, .45f);
            void Ring(string name, float z, float diameter, float length, Material material)
            {
                var part = Prims.Shape(PrimitiveType.Cylinder, _patrolLamp, name, Vector3.forward*z,
                    new Vector3(diameter, length*.5f, diameter), material);
                part.transform.localRotation = Quaternion.Euler(90, 0, 0);
            }
            Ring("Grip", .016f, .069f, .19f, metal);
            Ring("Head", .12f, .10f, .075f, metal);
            Ring("Lens", .16f, .087f, .009f,
                Mats.Glow(new Color(1f,.91f,.68f), new Color(1f,.85f,.52f), false));
            ApplyPose();
            return _patrolLamp;
        }

        private void ApplyPose(float garmentStep = 0)
        {
            // The ordinary standing/walking poses inherit the head and wrists from the previous frame.
            if (_cookingJointsPosed)
            {
                _head.localRotation = Quaternion.identity;
                _hands[1].localRotation = Quaternion.identity;
                _cookingJointsPosed = false;
            }
            ApplySkeletonPose();
            if (_flyerInHand != null) ApplyFlyerPose();
            _character.SetBedClothingPose(_bedWakePose.HasValue);
            if (_patrolLamp != null)
            {
                float swing = Mathf.Sin(_phase * 2f * Mathf.PI) * _blend;
                var grip = _arms[1].localPosition + new Vector3(.045f, -.30f + .018f * swing, .17f + .048f * swing);
                AimLimb(_arms[1], _elbows[1], _hands[1], grip, new Vector3(.7f, -1, 0));
                _patrolLamp.rotation = PatrolFacing;
            }
            if (_garmentHem != null)
            {
                float seated = _seated ? 1 : _furnitureSeatBlend;
                float forwardLeg = Mathf.Min(0, Mathf.Min(Mathf.DeltaAngle(0, _hips[0].localEulerAngles.x), Mathf.DeltaAngle(0, _hips[1].localEulerAngles.x)));
                float lift = Mathf.Lerp(forwardLeg * .80f - 5f * _blend - 12f * _reachCrouch, -78f, seated);
                _garmentHem.localPosition = new Vector3(0,PlayerCharacterModel.HipHeight,.025f*_blend*(1-seated));
                _garmentHem.localRotation = Quaternion.Euler(lift, 0, 0);
                _character.SetGarmentSeat(seated,_blend,garmentStep);
            }
        }

        private bool _restingHead;
        private void ApplySkeletonPose()
        {
            if (_restingHead)
            {
                _head.localRotation = Quaternion.identity;
                _restingHead = false;
            }
            if (_hairTailL != null)
            {
                float sway = Mathf.Sin(_phase * Mathf.PI * 2) * _blend * 5f;
                float idle = Mathf.Sin(_idleTime * 1.7f) * .8f * (1 - _blend);
                // 步幅越大，马尾越往肩后抬，为向后摆的袖口留出空间。
                float trail = _blend * Mathf.Lerp(4f, 19f, _runBlend);
                _hairTailL.localRotation = Quaternion.Euler(trail, 0, sway + idle);
                _hairTailR.localRotation = Quaternion.Euler(trail, 0, sway - idle);
            }
            bool working = CanUseWorkPose;
            const float hipHeight = PlayerCharacterModel.HipHeight;
            const float segment = PlayerCharacterModel.LegSegment;
            const float ankle = PlayerCharacterModel.AnkleHeight;
            bool cookingPose = working && _cookAmount > 0
                && (_workAction == FigureWorkAction.Cook || _workAction == FigureWorkAction.None);
            // Blend the hands back to idle, but never carry the spatula out of the cooking job.
            bool grippingSpatula = _workAction == FigureWorkAction.Cook && cookingPose && _cookAmount > .34f;
            if (_spatula != null) _spatula.SetActive(grippingSpatula);
            _character.SetCookingGrip(grippingSpatula);
            if (_screwdriver != null) _screwdriver.SetActive(working && _workAction == FigureWorkAction.Assemble);
            if (_scooter != null)
            {
                ApplyScooterPose();
                return;
            }
            if (_bedWakePose.HasValue)
            {
                var (progress, surface, braceHand, standing, braceArm) = _bedWakePose.Value;
                ApplyBedWakePose(progress, surface, braceHand, standing, braceArm);
                return;
            }
            if (_furnitureSeatBlend > 0)
            {
                ApplyFurnitureSeatPose();
                return;
            }
            if(_seated)
            {
                float seatOffset = hipHeight - segment - ankle - .23f;
                _visual.localPosition = Vector3.down * (seatOffset * _scale);
                Torso.localPosition=Vector3.zero;Torso.localRotation=Quaternion.Euler(-4,0,0);
                for(int i=0;i<2;i++)
                {
                    _hips[i].localRotation=Quaternion.Euler(-90,0,0);
                    _knees[i].localRotation=Quaternion.Euler(90,0,0);
                    _feet[i].localRotation=Quaternion.identity;
                    float gesture=string.IsNullOrEmpty(ActivityKind)?0:Mathf.Sin(_idleTime*2.2f+i*1.4f)*12f;
                    _arms[i].localRotation=Quaternion.Euler(-35+gesture,0,i==0?-8:8);
                    SetElbow(i, 26 + gesture * .4f);
                }
                return;
            }
            Vector2 leftAnkle = GaitAnkle(_phase) * _blend;
            Vector2 rightAnkle = GaitAnkle(Mathf.Repeat(_phase + .5f, 1f)) * _blend;
            // Set the hip height from the feet so the supporting leg can straighten as it passes under the body.
            float legReach = 2 * segment - .003f * _blend;
            float pelvisHeight = ankle + Mathf.Min(
                leftAnkle.y + Mathf.Sqrt(legReach * legReach - leftAnkle.x * leftAnkle.x),
                rightAnkle.y + Mathf.Sqrt(legReach * legReach - rightAnkle.x * rightAnkle.x));
            _visual.localPosition = Vector3.up * ((pelvisHeight - hipHeight) * _scale);
            float gaitAngle = _phase * 2f * Mathf.PI;
            Torso.localRotation = Quaternion.Euler(Mathf.Lerp(2f, 14f, _runBlend) * _blend,
                -Mathf.Cos(gaitAngle) * 3f * _blend, Mathf.Sin(gaitAngle) * _blend);
            Vector3 walkPelvis = Vector3.up * hipHeight;
            Torso.localPosition = walkPelvis - Torso.localRotation * walkPelvis
                + Vector3.up * (Mathf.Sin(_idleTime * 1.8f) * .003f * (1f - _blend));
            for (int i = 0; i < 2; i++)
            {
                Vector2 foot = i == 0 ? leftAnkle : rightAnkle;
                float down = pelvisHeight - ankle - foot.y;
                float reach = Mathf.Min(Mathf.Sqrt(down * down + foot.x * foot.x), 2 * segment);
                float knee = 2f * Mathf.Acos(reach / (2 * segment)) * Mathf.Rad2Deg;
                float hip = Mathf.Atan2(-foot.x, down) * Mathf.Rad2Deg - knee * .5f;
                _hips[i].localRotation = Quaternion.Euler(hip, 0, 0);
                _knees[i].localRotation = Quaternion.Euler(knee, 0, 0);
                _feet[i].localRotation = Quaternion.Euler(-hip - knee, 0, 0);
                float armSwing = Mathf.Cos(gaitAngle + i * Mathf.PI);
                const float armSpread = 1.5f;
                float swing = (armSwing * Mathf.Lerp(14f, 32f, _runBlend) + 13f * _runBlend) * _blend;
                _arms[i].localRotation = Quaternion.Euler(swing, 0, i == 0 ? -armSpread : armSpread);
                SetElbow(i, 6 + Mathf.Lerp(4 - 3 * armSwing, 63 - 13 * armSwing, _runBlend) * _blend);
            }
            if (_carriedItem != null)
            {
                Vector3 center = Torso.InverseTransformPoint(_carriedItem.position);
                float grip = _carriedItem.localScale.x * .43f;
                for (int side = 0; side < 2; side++)
                {
                    float sign = side == 0 ? -1 : 1;
                    AimLimb(_arms[side], _elbows[side], _hands[side],
                        center + new Vector3(sign * grip, -.07f, -.035f), new Vector3(sign, -1, 0));
                }
            }
            if (InteractionPlaying)
            {
                ApplyInteractionPose();
                return;
            }
            if (_victoryRaise > 0)
            {
                for (int side = 0; side < 2; side++)
                {
                    float spread = (side == 0 ? -1 : 1) * 112f * _victoryRaise;
                    _arms[side].localRotation = Quaternion.Euler(-10f * _victoryRaise, 0, spread);
                    SetElbow(side, 6f + 23f * _victoryRaise);
                }
                return;
            }
            if (_kickFollowThrough > 0)
            {
                float kick = _kickFollowThrough;
                _hips[1].localRotation = Quaternion.Euler(-62 * kick, 0, 0);
                _knees[1].localRotation = Quaternion.Euler(12 * kick, 0, 0);
                _feet[1].localRotation = Quaternion.Euler(-13 * kick, 0, 0);
                _arms[0].localRotation = Quaternion.Euler(-28 * kick, 0, -22 * kick);
                _arms[1].localRotation = Quaternion.Euler(17 * kick, 0, 24 * kick);
                return;
            }
            if (_reachWeight > 0)
            {
                float bend = 68f * _reachCrouch * _reachWeight;
                _visual.localPosition = Vector3.down * (2 * segment * (1f - Mathf.Cos(bend * Mathf.Deg2Rad)) * _scale);
                Torso.localRotation = Quaternion.Euler(19f * _reachCrouch * _reachWeight, 0, 0);
                // Hips and torso are sibling bones. Keep the waist attached as the torso leans.
                Vector3 pelvis = Vector3.up * hipHeight;
                Torso.localPosition = pelvis - Torso.localRotation * pelvis;
                if (bend > 0)
                {
                    for (int i = 0; i < 2; i++)
                    {
                        _hips[i].localRotation = Quaternion.Euler(-bend, 0, 0);
                        _knees[i].localRotation = Quaternion.Euler(2 * bend, 0, 0);
                        _feet[i].localRotation = Quaternion.Euler(-bend, 0, 0);
                    }
                }
                if (_reachBoth)
                {
                    Vector3 target = Torso.InverseTransformPoint(_reachTarget);
                    for (int i = 0; i < 2; i++)
                        AimReachArm(i, target + Vector3.right * (i == 0 ? -_handSpacing : _handSpacing), 13);
                    return;
                }
                int other = 1 - _reachArm;
                SetElbow(other, 24 * _reachCrouch * _reachWeight);
                _arms[other].localRotation = Quaternion.Slerp(_arms[other].localRotation,
                    Quaternion.Euler(-24, 0, other == 0 ? -17 : 17), _reachWeight * _reachCrouch);
                AimReachArm(_reachArm, Torso.InverseTransformPoint(_reachTarget), 4);
                if (_character.WearingLongSkirt)
                {
                    // 伸手途中绕过刚抬起的膝盖。动作到位后仍指向原本的物品。
                    float arc = Mathf.Sin(Mathf.PI * _reachWeight) * _reachCrouch;
                    _arms[_reachArm].localRotation = Quaternion.Euler(-22 * arc, 0,
                        (_reachArm == 0 ? -15 : 15) * arc) * _arms[_reachArm].localRotation;
                }
                return;
            }
            if (cookingPose)
            {
                ApplyCookingPose();
                return;
            }
            if (working && _workAction != FigureWorkAction.None && _workAction != FigureWorkAction.Cook)
            {
                ApplyWorkPose();
                return;
            }
            if (!string.IsNullOrEmpty(ActivityKind) && _blend < .1f)
            {
                if (ActivityKind == "court")
                {
                    float release = Mathf.Pow((1 + Mathf.Sin(_idleTime * 3.5f)) * .5f, 3f);
                    bool shooting = ActivityOption == 1;
                    Torso.localRotation = Quaternion.Euler(shooting ? 6 - 13 * release : 5 + 9 * release, 0, 0);
                    _visual.localPosition += Vector3.up * (shooting ? .09f * release * _scale : 0);
                    _arms[0].localRotation = Quaternion.Euler(shooting ? -67 - 83 * release : -44 - 48 * release, 0, -10);
                    _arms[1].localRotation = Quaternion.Euler(shooting ? -60 - 62 * release : -44 - 48 * release, 0, 10);
                    SetElbow(0, shooting ? 66 - 48 * release : 30);
                    SetElbow(1, shooting ? 57 - 36 * release : 34);
                    return;
                }
                if (ActivityKind == "golf")
                {
                    float swing = Mathf.Sin(_idleTime * (ActivityOption == 1 ? 2.5f : 1.6f));
                    Torso.localRotation = Quaternion.Euler(16, swing * 35, 0);
                    _arms[0].localRotation = Quaternion.Euler(-42 - 24 * swing, swing * 28, -12);
                    _arms[1].localRotation = Quaternion.Euler(-42 - 24 * swing, swing * 28, 12);
                    return;
                }
                float gesture=Mathf.Sin(_idleTime*2.4f)*12f;
                // Both participants share a readable activity pose, rather than a walking loop.
                bool energetic=ActivityKind=="hike";
                Torso.localRotation=Quaternion.Euler(energetic?8:0,Mathf.Sin(_idleTime*1.5f)*4,0);
                _arms[0].localRotation=Quaternion.Euler(ActivityKind=="ktv"?-100+gesture:-45+gesture,0,-12);
                _arms[1].localRotation=Quaternion.Euler(energetic?-65-gesture:-20-gesture,0,12);
                SetElbow(0, 31 + gesture);
                SetElbow(1, 18 - gesture * .5f);
                return;
            }
            if (_character.StandingStyle != PlayerCharacterModel.Stance.Default &&
                _blend < .95f && _carriedItem == null && _patrolLamp == null && _flyerInHand == null)
                ApplyStandingStyle(1f - Mathf.SmoothStep(0, 1, _blend / .95f));
        }

        // 普通站姿沿用走路骨架。移动时逐渐松开双手，交互、工作和坐姿单独接管。
        private void ApplyStandingStyle(float weight)
        {
            bool singer = _character.StandingStyle == PlayerCharacterModel.Stance.HandsTogether;
            float breath = Mathf.Sin(_idleTime * 1.8f);
            _restingHead = true;
            _head.localRotation = Quaternion.Euler((singer ? -2f : -3f) * weight,
                (singer ? -4 : 3) * weight, (singer ? 5.4f : -3f) * weight);
            var pivot = Vector3.up * PlayerCharacterModel.HipHeight;
            var waist = Torso.localPosition + Torso.localRotation * pivot;
            Torso.localRotation *= Quaternion.Euler(.45f*breath*weight, (singer ? 3 : -5)*weight,
                (singer ? 1.5f : -2f)*weight);
            Torso.localPosition = waist - Torso.localRotation * pivot;
            for (int i = 0; i < 2; i++)
            {
                float sign = i == 0 ? -1 : 1;
                float lean = (singer ? -sign*1.2f : (i == 0 ? -1.4f : 5.5f)) * weight;
                _hips[i].localRotation *= Quaternion.Euler(0, sign * (singer ? -2f : 9f) * weight, lean);
                _feet[i].localRotation *= Quaternion.Euler(0, 0, -lean);
                if (!singer && i == 0) continue;
                var shoulder = _arms[i].localRotation;
                var elbow = _elbows[i].localRotation;
                var target = singer
                    ? new Vector3(sign * .042f, .752f + i*.015f, .141f + i*.032f)
                    : new Vector3(.163f, .863f, .045f);
                var pole = singer ? new Vector3(sign, -.24f, -.6f) : new Vector3(1, -.24f, .19f);
                AimLimb(_arms[i], _elbows[i], _hands[i], target, pole);
                _arms[i].localRotation = Quaternion.Slerp(shoulder, _arms[i].localRotation, weight);
                // 合拢或放开双手时先抬腕，避免手掌走捷径穿过裙腰。
                if (singer)
                    _arms[i].localRotation = Quaternion.Euler(-23 * Mathf.Sin(weight * Mathf.PI), 0, 0)
                        * _arms[i].localRotation;
                _elbows[i].localRotation = Quaternion.Slerp(elbow, _elbows[i].localRotation, weight);
            }
        }

        private Vector2 GaitAnkle(float phase)
        {
            float support = Mathf.Lerp(WalkSupportFraction, RunSupportFraction, _runBlend);
            float cycleDistance = Mathf.Lerp(WalkCycleDistance, RunCycleDistance, _runBlend);
            float halfTravel = cycleDistance * support * .5f;
            // During support, the foot moves backwards relative to the body at the body's forward speed.
            if (phase < support)
                return new Vector2(Mathf.Lerp(halfTravel, -halfTravel, phase / support), 0);

            float swing = Mathf.InverseLerp(support, 1f, phase);
            float forward = Mathf.SmoothStep(-halfTravel, halfTravel, swing);
            float lift = Mathf.Sin(swing * Mathf.PI);
            return new Vector2(forward, Mathf.Lerp(.10f, .31f, _runBlend) * lift * lift);
        }

        private void ApplyScooterPose()
        {
            Vector3 pelvis = Vector3.up * PlayerCharacterModel.HipHeight;
            _visual.localPosition = transform.InverseTransformPoint(_scooter.TransformPoint(MotorVisual.ScooterPelvis)) - pelvis * _scale;
            Torso.localRotation = Quaternion.Euler(15, 0, 0);
            Torso.localPosition = pelvis - Torso.localRotation * pelvis;

            Vector3 deck = new Vector3(0, MotorVisual.ScooterDeckHeight, MotorVisual.ScooterAnkleDepth);
            Vector3 ankle = _visual.InverseTransformPoint(_scooter.TransformPoint(deck));
            const float shoeSole = .014f;
            ankle.y += PlayerCharacterModel.AnkleHeight - shoeSole;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                ankle.x = _hips[i].localPosition.x * 1.25f;
                AimLimb(_hips[i], _knees[i], _feet[i], ankle, Vector3.forward);
                _feet[i].localRotation = Quaternion.Inverse(_hips[i].localRotation * _knees[i].localRotation);

                Vector3 grip = Torso.InverseTransformPoint(_scooter.TransformPoint(MotorVisual.ScooterGrip(side)));
                Quaternion handRotation = Quaternion.Euler(-25, 0, 0);
                Vector3 palmOffset = new Vector3(side * .006f, -.035f, .003f);
                AimLimb(_arms[i], _elbows[i], _hands[i], grip - handRotation * palmOffset, new Vector3(side * .4f, -1, 0));
                _hands[i].localRotation = Quaternion.Inverse(_arms[i].localRotation * _elbows[i].localRotation) * handRotation;
            }
        }

        // Solve the two segments in the upper joint's parent space so scaled figures reach the same contact points.
        private static void AimLimb(Transform upper, Transform joint, Transform end, Vector3 target, Vector3 bendDirection)
        {
            Vector3 reach = target - upper.localPosition;
            Vector3 direction = reach.normalized;
            float upperLength = joint.localPosition.magnitude;
            float lowerLength = end.localPosition.magnitude;
            float distance = Mathf.Clamp(reach.magnitude, Mathf.Abs(upperLength - lowerLength) + .001f, upperLength + lowerLength - .001f);
            float projected = (upperLength * upperLength - lowerLength * lowerLength + distance * distance) / (2f * distance);
            float offset = Mathf.Sqrt(Mathf.Max(0, upperLength * upperLength - projected * projected));
            Vector3 bend = Vector3.ProjectOnPlane(bendDirection, direction).normalized;
            Vector3 jointOffset = direction * projected + bend * offset;
            upper.localRotation = Quaternion.FromToRotation(joint.localPosition, jointOffset);
            joint.localRotation = Quaternion.FromToRotation(end.localPosition,
                Quaternion.Inverse(upper.localRotation) * (direction * distance - jointOffset));
        }

        private void ApplyFurnitureSeatPose()
        {
            const float maxThighBend = 79f;
            const float segment = PlayerCharacterModel.LegSegment;
            const float ankle = PlayerCharacterModel.AnkleHeight;
            const float hip = PlayerCharacterModel.HipHeight;
            float blend = _furnitureSeatBlend;
            // 坐骨到座面的距离。高座位适当压低膝盖，保留脚掌着地。
            float cushion = _furnitureSeatHeight / _scale;
            float seatedHip = cushion + .074f;
            float thighBend = Mathf.Clamp(Mathf.Acos(Mathf.Clamp01((seatedHip - ankle - segment) / segment)) * Mathf.Rad2Deg,
                76f, maxThighBend);
            float thighDrop = segment * Mathf.Cos(thighBend * Mathf.Deg2Rad);
            float shinBend = Mathf.Acos(Mathf.Clamp01((seatedHip - ankle - thighDrop) / segment)) * Mathf.Rad2Deg;
            float thigh = thighBend * blend;
            float shin = shinBend * blend;
            float pelvisHeight = ankle + segment * (Mathf.Cos(thigh * Mathf.Deg2Rad) + Mathf.Cos(shin * Mathf.Deg2Rad));
            float seatCorrection = seatedHip - (ankle + thighDrop + segment * Mathf.Cos(shinBend * Mathf.Deg2Rad));
            _visual.localPosition = Vector3.up * ((pelvisHeight - hip + seatCorrection * blend) * _scale);
            // 坐面略高于小腿时，鞋尖自然下垂。随脚踝离地高度过渡。
            float toe = Mathf.Asin(Mathf.Clamp(seatCorrection / .14f, 0, .42f)) * Mathf.Rad2Deg;

            // Lean during the transition, then settle upright with the hands over the thighs.
            float lean = 4f * blend + 15f * Mathf.Sin(Mathf.PI * blend);
            Torso.localRotation = Quaternion.Euler(lean, 0, 0);
            Vector3 pelvis = Vector3.up * hip;
            Torso.localPosition = pelvis - Torso.localRotation * pelvis;
            for (int i = 0; i < 2; i++)
            {
                _hips[i].localRotation = Quaternion.Euler(-thigh, 0, 0);
                _knees[i].localRotation = Quaternion.Euler(thigh - shin, 0, 0);
                _feet[i].localRotation = Quaternion.Euler(shin + toe * blend, 0, 0);
                _arms[i].localRotation = Quaternion.Euler(-28f * blend, 0, (i == 0 ? -1 : 1) * (1.5f + 4f * blend));
                SetElbow(i, 6f + 19f * blend);
            }
            if (_diningFoodPosition is Vector3 food) ApplyDiningMealPose(food);
            if (_drinkPosition is Vector3 drink) ApplyBarDrinkPose(drink);
        }

        private void ApplyBedWakePose(float progress, float surface, Vector3 braceHand, Vector3 standing, int braceArm)
        {
            const float hipHeight = PlayerCharacterModel.HipHeight;
            const float ankleHeight = PlayerCharacterModel.AnkleHeight;
            float sitUp = WakeEase(progress, .08f, .52f);
            float tuckKnees = WakeEase(progress, .05f, .31f) * (1 - WakeEase(progress, .40f, .60f));
            float support = WakeEase(progress, .04f, .20f) * (1 - WakeEase(progress, .41f, .59f));
            float leanForward = WakeEase(progress, .57f, .78f) * (1 - WakeEase(progress, .80f, .98f));
            float rise = WakeEase(progress, .75f, 1f);
            float settle = WakeEase(progress, .96f, 1f);
            float seatedHeight = Mathf.Max(.15f * _scale, surface + .025f * _scale);
            float heightOnBed = Mathf.Lerp(surface + .10f * _scale, seatedHeight, sitUp) - .026f * _scale * leanForward;
            float pelvisHeight = Mathf.Lerp(heightOnBed, hipHeight * _scale, rise);
            _visual.localPosition = Vector3.up * (pelvisHeight - hipHeight * _scale);

            float braceSide = braceArm == 0 ? -1f : 1f;
            Vector3 pelvis = Vector3.up * hipHeight;
            Torso.localRotation = Quaternion.Euler(Mathf.Lerp(-86f, 4f, sitUp) * (1 - rise) + 29f * leanForward,
                -7f * braceSide * support, -10f * braceSide * support);
            Torso.localPosition = pelvis - Torso.localRotation * pelvis;
            _head.localRotation = Quaternion.Euler(19f * Mathf.Sin(sitUp * Mathf.PI) + 11f * leanForward,
                -7f * braceSide * Mathf.Sin(sitUp * Mathf.PI), 0);

            // Keep the floor contact in world space while the pelvis comes forward over the feet.
            Vector3 planted = _visual.InverseTransformPoint(standing) + Vector3.up * ankleHeight;
            for (int i = 0; i < 2; i++)
            {
                bool bracing = i == braceArm;
                float swing = bracing ? WakeEase(progress, .46f, .73f) : WakeEase(progress, .37f, .66f);
                float tuck = tuckKnees * (bracing ? .72f : 1f);
                float thigh = -90f - 37f * tuck;
                float shin = thigh + 6f + 70f * tuck;
                Vector3 onBed = _hips[i].localPosition + Quaternion.Euler(thigh, 0, 0) * _knees[i].localPosition
                    + Quaternion.Euler(shin, 0, 0) * _feet[i].localPosition;
                Vector3 onFloor = planted + Vector3.right * _hips[i].localPosition.x;
                Vector3 ankle = Vector3.Lerp(onBed, onFloor, swing) + Vector3.up * (.13f * Mathf.Sin(swing * Mathf.PI));
                AimLimb(_hips[i], _knees[i], _feet[i], ankle, Vector3.forward + Vector3.up * (1 - swing));
                _hips[i].localRotation = Quaternion.Slerp(_hips[i].localRotation, Quaternion.identity, settle);
                _knees[i].localRotation = Quaternion.Slerp(_knees[i].localRotation, Quaternion.identity, settle);
                _feet[i].localRotation = Quaternion.Inverse(_hips[i].localRotation * _knees[i].localRotation)
                    * Quaternion.Euler(Mathf.Lerp(-69f, 0, swing), 0, 0);

                float side = i == 0 ? -1f : 1f;
                _arms[i].localRotation = Quaternion.Euler((-6f - (bracing ? 6f : 24f) * sitUp) * (1 - rise),
                    0, side * Mathf.Lerp(10f, 1.5f, rise));
                SetElbow(i, Mathf.Lerp(12f + 15f * sitUp, 6f, rise));
                _hands[i].localRotation = Quaternion.identity;
                if (bracing && support > 0)
                {
                    Quaternion shoulder = _arms[i].localRotation;
                    Quaternion elbow = _elbows[i].localRotation;
                    AimLimb(_arms[i], _elbows[i], _hands[i], Torso.InverseTransformPoint(braceHand), new Vector3(side, 0, -.45f));
                    _arms[i].localRotation = Quaternion.Slerp(shoulder, _arms[i].localRotation, support);
                    _elbows[i].localRotation = Quaternion.Slerp(elbow, _elbows[i].localRotation, support);
                    Quaternion palm = Quaternion.Inverse(Torso.localRotation * _arms[i].localRotation * _elbows[i].localRotation)
                        * Quaternion.Euler(84, side * 16, 0);
                    _hands[i].localRotation = Quaternion.Slerp(Quaternion.identity, palm, support);
                }
            }
        }

        private void ApplyDiningMealPose(Vector3 foodPosition)
        {
            float cycle = Mathf.Repeat(_idleTime / 2.25f + _diningPhase, 1f);
            float raise = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.16f, .47f, cycle));
            float lower = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.61f, .97f, cycle));
            float bite = raise - lower;
            Vector3 food = Torso.InverseTransformPoint(transform.TransformPoint(foodPosition)) + Vector3.up * .025f;
            // The head pivot is at the base of the face. Follow the lips through head scaling and seated poses.
            Vector3 lipOffset = _paintedSample ? new Vector3(0, .012f, .080f) : new Vector3(0, .018f, .090f);
            Vector3 mouth = Torso.InverseTransformPoint(_head.TransformPoint(lipOffset));
            Vector3 tips = Vector3.Lerp(food, mouth, bite);
            Vector3 direction = Vector3.Slerp(new Vector3(-.26f, -.7f, .68f), new Vector3(-.52f, .48f, -.7f), bite).normalized;
            Quaternion grip = Quaternion.LookRotation(direction);
            AimLimb(_arms[1], _elbows[1], _hands[1], tips - grip * ChopstickGrip - direction * ChopstickReach,
                new Vector3(.65f, -1f, 0));
            _hands[1].localRotation = Quaternion.Inverse(_arms[1].localRotation * _elbows[1].localRotation) * grip;
        }

        private void ApplyBarDrinkPose(Vector3 position)
        {
            float cycle = Mathf.Repeat(_idleTime / 3.4f + _refreshmentGuest * .37f, 1f);
            float reach = WakeEase(cycle, .08f, .23f) - WakeEase(cycle, .79f, .96f);
            float sip = WakeEase(cycle, .27f, .52f) - WakeEase(cycle, .62f, .79f);
            Vector3 baseWorld = transform.TransformPoint(position);
            Vector3 rest = Torso.InverseTransformPoint(_hands[1].position);
            Vector3 grip = Torso.InverseTransformPoint(baseWorld + transform.up * .073f + transform.right * .05f);
            Vector3 lips = Torso.InverseTransformPoint(_head.TransformPoint(new Vector3(0, .018f, .09f)));
            Vector3 drinkingGrip = lips + new Vector3(.045f, -.08f, .09f);
            Vector3 target = Vector3.Lerp(rest, Vector3.Lerp(grip, drinkingGrip, sip), reach);
            AimLimb(_arms[1], _elbows[1], _hands[1], target, new Vector3(.65f, -1f, 0));
            Quaternion tilt = transform.rotation * Quaternion.Euler(-49f * sip, 0, 0);
            Vector3 held = _hands[1].position - tilt * new Vector3(.05f, .073f, 0);
            _drinkCup.transform.SetPositionAndRotation(sip > 0 ? held : baseWorld, tilt);
        }

        private void LeanAtHips(Quaternion rotation)
        {
            // The torso and legs are sibling bones; keep the belt over the leg joints when leaning.
            Vector3 pelvis = Vector3.up * PlayerCharacterModel.HipHeight;
            Torso.localPosition += Torso.localRotation * pelvis - rotation * pelvis;
            Torso.localRotation = rotation;
        }

        private void ApplyCookingPose()
        {
            float weight = Mathf.SmoothStep(0, 1, _cookAmount);
            float phase = _cookTime * (2f * Mathf.PI / 1.45f);
            float sweep = Mathf.Sin(phase);
            float lift = (.5f + .5f * Mathf.Cos(phase));
            lift *= lift;

            float knee = weight * (6f + .6f * sweep);
            float drop = 2f * PlayerCharacterModel.LegSegment * (1f - Mathf.Cos(knee * Mathf.Deg2Rad));
            _visual.localPosition -= Vector3.up * (drop * _scale);
            for (int side = 0; side < 2; side++)
            {
                _hips[side].localRotation = Quaternion.Euler(-knee, 0, 0);
                _knees[side].localRotation = Quaternion.Euler(2f * knee, 0, 0);
                _feet[side].localRotation = Quaternion.Euler(-knee, 0, 0);
            }
            LeanAtHips(Quaternion.Slerp(Torso.localRotation,
                Quaternion.Euler(4f - lift, -2f + 1.8f * sweep, .7f), weight));
            _head.localRotation = Quaternion.Euler((9f - 2f * lift) * weight, 0, 0);
            _cookingJointsPosed = true;

            // Keep the free hand near the apron. The wooden pan handle on this range faces away from the cook.
            var left = _arms[0].localPosition + new Vector3(-.055f, -.32f, .14f);
            AimLimb(_arms[0], _elbows[0], _hands[0],
                Vector3.Lerp(Torso.InverseTransformPoint(_hands[0].position), left, weight), new Vector3(-.55f, -1, -.3f));

            Vector3 pan = _cookingPan ?? transform.TransformPoint(new Vector3(0, 1.025f, .64f));
            Vector3 bladeWorld = pan + transform.right * (.075f * sweep)
                - transform.forward * (.079f + .037f * Mathf.Cos(phase))
                + Vector3.up * (-.010f + .084f * lift);
            Vector3 blade = Torso.InverseTransformPoint(bladeWorld);
            Vector3 shoulder = _arms[1].localPosition;
            Vector3 guide = shoulder + new Vector3(.065f, -.10f, .24f);
            // Enter the near half of the bowl from above its rim even at the bottom of the stroke.
            Vector3 direction = bladeWorld - Torso.TransformPoint(guide);
            Vector3 flat = Vector3.ProjectOnPlane(direction, Vector3.up);
            Vector3 offset = Vector3.ProjectOnPlane(bladeWorld - pan, Vector3.up);
            float along = Vector3.Dot(offset, -flat.normalized);
            const float rimRadius = .23f;
            float toRim = Mathf.Sqrt(Mathf.Max(0, rimRadius * rimRadius - offset.sqrMagnitude + along * along)) - along;
            float clearance = pan.y + .074f - bladeWorld.y;
            direction.y = Mathf.Min(direction.y, -flat.magnitude * clearance / Mathf.Max(.05f, toRim));
            Quaternion strokeRotation = Quaternion.LookRotation(Torso.InverseTransformDirection(direction));
            Vector3 palm = blade - strokeRotation * Vector3.forward * SpatulaReach;
            float reach = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.40f, 1f, _cookAmount));
            Vector3 ready = shoulder + new Vector3(.06f, -.18f, .12f);
            Vector3 resting = Torso.InverseTransformPoint(_hands[1].position);
            Vector3 raised = Vector3.Lerp(resting, ready, Mathf.SmoothStep(0, 1, Mathf.Clamp01(_cookAmount / .52f)));
            Quaternion toolRotation = Torso.rotation * Quaternion.Slerp(Quaternion.Euler(-22f, -8f, 0), strokeRotation, reach);
            Vector3 backOfHand = toolRotation * Vector3.right;

            // The shaft runs from the heel of the right palm toward the index finger.
            Quaternion palmRotation = toolRotation * Quaternion.Inverse(SpatulaInHand);
            Vector3 palmOffset = Quaternion.Inverse(Torso.rotation) * palmRotation * SpatulaGrip;
            Transform elbow = _elbows[1];
            Transform hand = _hands[1];
            AimLimb(_arms[1], elbow, hand, Vector3.Lerp(raised, palm - palmOffset, reach), new Vector3(.55f, -.85f, -.65f));

            // Rotate the forearm about its length so the cuff follows the back of the hand.
            Vector3 forearm = (hand.position - elbow.position).normalized;
            float roll = Vector3.SignedAngle(Vector3.ProjectOnPlane(elbow.right, forearm),
                Vector3.ProjectOnPlane(backOfHand, forearm), forearm);
            elbow.localRotation *= Quaternion.AngleAxis(roll * weight, hand.localPosition.normalized);
            hand.rotation = Quaternion.Slerp(elbow.rotation, palmRotation, Mathf.Clamp01(_cookAmount / .34f));
            _spatula.transform.rotation = toolRotation;
        }

        private void ApplyWorkPose()
        {
            SetElbow(0, 12);
            SetElbow(1, 12);
            switch (_workAction)
            {
                case FigureWorkAction.Assemble:
                    float turn = _idleTime * 7f;
                    float press = Mathf.Pow((1 + Mathf.Sin(turn * .5f)) * .5f, 2);
                    LeanAtHips(Quaternion.Euler((_paintedSample ? 8 + 4 * press : 13 + 7 * press), -4, -3));
                    _arms[0].localRotation = Quaternion.Euler((_paintedSample ? -56 : -99) + 4 * press, -8, 13);
                    _arms[1].localRotation = Quaternion.Euler((_paintedSample ? -63 : -112) + 11 * press, -18 + Mathf.Sin(turn) * 5, -12);
                    _screwdriver.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(turn) * 35);
                    break;
                case FigureWorkAction.Plate:
                case FigureWorkAction.Serve:
                case FigureWorkAction.Clear:
                    float lift = Mathf.Sin(_idleTime * 4f);
                    float reach = _workAction == FigureWorkAction.Clear ? -53 : -72;
                    LeanAtHips(Quaternion.Euler(10 + lift * 4, 0, 0));
                    _arms[0].localRotation = Quaternion.Euler(reach + lift * 13, 0, 12);
                    _arms[1].localRotation = Quaternion.Euler(reach + lift * 13, 0, -12);
                    break;
            }
        }

        private void AimReachArm(int index, Vector3 target, float bend)
        {
            SetElbow(index, bend);
            var arm = _arms[index];
            Vector3 direction = target - arm.localPosition;
            if (direction.sqrMagnitude > .0001f)
                arm.localRotation = Quaternion.Slerp(arm.localRotation,
                    Quaternion.FromToRotation(_elbows[index].localPosition, direction), _reachWeight);
        }

        private void SetElbow(int side, float degrees)
        {
            if (_elbows[side] != null)
                _elbows[side].localRotation = Quaternion.Euler(-degrees, 0, 0);
        }

        private void ApplyInteractionPose()
        {
            float progress = _interactionTime / _interactionDuration;
            float weight = WakeEase(progress, 0, .32f) * (1f - WakeEase(progress, .64f, 1));
            float stroke = Mathf.Sin(Mathf.Clamp01((progress - .30f) / .36f) * Mathf.PI);
            bool care = _interaction is FigureInteraction.PetFeed or FigureInteraction.PetWater or FigureInteraction.PetClean;
            bool twoHands = _interaction is FigureInteraction.StockBox or FigureInteraction.Type;
            bool greet = _interaction == FigureInteraction.Greet;
            float bend = care ? 49f : _interaction == FigureInteraction.StockBox ? 23f : 0f;
            bend *= weight;
            float lean = (care ? 29f : _interaction == FigureInteraction.DisinfectWipe ? 23f : greet ? 0 : 10f) * weight;
            Torso.localRotation = Quaternion.Euler(lean, 0, 0);
            Vector3 pelvis = Vector3.up * PlayerCharacterModel.HipHeight;
            Torso.localPosition = pelvis - Torso.localRotation * pelvis;
            if (bend > 0)
            {
                float drop = 2 * PlayerCharacterModel.LegSegment * (1f - Mathf.Cos(bend * Mathf.Deg2Rad));
                _visual.localPosition = Vector3.down * (drop * _scale);
                for (int i = 0; i < 2; i++)
                {
                    _hips[i].localRotation = Quaternion.Euler(-bend, 0, 0);
                    _knees[i].localRotation = Quaternion.Euler(2 * bend, 0, 0);
                    _feet[i].localRotation = Quaternion.Euler(-bend, 0, 0);
                }
            }
            float nod = _interaction == FigureInteraction.Register
                ? 17f * Mathf.Sin(Mathf.Clamp01((progress - .53f) / .36f) * Mathf.PI)
                : greet ? 15f * stroke : 0;
            _head.localRotation = Quaternion.Euler((greet ? 3f : 13f) * weight + nod, 0, 0);
            if (_interaction == FigureInteraction.Look) return;

            Vector3 target = _interactionTarget.HasValue
                ? Torso.InverseTransformPoint(_interactionTarget.Value)
                : greet ? new Vector3(.34f, 1.285f, .22f) : new Vector3(.16f, .95f, .34f);
            if (_interaction is FigureInteraction.DisinfectSpray or FigureInteraction.DisinfectWipe or FigureInteraction.Stocktake)
            {
                ApplyMaintenancePose(target, progress, weight);
                return;
            }
            if (_interaction == FigureInteraction.Register)
                target = Vector3.Lerp(new Vector3(.18f, 1.04f, .29f), target, WakeEase(progress, .27f, .55f));
            if (_interaction == FigureInteraction.Checkout || _interaction == FigureInteraction.Type) target.y += .026f * (1 - stroke);
            if (_interaction is FigureInteraction.PetClean or FigureInteraction.Paint or FigureInteraction.Inspect)
                target.x += Mathf.Sin(progress * Mathf.PI * 4) * .07f;
            if (_interaction == FigureInteraction.Repair) target.y += Mathf.Sin(progress * Mathf.PI * 6) * .025f;
            if (_interaction is FigureInteraction.Take or FigureInteraction.Scan) target.z += stroke * .045f;
            if (twoHands)
                ReachForInteraction(0, target + Vector3.left * .15f, weight);
            ReachForInteraction(1, target + (twoHands ? Vector3.right * .15f : Vector3.zero), weight);
            UpdateInteractionProp(progress, stroke);
        }

        private void ReachForInteraction(int side, Vector3 point, float amount)
        {
            Vector3 startingPoint = Torso.InverseTransformPoint(_hands[side].position);
            Vector3 elbowOut = side == 1 && _interaction == FigureInteraction.Stocktake
                ? new Vector3(1.5f, -.78f, 0)
                : new Vector3(side == 0 ? -.65f : .65f, -.75f, 0);
            AimLimb(_arms[side], _elbows[side], _hands[side],
                Vector3.Lerp(startingPoint, point, amount), elbowOut);
        }

        private void ApplyMaintenancePose(Vector3 target, float progress, float weight)
        {
            target.z = Mathf.Clamp(target.z, .27f, .51f);
            switch (_interaction)
            {
                case FigureInteraction.DisinfectSpray:
                    target.y = Mathf.Clamp(target.y + .24f, 1.08f, 1.36f);
                    target.x += Mathf.Lerp(-.11f, .20f, Mathf.InverseLerp(.25f, .64f, progress));
                    ReachForInteraction(1, target, weight);
                    if (_sprayBottle == null) _sprayBottle = BuildSprayBottle();
                    _sprayBottle.SetActive(progress is > .10f and < .92f);
                    _sprayBottle.transform.rotation = transform.rotation * Quaternion.Euler(14, 0, 0);
                    if (!_sprayEmitted && progress >= .37f)
                    {
                        _sprayEmitted = true;
                        AmbientFx.SprayMist(_sprayBottle.transform.TransformPoint(new Vector3(0, .083f, .094f)),
                            (transform.forward - Vector3.up * .24f).normalized);
                    }
                    break;
                case FigureInteraction.DisinfectWipe:
                    target.y = Mathf.Clamp(target.y, .77f, 1.18f);
                    target.x += Mathf.Sin(Mathf.InverseLerp(.20f, .76f, progress) * Mathf.PI * 4) * .22f;
                    ReachForInteraction(1, target, weight);
                    if (_cleaningCloth == null)
                        _cleaningCloth = Prims.Box(_hands[1], "Cleaning cloth", new Vector3(0, -.041f, .046f),
                            new Vector3(.126f, .027f, .16f), Mats.Lit(ArtDirection.Hex("E8C67D")));
                    _cleaningCloth.SetActive(progress is > .11f and < .90f);
                    _cleaningCloth.transform.rotation = transform.rotation;
                    break;
                case FigureInteraction.Stocktake:
                    // 夹板略向执笔手靠拢，让手肘保留自然弯曲的空间。
                    Vector3 clipboard = new(-.10f, 1.0f, .260f);
                    ReachForInteraction(0, clipboard, weight);
                    float write = WakeEase(progress, .42f, .59f);
                    Vector3 point = target + Vector3.right * Mathf.Lerp(-.1f, .16f, progress);
                    Vector3 pencil = clipboard + new Vector3(.13f + Mathf.Sin(progress * 44) * .05f, .11f, .06f);
                    ReachForInteraction(1, Vector3.Lerp(point, pencil, write), weight);
                    _head.localRotation = Quaternion.Euler(Mathf.Lerp(1, 27, write) * weight, Mathf.Lerp(11, -12, write) * weight, 0);
                    if (_stocktakeBoard == null) BuildStocktakeTools();
                    _stocktakeBoard.SetActive(progress is > .10f and < .93f);
                    _stocktakeBoard.transform.rotation = transform.rotation * Quaternion.Euler(-20, -8, 0);
                    _stocktakePencil.SetActive(progress is > .48f and < .93f);
                    break;
            }
        }

        private GameObject BuildSprayBottle()
        {
            var bottle = new GameObject("Disinfectant spray bottle");
            bottle.transform.SetParent(_hands[1], false);
            bottle.transform.localPosition = new Vector3(0, -.015f, .052f);
            var body = Mats.Lit(ArtDirection.Hex("72AEAA"));
            var cap = Mats.Lit(ArtDirection.Cream);
            Prims.Box(bottle.transform, "Reservoir", new Vector3(0, -.033f, 0), new Vector3(.085f, .15f, .082f), body);
            Prims.Box(bottle.transform, "Label", new Vector3(0, -.045f, .043f), new Vector3(.059f, .059f, .006f), cap);
            Prims.Box(bottle.transform, "Spray head", new Vector3(0, .077f, .029f), new Vector3(.061f, .048f, .11f), cap);
            Prims.Box(bottle.transform, "Trigger", new Vector3(0, .039f, .062f), new Vector3(.019f, .042f, .022f), body);
            return bottle;
        }

        private void BuildStocktakeTools()
        {
            var board = new GameObject("Inventory clipboard");
            board.transform.SetParent(_hands[0], false);
            board.transform.localPosition = new Vector3(0, .018f, .08f);
            Prims.Box(board.transform, "Board", Vector3.zero, new Vector3(.19f, .018f, .26f), Mats.Lit(ArtDirection.Wood));
            Prims.Box(board.transform, "Stock sheet", Vector3.up * .013f, new Vector3(.159f, .007f, .217f), Mats.Lit(ArtDirection.Cream));
            Prims.Box(board.transform, "Clip", new Vector3(0, .02f, .101f), new Vector3(.071f, .018f, .032f), Mats.Lit(ArtDirection.Ink));
            _stocktakeBoard = board;
            _stocktakePencil = Prims.Box(_hands[1], "Inventory pencil", new Vector3(0, -.02f, .056f),
                new Vector3(.018f, .018f, .116f), Mats.Lit(ArtDirection.Brass));
            _stocktakePencil.transform.localRotation = Quaternion.Euler(18, 12, 0);
        }

        private void UpdateInteractionProp(float progress, float stroke)
        {
            if (_interaction is not (FigureInteraction.Register or FigureInteraction.Cash or FigureInteraction.Scan or FigureInteraction.StockBox
                or FigureInteraction.PetFeed or FigureInteraction.PetWater or FigureInteraction.PetClean
                or FigureInteraction.Repair or FigureInteraction.Paint)) return;
            if (_interactionPropKind != _interaction)
            {
                if (_interactionProp != null)
                {
                    _interactionProp.SetActive(false);
                    Kill.It(_interactionProp);
                }
                _interactionPropKind = _interaction;
                var (size, color) = _interaction switch
                {
                    FigureInteraction.Register => (new Vector3(.14f, .015f, .105f), ArtDirection.Cream),
                    FigureInteraction.Cash => (new Vector3(.10f, .012f, .057f), new Color(.79f, .66f, .54f)),
                    FigureInteraction.Scan => (new Vector3(.075f, .022f, .14f), new Color(.23f, .34f, .42f)),
                    FigureInteraction.StockBox => (new Vector3(.27f, .23f, .25f), new Color(.67f, .47f, .29f)),
                    FigureInteraction.PetFeed => (new Vector3(.12f, .17f, .095f), ArtDirection.Brass),
                    FigureInteraction.PetWater => (new Vector3(.09f, .18f, .09f), ArtDirection.Sage),
                    FigureInteraction.PetClean => (new Vector3(.105f, .035f, .19f), ArtDirection.Wood),
                    FigureInteraction.Paint => (new Vector3(.063f, .065f, .145f), ArtDirection.Sage),
                    _ => (new Vector3(.045f, .045f, .17f), ArtDirection.Brass)
                };
                Vector3 grip = _interaction == FigureInteraction.StockBox
                    ? new Vector3(-.12f, -.02f, .065f) : new Vector3(0, -.065f, .045f);
                _interactionProp = Prims.Box(_hands[1], "InteractionProp", grip, size, Mats.Lit(color));
            }
            bool visible = progress is > .18f and < .78f;
            if (_interactionProp.activeSelf != visible) _interactionProp.SetActive(visible);
            if (_interaction is FigureInteraction.PetFeed or FigureInteraction.PetWater)
                _interactionProp.transform.localRotation = Quaternion.Euler(40f * stroke, 0, 0);
        }
    }
}
