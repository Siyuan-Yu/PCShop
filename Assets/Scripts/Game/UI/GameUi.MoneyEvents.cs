using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Game.Runtime;
using UnityEngine;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private void BuildMoneyEventTasks(Window w)
        {
            var ticket = S.ScratchTicket;
            if (ticket != null)
            {
                var row = Ui.Row(w.Content, 38, 8);
                Ui.Size(Ui.Label(row, GameText.Translate(ticket.Paid ? "刮刮乐 · 已开奖" : "刮刮乐 · 待刮"), 18), -1, 38, 1);
                if (ticket.Paid)
                    Ui.Size(Ui.Button(row, GameText.Translate("查看结果"), () => Popup(GameText.Translate("刮刮乐结果"), LocalizedScratchResult(ticket)), 17), 108, 38);
                else
                    Ui.Size(Ui.Button(row, GameText.Translate(ticket.ProgressPercent > 0 ? "继续刮" : "刮开"), () => OpenEventScratch(w), 17), 108, 38);
            }
            Line(w.Content, S.HasHospitalCoverage
                ? GameText.Render(null, $"住院保障 · 有效至 {new GameTimestamp(S.HospitalPolicyUntil)} · 报销80%，不封顶")
                : GameText.Translate("住院保障 · 未生效或已到期"), 17);
            if (S.HospitalPolicyUntil > 0)
            {
                var row = Ui.Row(w.Content, 38, 8); Ui.Size(Ui.Label(row, GameText.Format("年度保费{0} · 自行续费", Money.FromYuan(3000)), 17), -1, 38, 1);
                Ui.Size(Ui.Button(row, GameText.Translate("续保一年"), () => { if (!S.BuyHospitalPolicy()) Toast(GameText.Translate("现金不足，未续保。")); w.Rebuild(); }, 17), 120, 38);
            }
            foreach (var i in S.PrivateInvestments)
                Line(w.Content, GameText.Format("私人投资{0} · {1}", Money.FromYuan(10000), i.Settled
                    ? i.Success ? GameText.Format("已回款{0}", Money.FromYuan(20000)) : GameText.Translate("本金已损失")
                    : GameText.Render(null, $"{new GameTimestamp(i.At)}到期")), 17);
            foreach (var bill in S.EventBills)
            {
                var b = bill;
                if (b.CreditCents > 0) Line(w.Content, GameText.Format("账单抵扣余额 · {0} · {1}", S.City.HasPlace(b.PropertyId) ? LocalizedPlaceTitle(b.PropertyId) : GameText.Translate("原租约"), Money.FromCents(b.CreditCents)), 17);
                if (b.Settled) continue;
                // Only show proven differences; regular correctly charged invoices stay out of the task list.
                long extra = S.EventBillRefundDue(b.Id); if (extra <= 0) continue;
                var row = Ui.Row(w.Content, 38, 8); Ui.Size(Ui.Label(row, GameText.Render(null, $"账单待退 {Money.FromCents(extra)} · {new GameDate(b.Day)}"), 17), -1, 38, 1);
                Ui.Size(Ui.Button(row, GameText.Translate("退款"), () => { S.SettleEventBill(b.Id, false); w.Rebuild(); }, 17), 85, 38);
                Ui.Size(Ui.Button(row, GameText.Translate("抵下期"), () => { S.SettleEventBill(b.Id, true); w.Rebuild(); }, 17), 95, 38);
            }
            if (S.Flags.Contains("event-idle-sale"))
            {
                var row = Ui.Row(w.Content, 38, 8); Ui.Size(Ui.Label(row, GameText.Translate("随身闲置 · 到旧物市场交货"), 17), -1, 38, 1);
                Ui.Size(Ui.Button(row, GameText.Translate("查看"), OpenEventIdleSale, 17), 90, 38);
            }
        }
        public void OpenEventScratch(Window owner = null)
        {
            OpenWindow("刮刮乐", 760, 400, w =>
            {
                var ticket = S.ScratchTicket;
                if (ticket == null) { Line(w.Content, GameText.Translate("没有待刮的彩票。"), 18); return; }
                var instruction = Line(w.Content, "", 19);
                var area = Ui.Size(Ui.Panel(w.Content, "ScratchTicketSurface", Ui.PanelBg2), -1, 180).rectTransform;
                string prizeText = ticket.PrizeYuan > 0 ? GameText.Format("奖金 {0}", Money.FromYuan(ticket.PrizeYuan)) : GameText.Translate("谢谢参与");
                Ui.Label(area, prizeText, 40, TextAnchor.MiddleCenter, Ui.Accent).rectTransform.Fill();
                var cover = Ui.Rect(area, "ScratchCover").Fill();
                var graphic = cover.gameObject.AddComponent<ScratchTicketGraphic>();
                graphic.Session = S;

                var row = Ui.Row(w.Content, 44, 8);
                var status = Ui.Size(Ui.Label(row, "", 18), 0, 44, 1);
                var finish = Ui.Size(Ui.Button(row, GameText.Translate("完成"), w.Close, 18, Ui.ButtonHot), 110, 42);
                void Refresh()
                {
                    S.ClaimEventScratch(showPopup: false);
                    var current = S.ScratchTicket;
                    instruction.text = GameText.Translate(current.Paid ? "本张已开奖" : "按住鼠标左键，在银色涂层上来回刮。");
                    status.text = current.Paid ? Ui.EmphasizeReading(LocalizedScratchResult(current), signedMoneyOnly: true) : GameText.Format("已刮开 {0}%", current.ProgressPercent);
                    finish.gameObject.SetActive(current.Paid);
                    graphic.raycastTarget = !current.Paid;
                }
                graphic.Changed = Refresh;
                Refresh();
                graphic.SetVerticesDirty();
            }, onClosed: () => owner?.RequestRebuild());
        }
        private static string LocalizedScratchResult(EventScratchTicket ticket) => ticket.PrizeYuan > 0
            ? GameText.Format("刮刮乐中奖，奖金到账 +{0}。", Money.FromYuan(ticket.PrizeYuan))
            : GameText.Translate(ticket.ResultText);

        public void OpenEventIdleSale()
        {
            OpenWindow("随身闲置", 850, 600, w =>
            {
                Line(w.Content, GameText.Translate("只出售带在身上的闲置家具和市场旧物。"), 18);
                if (!S.AtOldMarket)
                {
                    Ui.Size(Ui.Button(w.Content, GameText.Translate("前往青湾旧物市场"), () => { CloseAllWindows(); _ctrl.GoToPlace(S.City.GetPlace(GameSession.OldMarketVenueId)); }, 18), -1, 40);
                }
                foreach (var item in S.EventIdleItems)
                {
                    var i = item; var row = Ui.Row(w.Content, 66, 8);
                    Ui.Size(Ui.Label(row, GameText.Format("{0} ×{1}\n回收单价 {2}", GameText.Translate(i.Name), i.Count, i.Price), 18), -1, 64, 1);
                    Ui.Size(Ui.Button(row, GameText.Translate("卖1件"), () => { S.SellEventIdle(i.Id, i.Furniture, 1); w.Rebuild(); }, 17, Ui.ButtonBg, S.AtOldMarket), 90, 38);
                    if (i.Count > 1) Ui.Size(Ui.Button(row, GameText.Translate("全卖"), () => { S.SellEventIdle(i.Id, i.Furniture, i.Count); w.Rebuild(); }, 17, Ui.ButtonBg, S.AtOldMarket), 90, 38);
                }
                if (S.EventIdleItems.Length == 0) Line(w.Content, GameText.Translate("没有可卖的随身闲置。"), 18, Ui.Dim);
            });
        }
    }
}
