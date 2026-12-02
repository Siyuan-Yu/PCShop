using System;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private const float HuntSearchSeconds = 2.5f;
        private static readonly string[] HuntStallArt =
        {
            "event_oldmarket", "market_hunt_clocks", "market_hunt_records"
        };
        // Click regions use the actual prop locations in the three backgrounds, with the origin at the bottom left.
        private static readonly Rect[] HuntRegions =
        {
            Rect.MinMaxRect(.10f, .30f, .231f, .596f),
            Rect.MinMaxRect(.315f, .354f, .419f, .521f),
            Rect.MinMaxRect(.419f, .362f, .532f, .519f),
            Rect.MinMaxRect(.102f, .258f, .272f, .524f),
            Rect.MinMaxRect(.301f, .263f, .504f, .546f),
            Rect.MinMaxRect(.523f, .265f, .709f, .536f),
            Rect.MinMaxRect(.057f, .266f, .262f, .544f),
            Rect.MinMaxRect(.286f, .266f, .523f, .653f),
            Rect.MinMaxRect(.543f, .266f, .689f, .522f)
        };
        private static Sprite _huntLensDisc;
        private Window _marketHuntWindow;

        private void OpenMarketHunt()
        {
            if ((_marketHuntWindow != null && !_marketHuntWindow.Closed) || S.CurrentPlace?.Id != GameSession.OldMarketVenueId
                || S.MarketHuntRemaining == 0 && S.PendingMarketFind == null)
                return;

            var session = S;
            int stall = OldMarketHuntCatalog.Spot(S.PendingMarketFind?.MarketSpotId)?.Stall
                ?? S.MarketHuntSuggestedSpot?.Stall ?? S.ActiveVenueMarketTheme;
            int selected = -1;
            float animationLeft = 0;
            _marketHuntWindow = OpenWindow(GameText.Translate("青湾旧物市场 · 淘旧物"), 1920, 1080, w =>
            {
                var texture = Resources.Load<Texture2D>("EventCg/" + HuntStallArt[stall]);
                float aspect = texture == null ? 16f / 9f : (float)texture.width / texture.height;
                var stage = Ui.Rect(w.Content, "MarketHuntStage").Anchor(0, 0, 1, 1, 24, 22, 24, 82);
                var scene = Ui.Rect(stage, "MarketStallScene").Fill();
                var fitter = scene.gameObject.AddComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                fitter.aspectRatio = aspect;
                if (texture != null)
                {
                    var image = Ui.Rect(scene, "StallArt").Fill().gameObject.AddComponent<RawImage>();
                    image.texture = texture;
                    image.raycastTarget = false;
                }
                void ReturnToReception()
                {
                    var place = S.CurrentPlace;
                    w.Close();
                    if (place?.Id == GameSession.OldMarketVenueId) OpenOldMarket(place, null, showReception: true);
                }
                var result = S.PendingMarketFind;
                bool browsing = result == null;
                void MoveTo(int next)
                {
                    if (!browsing || w.RebuildPending) return;
                    stall = (next + HuntStallArt.Length) % HuntStallArt.Length;
                    selected = -1;
                    w.RequestRebuild();
                }
                BuildMarketHuntHeader(w.Content, stall, browsing, MoveTo, ReturnToReception);
                void Refresh(Action update = null)
                {
                    w.RefreshContent = () =>
                    {
                        if (S != session || session.CurrentPlace?.Id != GameSession.OldMarketVenueId || session.IsGameOver)
                        {
                            w.Close();
                            return;
                        }
                        if (_windows.LastOrDefault() == w && !w.RebuildPending) update?.Invoke();
                    };
                }

                if (browsing)
                {
                    var suggested = S.MarketHuntSuggestedSpot;
                    var hint = Ui.FlatPanel(scene, "StallMoveHint", Ui.Chrome, Ui.ChromeEdge);
                    hint.raycastTarget = false;
                    var hintText = Ui.Label(hint.transform, GameText.Translate("A / D 或 ← / → 换摊 · 点击实物挑选"), 17, color: Ui.ChromeInk);
                    float hintWidth = Mathf.Ceil(hintText.preferredWidth) + 32;
                    hint.rectTransform.Anchor(0, 0, 0, 0, 16, 16, -16 - hintWidth, -54);
                    hintText.rectTransform.Anchor(0, 0, 1, 1, 12, 0, 12, 0);
                    for (int i = 0; i < OldMarketHuntCatalog.Spots.Length; i++)
                    {
                        if (OldMarketHuntCatalog.Spots[i].Stall != stall) continue;
                        int index = i;
                        BuildMarketHuntSpot(scene, i, selected == i, OldMarketHuntCatalog.Spots[i] == suggested, () =>
                        {
                            selected = index;
                            w.RequestRebuild();
                        });
                    }

                    if (selected >= 0)
                    {
                        var spot = OldMarketHuntCatalog.Spots[selected];
                        var box = BuildMarketHuntCard(scene, "ConfirmHunt", "准备淘货");
                        Line(box, GameText.Translate(spot.Label), 23);
                        if (spot == suggested) Para(box, GameText.Translate("同行推荐 · 至少是成色很好的旧物"), 17, Ui.Good);
                        Para(box, GameText.Format("消耗 1 次 · 游戏内 {0} 分钟", OldMarketHuntCatalog.MinutesPerSearch), 17, Ui.Dim);
                        string blocker = S.MarketHuntSearchBlocker(spot);
                        if (blocker != null) Para(box, GameText.Dialogue(blocker), 17, Ui.Warn);
                        var confirmationButtons = Ui.Row(box, 44, 8);
                        Ui.Size(Ui.Button(confirmationButtons, GameText.Translate("继续逛"), () => { selected = -1; w.RequestRebuild(); }, 17), 118, 44);
                        Ui.Size(Ui.Button(confirmationButtons, GameText.Translate("开始淘"), () =>
                        {
                            if (S.BeginMarketHunt(spot.Id)) animationLeft = HuntSearchSeconds;
                            w.RequestRebuild();
                        }, 18, Ui.ButtonHot, blocker == null), 0, 44, 1).name = "StartMarketHunt";
                    }

                    Refresh(() =>
                    {
                        if (session.TryOfferMarketHuntTip(out string personId, out var spot))
                        {
                            w.RequestRebuild();
                            ShowMarketHuntTip(personId, spot, () =>
                            {
                                stall = spot.Stall;
                                selected = Array.IndexOf(OldMarketHuntCatalog.Spots, spot);
                                w.RequestRebuild();
                            });
                            return;
                        }
                        if (DirectionalInput.LeftPressed) MoveTo(stall - 1);
                        else if (DirectionalInput.RightPressed) MoveTo(stall + 1);
                    });
                    return;
                }

                var shade = Ui.Panel(scene, "HuntFocusShade", new Color(.10f, .14f, .11f, animationLeft > 0 ? .34f : .18f));
                shade.rectTransform.Fill();
                shade.raycastTarget = false;
                if (animationLeft > 0)
                {
                    int targetIndex = Array.FindIndex(OldMarketHuntCatalog.Spots, spot => spot.Id == result.MarketSpotId);
                    Vector2 center = targetIndex < 0 ? new Vector2(.39f, .44f) : HuntRegions[targetIndex].center;
                    var lens = BuildHuntLens(scene, texture);
                    var status = BuildMarketHuntCard(scene, "SearchProgress", "正在翻找");
                    if (targetIndex >= 0) Line(status, GameText.Translate(OldMarketHuntCatalog.Spots[targetIndex].Label), 23);
                    var bar = Ui.Row(status, ActivityProgress.Height);
                    var progressBar = ActivityProgress.Create(bar, ActivityProgressKind.Search);
                    void RenderSearch()
                    {
                        float progress = 1 - animationLeft / HuntSearchSeconds;
                        var point = center + new Vector2(Mathf.Sin(progress * 8.4f - 1.1f) * .031f,
                            Mathf.Sin(progress * 12f) * .02f);
                        float y = .139f, x = y / aspect;
                        lens.frame.Anchor(point.x - x, point.y - y, point.x + x, point.y + y);
                        const float zoom = 1.62f;
                        lens.glass.uvRect = new Rect(point.x - x / zoom, point.y - y / zoom, 2 * x / zoom, 2 * y / zoom);
                        progressBar.SetProgress(progress);
                    }
                    RenderSearch();
                    Refresh(() =>
                    {
                        animationLeft = Mathf.Max(0, animationLeft - Time.unscaledDeltaTime);
                        RenderSearch();
                        if (animationLeft <= 0) w.RequestRebuild();
                    });
                    return;
                }

                var recipients = S.MarketHuntGiftRecipients.ToArray();
                const int recipientsPerRow = 2;
                var content = BuildMarketHuntCard(scene, "HuntReward", "淘到了");
                ItemLabel(content, GameSession.UsedItemPortrait(result), LocalizedUsedItemName(result), 21, 68, Ui.TextColor);
                Line(content, GameText.Format("{0} · {1:0.##} 千克", GameText.Translate(GameSession.UsedConditionName(result)), GameSession.UsedWeight(result)), 17);
                Para(content, GameText.Dialogue(OldMarketHuntCatalog.GradeDetails[result.MarketGrade]), 17, Ui.Dim);
                var value = Ui.Row(content, 38, 8);
                Ui.Size(Ui.Label(value, GameText.Translate("二手店参考价"), 16, color: Ui.Dim), 0, 38, 1);
                var price = Ui.Label(value, GameText.Amount(Money.FromYuan(GameSession.UsedValue(result))), 24, TextAnchor.MiddleRight, Ui.Good);
                price.fontStyle = FontStyle.Bold;
                Ui.Size(price, 156, 38);
                bool canCarry = GameSession.UsedWeight(result) <= S.FreeKg + 1e-9 && !S.IsGameOver;
                if (!canCarry) Line(content, GameText.Translate("背包空间不足，腾出负重后再领取。"), 17, Ui.Warn);

                void ResolveFind(Func<bool> resolve)
                {
                    var outing = S.RunningCityActivity;
                    if (!resolve()) return;
                    selected = -1;
                    if (outing != null && !outing.Active) w.Close();
                    else if (S.MarketHuntRemaining > 0) w.RequestRebuild();
                    else ReturnToReception();
                }

                void GiftButton(RectTransform row, string personId)
                {
                    string name = S.CityPerson(personId)?.Name ?? "同行者";
                    Ui.Size(Ui.Button(row, GameText.Format("送给{0}", GameText.Translate(name)), () => ResolveFind(() => S.GiftMarketFindToCompanion(personId)),
                        18, Ui.ButtonBg), 0, 46, 1).name = "MarketHuntGift_" + personId;
                }

                if (recipients.Length > 1)
                    for (int i = 0; i < recipients.Length; i += recipientsPerRow)
                    {
                        var giftRow = Ui.Row(content, 48, 8);
                        foreach (string id in recipients.Skip(i).Take(recipientsPerRow)) GiftButton(giftRow, id);
                    }
                var actions = Ui.Row(content, 48, 8);
                if (recipients.Length == 1) GiftButton(actions, recipients[0]);
                Ui.Size(Ui.Button(actions, GameText.Translate("收进背包"), () => ResolveFind(S.ClaimMarketFind),
                    18, Ui.ButtonHot, canCarry), 0, 46, 1);
                Refresh();
            }, onClosed: () => _marketHuntWindow = null, scrollContent: false, showTitleBar: false, fullScreen: true);
        }

        private void BuildMarketHuntHeader(Transform parent, int stall, bool browsing, Action<int> move, Action returnToReception)
        {
            const int tabWidth = 140;
            var header = Ui.FlatPanel(parent, "MarketHuntHeader", Ui.Chrome, Ui.ChromeEdge).rectTransform
                .Anchor(0, 1, 1, 1, 16, -70, 16, 10);
            var icon = Ui.Artwork(header, UiIcon.Leisure);
            if (icon != null) icon.rectTransform.Anchor(0, .5f, 0, .5f, 16, -18, -52, -18);
            var title = Ui.Label(header, GameText.Translate("青湾旧物市场"), 23, color: Ui.ChromeInk);
            title.fontStyle = FontStyle.Bold;
            title.rectTransform.Anchor(0, .45f, 0, 1, 64, 0, -320, 4);
            Ui.Label(header, GameText.Format("{0} · 淘旧物", Ui.Hm(S.Clock.MinuteOfDay)), 16, color: Ui.ChromeDim)
                .rectTransform.Anchor(0, 0, 0, .45f, 64, 4, -320, 0).name = "VenueClock";

            var tabs = Ui.Row(header, 42, 8).Anchor(.5f, .5f, .5f, .5f, -280, -21, -280, -21);
            tabs.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            Ui.Size(Ui.Button(tabs, "‹", () => move(stall - 1), 22, Ui.ChromeButton, browsing), 40, 40).Tip(GameText.Translate("上一摊 · A 或 ←"));
            for (int i = 0; i < OldMarketHuntCatalog.Stalls.Length; i++)
            {
                int index = i;
                var tab = Ui.Tab(tabs, GameText.Translate(OldMarketHuntCatalog.Stalls[i]), () => move(index), i == stall, tabWidth);
                tab.name = "MarketHuntStall_" + index;
                tab.interactable = browsing;
            }
            Ui.Size(Ui.Button(tabs, "›", () => move(stall + 1), 22, Ui.ChromeButton, browsing), 40, 40).Tip(GameText.Translate("下一摊 · D 或 →"));

            if (S.MarketHuntPassSize > 0)
            {
                var pass = Ui.FlatPanel(header, "MarketHuntPass", Ui.ChromeButton, Ui.ChromeEdge);
                pass.rectTransform.Anchor(1, .5f, 1, .5f, -362, -20, 152, -20);
                Ui.Label(pass.transform, GameText.Translate(OldMarketHuntCatalog.Tiers[S.MarketHuntTier]), 16, color: Ui.ChromeDim)
                    .rectTransform.Anchor(0, 0, .36f, 1, 12, 0, 0, 0);
                var remaining = Ui.Label(pass.transform, GameText.Format("剩 {0} / {1} 次", S.MarketHuntRemaining, S.MarketHuntPassSize), 19,
                    TextAnchor.MiddleRight, Ui.ChromeGold);
                remaining.fontStyle = FontStyle.Bold;
                remaining.rectTransform.Anchor(.36f, 0, 1, 1, 0, 0, 12, 0);
            }
            Ui.Button(header, GameText.Translate("返回柜台"), returnToReception, 17, Ui.ButtonDanger).GetComponent<RectTransform>()
                .Anchor(1, .5f, 1, .5f, -140, -20, 12, -20);
        }

        private void ShowMarketHuntTip(string personId, OldMarketHuntSpot spot, Action select)
        {
            string name = S.CityPerson(personId)?.Name ?? "同行者";
            OpenWindow(GameText.Translate(name), 560, 220, w =>
            {
                var row = Ui.Row(w.Content, 78, 12);
                PortraitThumb(row, personId, 64, null);
                string stall = OldMarketHuntCatalog.Stalls[spot.Stall];
                Ui.Size(Ui.Label(row, GameText.Format("还剩一次吧？我看「{0}」的{1}挺靠谱，要不要去看看？", GameText.Translate(stall), GameText.Translate(spot.Label)),
                    20), 0, 78, 1);

                var actions = Ui.Row(w.Content, 44, 8);
                Ui.Size(Ui.Button(actions, GameText.Translate("继续逛"), w.Close, 17), 110, 44);
                Ui.Size(Ui.Button(actions, GameText.Translate("看看这件"), () =>
                {
                    w.Close();
                    select();
                }, 18, Ui.ButtonHot), 0, 44, 1);
            }, scrollContent: false);
        }

        private static void BuildMarketHuntSpot(Transform scene, int index, bool selected, bool suggested, Action select)
        {
            var spot = OldMarketHuntCatalog.Spots[index];
            var bounds = HuntRegions[index];
            var hitArea = Ui.Rect(scene, "SearchProp_" + spot.Id).Anchor(bounds.xMin, bounds.yMin, bounds.xMax, bounds.yMax);
            var target = hitArea.gameObject.AddComponent<Image>();
            target.color = selected ? new Color(1f, .85f, .54f, .13f) : Color.clear;
            Ui.Round(target);
            var hit = hitArea.gameObject.AddComponent<Button>();
            hit.targetGraphic = target;
            hit.transition = Selectable.Transition.None;
            hit.navigation = new Navigation { mode = Navigation.Mode.None };
            hit.onClick.AddListener(() => select());

            var tag = Ui.StyleTab(Ui.Button(scene, GameText.Translate(spot.Label), select, 17, Ui.SelectedButton(selected)));
            var caption = tag.GetComponentInChildren<Text>();
            float halfWidth = Mathf.Max(76, Mathf.Ceil(caption.preferredWidth) + 32) * .5f;
            tag.GetComponent<RectTransform>().Anchor(bounds.center.x, bounds.yMax, bounds.center.x, bounds.yMax, -halfWidth, 5, -halfWidth, -45);
            if (suggested)
            {
                var badge = Ui.FlatPanel(scene, "CompanionRecommendation", Ui.Chrome, Ui.ChromeGold);
                badge.raycastTarget = false;
                badge.rectTransform.Anchor(bounds.center.x, bounds.yMax, bounds.center.x, bounds.yMax, -46, 48, -46, -73);
                Ui.Label(badge.transform, GameText.Translate("同行推荐"), 15, TextAnchor.MiddleCenter, Ui.ChromeGold).rectTransform.Fill();
            }
        }

        private static RectTransform BuildMarketHuntCard(Transform scene, string name, string title)
        {
            var card = Ui.FlatPanel(scene, name, Ui.PanelBg);
            var panel = card.rectTransform;
            panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.right;
            panel.anchoredPosition = new Vector2(-16, 16);
            panel.sizeDelta = new Vector2(460, 0);
            Ui.VList(panel, 0, 0);
            panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var header = Ui.Size(Ui.Panel(panel, "HuntCardHeader", Ui.Chrome), -1, 42);
            Ui.StyleWindow(card, header);
            var heading = Ui.Label(header.transform, GameText.Translate(title), 18, color: Ui.ChromeInk);
            heading.fontStyle = FontStyle.Bold;
            heading.rectTransform.Anchor(0, 0, 1, 1, 16, 0, 16, 0);
            var body = Ui.Rect(panel, name == "HuntReward" ? "FoundItem" : "HuntCardBody");
            Ui.VList(body, 8, 16);
            return body;
        }

        private static (RectTransform frame, RawImage glass) BuildHuntLens(Transform parent, Texture2D texture)
        {
            var frame = Ui.Rect(parent, "Magnifier");
            var handle = Ui.Panel(frame, "MagnifierHandle", ArtDirection.Hex("735139"));
            handle.raycastTarget = false;
            handle.rectTransform.Anchor(.81f, .01f, 1.36f, .105f);
            handle.rectTransform.pivot = new Vector2(.1f, .5f);
            handle.rectTransform.localRotation = Quaternion.Euler(0, 0, -43);
            var rim = Ui.Rect(frame, "MagnifierRim").Fill().gameObject.AddComponent<Image>();
            rim.sprite = HuntLensDisc();
            rim.color = ArtDirection.Hex("D4AE71");
            rim.raycastTarget = false;
            var mask = Ui.Rect(frame, "LensMask").Fill(10);
            var maskImage = mask.gameObject.AddComponent<Image>();
            maskImage.sprite = rim.sprite;
            maskImage.raycastTarget = false;
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var glass = Ui.Rect(mask, "MagnifiedStall").Fill().gameObject.AddComponent<RawImage>();
            glass.texture = texture;
            glass.raycastTarget = false;
            return (frame, glass);
        }

        private static Sprite HuntLensDisc()
        {
            if (_huntLensDisc != null) return _huntLensDisc;
            const int size = 96;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float radius = new Vector2(x + .5f - size / 2f, y + .5f - size / 2f).magnitude;
                    byte alpha = (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(size / 2f - radius));
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            _huntLensDisc = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f));
            _huntLensDisc.hideFlags = HideFlags.HideAndDontSave;
            return _huntLensDisc;
        }
    }
}
