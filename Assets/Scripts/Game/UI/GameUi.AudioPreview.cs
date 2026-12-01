#if UNITY_EDITOR
using System.Linq;
using System.Collections.Generic;
using PCShopSell.Game.Runtime;
using UnityEngine;
#endif

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
#if UNITY_EDITOR
        private Window _audioPreview;
        internal bool AudioPreviewOpen => _audioPreview != null && !_audioPreview.Closed;

        private void OpenAudioPreview()
        {
            AudioSource source = null;
            string selected = null;
            var categories = SoundFx.PreviewCatalog.GroupBy(cue => cue.Category).ToArray();
            _audioPreview = OpenWindow("游戏音效试听", 1060, 860, w =>
            {
                if (source == null)
                {
                    source = w.Root.gameObject.AddComponent<AudioSource>();
                    source.playOnAwake = false;
                    source.spatialBlend = 0;
                }

                var controls = Ui.Row(w.Content, 42);
                var status = Ui.Size(Ui.Label(controls, selected ?? "选择一条音效试听", 18), 0, 42, 1);
                Ui.Size(Ui.QuietClick(Ui.Button(controls, "停止", () =>
                {
                    source.Stop();
                    selected = null;
                    status.text = "选择一条音效试听";
                }, 17)), 108, 42);

                foreach (var group in categories)
                {
                    Para(w.Content, group.Key, 18);
                    PreviewGrid(w.Content, group.ToArray(), (row, cue) =>
                    {
                        PreviewButton(row, cue.Cue.ToString(), cue.Description, () =>
                        {
                            source.Stop();
                            source.loop = false;
                            source.volume = 1;
                            SoundFx.PlayPreview(source, cue.Cue);
                            status.text = selected = cue.Description;
                        });
                    });
                }

                Para(w.Content, "环境声（循环）", 18);
                PreviewGrid(w.Content, SoundFx.AmbiencePreviewCatalog, (row, loop) =>
                {
                    string label = loop.Description.Split('：')[0];
                    PreviewButton(row, loop.Name, label, () =>
                    {
                        var clip = Resources.Load<AudioClip>("Sfx/Ambience/" + loop.Name);
                        bool stop = source.loop && source.clip == clip && source.isPlaying;
                        source.Stop();
                        source.clip = clip;
                        source.loop = true;
                        source.volume = .35f;
                        if (!stop && clip != null) source.Play();
                        selected = stop ? null : clip == null ? "找不到音频资源" : loop.Description;
                        status.text = selected ?? "选择一条音效试听";
                    });
                });
            }, onClosed: () => { if (source != null) source.Stop(); }, openingSound: null);
        }

        private static void PreviewButton(Transform row, string label, string tip, System.Action action)
        {
            Ui.Size(Ui.QuietClick(Ui.Button(row, $"{label}\n<size=15>{tip}</size>", action, 17)), 0, 52, 1);
        }

        private static void PreviewGrid<T>(Transform content, IReadOnlyList<T> items, System.Action<Transform, T> build)
        {
            for (int start = 0; start < items.Count; start += 4)
            {
                var row = Ui.Row(content, 52, 6);
                for (int i = start; i < start + 4; i++)
                {
                    if (i < items.Count) build(row, items[i]);
                    else Ui.Size(Ui.Rect(row, "Spacer"), 0, 52, 1);
                }
            }
        }
#else
        internal bool AudioPreviewOpen => false;
#endif
    }
}
