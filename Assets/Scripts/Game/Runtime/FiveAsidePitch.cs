using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    internal sealed class FiveAsidePitch
    {
        private readonly Transform _root, _ball, _marker, _aimGuide, _receiveGuide;
        private readonly Transform[] _players;
        private readonly FigureMotion[] _motion;
        private readonly string[] _names;
        private readonly Camera _camera;
        private readonly bool _oldOrtho;
        private readonly float _oldSize;
        private readonly Vector3 _oldPosition;
        private readonly Quaternion _oldRotation;
        private Vector2 _focus;
        private const float MatchViewSize = 13.4f;
        private float _size = MatchViewSize;
        private float _championFrameTime;
        internal Vector3 BallWorld => _ball.position;
        internal Vector3 PlayerLabelWorld(int player) => _players[player].position + Vector3.up * 2.15f;
        internal string PlayerName(int player) => _names[player];

        internal FiveAsidePitch(Transform parent, Camera camera, GameSession session, bool duel)
            : this(parent, camera, duel ? new[] { GameSession.FiveAsidePlayerId,
                session.RunningCityActivity.Participants.FirstOrDefault()?.PersonId ?? "life_coach" } : session.FiveAsideLineup,
                session.FiveAsideOpponent, session, duel)
        {
        }

        internal FiveAsidePitch(Transform parent, Camera camera, string[] squad)
            : this(parent, camera, (squad?.Length == 5 ? squad : SportSeason.DefaultFootballSquad())
                .Concat(Enumerable.Range(0, 5).Select(slot => SportSeason.RivalPlayer(1, slot)))
                .ToArray(), null, null, false)
        {
        }

        private FiveAsidePitch(Transform parent, Camera camera, string[] people, FootballClub rival, GameSession session, bool duel)
        {
            _camera = camera;
            _oldOrtho = camera.orthographic;
            _oldSize = camera.orthographicSize;
            _oldPosition = camera.transform.position;
            _oldRotation = camera.transform.rotation;
            _root = new GameObject(duel ? "CommunityFootballDuel" : "CommunityFiveAsidePitch").transform;
            _root.SetParent(parent, false);
            _root.position = new Vector3(8100, 0, 8100);
            float halfLength = duel ? FiveAsideMatch.DuelHalfLength : FiveAsideMatch.HalfLength;
            float halfWidth = duel ? FiveAsideMatch.DuelHalfWidth : FiveAsideMatch.HalfWidth;
            BuildGround(halfLength, halfWidth, session?.CurrentPlace, duel);
            FootballPitchArt.BuildGoals(_root, halfLength, duel ? FiveAsideMatch.DuelGoalHalfWidth : FiveAsideMatch.GoalHalfWidth);
            _ball = FootballPitchArt.BuildBall(_root);
            _players = new Transform[people.Length];
            _motion = new FigureMotion[people.Length];
            _names = new string[people.Length];
            for (int i = 0; i < people.Length; i++)
            {
                var person = session?.CityPerson(people[i]);
                bool isPlayer = session != null && people[i] == GameSession.FiveAsidePlayerId;
                _names[i] = isPlayer ? (duel ? session.Identity.Name : GameText.Format("{0}（你）", session.Identity.Name))
                    : GameText.Translate(person?.Name ?? GameText.Format("{0} 号球员", i % 5 + 1));
                var player = isPlayer
                    ? Prims.Figure(_root, "Footballer" + i, ArtDirection.Clay, ArtDirection.Cream, 1, FigureAppearance.Player)
                    : Prims.FigureForPerson(_root, "Footballer" + i, ArtDirection.Clay, ArtDirection.Cream, 1, people[i],
                        recruitAppearance: person?.RecruitAppearance ?? 0);
                if (duel && isPlayer) Prims.Dress(player, session.EquippedOutfit);
                else
                {
                    string homeKit = session?.FiveAsideUsesClubKit == true
                        ? GameSession.FootballKitColors[session.MyFootballClub.Kit] : "167F88";
                    Color kit = ArtDirection.Hex(duel ? "CE512C" : i == 0 ? "F3B344" : i == 5 ? "7E5BA6"
                        : i < 5 ? homeKit : rival?.KitColor ?? "CE512C");
                    Color shorts = ArtDirection.Hex(!duel && i < 5 ? "153E56" : "FBDFBB");
                    var model = player.GetComponent<PlayerCharacterModel>();
                    if (isPlayer) model.Dress("sport", kit, shorts);
                    else model.DressNpc("short", kit, shorts, kit, ArtDirection.Cream, "shorts");
                }
                _players[i] = player.transform;
                _motion[i] = player.GetComponent<FigureMotion>();
                _motion[i].SportsLocomotion = true;
            }
            _marker = NewChild(_root, "ControlledPlayer");
            var badge = new VenueMesh();
            var gold = Mats.Unlit(ArtDirection.Hex("FFD66D"));
            badge.Arc(Vector3.up*.08f,Vector3.right*.44f,Vector3.forward*.44f,0,360,32,.05f,gold);
            var left = new Vector3(-.13f,1.97f,0);
            var right = new Vector3(.13f,1.97f,0);
            var tip = Vector3.up*1.78f;
            badge.Triangle(gold, left, right, tip);
            badge.Triangle(gold, tip, right, left);
            badge.Build(_marker,"ControlMarker");

            _aimGuide = NewChild(_root, "KickAimGuide");
            var arrow = new VenueMesh();
            arrow.Box(new Vector3(0, 0, .86f), .075f, .018f, .9f, gold);
            arrow.Triangle(gold, new Vector3(0, .01f, 1.68f), new Vector3(.16f, .01f, 1.30f), new Vector3(-.16f, .01f, 1.30f));
            arrow.Build(_aimGuide, "Kick aim arrow");
            _aimGuide.gameObject.SetActive(false);

            _receiveGuide = NewChild(_root, "FirstTouchPoint");
            if (!duel)
            {
                var landing = new VenueMesh();
                var mint = Mats.Unlit(ArtDirection.Hex("B5FFEA"));
                for (int quarter = 0; quarter < 4; quarter++)
                    landing.Arc(Vector3.zero, Vector3.right * .59f, Vector3.forward * .59f,
                        quarter * 90 + 12, quarter * 90 + 78, 6, .044f, mint);
                landing.Build(_receiveGuide, "Receiving point");
            }
            _receiveGuide.gameObject.SetActive(false);
        }

        private static Transform NewChild(Transform parent, string name)
        {
            var result = new GameObject(name).transform;
            result.SetParent(parent,false);
            return result;
        }

        private void BuildGround(float halfLength, float halfWidth, Place venue, bool duel)
        {
            Prims.Box(_root,"Park grass",new Vector3(0,-.24f,0),new Vector3(120,.4f,80),DistrictFinishes.Meadow());
            Prims.Box(_root, "Paving", Vector3.down * .06f, new Vector3(halfLength * 2 + 6, .12f, halfWidth * 2 + 5),
                DistrictFinishes.Tile("graniteWalk",new Vector2(15,9)));
            FootballPitchArt.BuildSurface(_root, halfLength, halfWidth);
            var fence = new VenueMesh();
            var rail = ArtDirection.Hex(venue?.Id switch
            {
                CityLifeCatalog.OldTowerFootballVenue => "786953",
                CityLifeCatalog.ParkFootballVenue => "52756B",
                CityLifeCatalog.GardenFootballVenue => "6E7989",
                _ => "557368"
            });
            var steel = Mats.Lit(rail);
            int fenceEnd = (int)halfLength + 2;
            float fenceZ = halfWidth + 2;
            for (int x = -fenceEnd; x <= fenceEnd; x += 2) fence.Box(new Vector3(x, 1, fenceZ), .07f, 2, .07f, steel);
            for (int i = 0; i < 7; i++) fence.Rod(new Vector3(-fenceEnd,.2f+i*.29f,fenceZ),new Vector3(fenceEnd,.2f+i*.29f,fenceZ),.025f,steel);
            for (int i = -fenceEnd * 4; i <= fenceEnd * 4; i++) fence.Rod(new Vector3(i*.25f,.12f,fenceZ),new Vector3(i*.25f,1.96f,fenceZ),.014f,steel);
            fence.Build(_root,"Park sideline fence");
            if (venue != null && !duel)
            {
                Prims.Box(_root, "Pitch sign", new Vector3(0, 1.04f, fenceZ - .09f), new Vector3(11.4f, 1.06f, .15f), steel);
                Prims.SignText(_root, GameText.Translate(venue.Name), new Vector3(0, 1.06f, fenceZ - .18f),
                    10.8f, .67f, ArtDirection.Cream);
            }
            int benches = (int)(halfLength / 6);
            for (int i=-benches;i<=benches;i++) DistrictFinishes.SlattedBench(_root,new Vector3(i*6,.08f,fenceZ+1.4f),180);
            for (int i=-6;i<=6;i++) PaintedWoodland.Plant(_root,new Vector3(i*5.3f,0,halfWidth+8+i%3),7+Mathf.Abs(i)%4,i%3==0?1:0,34+i*2,true,2);
            foreach (int side in new[]{-1,1}) for (int i=-2;i<=3;i++)
                PaintedWoodland.Plant(_root,new Vector3(side*(halfLength+10+Mathf.Abs(i)%2),0,i*5.3f),8+Mathf.Abs(i)%3,0,93+i+side,true,2);
        }

        internal void Draw(FiveAsideMatch match,float dt)
        {
            for (int i = 0; i < match.Players.Length; i++)
            {
                var p=match.Players[i];
                var body=_players[i]; var motion=_motion[i];
                body.localPosition = new Vector3(p.Position.x,.08f,p.Position.y);
                if (p.Facing.sqrMagnitude>.01f) body.localRotation=Quaternion.LookRotation(new Vector3(p.Facing.x,0,p.Facing.y));
                motion.Advance(dt);
                float trap = .28f * Mathf.Sin(Mathf.PI * p.FirstTouch / FiveAsideMatch.FirstTouchTime);
                motion.SetKickPose(Mathf.Max(trap, Mathf.Sin(Mathf.PI * Mathf.Clamp01(p.Kick / .3f))));
                if (p.Slide>0) motion.ApplyFootballSlide(Mathf.Clamp01(p.Slide/.44f));
                if (!match.IsDuel && i % match.TeamSize == 0)
                {
                    if (p.Stretch > 0 || p.Dive > 0)
                    {
                        float weight = p.Dive > 0
                            ? Mathf.SmoothStep(0, 1, Mathf.Clamp01(p.Dive / (FiveAsideMatch.SaveAnimationTime * .78f)))
                            : p.Stretch;
                        float lateral = Vector2.Dot(p.SavePoint - p.Position, new Vector2(p.Facing.y, -p.Facing.x));
                        // Keep the trailing foot planted. A full roll around the ankles would
                        // put the head on top of the feet in the near-side camera projection.
                        float reachSide = Mathf.Clamp(lateral, -1, 1) * weight;
                        body.localRotation *= Quaternion.Euler(12 * Mathf.Abs(reachSide), 0, -29 * reachSide);
                        body.localPosition += Vector3.up * (.055f * Mathf.Abs(reachSide));
                        bool gathering = match.Owner == i && match.KeeperHolding;
                        Vector2 ballAt = gathering ? match.Ball : p.SavePoint;
                        float height = gathering ? match.Height : p.SaveHeight;
                        Vector3 reach = _root.TransformPoint(new Vector3(ballAt.x, .22f + height, ballAt.y));
                        float crouch = Mathf.Lerp(.78f, .08f, Mathf.InverseLerp(.05f, 1.35f, height));
                        if (!gathering && Mathf.Abs(lateral) > .58f)
                            motion.SetReachPose(reach, weight, crouch, lateral < 0);
                        else
                            motion.SetFootballCatchPose(reach, gathering ? 1 : weight, crouch);
                    }
                    else if ((match.KeeperHolding && match.Owner == i) ||
                        (match.RestartKind == FootballRestart.GoalClearance && match.RestartTeam == match.TeamOf(i)))
                        motion.SetFootballCatchPose(_root.TransformPoint(new Vector3(match.Ball.x, .22f + match.Height, match.Ball.y)), 1, 0);
                    else if (p.Throw > 0)
                    {
                        float t = 1 - p.Throw / .28f;
                        Vector3 reach = body.TransformPoint(new Vector3(.20f, Mathf.Lerp(1.08f, 1.46f, t), Mathf.Lerp(.38f, .75f, t)));
                        motion.SetReachPose(reach, 1 - t * t, 0, false);
                    }
                    else if (!match.Stopped && match.TeamOf(match.LastTouch) != match.TeamOf(i)
                        && (match.Ball - p.Position).sqrMagnitude < 15 * 15)
                    {
                        var ready = body.TransformPoint(new Vector3(0, .85f, .5f));
                        motion.SetFootballCatchPose(ready, .58f, .45f);
                    }
                    else motion.ClearReachPose();
                }
            }
            var ball=match.Ball;
            _ball.localPosition=new Vector3(ball.x,.22f+match.Height,ball.y);
            Vector2 roll=match.BallVelocity;
            _ball.Rotate(new Vector3(roll.y,0,-roll.x)*((Mathf.Rad2Deg/.16f)*dt), Space.World);
            _marker.localPosition=_players[match.Active].localPosition;
            UpdateAimGuide(match);
            if (match.IsDuel)
            {
                var target = _root.position + Vector3.up * .3f;
                _camera.orthographic = true;
                _camera.orthographicSize = Mathf.Max(7.8f, 14.8f / _camera.aspect);
                _camera.transform.position = target + new Vector3(0, 20, -21);
                _camera.transform.LookAt(target);
                return;
            }
            // A first touch can reverse the ball in a few frames. Follow the carrier, not each foot tap.
            Vector2 lead = match.Owner >= 0 ? match.Players[match.Owner].Velocity * .25f : roll * .22f;
            if (match.Receiving) lead = (match.KickOrigin - ball) * .30f;
            Vector2 wanted=ball+Vector2.ClampMagnitude(lead,3.3f);
            wanted.x=Mathf.Clamp(wanted.x,-22.5f,22.5f);
            wanted.y=Mathf.Clamp(wanted.y*.60f,-match.PitchHalfWidth*.53f,match.PitchHalfWidth*.53f);
            float blend=dt<=0?1:1-Mathf.Exp(-dt*4);
            _focus=Vector2.Lerp(_focus,wanted,blend);
            float zoom = match.Owner >= 0 ? 0 : Mathf.Clamp((roll.magnitude - 13) * .09f, 0, 1.25f);
            _size=Mathf.Lerp(_size,MatchViewSize+zoom,blend);
            var look=_root.position+new Vector3(_focus.x,.3f,_focus.y);
            _camera.orthographic=true;
            _camera.orthographicSize=Mathf.Max(_size,18f/Mathf.Max(.5f,_camera.aspect));
            _camera.transform.position=look+new Vector3(0,18.5f,-25);
            _camera.transform.LookAt(look);
        }

        internal void UpdateAimGuide(FiveAsideMatch match)
        {
            Vector2 origin = match.KickOrigin;
            bool receive = match.Receiving && !match.Paused && !match.Finished &&
                (origin - match.Ball).sqrMagnitude > 1.4f && (origin - match.Players[match.Active].Position).sqrMagnitude > .64f;
            _receiveGuide.gameObject.SetActive(receive);
            if (receive) _receiveGuide.localPosition = new Vector3(origin.x, .085f, origin.y);
            Vector2 direction = match.KickDirection;
            bool visible = !match.Paused && !match.Finished && direction.sqrMagnitude > .01f;
            _aimGuide.gameObject.SetActive(visible);
            if (!visible) return;
            _aimGuide.localPosition = new Vector3(origin.x, .09f, origin.y);
            _aimGuide.localRotation = Quaternion.LookRotation(new Vector3(direction.x, 0, direction.y));
        }

        internal Transform FrameChampions(float elapsed)
        {
            const float gatherSeconds = 1.6f;
            bool portrait = elapsed >= gatherSeconds;
            float gather = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / gatherSeconds));
            float dt = elapsed - _championFrameTime;
            _championFrameTime = elapsed;
            _marker.gameObject.SetActive(false);
            _aimGuide.gameObject.SetActive(false);
            _receiveGuide.gameObject.SetActive(false);
            for (int i = 0; i < 10; i++)
            {
                if (i >= 5) { _players[i].gameObject.SetActive(false); continue; }
                float x = (i - 2) * 1.12f;
                var start = new Vector3(x * 2.3f, .07f, i % 2 * 2.3f + 1.8f);
                var end = new Vector3(x, .07f, Mathf.Abs(x) * .2f);
                var body = _players[i];
                var motion = _motion[i];
                body.localPosition = Vector3.Lerp(start, end, gather);
                var approach = Quaternion.LookRotation(end - start);
                float faceFront = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.77f, 1f, gather));
                body.localRotation = Quaternion.Slerp(approach, Quaternion.Euler(0, 180, 0), faceFront);
                if (elapsed <= 0 || dt < 0)
                {
                    motion.ClearReachPose();
                    motion.ResetMotion();
                }
                motion.Advance(dt > 0 ? dt : .001f);
                float raise = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.43f + i * .025f, 1.91f + i * .025f, elapsed));
                motion.SetFootballVictory(raise * (.97f + .03f * Mathf.Sin(elapsed * 4f + i)));
            }
            _ball.localPosition = new Vector3(-2.8f,.22f,-.55f);
            var target = _root.TransformPoint(Vector3.up * (portrait ? 1.05f : .7f));
            _camera.orthographic = true;
            _camera.orthographicSize = portrait ? 2.2f : Mathf.Lerp(6,4,gather);
            _camera.transform.position = target + (portrait ? new Vector3(.7f,1.05f,-10) : new Vector3(3,7,-12));
            _camera.transform.LookAt(target);
            return _root;
        }

        internal void Close()
        {
            if (_camera != null)
            {
                _camera.orthographic=_oldOrtho; _camera.orthographicSize=_oldSize;
                _camera.transform.SetPositionAndRotation(_oldPosition,_oldRotation);
            }
            _root.gameObject.SetActive(false);
            Kill.It(_root.gameObject);
        }
    }
}
