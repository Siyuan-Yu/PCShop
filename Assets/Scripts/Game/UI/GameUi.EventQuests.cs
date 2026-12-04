using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private sealed class EventJournalTask
        {
            public string Id, Title, Next, Progress, ActionLabel;
            public Place Place;
            public Action Action;
            public bool AutoTrack;
        }

        private IEnumerable<EventJournalTask> EventJournalTasks(bool history = false)
        {
            EventJournalTask Task(string id, string title, string next, string placeId = null, string label = null,
                Action action = null, string progress = null, bool autoTrack = true) => new EventJournalTask
            {
                Id = id, Title = title, Next = next, Progress = progress, ActionLabel = label, Action = action,
                Place = placeId != null && S.City.HasPlace(placeId) ? S.City.GetPlace(placeId) : null, AutoTrack = autoTrack
            };

            if (!history && S.WalletReturnStation is Place station)
            {
                bool atStation = S.CurrentPlace == station && S.Trip == null;
                string next = !atStation ? GameText.Translate("前往站内等候")
                    : S.WalletWaitLeft > 0 ? GameText.Format("站内再等 {0} 分钟", S.WalletWaitLeft)
                    : S.WalletOwnerAtStation ? GameText.Translate("当面交给失主")
                    : S.WalletReturnOwnerName == null ? GameText.Translate("交给服务台")
                    : GameText.Translate("失主未到，可继续等候或交给服务台。");
                yield return Task("event:wallet", "归还钱包", next, station.Id,
                    atStation ? "查看站内交接" : "前往地铁站", OpenWalletReturnDestination);
            }
            if (history)
                foreach (var record in S.WalletReturns.Reverse())
                    yield return Task("event:wallet:" + record.At, "归还钱包", string.IsNullOrEmpty(record.OwnerId)
                        ? "钱包已交到服务台" : "钱包已归还", record.StationId,
                        progress: EventQuestTime(record.At));

            var child = S.LostChild;
            if (child != null && history == (child.Stage == "done"))
            {
                string place = child.Stage == "following" ? child.Asked ? child.CluePlace : GameSession.LifeServicePlace : child.Place;
                string next = history ? child.Message : child.Helper != null ? "陪同孩子完成交接"
                    : child.Stage == "following" ? "陪孩子去找家人或到服务站交接"
                    : child.Asked ? "按线索找家人" : "到孩子身边问清线索";
                yield return Task("event:lost-child", "帮孩子找家人", next, place, "查看交接", () => OpenNeighborhoodPanel(1));
            }

            var leak = S.RoofLeak;
            if (leak != null && history == leak.Fixed
                && (!history || leak.Message == "师傅已完成60分钟修补，漏点与积水已清理。"))
                yield return Task("event:roof-leak", "漏水维修", leak.Message, leak.Shop, "查看维修", () => OpenNeighborhoodPanel(2),
                    autoTrack: leak.Worker == null);

            var dog = S.LifeDog;
            if (dog != null && history == (dog.Stage is "adopted" or "rescued"))
            {
                var rescue = S.LifeTasks.FirstOrDefault(task => task.Kind == "dog-rescue");
                string next = dog.Stage switch
                {
                    "adopted" => "已收养",
                    "rescued" => "已交给救助者",
                    "adopting" => "到服务站完成收养登记",
                    _ => rescue != null ? "按预约完成救助交接" : "去看看小狗，安排收养或救助。"
                };
                yield return Task("event:dog", "安置走失的小狗", next, rescue?.Place ?? dog.Place, "查看小狗",
                    rescue?.Activity is string id ? () => OpenCityActivityDetail(id) : () => OpenLifeEventPanel(1), autoTrack: rescue == null);
            }

            var lifeTasks = history ? S.CompletedLifeEventTasks : S.LifeTasks;
            var blood = S.BloodDonation;
            var bloodStep = lifeTasks.FirstOrDefault(task => task.Kind.StartsWith("blood-", StringComparison.Ordinal));
            if (blood != null && (history ? blood.Stage == "done" : blood.Stage != "done" && bloodStep != null))
                yield return Task("event:blood-donation", "献血车", blood.Message, GameSession.LifeServicePlace, "前往献血车",
                    () => OpenNeighborhoodPanel(0), !history && bloodStep.Remaining > 0 ? GameText.Format("还需{0}分钟", bloodStep.Remaining) : null);
            if (history ? S.LifeGymRounds >= 3 : S.LifeGymReady)
                yield return Task("event:gym", "健身训练", history ? "已完成" : "到健身场完成三轮训练。", GameSession.LifeFitnessPlace,
                    "查看训练", () => OpenLifeEventPanel(5), GameText.Format("已完成 {0}/3 轮", S.LifeGymRounds));
            if (S.Flags.Contains("life:library-invited") && history == S.Flags.Contains("life:first-book"))
                yield return Task("event:first-book", "桥东图书角", history ? "已完成" : "到服务站找叶书，免费领一本书。",
                    GameSession.LifeServicePlace, "查看图书角", () => OpenLifeEventPanel(2), autoTrack: false);

            foreach (var task in lifeTasks.Reverse())
            {
                string title = task.Kind switch
                {
                    "donation" => "募书登记", "disinfect" => "到店消毒", "rest" => "在家休息", "chat" => "电话聊天",
                    "neighbor" => "和邻居谈噪音", _ => null
                };
                if (title == null) continue;
                var activity = task.Activity == null ? null : S.CityActivities.FirstOrDefault(a => a.Id == task.Activity);
                if (!history && task.Activity != null && activity?.Active != true) continue;
                string progress = history ? null : activity != null ? EventQuestTime(activity.ScheduledStart)
                    : task.Remaining > 0 ? GameText.Format("还需{0}分钟", task.Remaining) : null;
                string next = history ? "已完成" : task.Kind == "chat"
                    ? GameText.Format("打给{0}", GameText.Translate(S.CityPerson(task.Person)?.Name ?? "老朋友"))
                    : activity != null ? "按约定时间到场" : task.Started ? "在现场完成剩余时间" : "查看待办并开始";
                yield return Task(task.Id, title, next, task.Place, activity == null ? "查看生活待办" : "查看预约",
                    activity == null ? () => OpenLifeEventPanel(0) : () => OpenCityActivityDetail(activity.Id), progress,
                    autoTrack: activity == null || activity.ScheduledStart <= S.Clock.Now.TotalMinutes);
            }

            foreach (var task in (history ? S.CompletedShopEventTasks : S.ShopEventTasks).Reverse())
            {
                string title = task.Kind switch
                {
                    "sample" => "试用样品", "design" => "设计师布置", "self-display" => "自己调整陈列",
                    "audit" => "库存盘点", "complaint" => "顾客反馈", "bank" => "银行柜台", _ => null
                };
                if (title == null) continue;
                if (task.Kind == "audit" && history)
                {
                    string method = task.Status == "未查清" ? GameText.Translate("本次未查清") : task.AuditDelegated
                        ? GameText.Format("委托盘点 · 已付 {0}", Money.FromCents(task.Paid))
                        : GameText.Translate(task.AuditDeferred ? "延后盘点完成" : "亲自盘点完成");
                    string report = AuditReport(task);
                    if (task.AuditSettlementRecorded) report = AuditInsightText(task) + "\n\n" + report;
                    yield return Task(task.Id, title, method, task.ShopId, progress: report);
                    continue;
                }
                bool waiting = task.At > S.Clock.Now.TotalMinutes || task.Kind == "complaint" && task.Status != "待回应";
                string next = history ? task.Kind == "sample" ? task.Status : "已完成"
                    : task.Kind == "complaint" && task.Status == "待回应" ? "查看反馈并处理"
                    : task.Kind == "sample" && task.Status is "已到店" or "已试用" ? "归还或买下样品"
                    : waiting ? task.Status : task.Started ? "在现场完成剩余时间" : "查看待办并开始";
                string progress = history ? null : waiting && task.At > S.Clock.Now.TotalMinutes ? EventQuestTime(task.At)
                    : task.Remaining > 0 ? GameText.Format("还需{0}分钟", task.Remaining) : null;
                yield return Task(task.Id, title, next, task.ShopId, "查看经营待办", () => OpenTrackedShopEventTask(task.Id),
                    progress, autoTrack: !waiting);
            }

            foreach (var activity in S.CityActivities.Reverse())
            {
                string title = activity.DefinitionId switch
                {
                    GameSession.SignHelpActivityId => "帮邻居换招牌", "social_66_delivery" => "送餐到岗", _ => null
                };
                if (title == null || (history ? activity.State != CityActivityPhase.Completed : !activity.Active)) continue;
                string next = history ? "已完成" : activity.DefinitionId == "social_66_delivery" && !activity.EventGiftDelivered
                    ? "带一份餐食到约定地点交给对方。" : "按约定时间到场";
                yield return Task("event:activity:" + activity.Id, title, next, activity.VenueId, "查看预约",
                    () => OpenCityActivityDetail(activity.Id), EventQuestTime(activity.ScheduledStart),
                    autoTrack: activity.ScheduledStart <= S.Clock.Now.TotalMinutes);
            }

            if (!history && S.Flags.Contains("event-idle-sale"))
                yield return Task("event:idle-sale", "出售随身闲置", "带上闲置物品，到青湾旧物市场交货。",
                    GameSession.OldMarketVenueId, "查看随身闲置", OpenEventIdleSale);

            if (!history)
                foreach (var shop in S.MyShops.Where(shop => S.Flags.Contains("shop-event:aircon:" + shop.Place.Id) && !S.HasSeasonalAircon(shop.Place.Id)))
                {
                    bool owned = S.FurnitureOwnedUnplaced(FurnitureCatalog.AirConditioner) > 0;
                    var (label, action, _) = owned ? QuestShopAction(ShopTab.Renovate, "打开装修", shop.Place)
                        : ("打开家具采购", (Action)(() => { _onlineTab = 1; OpenOnlinePanel(shop); }), null);
                    yield return Task("event:aircon:" + shop.Place.Id, "给门店装空调",
                        owned ? "将空调送到本店并安装。" : "买一台空调，送到本店后安装。", shop.Place.Id, label, action);
                }
        }

        private static string AuditReport(ShopEventTask task)
        {
            if (task.Status == "未查清") return GameText.Translate("原来的出入库记录找不齐，这批库存没能查清。");
            if (!task.AuditReportReady) return task.Message;
            string Inventory(ShopAuditSnapshot snapshot)
            {
                string text = GameText.Format("后仓配件 {0} 件 · 零售商品 {1} 件\n待结账 {2} 人 · 当日成交 {3} 笔（{4}）",
                    snapshot.Parts, snapshot.Goods, snapshot.WaitingCustomers, snapshot.Sales, Money.FromCents(snapshot.SalesCents));
                if (task.RetailKind == "secondhand") text += "\n" + GameText.Format("二手实物 {0} 件", snapshot.UsedGoods);
                if (task.RetailKind == "restaurant") text += "\n" + GameText.Format("大米库存 {0:0.##} 千克", snapshot.RiceKg);
                return text;
            }

            string before = task.AuditHasStart ? Inventory(task.AuditStart) : task.Before;
            return (string.IsNullOrEmpty(before) ? "" : GameText.Translate("盘点前") + "\n" + before + "\n\n")
                + GameText.Translate("盘点后") + "\n" + Inventory(task.AuditEnd);
        }

        private static string AuditInsightText(ShopEventTask task) => GameText.Format("见识 {0} → {1}（+{2}）",
            task.AuditInsightBefore, task.AuditInsightBefore + task.AuditInsightGain, task.AuditInsightGain);

        private static string EventQuestTime(long minute) => GameText.Render(null, $"{new GameTimestamp(minute)}");

        private string EventQuestLocation(EventJournalTask task) => task.Place == null ? null
            : GameText.Format("地点：{0}", LocalizedPlaceTitle(task.Place.Id));
    }
}
