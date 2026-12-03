using PCShopSell.Game.Runtime;
using System;
using System.Linq;
using System.Text.RegularExpressions;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Core.Trade;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private int _outdoorPurchaseCount = 3;

        private void OpenOutdoorMarketVisit(CityActivity activity)
        {
            var definition = S.CityActivityService(activity);
            CloseAllWindows();
            var window = OpenWindow(GameText.Translate(definition.Name), 1040, 860, w =>
            {
                if (activity.State != CityActivityPhase.Running)
                {
                    Line(w.Content, GameText.Translate(GameSession.CityPhaseText(activity.State)), 22, Ui.Accent);
                    Para(w.Content, GameText.Dialogue(activity.EndReason), 18);
                    if (!string.IsNullOrEmpty(activity.SettlementSummary))
                        Ui.Size(Ui.Button(w.Content, GameText.Translate("查看活动结算"), () => OpenCityActivitySettlement(activity.Id), 19, Ui.ButtonHot), -1, 44);
                    return;
                }

                var state = S.OutdoorActivityState(activity.Id);
                if (state == null) return;
                Line(w.Content, GameText.Format("走访进度 {0}/3", state.Visited), 22, Ui.Accent);
                Line(w.Content, GameText.Format("游戏时间暂停 · 完成后结算 {0}", GameText.Format("{0} 分钟", activity.Duration)), 18, Ui.Dim);
                BuildOutdoorBatchStatus(w, activity);
                BuildMarketVisitChoices(w, activity, definition, state);
                if (state.Pending == null && state.Visited > 0) BuildOutdoorBatchProcurement(w, activity);
                BuildManualActivityFinish(w, activity);
                Ui.Size(Ui.Button(w.Content, GameText.Translate("提前离开"), () => ConfirmEndCityActivity(activity, false), 18, Ui.ButtonDanger), -1, 44);
            }, fitContent: true);
            if (window == null) return;
            window.LiveConversation = true;
            window.LiveKey = () =>
            {
                if (window.HasFocusedInput()) return window.LiveStamp;
                var state = S.OutdoorActivityState(activity.Id);
                return $"{activity.State}:{state?.Pending}:{state?.Visited}";
            };
            window.LiveStamp = window.LiveKey();
        }

        private void BuildMarketVisitChoices(Window w, CityActivity activity, CityActivityDefinition definition, OutdoorBatchState state)
        {
            // The last choice points to the procurement form already shown below.
            for (int i = definition.ServiceCount; i < definition.Choices.Length - 1; i++)
            {
                int index = i;
                if (index == 1 && state.Visited >= 3) continue;
                bool available = state.Pending == null;
                if (IsActivityTopic(definition, index)) available &= !activity.Choices.Contains(index.ToString())
                    && ActivitySpeakers(activity, definition.Choices[index]).Length > 0;
                if (state.Number == 69 && index is >= 2 and <= 4)
                    available &= state.Visited >= 3 && state.Answers == 0 && state.QuoteCents.Length >= 2 && index - 2 < state.QuoteCents.Length;
                if (state.Number == 69 && index == 5) available &= !state.Negotiated;
                if (state.Number == 70 && index == 2) available &= !state.Tested;
                if (state.Number == 70 && index == 3) available &= state.Tested && !state.Negotiated;
                Ui.Size(Ui.Button(w.Content, S.EventActivityChoiceLabel(definition, index, GameText.Render), () =>
                {
                    if (SelectCityActivityOption(activity, definition, index)) w.RequestRebuild();
                }, 18, Ui.ButtonBg, available), -1, 44).name = "CityActivityChoice_" + index;
            }
        }

        private void BuildOutdoorBatchStatus(Window w, CityActivity activity)
        {
            var state = S.OutdoorActivityState(activity.Id); if (state == null) return;
            string status = LocalizedOutdoorStatus(state);
            if (state.Pending != null) status += "\n" + GameText.Translate("现场步骤正在进行，游戏时间暂停。");
            Para(w.Content, status, 18, Ui.Accent);
            if (state.Number == 64)
                Line(w.Content, GameText.Format("已看样株 {0}/3 · 已答 {1}/3 · 正确 {2}", state.Visited, state.Answers, state.Correct), 17, Ui.Dim);
            if (state.Number < 68) return;
            if (state.QuoteSources.Length > 0)
                for (int i = 0; i < state.QuoteSources.Length; i++)
                    Line(w.Content, GameText.Format("报价 {0} · {1} · {2}", i + 1, GameText.Translate(state.QuoteNames[i]), Money.FromCents(state.QuoteCents[i])), 16);
        }

        private static readonly Regex OutdoorWalking = new(@"^正前往第 (\d+) 处现场。$");
        private static readonly Regex OutdoorRecap = new(@"^现场节点 (\d+)；辨认 (\d+)/(\d+)；实际采购 (\d+) 件。$");

        private static string LocalizedOutdoorStatus(OutdoorBatchState state)
        {
            string message = state.Message;
            if (string.IsNullOrEmpty(message) || MenuLocalization.Current == GameLanguage.Chinese) return message;
            var walking = OutdoorWalking.Match(message);
            if (walking.Success)
                return GameText.Format("正前往第 {0} 处现场。", walking.Groups[1].Value);
            if (message.StartsWith("已走到第 ", StringComparison.Ordinal))
                return GameText.Format("已走到第 {0} 处现场，可继续、休息或选择本次任务。", state.Visited);
            if (message.StartsWith("已到青湾旧物市场第 ", StringComparison.Ordinal))
                return GameText.Format("已到青湾旧物市场第 {0} 个摊位。可现场学习，也可到柜台买次数淘旧物。", state.Visited);
            if (message.StartsWith("核对完成：", StringComparison.Ordinal) && PartCatalog.Exists(state.PartId))
            {
                var part = PartCatalog.Get(state.PartId);
                return GameText.Format("核对完成：{0}，档次 {1}，标称功率 {2}W。", GameText.Translate(part.Name),
                    GameText.Translate(PartCatalog.TierName(part.Tier)), part.Watts);
            }
            if (state.QuoteCents.Length > 0 && state.QuoteNames.Length == state.QuoteCents.Length)
            {
                Money price = Money.FromCents(state.QuoteCents[^1]);
                if (message.StartsWith("李承业在平台核对同款报价：", StringComparison.Ordinal))
                    return GameText.Format("李承业在平台核对同款报价：{0}，运费另计，次日到货。", price);
                if (message.StartsWith("已核对直供协议单价 ", StringComparison.Ordinal))
                    return GameText.Format("已核对直供协议单价 {0}，至少3件，按真实协议条件下单。", price);
                if (message.StartsWith("现场报价 ", StringComparison.Ordinal) && PartCatalog.Exists(state.PartId))
                    return GameText.Format("现场报价 {0}：{1} · {2} · {3}。本市场统一报价。", state.QuoteCents.Length,
                        GameText.Translate(state.QuoteNames[^1]), GameText.Translate(PartCatalog.Get(state.PartId).Name), price);
            }
            return GameText.Dialogue(message);
        }

        private static string LocalizedOutdoorRecap(string note)
        {
            if (string.IsNullOrEmpty(note) || MenuLocalization.Current == GameLanguage.Chinese) return note;
            return string.Join("\n", note.Split('\n').Select(line =>
            {
                var match = OutdoorRecap.Match(line);
                return match.Success ? GameText.Format("现场节点 {0}；辨认 {1}/{2}；实际采购 {3} 件。",
                    match.Groups[1].Value, match.Groups[2].Value, match.Groups[3].Value, match.Groups[4].Value) : GameText.Dialogue(line);
            }));
        }

        private void BuildManualActivityFinish(Window w, CityActivity activity)
        {
            Ui.Size(Ui.Button(w.Content, GameText.Format("结束并结算 · {0} 分钟", activity.Duration), () =>
            {
                FinishVenueActivity(w, activity, () => S.FinishManualCityActivity(activity.Id));
            }, 19, Ui.ButtonHot, S.CanFinishManualCityActivity(activity.Id)), -1, 46).name = "FinishManualCityActivity";
        }
        private void BuildOutdoorBatchProcurement(Window w, CityActivity activity)
        {
            var state = S.OutdoorActivityState(activity.Id); if (state == null || state.Number < 68) return;
            var parts = S.OutdoorMarketParts(activity.Id);
            if (parts.Length == 0) return;
            Line(w.Content, GameText.Translate("实际采购 · 不下单不会扣款或生成商品"), 19, Ui.Accent);
            int selected = Array.FindIndex(parts, p => p.Id == state.PartId);
            var product = Ui.Row(w.Content, 52);
            ItemPortrait(product, parts[Math.Max(0, selected)].Id, 48);
            Ui.Size(Ui.Choice(product, parts.Select(p => GameText.Translate(p.Name)), Math.Max(0, selected), index =>
            { S.SelectOutdoorMarketPart(activity.Id, parts[index].Id); w.RequestRebuild(); }), 0, 42, 1);
            if (state.Number == 69 && state.QuoteSources.Length > 0)
                Ui.Size(Ui.Choice(w.Content, state.QuoteNames.Select(GameText.Translate), state.PurchaseSource, index =>
                { S.SelectOutdoorPurchaseSource(activity.Id, index); w.RequestRebuild(); }), -1, 42);
            string source = state.Number == 69 && state.PurchaseSource < state.QuoteSources.Length ? state.QuoteSources[state.PurchaseSource] : null;
            int minimum = source == "direct:zhou" ? 3 : 1;
            _outdoorPurchaseCount = Math.Max(minimum, _outdoorPurchaseCount);
            var countRow = Ui.Row(w.Content, 38, 12);
            Ui.Size(Ui.Label(countRow, GameText.Translate("数量"), 18), 52);
            PurchaseQuantity(w, countRow, "outdoorPurchase", _outdoorPurchaseCount, minimum, 30, value => _outdoorPurchaseCount = (int)value);
            var price = S.OutdoorMarketGoodsPrice(activity.Id, _outdoorPurchaseCount);
            string delivery = source == Online1788.Shopping.Id ? GameText.Format("网购运费 {0}，按实际网购时间配送。", Online1788.ShippingFee)
                : GameText.Translate(source == "direct:zhou" ? "协议直供至少3件，次日10点送店。"
                    : "有电脑店时走实际货运，运费按路线另计；无电脑店时放入随身载具。");
            Para(w.Content, GameText.Format("货款 {0}。", price) + " " + delivery, 16, Ui.Dim);
            if (state.Number == 70) Para(w.Content, GameText.Translate("先完成所选型号实测；切换型号需要重新实测。账期采购需先谈成，30%首款、70%尾款14天内结清，次日10点送店。"), 16, Ui.Dim);
            Ui.Size(Ui.Button(w.Content, GameText.Format("确认现款采购 · {0}", price), () =>
            {
                int count = _outdoorPurchaseCount;
                var total = S.OutdoorMarketGoodsPrice(activity.Id, count);
                ConfirmBusiness(GameText.Translate("确认实际采购"), GameText.Format("所选型号 ×{0}，货款 {1}。", count, total) + " " + delivery, () =>
                { S.OrderOutdoorMarketGoods(activity.Id, count); w.RequestRebuild(); });
            }, 18, Ui.ButtonHot, state.OrderCount == 0 && (state.Number != 70 || state.Tested)), -1, 42);
            if (state.Number == 70)
                Ui.Size(Ui.Button(w.Content, GameText.Format("确认账期采购 · 首款 {0}", price.Scale(.3)), () =>
                {
                    int count = _outdoorPurchaseCount;
                    var total = S.OutdoorMarketGoodsPrice(activity.Id, count);
                    ConfirmBusiness(GameText.Translate("确认账期采购"), GameText.Format("所选型号 ×{0}，货款 {1}；首款30%，尾款70%在14天内支付。", count, total), () =>
                    { S.OrderOutdoorMarketGoods(activity.Id, count, true); w.RequestRebuild(); });
                }, 18, Ui.ButtonHot, state.CreditGranted && state.Tested && state.OrderCount == 0), -1, 42);
        }
    }
}
