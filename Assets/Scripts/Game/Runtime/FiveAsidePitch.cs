using System.Linq;
using PCShopSell.Core.Session;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    internal sealed class FiveAsidePitch
    {
        private readonly Transform _root, _ball, _marker;
        private readonly Transform[] _players;
        private readonly FigureMotion[] _motion;
        private readonly Camera _camera;
        private readonly bool _oldOrtho;
        private readonly float _oldSize;
        private readonly Vector3 _oldPosition;
        private readonly Quaternion _oldRotation;
        private Vector2 _focus;
        private float _size = 8.7f;
        private float _championFrameTime;
        internal Vector3 BallWorld => _ball.position;

        internal static readonly string[] AwayKits = { "CE512C", "BD493D", "4C61AE", "824FA4", "47783B", "A65D26", "49774B", "8B4A3A", "394D80", "D79B41" };

        internal FiveAsidePitch(Transform parent, Camera camera, string[] squad = null, int rival = 0, GameSession duelSession = null)
        {
            bool duel = duelSession != null;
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
            BuildGround(halfLength, halfWidth);
            FootballPitchArt.BuildGoals(_root, halfLength, duel ? FiveAsideMatch.DuelGoalHalfWidth : FiveAsideMatch.GoalHalfWidth);
            _ball = FootballPitchArt.BuildBall(_root);
            string[] people = { "life_coach", "res_coder", "keeper_phone", "res_flower", "life_golfer",
                "life_enterprise", "resident_zengyu", "life_coach", "res_coder", "keeper_phone" };
            if (squad?.Length == 5) System.Array.Copy(squad, people, 5);
            if (rival > 0)
            {
                for (int i = 0; i < 5; i++) people[i + 5] = PCShopSell.Core.Session.SportSeason.RivalPlayer(rival, i);
            }
            if (duel) people = new[] { "player", duelSession.RunningCityActivity.Participants.FirstOrDefault()?.PersonId ?? "life_coach" };
            _players = new Transform[people.Length];
            _motion = new FigureMotion[people.Length];
            for (int i = 0; i < people.Length; i++)
            {
                var player = duel && i == 0
                    ? Prims.Figure(_root, "Footballer0", ArtDirection.Clay, ArtDirection.Cream, 1, FigureAppearance.Player)
                    : Prims.FigureForPerson(_root, "Footballer" + i, ArtDirection.Clay, ArtDirection.Cream, 1, people[i],
                        recruitAppearance: duelSession?.CityPerson(people[i])?.RecruitAppearance ?? 0);
                if (duel && i == 0) Prims.Dress(player, duelSession.EquippedOutfit);
                else
                {
                    Color kit = ArtDirection.Hex(duel ? "CE512C" : i == 0 ? "F3B344" : i == 5 ? "7E5BA6" : i < 5 ? "167F88" : AwayKits[rival]);
                    player.GetComponent<PlayerCharacterModel>().DressNpc("short", kit,
                        ArtDirection.Hex(!duel && i < 5 ? "153E56" : "FBDFBB"), kit, ArtDirection.Cream, "shorts");
                }
                _players[i] = player.transform;
                _motion[i] = player.GetComponent<FigureMotion>();
                _motion[i].SportsLocomotion = true;
            }
            _marker = NewChild(_root, "ControlledPlayer");
            var badge = new VenueMesh();
            var gold = Mats.Unlit(ArtDirection.Hex("FFD66D"));
            badge.Arc(Vector3.up*.08f,Vector3.right*.40f,Vector3.forward*.40f,0,360,32,.035f,gold);
            var left = new Vector3(-.13f,1.97f,0);
            var right = new Vector3(.13f,1.97f,0);
            var tip = Vector3.up*1.78f;
            badge.Triangle(gold, left, right, tip);
            badge.Triangle(gold, tip, right, left);
            badge.Build(_marker,"ControlMarker");
        }

        private static Transform NewChild(Transform parent, string name)
        {
            var result = new GameObject(name).transform;
            result.SetParent(parent,false);
            return result;
        }

        private void BuildGround(float halfLength, float halfWidth)
        {
            Prims.Box(_root,"Park grass",new Vector3(0,-.24f,0),new Vector3(120,.4f,80),DistrictFinishes.Meadow());
            Prims.Box(_root, "Paving", Vector3.down * .06f, new Vector3(halfLength * 2 + 6, .12f, halfWidth * 2 + 5),
                DistrictFinishes.Tile("graniteWalk",new Vector2(15,9)));
            FootballPitchArt.BuildSurface(_root, halfLength, halfWidth);
            var fence = new VenueMesh();
            var steel = Mats.Lit(ArtDirection.Hex("557368"));
            int fenceEnd = (int)halfLength + 2;
            float fenceZ = halfWidth + 2;
            for (int x = -fenceEnd; x <= fenceEnd; x += 2) fence.Box(new Vector3(x, 1, fenceZ), .07f, 2, .07f, steel);
            for (int i = 0; i < 7; i++) fence.Rod(new Vector3(-fenceEnd,.2f+i*.29f,fenceZ),new Vector3(fenceEnd,.2f+i*.29f,fenceZ),.025f,steel);
            for (int i = -fenceEnd * 4; i <= fenceEnd * 4; i++) fence.Rod(new Vector3(i*.25f,.12f,fenceZ),new Vector3(i*.25f,1.96f,fenceZ),.014f,steel);
            fence.Build(_root,"Park sideline fence");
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
                motion.SetKickPose(Mathf.Sin(Mathf.PI*Mathf.Clamp01(p.Kick/.3f)));
                if (p.Slide>0) motion.ApplyFootballSlide(Mathf.Clamp01(p.Slide/.44f));
                if (!match.IsDuel && i % 5 == 0)
                {
                    if (p.Dive>0)
                    {
                        float weight=Mathf.Sin(Mathf.PI*p.Dive/.43f);
                        float lateral=Vector2.Dot(p.SavePoint-p.Position,new Vector2(p.Facing.y,-p.Facing.x));
                        body.localRotation *= Quaternion.Euler(0,0,-Mathf.Clamp(lateral*70,-58,58)*weight);
                        Vector3 reach=_root.TransformPoint(new Vector3(p.SavePoint.x,.28f+p.SaveHeight,p.SavePoint.y));
                        motion.SetReachPose(reach, weight,.5f,lateral<0);
                    }
                    else motion.ClearReachPose();
                }
            }
            var ball=match.Ball;
            _ball.localPosition=new Vector3(ball.x,.22f+match.Height,ball.y);
            Vector2 roll=match.BallVelocity;
            _ball.Rotate(new Vector3(roll.y,0,-roll.x)*((Mathf.Rad2Deg/.16f)*dt), Space.World);
            _marker.localPosition=_players[match.Active].localPosition;
            if (match.IsDuel)
            {
                var target = _root.position + Vector3.up * .3f;
                _camera.orthographic = true;
                _camera.orthographicSize = Mathf.Max(7.8f, 14.8f / _camera.aspect);
                _camera.transform.position = target + new Vector3(0, 20, -21);
                _camera.transform.LookAt(target);
                return;
            }
            Vector2 wanted=ball+Vector2.ClampMagnitude(roll*.22f,2.6f);
            wanted.x=Mathf.Clamp(wanted.x,-13.6f,13.6f);
            wanted.y=Mathf.Clamp(wanted.y*.47f,-4,4);
            float blend=dt<=0?1:1-Mathf.Exp(-dt*5);
            _focus=Vector2.Lerp(_focus,wanted,blend);
            _size=Mathf.Lerp(_size,8.7f+Mathf.Clamp((roll.magnitude-7)*.12f,0,1.7f),blend);
            var look=_root.position+new Vector3(_focus.x,.3f,_focus.y);
            _camera.orthographic=true;
            _camera.orthographicSize=Mathf.Max(_size,12.2f/Mathf.Max(.5f,_camera.aspect));
            _camera.transform.position=look+new Vector3(0,15.7f,-26);
            _camera.transform.LookAt(look);
        }

        internal Transform FrameChampions(float elapsed)
        {
            const float gatherSeconds = 1.6f;
            bool portrait = elapsed >= gatherSeconds;
            float gather = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / gatherSeconds));
            float dt = elapsed - _championFrameTime;
            _championFrameTime = elapsed;
            _marker.gameObject.SetActive(false);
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
