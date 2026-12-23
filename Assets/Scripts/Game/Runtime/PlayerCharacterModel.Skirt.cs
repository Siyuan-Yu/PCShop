using System.Collections.Generic;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    internal sealed partial class PlayerCharacterModel
    {
        private const string LongSkirt = "NpcBottom-painted_longskirt";
        private bool _longSkirt;
        internal bool WearingLongSkirt => _longSkirt;
        private float _sweep, _trail, _sway;

        // 长裙跨过膝盖后应重新向下垂落。将骨骼旋转改为分段变形，
        // 只在创建共享网格时计算形状，动作过程中只需调整权重。
        private static void AddLongSkirtFolds(Mesh mesh, List<Vector3> points, List<bool> cloth)
        {
            var back = new Vector3[points.Count];
            var knee = new Vector3[points.Count];
            var hem = new Vector3[points.Count];
            var left = new Vector3[points.Count];
            var right = new Vector3[points.Count];
            var gather = new Vector3[points.Count];
            var shin = new Vector3[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                if (!cloth[i]) continue;
                Vector3 p = points[i];
                float d = Mathf.Max(0, HipHeight - p.y);
                float edge = Ease(.24f, .53f, d);
                float side = Ease(.065f, .17f, Mathf.Abs(p.x));
                float spread = Mathf.Sign(p.x) * side;
                float front = Ease(-.045f, .074f, p.z);
                float rear = Ease(.045f, -.065f, p.z);
                float thigh = Mathf.Clamp01(d / .307f);
                float cap = 1 - Ease(.212f, .49f, d);
                float curve = Ease(.02f, .365f, d);
                // 膝盖先将前片顶起，越过膝盖的布料向下弯折。
                knee[i] = new Vector3(.034f * spread * curve, (.154f + .133f * cap) * thigh * front,
                    (.312f * Ease(.008f, .331f, d) - .212f * edge) * front);
                // 只有小腿向前伸直时才把下缘带出去，屈膝时让它绕过膝头回落。
                shin[i] = new Vector3(.011f * spread, .013f * front, .158f * front) * edge;
                // 后片为后撤的腿让位，不能把另一侧的褶也带成直线。
                back[i] = new Vector3(.029f * spread * curve, .088f * edge * rear,
                    -(.106f * curve + .154f * edge) * rear);
                hem[i] = new Vector3(.011f * spread, -.018f * front + .018f * rear,
                    .042f * front - .026f * rear) * edge;
                // 左右步交替时，抬腿的一侧提起，另一侧垂落。
                float cross = Mathf.Clamp(p.x / .18f, -1, 1);
                var roll = new Vector3(.021f, .039f * cross, .026f * cross) * edge;
                var fall = new Vector3(0, -.117f, -.082f) * curve * front;
                right[i] = roll + fall * Ease(.016f, -.141f, p.x);
                left[i] = -roll + fall * Ease(-.016f, .141f, p.x);
                gather[i] = new Vector3(.042f * spread, .229f * (.97f - .74f * front),
                    .100f * rear) * Ease(.19f, .50f, d);
            }
            // 只在建模时计算折面的法线差值，复用相同的拓扑和缓冲区。
            var triangles = mesh.triangles;
            var normals = mesh.normals;
            var dn = new Vector3[points.Count];
            void Fold(string name, Vector3[] delta)
            {
                System.Array.Clear(dn, 0, dn.Length);
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    int a = triangles[i], b = triangles[i+1], c = triangles[i+2];
                    if (!cloth[a]) continue;
                    Vector3 ab = points[b] - points[a], ac = points[c] - points[a];
                    var area = Vector3.Cross(ab + delta[b] - delta[a], ac + delta[c] - delta[a]);
                    if (Vector3.Dot(Vector3.Cross(ab, ac), normals[a]) < 0) area = -area;
                    dn[a] += area;
                    dn[b] += area;
                    dn[c] += area;
                }
                for (int i = 0; i < dn.Length; i++)
                    if (dn[i].sqrMagnitude > 1e-10f) dn[i] = dn[i].normalized - normals[i];
                mesh.AddBlendShapeFrame(name, 100, delta, dn, null);
            }
            Fold("SkirtStride", back);
            Fold("SkirtKnee", knee);
            Fold("HemFollow", hem);
            Fold("HemLeft", left);
            Fold("HemRight", right);
            Fold("HemGather", gather);
            Fold("ShinClearance", shin);
        }

        private void DrapeLongSkirt(float seat, float dt)
        {
            Vector3 Knee(int hip) => _bones[hip].localRotation * _bones[hip+1].localPosition;
            Vector3 Ankle(int hip, Vector3 knee) => knee + _bones[hip].localRotation *
                (_bones[hip+1].localRotation * _bones[hip+2].localPosition);
            Vector3 a = Knee(9), b = Knee(12);
            Vector3 fa = Ankle(9, a), fb = Ankle(12, b);
            float forward = Mathf.Max(a.z, b.z);
            float lift = Mathf.Clamp01((forward - .012f) / .303f);
            float rear = Mathf.Max(-Mathf.Min(a.z, b.z) / .146f, (-Mathf.Min(fa.z, fb.z) - .055f) / .275f);
            rear = Mathf.Clamp01(rear);
            float reach = Mathf.Clamp01((Mathf.Max(fa.z, fb.z) - .02f) / .29f);
            float bend = Ease(.62f, .275f, -Mathf.Min(fa.y, fb.y));
            float swing = Mathf.Clamp((b.z - a.z) / .31f, -1, 1);
            if (seat > .99f || dt < 0)
                _sweep = _sway = _trail = 0;
            // 同一帧内动作会多次求姿态。只在实际经过时间时推进惯性。
            else if (dt > 0)
            {
                _sweep = Mathf.Lerp(_sweep, Mathf.Max(lift, reach), 1 - Mathf.Exp(-dt * 12));
                _sway = Mathf.Lerp(_sway, swing, 1 - Mathf.Exp(-dt * 26));
                _trail = Mathf.Lerp(_trail, rear, 1 - Mathf.Exp(-dt * 14));
            }
            float amount = 100 * (1 - seat);
            _legs.SetBlendShapeWeight(1, amount * Mathf.Max(rear, _trail));
            _legs.SetBlendShapeWeight(2, amount * Mathf.Max(lift, Mathf.Max(reach * .76f, _sweep * .73f)));
            _legs.SetBlendShapeWeight(3, amount * _sweep);
            _legs.SetBlendShapeWeight(4, amount * Mathf.Max(0, -_sway));
            _legs.SetBlendShapeWeight(5, amount * Mathf.Max(0, _sway));
            _legs.SetBlendShapeWeight(6, amount * bend);
            // 下蹲时双膝同时向前，脚踝仍在原处。
            float crouch = Ease(.045f, .215f, Mathf.Min(a.z, b.z));
            _legs.SetBlendShapeWeight(7, amount * Mathf.Max(reach, .56f * crouch));
        }
    }
}
