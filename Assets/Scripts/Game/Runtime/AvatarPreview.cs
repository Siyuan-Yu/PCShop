using PCShopSell.Core.Session;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    /// <summary>
    /// 衣柜里的“镜子”：远处一个小舞台 + 一台只渲染到 RenderTexture 的相机，
    /// 把主角按当前衣服画成一张图给界面用。每次需要时手动渲染一次，不占每帧开销。
    /// </summary>
    public sealed class AvatarPreview
    {
        internal const float CreatorFaceZoom = .09f;
        private static readonly Vector3 Origin = new Vector3(4000, 0, 4000);

        private readonly GameObject _root;
        private readonly GameObject _figure;
        private readonly Camera _cam;
        private readonly HomeRoomView _creatorRoom;
        private string _previewOutfit;
        private Transform _gestureHead, _waveArm;
        private Quaternion _waveArmRest;

        public RenderTexture Texture { get; }

        public AvatarPreview(bool portrait = false, bool verification = false, int creatorStage = 0)
        {
            bool inRoom = creatorStage == 1;
            Texture = new RenderTexture(inRoom ? 1600 : 300, inRoom ? 900 : 380, 16) { name = "AvatarPreview" };
            if (inRoom) Texture.antiAliasing = 2;
            _root = new GameObject("AvatarPreview");
            _root.transform.position = Origin + Vector3.right * (creatorStage > 0 ? 110 + creatorStage * 40 : verification ? 80 : portrait ? 40 : 0);

            if (inRoom)
            {
                _creatorRoom = new HomeRoomView(_root.transform);
                _figure = _creatorRoom.PrepareCreatorStage();
                _creatorRoom.Root.localPosition = -_figure.transform.localPosition;
            }
            else
            {
                _figure = Prims.Figure(_root.transform, "Figure", ArtDirection.Clay, new Color(0.95f, 0.8f, 0.65f), 1.1f, FigureAppearance.Player);
                _figure.transform.localRotation = Quaternion.Euler(0, -22f, 0);
                Prims.Shape(PrimitiveType.Cylinder, _root.transform, "Floor", new Vector3(0, -0.02f, 0), new Vector3(2.4f, 0.02f, 2.4f), Mats.Lit(new Color(0.33f, 0.31f, 0.3f)));
            }

            var camGo = new GameObject("Camera");
            camGo.transform.SetParent(_root.transform, false);
            camGo.transform.localPosition = new Vector3(0, 0.82f, 4.4f);
            camGo.transform.localRotation = Quaternion.Euler(2f, 180f, 0);
            _cam = camGo.AddComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0.17f, 0.19f, 0.24f);
            _cam.fieldOfView = 28f;
            _cam.nearClipPlane = 0.3f;
            _cam.farClipPlane = 20f;
            if (inRoom)
            {
                camGo.transform.localRotation = Quaternion.Euler(7, 0, 0);
                _cam.orthographic = true;
            }
            else if (portrait)
            {
                camGo.transform.localPosition = new Vector3(0, 1.31f, 4.4f);
                camGo.transform.localRotation = Quaternion.Euler(0, 180, 0);
                _cam.orthographic = true;
                _cam.orthographicSize = .47f;
                _cam.backgroundColor = new Color(.27f, .24f, .19f);
            }
            else if (verification)
            {
                _figure.transform.localRotation = Quaternion.identity;
                camGo.transform.localPosition = new Vector3(0, 1.03f, 4.4f);
                camGo.transform.localRotation = Quaternion.Euler(0, 180, 0);
                _cam.orthographic = true;
                _cam.orthographicSize = .82f;
                _cam.backgroundColor = new Color(.10f, .15f, .21f);
            }
            _cam.targetTexture = Texture;
            _cam.enabled = false;

            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(_root.transform, false);
            lightGo.transform.localPosition = new Vector3(1.6f, 2.4f, 2.6f);
            if (inRoom) lightGo.transform.localPosition = new Vector3(-1.2f, 2.6f, -1.8f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 9f;
            light.intensity = 6f;
            light.color = new Color(1f, 0.96f, 0.9f);
        }

        /// <summary>按这件衣服换装，渲染一次。</summary>
        public void Render(string outfitId)
        {
            Prims.Dress(_figure, outfitId);
            _cam.Render();
        }

        internal void SetCreatorViewport(float width, float height)
        {
            if (width < 1 || height < 1) return;
            float scale = Mathf.Min(1f, 1600f / width, 1080f / height);
            int w = Mathf.Max(1, Mathf.RoundToInt(width * scale));
            int h = Mathf.Max(1, Mathf.RoundToInt(height * scale));
            _cam.aspect = width / height;
            if (Texture.width == w && Texture.height == h) return;
            _cam.targetTexture = null;
            Texture.Release();
            Texture.width = w;
            Texture.height = h;
            Texture.Create();
            _cam.targetTexture = Texture;
        }

        internal void RenderCreatorFrame(float distance)
        {
            distance = Mathf.Clamp01(distance);
            const float fullBodySize = 1.03f;
            _cam.orthographicSize = Mathf.Lerp(.30f, fullBodySize, distance);
            if (_creatorRoom != null)
            {
                // Keep the face close-up at its original scale and double the full-body framing.
                _cam.orthographicSize += fullBodySize * Mathf.InverseLerp(CreatorFaceZoom, 1f, distance);
                float z = -2.1f;
                float aim = Mathf.Lerp(1.36f, .84f, distance);
                _cam.transform.localPosition = new Vector3(.14f * _cam.aspect * _cam.orthographicSize,
                    aim - z * Mathf.Tan(7 * Mathf.Deg2Rad), z);
            }
            else
            {
                var pos = _cam.transform.localPosition;
                pos.y = Mathf.Lerp(1.41f,.87f,distance);
                _cam.transform.localPosition = pos;
            }
            _cam.Render();
        }

        internal void SetCreatorAppearance(PlayerIdentity identity, float yaw = -15f)
        {
            if (_creatorRoom != null && _previewOutfit != identity.StarterOutfit)
            {
                Prims.Dress(_figure, identity.StarterOutfit);
                _previewOutfit = identity.StarterOutfit;
            }
            _figure.GetComponent<PlayerCharacterModel>().SetLook(identity);
            _figure.transform.localRotation = Quaternion.Euler(0, yaw + (_creatorRoom != null ? 180f : 0), 0);
        }

        public void PrepareVerification(string outfitId)
        {
            Prims.Dress(_figure, outfitId);
            var motion = _figure.GetComponent<FigureMotion>();
            motion.LocomotionEnabled = false;
            var torso = motion.Torso;
            _gestureHead = torso.Find("Head");
            _waveArm = torso.Find("ShoulderR");
            _waveArmRest = _waveArm.localRotation;
            _cam.Render();
        }

        public void RenderGesture(LoanGesture gesture, float progress)
        {
            float envelope = Mathf.Sin(progress * Mathf.PI);
            float oscillation = Mathf.Sin(progress * Mathf.PI * 4);
            float pitch = gesture == LoanGesture.Nod ? Mathf.Abs(oscillation) * envelope * 31 : 0;
            float yaw = gesture == LoanGesture.ShakeHead ? oscillation * envelope * 38 : 0;
            _gestureHead.localRotation = Quaternion.Euler(pitch, yaw, 0);
            _waveArm.localRotation = gesture == LoanGesture.Wave
                ? _waveArmRest * Quaternion.Euler(-8 * envelope, 0, (135 + 19 * oscillation) * envelope)
                : _waveArmRest;
            _cam.Render();
        }

        public void Destroy()
        {
            // Destroy 会延迟到帧末；同帧打开下一面镜子时，旧人物不能继续参与渲染。
            if (_root != null) _root.SetActive(false);
            _creatorRoom?.Destroy();
            _cam.targetTexture = null;
            Kill.It(_root);
            if (Texture != null)
            {
                Texture.Release();
                Kill.It(Texture);
            }
        }
    }
}
