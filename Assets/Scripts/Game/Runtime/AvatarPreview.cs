using PCShopSell.Core.Session;
using UnityEngine;
using UnityEngine.Rendering;

namespace PCShopSell.Game.Runtime
{
    /// <summary>
    /// 衣柜里的“镜子”：远处一个小舞台 + 一台只渲染到 RenderTexture 的相机，
    /// 把主角按当前衣服画成一张图给界面用。每次需要时手动渲染一次，不占每帧开销。
    /// </summary>
    public sealed class AvatarPreview
    {
        internal const float CreatorFaceZoom = .09f;
        private const float CreatorFullBodySize = 2.06f;
        private const float CreatorFootX = .43f, CreatorFootY = .294f;
        private static readonly Vector3 Origin = new Vector3(4000, 0, 4000);

        private readonly GameObject _root;
        private readonly GameObject _figure;
        private readonly Camera _cam;
        private readonly bool _creatorStage;
        private readonly Transform _creatorBackdrop;
        private readonly Material _creatorBackdropMaterial;
        private readonly float _backdropAspect;
        private static Material _creatorShadow;
        private string _previewOutfit;
        private Transform _gestureHead, _waveArm;
        private Quaternion _waveArmRest;

        public RenderTexture Texture { get; }

        public AvatarPreview(bool portrait = false, bool verification = false, int creatorStage = 0)
        {
            _creatorStage = creatorStage == 1;
            Texture = new RenderTexture(_creatorStage ? 1600 : 300, _creatorStage ? 900 : 380, 16) { name = "AvatarPreview" };
            if (_creatorStage) Texture.antiAliasing = 2;
            _root = new GameObject("AvatarPreview");
            _root.transform.position = Origin + Vector3.right * (creatorStage > 0 ? 110 + creatorStage * 40 : verification ? 80 : portrait ? 40 : 0);

            _figure = Prims.Figure(_root.transform, "Figure", ArtDirection.Clay, new Color(0.95f, 0.8f, 0.65f),
                _creatorStage ? 1.05f : 1.1f, FigureAppearance.Player);
            _figure.GetComponent<PlayerCharacterModel>().HoldEyesOpen();
            if (!_creatorStage)
            {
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
            if (_creatorStage)
            {
                camGo.transform.localRotation = Quaternion.Euler(7, 0, 0);
                _cam.orthographic = true;
                _cam.backgroundColor = ArtDirection.Hex("B6A382");
                _cam.aspect = (float)Texture.width / Texture.height;
                _figure.GetComponent<FigureMotion>().LocomotionEnabled = false;
                var backdrop = Resources.Load<Texture2D>("Characters/CreatorDressingRoom");
                if (backdrop != null)
                {
                    _backdropAspect = (float)backdrop.width / backdrop.height;
                    _creatorBackdropMaterial = new Material(Mats.Unlit(Color.white)) { name = "Creator dressing room", mainTexture = backdrop };
                    _creatorBackdrop = MakeCreatorQuad("Dressing room backdrop", Vector3.zero, Vector3.one, _creatorBackdropMaterial);
                    _creatorBackdrop.localRotation = camGo.transform.localRotation;
                    FitCreatorBackdrop();
                }
                MakeCreatorQuad("Foot contact shadow", new Vector3(.012f, -.008f, .10f),
                    new Vector3(.65f, .52f, 1f), CreatorShadow()).localRotation = Quaternion.Euler(90f, 0f, 0f);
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
            if (_creatorStage) lightGo.transform.localPosition = new Vector3(-1.2f, 2.6f, -1.8f);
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
            float aspect = width / height;
            if (!Mathf.Approximately(_cam.aspect, aspect))
            {
                _cam.aspect = aspect;
                FitCreatorBackdrop();
            }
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
            _cam.orthographicSize = Mathf.Lerp(.30f, CreatorFullBodySize * .5f, distance);
            if (_creatorStage)
            {
                _cam.orthographicSize += CreatorFullBodySize * .5f * Mathf.InverseLerp(CreatorFaceZoom, 1f, distance);
                // Stage coordinates share the camera axes, so the backdrop moves with the zoom.
                float x = (.5f - CreatorFootX) * 2f * _cam.orthographicSize * _cam.aspect;
                float y = Mathf.Lerp(1.46f, (.5f - CreatorFootY) * 2f * CreatorFullBodySize, distance);
                _cam.transform.localPosition = _cam.transform.localRotation * new Vector3(x, y, -2.45f);
            }
            else
            {
                var pos = _cam.transform.localPosition;
                pos.y = Mathf.Lerp(1.41f,.87f,distance);
                _cam.transform.localPosition = pos;
            }
            _cam.Render();
        }

        internal void SetCreatorAppearance(PlayerIdentity identity, string outfitId, float yaw)
        {
            if (_previewOutfit != outfitId)
            {
                Prims.Dress(_figure, outfitId);
                _previewOutfit = outfitId;
            }
            _figure.GetComponent<PlayerCharacterModel>().SetLook(identity);
            _figure.transform.localRotation = Quaternion.Euler(0, yaw + (_creatorStage ? 180f : 0), 0);
        }

        private void FitCreatorBackdrop()
        {
            if (_creatorBackdrop == null) return;
            float viewHeight = 2f * CreatorFullBodySize;
            float width = viewHeight * _cam.aspect * 1.005f;
            float height = Mathf.Max(viewHeight * 1.005f, width / _backdropAspect);
            // Pin the tile under the feet even when a wide viewport crops the top and bottom.
            _creatorBackdrop.localPosition = _creatorBackdrop.localRotation *
                new Vector3((.5f - CreatorFootX) * width, (.5f - CreatorFootY) * height, 2f);
            _creatorBackdrop.localScale = new Vector3(width, height, 1f);
        }

        private Transform MakeCreatorQuad(string name, Vector3 center, Vector3 size, Material material)
        {
            var quad = Prims.Shape(PrimitiveType.Quad, _root.transform, name, center, size, material);
            var renderer = quad.GetComponent<Renderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return quad.transform;
        }

        private static Material CreatorShadow()
        {
            if (_creatorShadow != null) return _creatorShadow;
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Creator contact shadow", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var offset = new Vector2(x, y) * (2f / (size - 1)) - Vector2.one;
                float opacity = 1f - Mathf.SmoothStep(0f, 1f, offset.sqrMagnitude);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * opacity));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            _creatorShadow = new Material(Mats.Unlit(new Color(.16f, .10f, .055f, .56f)))
            {
                name = "Creator contact shadow", mainTexture = texture
            };
            return _creatorShadow;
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
            Kill.It(_creatorBackdropMaterial);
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
