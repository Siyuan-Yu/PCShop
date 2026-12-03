using System;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private void OpenCompletedVenueActivity(VenueSponsorship activity)
        {
            if (OpeningMealRestricted) return;
            bool sponsored = activity.FeeCents > 0;
            var venue = S.City.HasPlace(activity.VenueId) ? S.City.GetPlace(activity.VenueId) : null;
            var services = S.VenueCommunitySettledServices(activity);
            var illustration = activity.Cancelled ? null : VenueSettlementIllustration(venue, activity, services.LastOrDefault());
            OpenActivitySettlementWindow(sponsored ? "我的赞助活动 · 结算" : "活动结算", illustration != null ? 1180 : 960, (w, reveal) =>
            {
                var overview = Ui.Row(w.Content, 98, 14);
                var heading = SettlementCard(overview, "ActivityOverview", 2);
                reveal?.Fade(heading, 0);
                Line(heading, activity.Title, 24);
                Para(heading, $"{venue?.Name ?? activity.VenueId} · {CityTime(activity.Starts)}", 16, Ui.Dim);
                string sponsor = sponsored && !string.IsNullOrEmpty(activity.ShopName) ? activity.ShopName + "赞助" : null;
                string participation = activity.PlayerJoined ? "你已参加" : activity.Cancelled ? null : "你未参加";
                string note = string.Join(" · ", new[] { sponsor, participation }.Where(value => value != null));
                if (note.Length > 0) Para(heading, note, 16, Ui.Dim);

                if (!activity.Cancelled || activity.Arrived.Length > 0)
                {
                    var attendance = SettlementCard(overview, "ActivityAttendance");
                    reveal?.Fade(attendance, .04f);
                    Line(attendance, "实际到场街坊", 15, Ui.Dim);
                    var count = Line(attendance, $"{activity.Arrived.Length} 人", 24);
                    reveal?.Add(count.transform, .10f, .34f,
                        progress => count.text = $"{Mathf.RoundToInt(activity.Arrived.Length * progress)} 人");
                }

                if (sponsored)
                {
                    var finance = SettlementCard(overview, "ActivityCost");
                    reveal?.Fade(finance, .08f);
                    Line(finance, activity.Cancelled ? "已退回赞助费" : "赞助支出", 15, Ui.Dim);
                    var fee = Money.FromCents(activity.FeeCents);
                    string FormatFee(Money value) => (activity.Cancelled ? "+" : "") + value;
                    var amount = Line(finance, FormatFee(fee), 24, activity.Cancelled ? Ui.Good : Ui.Accent);
                    reveal?.CountMoney(amount, fee, FormatFee, .12f);
                }

                var (memory, results) = BuildActivitySettlementColumns(w, illustration, 285);
                if (w.DialogIllustration != null) reveal?.Fade(w.DialogIllustration, .06f);
                else if (!activity.Cancelled && venue != null)
                {
                    var service = S.VenueCommunityServices(venue).FirstOrDefault();
                    if (service != null)
                    {
                        var art = Ui.Size(Ui.FlatPanel(memory, "ActivityArtwork"), -1, 112).rectTransform;
                        AddVenueServiceIcon(art, service.Definition, service.Choice, 100)
                            .Anchor(.5f, .5f, .5f, .5f, -50, -50, -50, -50);
                        reveal?.Fade(art, .06f);
                    }
                }

                bool market = venue?.Id == GameSession.OldMarketVenueId;
                if (activity.Arrived.Length > 0 || !string.IsNullOrWhiteSpace(activity.PlayerResult) || market)
                {
                    var record = SettlementCard(memory, "ActivityMemory");
                    reveal?.Fade(record, .15f);
                    if (market)
                        Para(record, "本场主题 · " + OldMarketHuntCatalog.Stalls[GameSession.VenueMarketTheme(activity.Starts)], 17);
                    if (!string.IsNullOrWhiteSpace(activity.PlayerResult))
                    {
                        Line(record, "现场记录", 18, Ui.Accent);
                        Para(record, activity.PlayerResult, 17);
                    }
                    if (activity.Arrived.Length > 0)
                    {
                        Line(record, "到场街坊", 18, Ui.Accent);
                        Para(record, string.Join("、", activity.Arrived.Select(id => S.CityPerson(id)?.Name ?? id)), 16, Ui.Dim);
                    }
                }

                if ((!activity.Cancelled && sponsored) || activity.Product != null)
                    BuildVenueSettlementShop(results, activity, reveal);
                if (activity.PlayerJoined || !activity.Cancelled) BuildVenueSettlementRelationships(results, activity, services, reveal);
                if (activity.PlayerJoined) BuildVenueSettlementPlayer(memory, activity, services, reveal);
                BuildActivitySettlementFooter(w, activity.Cancelled ? "未能举办" : "已结算", !activity.Cancelled, "完成", w.Close);
            }, () => activity.SettlementNoticePending = false);
        }

        private EventCgFrame VenueSettlementIllustration(Place venue, VenueSponsorship activity, CityActivity service)
        {
            bool evening = activity.Starts % 1440 is >= 1080 or < 360;
            string background = S.VenueCommunityType(venue) switch
            {
                VenueCommunityKind.Restaurant => evening ? "event_restaurant_evening" : "friend_meal",
                VenueCommunityKind.Fishing => "event_fishing_pond_play",
                VenueCommunityKind.Golf => "event_golf_range",
                VenueCommunityKind.Fitness => "event_outdoor_gym",
                VenueCommunityKind.Market => "event_oldmarket",
                VenueCommunityKind.Racing => "event_race_track",
                VenueCommunityKind.Basketball => "event_basketball_court",
                VenueCommunityKind.Karaoke => "event_karaoke",
                VenueCommunityKind.Bar => "event_lighthouse_bar",
                _ => null
            };
            if (background == null) return null;
            var prop = service != null && GameSession.IsRestaurantMeal(service)
                ? RestaurantDishArt(S.CityActivityService(service), service.ServiceChoice) switch
                {
                    "prop_meal" => EventCgProp.Meal,
                    "prop_stew" => EventCgProp.Stew,
                    "prop_tastingtofu" => EventCgProp.TastingTofu,
                    _ => EventCgProp.None
                }
                : EventCgProp.None;
            return new EventCgFrame(background, prop, seated: prop != EventCgProp.None);
        }

        private static void BuildVenueSettlementShop(Transform parent, VenueSponsorship activity, UiReveal reveal)
        {
            var card = SettlementCard(parent, "ActivityShopChanges");
            reveal?.Fade(card, .12f);
            Line(card, activity.ShopName ?? "门店变化", 20, Ui.Accent);
            if (!activity.Cancelled && activity.FeeCents > 0)
            {
                if (activity.ShopStandingRecorded)
                {
                    SettlementChange(card, "柜台知名度", activity.AwarenessBefore, activity.AwarenessBefore + activity.Awareness, reveal, .20f);
                    SettlementChange(card, "柜台口碑", activity.ReputationBefore, activity.ReputationBefore + activity.Reputation, reveal, .23f);
                }
                else
                {
                    SettlementDelta(card, "柜台知名度", activity.Awareness, reveal, .20f);
                    SettlementDelta(card, "柜台口碑", activity.Reputation, reveal, .23f);
                }
            }
            if (activity.Product is not GameSession.EventStock product) return;

            var sales = Ui.Row(card, 32, 8);
            var income = Money.FromCents(activity.RevenueCents);
            Ui.Size(Ui.Label(sales, $"{product.Name} · 特卖收入", 17), 0, -1, 1);
            string FormatIncome(Money value) => (income.IsPositive ? "+" : "") + value;
            var amount = Ui.Size(Ui.Label(sales, FormatIncome(income), 22, TextAnchor.MiddleRight,
                income.IsPositive ? Ui.Good : Ui.Dim), 122);
            reveal?.CountMoney(amount, income, FormatIncome, .27f);
            Para(card, $"售出 {activity.Sold} 件 · 退回 {activity.Returned} 件"
                + (activity.Expired > 0 ? $" · 过期 {activity.Expired} 件" : ""), 16, Ui.Dim);
            if (activity.SalePriceInvalid) Para(card, "门店现价低于或等于活动价，本场特卖未售。", 16, Ui.Warn);
            else if (!activity.Cancelled) Para(card, $"特卖购买意愿 {activity.PurchaseIntent:P0}", 16, Ui.Dim);
        }

        private void BuildVenueSettlementRelationships(Transform parent, VenueSponsorship activity,
            CityActivity[] services, UiReveal reveal)
        {
            var card = SettlementCard(parent, "ActivityRelationships");
            reveal?.Fade(card, .17f);
            Line(card, "关系变化", 20, Ui.Accent);
            if (!activity.PlayerJoined)
            {
                Para(card, "未参加现场活动，本场关系无变化。", 16, Ui.Dim);
                return;
            }

            var companions = services.SelectMany(service => service.Participants).Where(p => p.ResultCaptured)
                .Select(p => (p.PersonId, Relation: p.RelationAfter - p.RelationBefore, Trust: p.TrustAfter - p.TrustBefore));
            var racers = activity.RaceRelationships.Select(p => (p.PersonId, Relation: (double)(p.After - p.Before), Trust: 0));
            var changes = companions.Concat(racers).GroupBy(p => p.PersonId)
                .Select(p => (Id: p.Key, Relation: p.Sum(x => x.Relation), Trust: p.Sum(x => x.Trust)))
                .Where(p => Math.Round(p.Relation, 1) != 0 || p.Trust != 0).ToArray();
            foreach (var change in changes)
            {
                var row = Ui.Row(card, -1, 8);
                row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                var portrait = Ui.Size(Ui.FlatPanel(row, "CompanionPortrait"), 42, 55).rectTransform;
                FitPortrait(portrait, change.Id, 2);
                var details = Ui.Size(Ui.Rect(row, "CompanionDetails"), 0, -1, 1);
                Ui.VList(details, 1, 0);
                Line(details, S.CityPerson(change.Id)?.Name ?? change.Id, 17);
                if (Math.Round(change.Relation, 1) != 0)
                    SettlementDelta(details, "好感", change.Relation, reveal, .24f);
                if (change.Trust != 0)
                    SettlementDelta(details, "履约信任", change.Trust, reveal, .24f);
            }
            if (changes.Length == 0) Para(card, "本场没有已记录的关系变化。", 16, Ui.Dim);
        }

        private static void BuildVenueSettlementPlayer(Transform parent, VenueSponsorship activity,
            CityActivity[] services, UiReveal reveal)
        {
            var sessions = services.Where(s => s.PlayerStatsBefore?.Length > 0 && s.PlayerStatsAfter?.Length > 0).ToArray();
            var supplemental = activity.SupplementalPlayerChanges;
            if (sessions.Length == 1 && supplemental.Length == 0)
            {
                BuildActivityPersonalResults(parent, sessions[0], reveal);
                return;
            }
            if (sessions.Length == 0 && supplemental.Length == 0) return;

            var card = SettlementCard(parent, "ActivityPersonalChanges");
            reveal?.Fade(card, .22f);
            Line(card, "个人状态", 20, Ui.Accent);
            var names = GameSession.CityActivityStatNames;
            bool any = false;
            for (int i = 0; i < names.Count; i++)
            {
                double delta = i < supplemental.Length ? supplemental[i] : 0;
                foreach (var service in sessions)
                    if (i < service.PlayerStatsBefore.Length && i < service.PlayerStatsAfter.Length)
                        delta += service.PlayerStatsAfter[i] - service.PlayerStatsBefore[i];
                if (Math.Round(delta, 1) == 0) continue;
                SettlementDelta(card, names[i], delta, reveal, .29f);
                any = true;
            }
            if (!any) Para(card, "本次没有数值变化", 16, Ui.Dim);
        }
    }
}
