using System;
using System.Collections.Generic;
using System.IO;
using PCShopSell.Core.Session;
using PCShopSell.Game.UI;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PCShopSell.EditorTools
{
    // Renders the actual runtime illustration animation in a temporary preview scene.
    // This is an art review export, not a gameplay test, and never opens or writes a player save.
    [InitializeOnLoad]
    public static class PartnerDatePreviewExport
    {
        private const int Width = 1280, Height = 720;
        private static bool _rigReview;
        private static bool _batchRigs;
        private static bool _idleReview;
        private static HashSet<string> _onlyPeople;
        private static int Fps => _rigReview || _batchRigs ? 60 : 24;
        private static readonly string[] People = { "keeper_phone", "life_singer", "lin", "resident_ningxi", "keeper_phone", "life_ming", "life_ning",
            "momo", "life_curator", "life_creator", "life_designer", "resident_zhaoyu", "resident_dengyue", "resident_zengyu", "resident_jiyun",
            "keeper_agent", "life_coach", "racer_0", "ake", "qiao", "resident_baiming", "res_student", "res_coder", "life_golfer", "racer_3", "resident_luoya" };
        private static readonly string[] Names = { "唐晓芸", "温音", "林远航", "宁汐", "唐晓芸（暖黄布）", "许明", "顾宁", "莫文宁", "任帆", "陆栀", "温岚",
            "赵予", "邓悦", "曾玉", "季云", "陈启明", "郑禾", "许星澜", "柯承安", "乔雨桐", "白明", "陆宇", "陈志衡", "陶川", "顾若宁", "罗雅" };
        private static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath,
            _idleReview ? "../work/rig-idle-review" : _rigReview ? "../work/singer-rig-review" : _batchRigs ? "../work/rig-batch-review" : "../work/partner-date-motion-preview"));
        private static bool OriginalReview => _batchRigs && _sample >= People.Length * 2;
        private static int PersonIndex => _rigReview ? 1 : OriginalReview ? _sample == People.Length * 2 ? 2 : 0 : _sample / 2;
        private static int ChapterIndex => _rigReview || OriginalReview ? 0 : _sample % 2;
        private static int SampleCount => _rigReview ? 1 : People.Length * 2 + (_batchRigs ? 2 : 0);
        private static string Variant => OriginalReview ? PersonIndex == 2 ? "original" : "choice"
            : PersonIndex == 4 ? "sun" : PersonIndex == 0 ? "stars" : null;
        private static string Title => OriginalReview ? PersonIndex == 2 ? "桌上两碗饭" : "旧兔子的补丁" : _chapter.Title;
        private static string Opening => OriginalReview ? PersonIndex == 2 ? "他把饭碗推到你面前，等你坐下来一起吃。" : "她举起两块布，让你给旧兔子挑一个补丁。" : _chapter.Opening;
        private static string TextureAsset => People[PersonIndex] + (Variant == null ? "" : "_" + Variant);
        private static MediaEncoder _encoder;
        private static Scene _preview;
        private static Camera _camera;
        private static RenderTexture _target;
        private static Texture2D _pixels;
        private static Action<float> _draw;
        private static Text _subtitle;
        private static RectTransform _reviewOptions;
        private static PartnerDateChapter _chapter;
        private static int _sample, _frame;
        private static bool _running;
        private static double _nextRequestCheck;
        private static readonly float Decision = 12f;
        private static float Duration => _idleReview ? 32f : _rigReview || _batchRigs ? 12f : 22f;

        static PartnerDatePreviewExport()
        {
            EditorApplication.update += PollRequest;
        }

        private static void PollRequest()
        {
            if (_running || EditorApplication.isCompiling || EditorApplication.isUpdating
                || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.timeSinceStartup < _nextRequestCheck) return;
            _nextRequestCheck = EditorApplication.timeSinceStartup + 1;
            string requestFolder = Path.GetFullPath(Path.Combine(Application.dataPath, "../work/partner-date-motion-preview"));
            try
            {
                string request = Path.Combine(requestFolder, "request.txt");
                if (!File.Exists(request)) return;
                string instruction = File.ReadAllText(request).Trim();
                bool rigReview = instruction == "singer-rig";
                _idleReview = instruction.StartsWith("rig-idle", StringComparison.Ordinal);
                bool batchRigs = _idleReview || instruction.StartsWith("rig-batch", StringComparison.Ordinal);
                int separator = instruction.IndexOf(':');
                _onlyPeople = separator >= 0 ? new HashSet<string>(instruction.Substring(separator + 1).Split(','), StringComparer.Ordinal) : null;
                File.Move(request, Path.Combine(requestFolder, "request-" + DateTime.Now.ToString("yyyyMMddHHmmssfff") + ".txt"));
                _rigReview = rigReview;
                _batchRigs = batchRigs;
                StartExport();
            }
            catch (Exception error) { Fail(error); }
        }

        [MenuItem("PCShopSell/恋爱演出/导出专属续约审阅视频")]
        public static void ExportSamples()
        {
            if (_running) return;
            _rigReview = false;
            _idleReview = false;
            _batchRigs = true;
            _onlyPeople = null;
            StartExport();
        }

        [MenuItem("PCShopSell/恋爱演出/导出温音关节样片")]
        public static void ExportSingerRig()
        {
            if (_running) return;
            _rigReview = true;
            _idleReview = false;
            _batchRigs = false;
            _onlyPeople = null;
            StartExport();
        }

        private static void StartExport()
        {
            if (_running || EditorApplication.isPlayingOrWillChangePlaymode) return;
            Directory.CreateDirectory(Folder);
            _sample = 0;
            _running = true;
            try
            {
                if (_batchRigs)
                    for (int i = 0; i < People.Length; i++)
                    {
                        string stem = People[i] + (i == 0 ? "_stars" : i == 4 ? "_sun" : "");
                        bool ready = People[i] == "life_singer"
                            ? Resources.Load<Texture2D>("EventCg/DateRig/life_singer_parts") != null
                            : Resources.Load<Texture2D>("EventCg/DateRig/" + stem + "_puppet") != null
                              && Resources.Load<TextAsset>("EventCg/DateRig/" + People[i] + "_rig") != null;
                        if (!ready) throw new InvalidOperationException("分层资源未完成导入，拒绝以旧姿态动画代替：" + People[i]);
                    }
                SkipUnselected();
                if (_sample >= SampleCount) throw new ArgumentException("没有匹配的审阅人物。");
                BeginSample();
                EditorApplication.update += Tick;
            }
            catch (Exception error) { Fail(error); }
        }

        private static void SkipUnselected()
        {
            while (_sample < SampleCount && _onlyPeople != null && !_onlyPeople.Contains(People[PersonIndex])) _sample++;
        }

        private static void BeginSample()
        {
            _frame = 0;
            _chapter = GameSession.PartnerDateChapterFor(People[PersonIndex], ChapterIndex);
            string texturePath = People[PersonIndex] == "life_singer" ? "EventCg/DateRig/life_singer_parts" : "EventCg/DateRig/" + TextureAsset + "_puppet";
            var motionTexture = Resources.Load<Texture2D>(texturePath);
            if (_rigReview && (Resources.Load<Texture2D>("EventCg/DateRig/life_singer_parts") == null
                || Resources.Load<Texture2D>("EventCg/DateRig/life_singer_room") == null))
                throw new InvalidOperationException("温音分层资源未导入，拒绝导出旧版姿态动画。");
            if (motionTexture == null)
                throw new InvalidOperationException("动作资源尚未完成导入，拒绝导出旧的静态镜头：" + People[PersonIndex]
                    + " texture=" + (motionTexture != null)
                    + " textureAsset=" + AssetDatabase.GetMainAssetTypeAtPath("Assets/Resources/" + texturePath + ".png"));
            _preview = EditorSceneManager.NewPreviewScene();
            var cameraObject = new GameObject("PartnerDateReviewCamera");
            SceneManager.MoveGameObjectToScene(cameraObject, _preview);
            _camera = cameraObject.AddComponent<Camera>();
            _camera.scene = _preview;
            _camera.orthographic = true;
            _camera.orthographicSize = Height / 2f;
            _camera.transform.position = new Vector3(0, 0, -10);
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.black;
            _camera.cullingMask = 1 << 31;
            _camera.allowHDR = _camera.allowMSAA = false;
            _camera.enabled = false;
            _target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            _target.Create();
            _camera.targetTexture = _target;
            _pixels = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            var root = new GameObject("PartnerDateReview", typeof(RectTransform), typeof(Canvas));
            SceneManager.MoveGameObjectToScene(root, _preview);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = _camera;
            var rect = (RectTransform)root.transform;
            rect.sizeDelta = new Vector2(Width, Height);
            RectTransform stage;
            if (_idleReview)
            {
                var shell = GameUi.BuildDateSceneShell(rect, Names[PersonIndex] + " · " + Title, true, true);
                stage = shell.Stage;
                _subtitle = shell.Subtitle;
                _reviewOptions = shell.Options;
                Ui.Size(Ui.Button(_reviewOptions, _chapter.First.Label, null, 17, Ui.ButtonHot), 0, -1, 1);
                Ui.Size(Ui.Button(_reviewOptions, _chapter.Second.Label, null, 17, Ui.ButtonSecondary), 0, -1, 1);
                // Display geometry only; these preview buttons do not invoke session decisions.
            }
            else
            {
                var header = Ui.Panel(rect, "Title", Ui.Chrome).rectTransform.Anchor(0, .92f, 1, 1);
                Ui.Label(header, Names[PersonIndex] + " · " + Title, 25, TextAnchor.MiddleCenter, Ui.ChromeGold).rectTransform.Fill();
                stage = Ui.Rect(rect, "Scene").Anchor(.035f, .13f, .965f, .905f);
                var footer = Ui.Panel(rect, "Subtitles", Ui.Chrome).rectTransform.Anchor(.035f, .026f, .965f, .112f);
                _subtitle = Ui.Label(footer, "", 21, TextAnchor.MiddleLeft, Ui.ChromeInk);
                _subtitle.rectTransform.Fill(14);
            }
            _draw = GameUi.BuildPartnerDateShots(stage, People[PersonIndex], ChapterIndex, () => _frame / (float)Fps > Decision ? _sample % 2 : -1, Decision, Duration,
                Variant);
            foreach (var child in root.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = 31;
            Canvas.ForceUpdateCanvases();
            _camera.Render();
            var attributes = new VideoTrackAttributes
            {
                frameRate = new MediaRational(Fps), width = Width, height = Height, includeAlpha = false
            };
            _encoder = new MediaEncoder(Path.Combine(Folder, _rigReview ? "温音-递话筒-分层关节样片.mp4"
                : _batchRigs ? TextureAsset + "-第" + (ChapterIndex + 1) + "段-关节样片.mp4"
                : TextureAsset + "-第" + (ChapterIndex + 1) + "段-动作预览.mp4"), attributes);
        }

        private static void Tick()
        {
            try
            {
                // Keep the editor responsive during the export.
                for (int batch = 0; batch < 3 && _running; batch++)
                {
                    float time = _frame / (float)Fps;
                    _draw(time);
                    bool waiting = _idleReview && time >= 8 && time < 25;
                    if (_reviewOptions != null) _reviewOptions.gameObject.SetActive(waiting);
                    _subtitle.text = time <= (_idleReview ? 25 : Decision) ? Opening : Names[PersonIndex] + "：" + _chapter.Reply(_sample % 2).Line;
                    Canvas.ForceUpdateCanvases();
                    _camera.Render();
                    var previous = RenderTexture.active;
                    try
                    {
                        RenderTexture.active = _target;
                        _pixels.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                        _pixels.Apply(false);
                    }
                    finally { RenderTexture.active = previous; }
                    if (!_encoder.AddFrame(_pixels)) throw new IOException("视频编码器未接受画面帧。");
                    if ((_rigReview || _batchRigs) && (_frame == 0 || _frame == 90 || _frame == 150 || _frame == 210 || _frame == 282 || _frame == 360 || _frame == 480 || _frame == 620
                        || _idleReview && (_frame == 810 || _frame == 1440 || _frame == 1530 || _frame == 1870)))
                        File.WriteAllBytes(Path.Combine(Folder, (_batchRigs ? TextureAsset + "-" + ChapterIndex + "-" : "") + "pose-" + _frame + ".png"), _pixels.EncodeToPNG());
                    else if (!_rigReview && (_frame == Fps || _frame == Fps * 3 || _frame == Fps * 6 || _frame == Fps * 15))
                        File.WriteAllBytes(Path.Combine(Folder, TextureAsset + "-第" + (ChapterIndex + 1) + "段-" + (_frame / Fps) + ".png"), _pixels.EncodeToPNG());
                    _frame++;
                    if (_frame < Fps * Duration) continue;
                    CleanSample();
                    _sample++;
                    SkipUnselected();
                    File.WriteAllText(Path.Combine(Folder, "progress.txt"), _sample + "/" + SampleCount);
                    if (_sample < SampleCount) BeginSample();
                    else
                    {
                        _running = false;
                        EditorApplication.update -= Tick;
                        File.WriteAllText(Path.Combine(Folder, "completed.txt"), "专属续约角色演出审阅导出完成。使用运行时渲染器，无音轨；仅检查画面，不代表玩法验收。\n" + DateTime.Now.ToString("O"));
                        Debug.Log("恋爱演出审阅视频已导出：" + Folder);
                    }
                }
            }
            catch (Exception error) { Fail(error); }
        }

        private static void CleanSample()
        {
            _encoder?.Dispose();
            _encoder = null;
            if (_camera != null) _camera.targetTexture = null;
            if (_preview.IsValid()) EditorSceneManager.ClosePreviewScene(_preview);
            if (_target != null) { _target.Release(); UnityEngine.Object.DestroyImmediate(_target); }
            if (_pixels != null) UnityEngine.Object.DestroyImmediate(_pixels);
            _camera = null;
            _target = null;
            _pixels = null;
            _reviewOptions = null;
        }

        private static void Fail(Exception error)
        {
            _running = false;
            EditorApplication.update -= Tick;
            CleanSample();
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, "failure.txt"), error.ToString());
            Debug.LogException(error);
        }
    }
}
