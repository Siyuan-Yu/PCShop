using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine.AI;
using PCShopSell.Core.Session;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    public sealed partial class QuarterlyExpoView
    {
        // Build a local, flat navigation surface from the footprints of the actual fittings.
        // Height on the carpet and stage is resolved separately for the figure's feet.
        private readonly List<NavMeshBuildSource> _walkSources = new();
        private int _permanentSources,_fittedSources;
        private string _walkEvent;
        public int WalkSurfaceVersion {get;private set;}
        private NavMeshData _walkMesh;
        private NavMeshDataInstance _walkRegistration;

        private void BlockWalk(Transform parent, Vector3 at, float width, float depth)
        {
            Vector3 p = _live.InverseTransformPoint(parent.TransformPoint(at));
            var rotation = Quaternion.Inverse(_live.rotation) * parent.rotation;
            _walkSources.Add(new NavMeshBuildSource {
                shape = NavMeshBuildSourceShape.Box, area = 1,
                transform = Matrix4x4.TRS(new Vector3(p.x, .78f, p.z), rotation, Vector3.one),
                size = new Vector3(width, 1.8f, depth)
            });
        }

        // 只在道具出现、消失或换区时更新占地；库存或热度独立变化无需重新烘焙。
        private void SyncEventFootprint(string effect,string zone)
        {
            string layout=effect==null?"clear":zone+":"+effect;
            if(layout==_walkEvent)return;
            _walkEvent=layout;
            _walkSources.RemoveRange(_fittedSources,_walkSources.Count-_fittedSources);
            if(effect!=null && _eventProps.TryGetValue(effect,out var prop))
            {
                var root=prop.transform;
                switch(effect)
                {
                    case "performance": BlockWalk(root,Vector3.zero,2,1.1f);break;
                    case "queue": BlockWalk(root,new Vector3(1.35f,0,0),2.84f,.12f);break;
                    case "stock": BlockWalk(root,new Vector3(.7f,0,0),2,.6f);break;
                    case "camera": case "interview": BlockWalk(root,Vector3.zero,.78f,.8f);break;
                    case "fault":
                        BlockWalk(root,Vector3.zero,.52f,.37f);
                        BlockWalk(root,new Vector3(.8f,0,0),.8f,.45f);
                        break;
                    default: BlockWalk(root,Vector3.zero,.52f,.37f);break;
                }
            }
            BakeWalkSurface();
        }

        private void BakeWalkSurface()
        {
            ReleaseWalkSurface();
            var settings = NavMesh.GetSettingsByIndex(0);
            settings.agentRadius = .29f;
            settings.overrideVoxelSize = true;
            settings.voxelSize = .10f;
            _walkMesh=NavMeshBuilder.BuildNavMeshData(settings,_walkSources,
                new Bounds(new Vector3(0,.5f,19.5f),new Vector3(84,6,42)),Vector3.zero,Quaternion.identity);
            if(_walkMesh != null) _walkRegistration=NavMesh.AddNavMeshData(_walkMesh,_live.position,_live.rotation);
            WalkSurfaceVersion++;
        }

        private void ReleaseWalkSurface()
        {
            if(_walkRegistration.valid) _walkRegistration.Remove();
            if(_walkMesh!=null) { Kill.It(_walkMesh); _walkMesh=null; }
        }
        private void OnDestroy() => ReleaseWalkSurface();

        private Vector3 WalkWorld(Vector2 point) => _live.TransformPoint(new Vector3(point.x,0,point.y));
        private Vector2 WalkLocal(Vector3 point)
        {
            Vector3 p=_live.InverseTransformPoint(point);
            return new Vector2(p.x,p.z);
        }

        public void RouteAcrossHall(Vector2 from,Vector2 to,Queue<Vector2> corners)
        {
            corners.Clear();
            if(!_walkRegistration.valid || !NavMesh.SamplePosition(WalkWorld(from),out var start,2.5f,1)
                || !NavMesh.SamplePosition(WalkWorld(to),out var end,3f,1)) return;
            var path=new NavMeshPath();
            if(!NavMesh.CalculatePath(start.position,end.position,1,path) || path.status!=NavMeshPathStatus.PathComplete) return;
            foreach(var corner in path.corners)
            {
                var pt=WalkLocal(corner);
                if((pt-from).sqrMagnitude>.0025f) corners.Enqueue(pt);
            }
        }

        public Vector2 WalkToward(Vector2 from,Vector2 direction)
        {
            if(!_walkRegistration.valid || !NavMesh.SamplePosition(WalkWorld(from),out var start,2.5f,1)) return from;
            var end=start.position+_live.TransformDirection(new Vector3(direction.x,0,direction.y));
            return NavMesh.Raycast(start.position,end,out var hit,1)? WalkLocal(hit.position):WalkLocal(end);
        }

        private float FloorHeight(float x,float z)
        {
            Vector3 stage=LocalPoint("stage");
            float dz=z-stage.z;
            if(Mathf.Abs(x-stage.x)<1.9f && dz>=-4.355f && dz< -3.2f)
                return FY+Mathf.Clamp(1+Mathf.FloorToInt((dz+4.355f)/.34f),1,3)*.12f;
            if(Mathf.Abs(x-stage.x)<7.7f && Mathf.Abs(z-stage.z)<3.2f) return stage.y;
            float halfWidth=(10+(_exhibit?.Booth??0)*3)*.5f;
            if(Mathf.Abs(x)<halfWidth && Mathf.Abs(z-13)<BoothDepth*.5f) return FY+.074f;
            return FY;
        }

        public Vector3 ExpoFloorPoint(double x,double z) =>
            _live.TransformPoint(new Vector3((float)x,FloorHeight((float)x,(float)z),(float)z));

        public bool TryExpoFloorPoint(Ray ray, out Vector2 point)
        {
            point = default;
            var plane = new Plane(_live.up, _live.TransformPoint(new Vector3(0,FY,0)));
            if (!plane.Raycast(ray, out float distance)) return false;
            var local = _live.InverseTransformPoint(ray.GetPoint(distance));
            float x=local.x,z=local.z;
            const float edgeTolerance = .015f;
            if (Mathf.Abs(x) > 42 + edgeTolerance || z < -edgeTolerance || z > 40 + edgeTolerance) return false;
            point = new Vector2(Mathf.Clamp(x, -40, 40), Mathf.Clamp(z, 0, 39));
            return true;
        }

        public void SyncExpoDispatchLocations(GameSession session)
        {
            if (_exhibit?.Attending != true || _exhibit.FlowVersion == 0 || !_kols.Any()) return;
            var e = _exhibit;
            foreach (var pair in _kols)
            {
                var assignment = e.Dispatches.FirstOrDefault(item =>
                    item.PersonId == pair.Key && item.Day == session.Clock.Today.TotalDays);
                if (assignment == null || QuarterlyExpoRules.Zone(assignment.Zone) is not ExpoZone zone) continue;
                int lane = Array.IndexOf(e.KolIds, pair.Key);
                float dx=(lane%5-2)*1.13f, dz=lane/5*1.06f;
                Vector2 point=zone.Id switch
                {
                    "talk" => new Vector2(-26+dx,28.4f+dz),
                    "rival" => new Vector2(-26+dx,15.2f-dz),
                    "rest" => new Vector2(33+dx,9.9f+dz),
                    "reception" => new Vector2(-24+dx,4.05f-dz),
                    "stage" => new Vector2(StagePresenterSpot(lane).x,StagePresenterSpot(lane).z),
                    _ => new Vector2((float)zone.X+dx,(float)zone.Z+1.78f+dz)
                };
                pair.Value.transform.position=ExpoFloorPoint(point.x,point.y);
                var motion=pair.Value.GetComponent<FigureMotion>();
                motion.ActivityKind=zone.Id=="stage" && (!_stageModerator.activeSelf || lane!=0) ? null : "expo";
            }
        }
    }
}
