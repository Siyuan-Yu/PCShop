using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private static readonly Color KolGiftGold = ArtDirection.Hex("F5CE62");

        private static void PlayKolGiftFx(Window viewer, KolWatch watch, KolGift gift)
        {
            SoundFx.Play(gift.Tier switch
            {
                1 => Sfx.Gift1, 2 => Sfx.Gift2, 3 => Sfx.Gift3,
                4 => Sfx.Gift4, 5 => Sfx.Gift5, _ => Sfx.Gift6
            });
            if (!UiFx.Enabled || viewer.Closed || watch.Stage == null || !watch.Stage.gameObject.activeInHierarchy) return;
            var stage = watch.Stage;
            var presenter = watch.Presenter;
            watch.GiftAnimating = true;
            UiFx.Pop(watch.HostStats.transform, .09f, .4f);
            UiFx.Pop(watch.ViewerCount.transform, .14f, .4f);
            if (stage.Find("KolGiftFx") is Transform previous)
                PCShopSell.Game.Kill.It(previous.gameObject);

            var stageFx = Ui.Rect(stage, "KolGiftFx").Fill();
            stageFx.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            // Keep the subtitles readable in front of the video effects.
            stageFx.SetSiblingIndex(stage.Find("LiveSubtitle").GetSiblingIndex());
            var stageParticles = AddGiftParticles(stageFx, gift.Tier);
            float duration = KolGiftFeedback[gift.Tier - 1].Seconds;
            RectTransform fullFx = null, fullBanner = null;
            Image shade = null;
            KolGiftParticles fireworks = null;
            if (gift.Tier == 6)
            {
                if (viewer.Root.Find("KolGiftScreenFx") is Transform oldScreen)
                    PCShopSell.Game.Kill.It(oldScreen.gameObject);
                fullFx = Ui.Rect(viewer.Root, "KolGiftScreenFx").Fill();
                fullFx.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
                shade = Ui.Panel(fullFx, "FireworksShade", Color.clear);
                shade.raycastTarget = false;
                shade.rectTransform.Fill();
                fireworks = AddGiftParticles(fullFx, KolGiftParticles.Fireworks);
                fullBanner = BuildKolGiftBanner(fullFx, gift, "你 送出了 夜空烟花 ×1 · 全场沸腾，直播间登上热度榜");
                fullBanner.pivot = new Vector2(.5f, .5f);
            }
            if (gift.Tier == 5)
            {
                var banner = BuildKolGiftBanner(stageFx, gift, "★ 你 送出了 星光礼盒，直播间星光闪耀");
                banner.Anchor(0, 1, 1, 1, 0, -86, 0, 49);
            }

            var combo = Ui.FlatPanel(stageFx, "GiftCombo",
                gift.Tier == 6 ? new Color(.59f, .12f, .15f, .91f) : new Color(.22f, .15f, .10f, .88f), KolGiftGold);
            combo.raycastTarget = false;
            combo.rectTransform.Anchor(0, 0, 0, 0, 14, 101, -396, -169);
            var avatar = AddGiftParticles(combo.transform, KolGiftParticles.Medallion);
            avatar.rectTransform.Anchor(0, .5f, 0, .5f, 8, -26, -60, -26);
            avatar.Progress = 1;
            Bold(Ui.Label(combo.transform, GameText.Translate("我"), 22, TextAnchor.MiddleCenter, ArtDirection.Hex("FFF5D9")))
                .rectTransform.Anchor(0, .5f, 0, .5f, 8, -26, -60, -26);
            Bold(Ui.Label(combo.transform, $"你\n送出了 {gift.Name}", 19, color: ArtDirection.Hex("FFF5D9")))
                .rectTransform.Anchor(0, 0, 1, 1, 70, 0, 128, 0);
            AddKolGiftArtwork(combo.transform, gift)?.Anchor(1, .5f, 1, .5f, -128, -35, 45, -49);
            GiftOutlined(combo.transform, "×1", 32, Color.white, ArtDirection.Hex("7B4516"))
                .rectTransform.Anchor(1, 0, 1, 1, -53, 0, 4, 0);
            var comboGroup = combo.gameObject.AddComponent<CanvasGroup>();

            Text[] deltas = { null, null, null };
            int[] amounts = { gift.Heat, gift.Followers, gift.Audience };
            string[] labels = { "人气", "粉丝", "在线" };
            for (int index = 0; index < deltas.Length; index++)
            {
                var pill = Ui.FlatPanel(stageFx, "GiftDelta", ArtDirection.Hex("FFF1CA"), ArtDirection.Hex("D7A84A"));
                pill.raycastTarget = false;
                deltas[index] = Bold(Ui.Label(pill.transform, $"{labels[index]} +{amounts[index]} ↑", 20, TextAnchor.MiddleCenter, ArtDirection.Hex("A25E20")));
                deltas[index].rectTransform.Fill();
                pill.gameObject.AddComponent<CanvasGroup>().alpha = 0;
            }

            AddGiftDanmaku(stageFx, gift, duration);
            RectTransform hero = gift.Tier == 3 ? null : AddKolGiftArtwork(stageFx, gift);
            if (hero != null && gift.Tier >= 5)
            {
                var halo = AddGiftParticles(hero, KolGiftParticles.Halo);
                halo.rectTransform.Fill(-55);
                halo.Progress = 1;
                // Keep the glow behind the supplied gift illustration.
                var art = hero.GetComponent<RawImage>();
                var foreground = Ui.Rect(hero, "GiftForeground").Fill().gameObject.AddComponent<RawImage>();
                foreground.texture = art.texture;
                foreground.raycastTarget = false;
                art.enabled = false;
            }
            if (hero != null && gift.Tier == 5) UiFx.Shake(stageParticles.transform, .38f, .42f);
            UiFx.FadeIn(stageFx, .12f);

            Vector2 presenterStart = presenter.anchoredPosition;
            Vector3 presenterScale = presenter.localScale;
            UiFx.Run(viewer.Root, duration, progress =>
            {
                if (viewer.Closed || stageFx == null || !stageFx.gameObject.activeInHierarchy)
                {
                    if (watch.Stage == stage) watch.GiftAnimating = false;
                    ClearGiftFx(stageFx);
                    ClearGiftFx(fullFx);
                    return;
                }
                float seconds = progress * duration;
                float fade = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.80f, 1, progress));
                stageParticles.Progress = progress;
                if (fireworks != null)
                {
                    fireworks.Progress = progress;
                    var backdrop = new Color(.11f, .07f, .17f, .40f * Mathf.Clamp01(seconds / .3f) * fade);
                    shade.color = backdrop;
                    PlaceFireworkBanner(viewer.Root, (RectTransform)viewer.Root.Find("Panel"), fullBanner);
                    fullBanner.GetComponent<CanvasGroup>().alpha = Mathf.Clamp01(seconds / .28f) * fade;
                }

                combo.rectTransform.anchoredPosition = new Vector2(205 - (1 - UiFx.OutCubic(seconds / .3f)) * 402, 135);
                comboGroup.alpha = fade;
                for (int index = 0; index < deltas.Length; index++)
                {
                    float t = Mathf.InverseLerp(index * .16f + .08f, duration, seconds);
                    var pill = (RectTransform)deltas[index].transform.parent;
                    pill.anchorMin = pill.anchorMax = new Vector2(1, 1);
                    pill.sizeDelta = new Vector2(184, 36);
                    pill.anchoredPosition = new Vector2(-130, -89 - index * 44 + (18 * t));
                    pill.GetComponent<CanvasGroup>().alpha = Mathf.Clamp01(t * 12) * fade;
                }
                if (hero != null) MoveKolGift(hero, gift.Tier, progress, fade);
                if (gift.Tier == 2 || gift.Tier == 4 || gift.Tier == 6)
                {
                    float lift = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(.05f, .87f, progress));
                    float bow = gift.Tier == 6 ? Mathf.Sin(Mathf.PI * Mathf.InverseLerp(.32f, .74f, progress)) : 0;
                    presenter.anchoredPosition = presenterStart + new Vector2(-8 * lift, (gift.Tier == 6 ? 26 : 6) * lift - 11 * bow);
                    presenter.localScale = presenterScale * (1 + .065f * lift);
                    presenter.localRotation = Quaternion.Euler(0, 0, -4 * bow);
                }
            }, done: () =>
            {
                if (watch.Stage == stage) watch.GiftAnimating = false;
                if (presenter != null)
                {
                    presenter.anchoredPosition = presenterStart;
                    presenter.localScale = presenterScale;
                    presenter.localRotation = Quaternion.identity;
                }
                ClearGiftFx(stageFx);
                ClearGiftFx(fullFx);
            });
        }

        private static void ClearGiftFx(RectTransform fx)
        {
            if (fx == null || !fx.gameObject.activeSelf) return;
            fx.gameObject.SetActive(false);
            PCShopSell.Game.Kill.It(fx.gameObject);
        }

        private static RectTransform BuildKolGiftBanner(Transform parent, KolGift gift, string message)
        {
            var banner = Ui.Rect(parent, "GiftBanner");
            banner.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            AddGiftParticles(banner, gift.Tier == 6 ? KolGiftParticles.RedBanner : KolGiftParticles.GoldBanner).Progress = 1;
            Bold(Ui.Label(banner, message, gift.Tier == 6 ? 25 : 19, TextAnchor.MiddleCenter, ArtDirection.Hex("FFF5D9")))
                .rectTransform.Anchor(0, 0, 1, 1, gift.Tier == 6 ? 110 : 6, 0, gift.Tier == 6 ? 85 : 6, 0);
            if (gift.Tier == 6)
            {
                AddKolGiftArtwork(banner, gift)?.Anchor(0, .5f, 0, .5f, 6, -48, -102, -48);
                GiftOutlined(banner, "✦", 30, KolGiftGold, ArtDirection.Hex("A44C36")).rectTransform.Anchor(1, 0, 1, 1, -70, 0, 13, 0);
                GiftOutlined(banner, "✦", 24, KolGiftGold, ArtDirection.Hex("A44C36")).rectTransform.Anchor(0, 0, 0, 1, 84, 0, -119, 0);
            }
            return banner;
        }

        private static void PlaceFireworkBanner(RectTransform root, RectTransform panel, RectTransform banner)
        {
            if (panel == null) return;
            var bounds = panel.rect;
            var center = panel.TransformPoint(new Vector3(bounds.center.x, bounds.yMax - 91, 0));
            banner.localPosition = root.InverseTransformPoint(center);
            banner.sizeDelta = new Vector2(bounds.width * .93f * panel.localScale.x, 65 * panel.localScale.y);
        }

        private static void MoveKolGift(RectTransform hero, int tier, float p, float fade)
        {
            Vector2 point;
            float size;
            switch (tier)
            {
                case 1:
                    point = Vector2.Lerp(new Vector2(.13f, .26f), new Vector2(.77f, .79f), UiFx.OutCubic(p));
                    size = 64;
                    break;
                case 2:
                    point = Vector2.Lerp(new Vector2(.42f, -.05f), new Vector2(.42f, .60f), UiFx.OutCubic(p * 3));
                    size = 84;
                    break;
                case 4:
                    point = Vector2.Lerp(new Vector2(.43f, .57f), new Vector2(.38f, .34f), Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.34f, .72f, p)));
                    size = Mathf.Lerp(146, 78, Mathf.InverseLerp(.34f, .72f, p)) * UiFx.OutBack(p * 5);
                    break;
                default:
                    point = new Vector2(.43f, .57f);
                    size = (tier == 6 ? 174 : 154) * UiFx.OutBack(p * 5);
                    break;
            }
            hero.anchorMin = hero.anchorMax = point;
            hero.anchoredPosition = Vector2.zero;
            hero.sizeDelta = Vector2.one * size;
            if (!hero.TryGetComponent<CanvasGroup>(out var group)) group = hero.gameObject.AddComponent<CanvasGroup>();
            group.alpha = fade;
        }

        private static void AddGiftDanmaku(Transform parent, KolGift gift, float duration)
        {
            string[] lines = gift.Tier switch
            {
                1 => new[] { "谢谢加油牌", "谢谢加油牌", "加油！", "谢谢加油牌" },
                2 => new[] { "主播喝口茶" },
                3 => new[] { "应援灯亮了", "应援灯亮了", "今晚一起应援" },
                6 => new[] { "老板大气！！", "全场起立", "榜一大哥", "烟花雨！！", "主播快谢", "666666",
                    "我也想看烟花", "鞠躬！鞠躬！", "关注了", "终于看到烟花了", "这也太豪了", "全场沸腾" },
                _ => System.Array.Empty<string>()
            };
            for (int i = 0; i < lines.Length; i++)
            {
                int index = i;
                var label = GiftOutlined(parent, lines[i], gift.Tier == 6 ? 19 : 17, Color.white, ArtDirection.Hex("35291F"));
                var rect = label.rectTransform;
                float y = .34f + (index % 7) * .072f;
                rect.anchorMin = rect.anchorMax = new Vector2(0, y);
                rect.sizeDelta = new Vector2(205, 30);
                var group = label.gameObject.AddComponent<CanvasGroup>();
                float delay = (index % 4) * .09f;
                UiFx.Run(rect, duration - delay, p =>
                {
                    rect.anchoredPosition = new Vector2(90 + (index % 3) * 150 + 560 * (.38f - p), 0);
                    group.alpha = Mathf.Clamp01(p * 15) * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.69f, 1, p)));
                }, delay);
            }
        }

        private static Text GiftOutlined(Transform parent, string text, int size, Color ink, Color edge)
        {
            var label = Bold(Ui.Label(parent, text, size, TextAnchor.MiddleCenter, ink));
            label.color = ink;
            Ui.FlatBorder(label, edge, 1.2f);
            return label;
        }

        private static KolGiftParticles AddGiftParticles(Transform parent, int style)
        {
            var graphic = Ui.Rect(parent, "GiftParticles").Fill().gameObject.AddComponent<KolGiftParticles>();
            graphic.raycastTarget = false;
            graphic.Style = style;
            return graphic;
        }
    }
}
