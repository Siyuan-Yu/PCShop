using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Shop;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    /// <summary>可拖动的配件卡片。</summary>
    public sealed class DragCard : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public PartDef Part;
        public Func<DragCard, Vector2, bool> OnDropped;
        private RectTransform _rt;
        private Transform _homeParent;
        private int _homeIndex;
        private CanvasGroup _group;
        private Transform _dragLayer;

        public void Init(PartDef part, Transform dragLayer, Func<DragCard, Vector2, bool> onDropped)
        {
            Part = part;
            OnDropped = onDropped;
            _dragLayer = dragLayer;
            _rt = (RectTransform)transform;
            _group = gameObject.AddComponent<CanvasGroup>();
        }

        public void OnBeginDrag(PointerEventData e)
        {
            _homeParent = transform.parent;
            _homeIndex = transform.GetSiblingIndex();
            Vector2 size = _rt.rect.size;
            transform.SetParent(_dragLayer, true);
            _rt.sizeDelta = size;
            _group.blocksRaycasts = false;
        }

        public void OnDrag(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToWorldPointInRectangle((RectTransform)_dragLayer, e.position, e.pressEventCamera, out Vector3 world);
            _rt.position = world;
        }

        public void OnEndDrag(PointerEventData e)
        {
            _group.blocksRaycasts = true;
            if (OnDropped != null && OnDropped(this, e.position)) return;
            transform.SetParent(_homeParent, false);
            transform.SetSiblingIndex(_homeIndex);
        }
    }

    public sealed partial class GameUi
    {
        /// <summary>
        /// 装机小游戏：把正确的配件拖进机箱对应的槽位。CPU、内存要先装主板；拿错档次/接口算失误，失误越多耗时越长。
        /// </summary>
        private static void DrawPartSymbol(RectTransform parent, PartCategory category)
        {
            var area = Ui.Rect(parent, "Technical drawing").Anchor(0.12f, 0.32f, 0.88f, 0.88f);
            Color line = new Color(0.66f, 0.75f, 0.65f, 0.85f);
            void Block(string id, float x, float y, float w, float h, Color c)
            {
                var shape = Ui.Panel(area, id, c); shape.raycastTarget = false;
                shape.rectTransform.Anchor(x, y, x + w, y + h);
            }
            if (category == PartCategory.Motherboard)
            {
                for (int i = 0; i < 5; i++)
                {
                    Block("Copper trace", 0.04f, 0.10f + i * 0.15f, 0.88f, 0.007f, line * 0.55f);
                    Block("Bus", 0.16f + i * 0.14f, 0.04f, 0.005f, 0.86f, line * 0.55f);
                }
                Block("IO shield", 0.01f, 0.1f, 0.07f, 0.8f, Ui.Dim);
            }
            else if (category == PartCategory.Cpu)
            {
                Block("CPU", 0.27f, 0.13f, 0.46f, 0.72f, line);
                Block("Die", 0.34f, 0.25f, 0.32f, 0.48f, Ui.PanelBg);
                for (int i = 0; i < 6; i++) { Block("Pin", 0.18f, 0.18f + i * 0.11f, 0.08f, 0.025f, Ui.Accent); Block("Pin", 0.74f, 0.18f + i * 0.11f, 0.08f, 0.025f, Ui.Accent); }
            }
            else if (category == PartCategory.Memory)
            {
                for (int i = 0; i < 2; i++)
                {
                    Block("DIMM", 0.17f + i * 0.4f, 0.05f, 0.25f, 0.86f, line);
                    for (int j = 0; j < 4; j++) Block("Memory chip", 0.21f + i * 0.4f, 0.13f + j * 0.17f, 0.17f, 0.1f, Ui.PanelBg);
                }
            }
            else if (category == PartCategory.Gpu)
            {
                Block("Shroud", 0.06f, 0.12f, 0.88f, 0.75f, line);
                for (int i = 0; i < 3; i++)
                {
                    Block("Fan", 0.14f + i * 0.25f, 0.25f, 0.15f, 0.48f, Ui.PanelBg);
                    Block("Hub", 0.20f + i * 0.25f, 0.4f, 0.03f, 0.17f, Ui.Accent);
                }
            }
            else
            {
                Block("Housing", 0.12f, 0.10f, 0.76f, 0.78f, line);
                for (int i = 0; i < 5; i++) Block("Vent", 0.20f + i * 0.12f, 0.22f, 0.035f, 0.4f, Ui.PanelBg);
                Block("Label", 0.22f, 0.69f, 0.32f, 0.08f, Ui.Accent);
            }
        }

        public void OpenBuildMinigame(BuildOrder order)
        {
            List<PartDef> need = PartCatalog.BuildList(order.Tier);
            var rng = new System.Random(order.Id * 31 + 7);
            var cards = new List<PartDef>(need);
            foreach (PartCategory c in new[] { PartCategory.Cpu, PartCategory.Memory, PartCategory.Gpu }.OrderBy(_ => rng.Next()).Take(3))
            {
                int other = (order.Tier + 1 + rng.Next(2)) % PartCatalog.TierCount;
                cards.Add(PartCatalog.Find(c, other));
            }
            cards = cards.OrderBy(_ => rng.Next()).ToList();

            var placed = new HashSet<PartCategory>();
            int mistakes = order.Mistakes;
            Text status = null;
            Button finish = null;

            OpenWindow($"装机：{order.ProductName}（报价 {order.Price}）", 1460, 800, w =>
            {
                Text tip = Ui.Label(w.Content, "对照右侧订单清单，把指定型号拖到对应位置。先装主板，再装 CPU 和内存。", 18);
                Ui.Size(tip, -1, 30);

                RectTransform body = Ui.Rect(w.Content, "Body");
                Ui.Size(body, -1, 560);
                var hl = body.gameObject.AddComponent<HorizontalLayoutGroup>();
                hl.spacing = 16;
                hl.childControlWidth = true;
                hl.childControlHeight = true;
                hl.childForceExpandWidth = false;

                Image bench = Ui.Panel(body, "Bench", Ui.PanelBg2);
                Ui.Size(bench, 400, 560);
                var grid = bench.gameObject.AddComponent<GridLayoutGroup>();
                grid.cellSize = new Vector2(180, 82);
                grid.spacing = new Vector2(10, 10);
                grid.padding = new RectOffset(12, 12, 12, 12);

                Image chassis = Ui.Panel(body, "Chassis", Ui.PanelBg2);
                Ui.Size(chassis, 700, 560);
                RectTransform crt = chassis.rectTransform;

                Image orderPreview = Ui.Panel(body, "OrderPreview", Ui.PanelBg2);
                Ui.Size(orderPreview, 250, 560);
                Ui.VList(orderPreview.rectTransform, 6, 12);
                Line(orderPreview.transform, $"订单 #{order.Id} · 配置要求", 19, Ui.Accent);
                Line(orderPreview.transform, S.Clock.OrderDeadlineText(order.DueAt.TotalMinutes), 15, Ui.Dim);
                var requirementLabels = new Dictionary<PartCategory, Text>();
                var buildSteps = new[] { PartCategory.Motherboard, PartCategory.Cpu, PartCategory.Memory,
                    PartCategory.Gpu, PartCategory.Storage, PartCategory.PowerCase };
                foreach (var category in buildSteps)
                {
                    var label = Ui.Label(orderPreview.transform, "", 16, TextAnchor.UpperLeft);
                    Ui.Size(label, -1, 64);
                    requirementLabels[category] = label;
                }
                Para(orderPreview.transform, "每类配件各 1 件。装好后清单会自动打勾。", 15, Ui.Dim);

                var slots = new Dictionary<PartCategory, RectTransform>();
                void Slot(PartCategory c, float x, float y, float sw, float sh)
                {
                    Image s = Ui.Panel(crt, "Slot_" + c, Ui.ButtonBg);
                    RectTransform rt = s.rectTransform;
                    rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
                    rt.pivot = new Vector2(0, 1);
                    rt.anchoredPosition = new Vector2(x, -y);
                    rt.sizeDelta = new Vector2(sw, sh);
                    DrawPartSymbol(rt, c);
                    Text t = Ui.Label(rt, PartCatalog.CategoryName(c), 16, TextAnchor.MiddleCenter, Ui.TextColor);
                    t.rectTransform.Anchor(0, 0, 1, 0.30f);
                    slots[c] = rt;
                }
                Slot(PartCategory.Motherboard, 160, 30, 380, 300);
                Slot(PartCategory.Cpu, 200, 60, 150, 110);
                Slot(PartCategory.Memory, 390, 60, 120, 110);
                Slot(PartCategory.Gpu, 170, 350, 360, 80);
                Slot(PartCategory.Storage, 560, 350, 120, 80);
                Slot(PartCategory.PowerCase, 20, 450, 300, 90);

                var progressRow = Ui.Row(w.Content, ActivityProgress.Height, 10);
                var progress = ActivityProgress.Create(progressRow, ActivityProgressKind.Assembly);
                status = Ui.Size(Ui.Label(progressRow, "", 19), 0, ActivityProgress.Height, 1);
                void UpdateStatus()
                {
                    status.text = $"已装 {placed.Count}/{need.Count} · 失误 {mistakes} 次";
                    progress.SetProgress(placed.Count / (float)need.Count);
                    foreach (var required in need)
                    {
                        bool installed = placed.Contains(required.Category);
                        string socket = required.Socket == null ? "" : "\n<size=15>接口 " + required.Socket + "</size>";
                        requirementLabels[required.Category].text = $"<b>{PartCatalog.CategoryName(required.Category)}</b> · "
                            + (installed ? "<color=#386047>✓ 已装</color>" : "<color=#80551F>待装</color>")
                            + "\n" + required.Name + socket;
                    }
                    if (finish != null) finish.interactable = placed.Count == need.Count;
                }

                Transform dragLayer = w.Root;
                foreach (PartDef p in cards)
                {
                    Button cardBtn = Ui.Button(bench.transform, $"{p.Name}\n<size=15>{PartCatalog.CategoryName(p.Category)} · {PartCatalog.TierName(p.Tier)}{(p.Socket != null ? " · " + p.Socket : "")}</size>", null, 15,
                        Ui.ButtonBg);
                    var card = cardBtn.gameObject.AddComponent<DragCard>();
                    card.Init(p, dragLayer, (dc, screen) =>
                    {
                        PartCategory? hit = null;
                        foreach (var kv in slots.OrderBy(k => k.Key == PartCategory.Motherboard ? 1 : 0))
                        {
                            if (RectTransformUtility.RectangleContainsScreenPoint(kv.Value, screen, null))
                            {
                                hit = kv.Key;
                                break;
                            }
                        }
                        if (hit == null) return false;
                        PartDef part = dc.Part;
                        if (placed.Contains(hit.Value))
                        {
                            Toast("这个位置已经装好了。");
                            return false;
                        }
                        if (part.Category != hit.Value)
                        {
                            SoundFx.Play(Sfx.Error);
                            mistakes++;
                            order.Mistakes = mistakes;
                            Toast($"{part.Name} 不是装在这里的。");
                            UpdateStatus();
                            return false;
                        }
                        if ((hit == PartCategory.Cpu || hit == PartCategory.Memory) && !placed.Contains(PartCategory.Motherboard))
                        {
                            SoundFx.Play(Sfx.Error);
                            mistakes++;
                            order.Mistakes = mistakes;
                            Toast("先把主板装进机箱。");
                            UpdateStatus();
                            return false;
                        }
                        if (part.Tier != order.Tier)
                        {
                            SoundFx.Play(Sfx.Error);
                            mistakes++;
                            order.Mistakes = mistakes;
                            Toast(part.Socket != null && part.Socket != need.First(x => x.Category == part.Category).Socket
                                ? $"接口不对：{part.Socket}"
                                : $"档次不对：订单要{PartCatalog.TierName(order.Tier)}档");
                            UpdateStatus();
                            return false;
                        }
                        placed.Add(hit.Value);
                        SoundFx.Play(Sfx.PartLatch);
                        RectTransform slot = slots[hit.Value];
                        dc.transform.SetParent(slot, false);
                        var rt = (RectTransform)dc.transform;
                        rt.anchorMin = Vector2.zero;
                        rt.anchorMax = Vector2.one;
                        rt.offsetMin = new Vector2(6, 6);
                        rt.offsetMax = new Vector2(-6, -6);
                        dc.GetComponent<Image>().color = Ui.SuccessSurface;
                        Destroy(dc);
                        UpdateStatus();
                        return true;
                    });
                }

                RectTransform row = Ui.Row(w.Content, 50);
                finish = Ui.Size(Ui.Button(row, "装好了，开机测试并交付", () =>
                {
                    if (S.CompleteBuild(order.Id, mistakes))
                    {
                        SoundFx.Play(Sfx.Coin);
                        Toast($"交付成功，收款 {order.Price} · 技术 +2" + (order.ReputationReward > 0 ? $" · 名望 +{order.ReputationReward:0.#}" : ""));
                        w.Close();
                        RebuildDock();
                    }
                }, 20, Ui.ButtonHot, false), 360);
                Ui.Size(Ui.Button(row, "先不装了", w.Close, 18, Ui.ButtonSecondary), 160);
                UpdateStatus();
            });
        }

        private static void Destroy(UnityEngine.Object o) => Kill.It(o);
    }
}
