using System;
using System.Collections.Generic;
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
        private string _selectedCompetition;
        private readonly HashSet<string> _openCompetitionOutings = new HashSet<string>();
        private readonly Dictionary<string, int> _competitionLevels = new Dictionary<string, int>();
        private string _modelSeries;

        public void OpenCityRetailPanel() => OpenMarketView(2);
        public void OpenCityModelCatalog()
        {
            _quoteCategory = QuoteCategory.Models;
            OpenMarketView(3);
        }

        private void BuildCompetitionMarket(Window window)
        {
            int today = S.Clock.Today.TotalDays;
            var events = S.CityCompetitions.Where(e => !e.Cancelled).ToArray();
            var future = events.Where(e => e.Scheduled && !e.Ended && e.StartDay > today).OrderBy(e => e.StartDay).ToArray();
            var active = events.Where(S.CompetitionActive).OrderBy(e => e.StartDay).ToArray();
            var past = events.Where(e => e.Ended).OrderByDescending(e => e.EndDay).ToArray();
            var current = future.Concat(active).Concat(past).FirstOrDefault(e => e.Id == _selectedCompetition)
                ?? future.FirstOrDefault() ?? active.FirstOrDefault();
            ReportText(window.Content, future.Length == 0 ? "近期没有风声" : "接下来会发生的事", 25, Ui.TextColor, 33);
            ReportText(window.Content, future.Length == 0 ? "多认识同行和供应商的老板，能更早知道他们的打算。"
                : "每月通常一件，最多两件，提前一个月预告。找老板谈、自己准备或花钱都能缓解影响。", 16, Ui.Dim, 29);

            void Select(CityCompetition e) { _selectedCompetition = e.Id; window.Rebuild(); }
            BuildCompetitionTimeline(window.Content, today, future, active, current, Select);
            if (current == null && past.Length == 0) return;
            var body = Ui.Row(window.Content, 566, 10);
            var left = ReportPanel(body, "CompetitionScheduleList", 566, .85f);
            var right = ReportPanel(body, "CompetitionDetails", 566, 1.15f);
            int listHeight = future.Length * 66 + active.Length * 66 + past.Length * 35 + 90;
            Transform list = listHeight > 542 ? Ui.Scroll(left, 537) : left;
            Group("将要发生", future, false);
            Group("进行中", active, false);
            Group("已结束", past, true);
            if (current != null) BuildCompetitionDetails(window, right, current);

            void Group(string title, CityCompetition[] group, bool ended)
            {
                if (group.Length == 0) return;
                ReportText(list, title, 19, Ui.TextColor, 26);
                foreach (var e in group)
                {
                    int height = ended ? 33 : 62;
                    Color selected = e == current ? Ui.SelectionSurface : S.CompetitionActive(e) ? Ui.PendingSurface : Ui.FlatWell;
                    var button = Ui.Size(Ui.Button(list, "", () => Select(e), 17, selected), -1, height);
                    Ui.FlatBorder(button.image, e == current || S.CompetitionActive(e) ? Ui.SelectionEdge : Ui.FlatCardEdge, 1);
                    var row = Ui.Row(button.transform, height, 6).Anchor(0, 0, 1, 1, 9, 0, 8, 0);
                    if (!ended) Ui.Size(Ui.Artwork(row, CompetitionIcon(e)), 38, 38);
                    var copy = Ui.Rect(row, "CompetitionEventTitle");
                    Ui.Size(copy, 0, height, 1);
                    Ui.VList(copy, 0, 0);
                    ReportText(copy, S.CityCompetitionTitle(e), 17, Ui.TextColor, ended ? 33 : 29).raycastTarget = false;
                    var rule = CityCompetitionRules.Get(e.Kind);
                    string summary = e.Scheduled ? S.CompetitionPreparations(e) : LegacyCompetitionPreparation(e);
                    if (!ended)
                        ReportText(copy, $"{S.CompetitionStatus(e)} · {S.CompetitionCounterparty(e)}", 14, Ui.Dim, 24).raycastTarget = false;
                    if (ended || S.CompetitionActive(e) && summary.Length > 0)
                        MarketBadge(row, CompetitionSummaryLabel(summary), 0, width: ended ? 220 : 176);
                    else if (rule != null) MarketBadge(row, rule.Impact, rule.Direction, rule.StrongImpact, 125);
                }
            }
        }

        private void BuildCompetitionTimeline(Transform parent, int today, CityCompetition[] future, CityCompetition[] active,
            CityCompetition current, Action<CityCompetition> select)
        {
            var band = Ui.Size(Ui.FlatPanel(parent, "CompetitionTimeline", Ui.FlatBand, Ui.FlatCardEdge), -1, 76);
            var track = Ui.Rect(band.transform, "CompetitionTimelineTrack").Anchor(0, 0, 1, 1, 54, 0, 54, 0);
            Ui.Panel(track, "CompetitionAxis", Ui.Edge).rectTransform.Anchor(0, .38f, 1, .38f, 0, -2, 0, -2);
            foreach (var tick in new[] { (0f, "今天"), (.5f, "30 天后"), (1f, "60 天后") })
            {
                Ui.Panel(track, "CompetitionTick", Ui.Dim).rectTransform.Anchor(tick.Item1, .38f, tick.Item1, .38f, -1, -5, -1, -5);
                Ui.Label(track, tick.Item2, 13, TextAnchor.MiddleCenter, Ui.Dim).rectTransform.Anchor(tick.Item1, 0, tick.Item1, .27f, -43, 0, -43, 0);
            }
            foreach (var e in active.Take(1))
            {
                float end = Mathf.Clamp((e.EndDay - today) / 60f, .015f, 1);
                var bar = Ui.Button(track, "", () => select(e), 14, Ui.Dim);
                bar.GetComponent<RectTransform>().Anchor(0, .38f, end, .38f, 0, -4, 0, -4);
                bar.Tip(S.CityCompetitionTitle(e));
            }
            float previous = -1;
            bool lowerLane = false;
            foreach (var e in future)
            {
                float x = Mathf.Clamp01((e.StartDay - today) / 60f);
                lowerLane = x - previous < .12f && !lowerLane;
                bool selected = e == current;
                var button = Ui.Button(track, selected ? "●" : "◉", () => select(e), selected ? 24 : 17, Color.clear);
                button.GetComponent<RectTransform>().Anchor(x, .38f, x, .38f, -16, -16, -16, -16);
                button.GetComponentInChildren<Text>().color = selected ? Ui.ButtonHot : Ui.Dim;
                var label = Ui.Label(track, S.CityCompetitionTitle(e), 14, TextAnchor.MiddleCenter, Ui.TextColor);
                label.raycastTarget = false;
                label.rectTransform.Anchor(x, lowerLane ? .48f : .72f, x, lowerLane ? .72f : .98f, -75, 0, -75, 0);
                previous = x;
            }
        }

        private static string CompetitionSummaryLabel(string summary)
        {
            if (summary.Length == 0) return "未安排应对";
            int separator = summary.IndexOf('、');
            return separator < 0 ? summary : summary.Substring(0, separator) + "等";
        }

        private static UiIcon CompetitionIcon(CityCompetition e) => e.Kind switch
        {
            "quota" or "shortage" or "terms" or "price" => UiIcon.Procurement,
            "poach" => UiIcon.Contacts,
            _ => UiIcon.Pricing
        };

        private static string LegacyCompetitionPreparation(CityCompetition e) => e.Response switch
        {
            "match" => "限时跟价", "position" => "加强服务", "maintain" => "维持原价",
            "small" => "小批量进货", "batch" => "接受新起订量", "alternative" => "改看其他货源", _ => ""
        };

        private void BuildCompetitionDetails(Window window, Transform parent, CityCompetition e)
        {
            var title = Ui.Row(parent, 38, 8);
            Ui.Size(Ui.Artwork(title, CompetitionIcon(e)), 36, 36);
            Ui.Size(Ui.Label(title, S.CityCompetitionTitle(e), 23), 0, 38, 1);
            var state = Ui.Size(Ui.FlatPanel(title, "CompetitionStatus", e.Ended ? NeutralSurface : Ui.PendingSurface), 174, 27);
            Ui.Label(state.transform, S.CompetitionStatus(e), 14, TextAnchor.MiddleCenter, e.Ended ? Ui.Dim : Ui.Accent).rectTransform.Fill();
            if (!e.Scheduled)
            {
                Para(parent, S.CityCompetitionTerms(e), 17);
                if (S.CompetitionActive(e) && e.Response == null)
                {
                    (string Label, string Id)[] choices = e.Kind == "promotion"
                        ? new[] { ("限时跟价", "match"), ("加强服务", "position"), ("维持原价", "maintain") }
                        : e.Kind == "terms" ? new[] { ("小批量进货", "small"), ("接受新起订量", "batch") } : new[] { ("改看其他货源", "alternative") };
                    foreach (var choice in choices)
                        Ui.Size(Ui.Button(parent, choice.Label, () => { S.RespondCityCompetition(e.Id, choice.Id); window.Rebuild(); }), -1, 37);
                }
                return;
            }
            var rule = CityCompetitionRules.Get(e.Kind);
            Para(parent, S.CompetitionSummary(e), 16, Ui.Dim);
            var impact = Ui.Row(parent, 34, 6);
            Ui.Size(Ui.Label(impact, "不处理的话", 16), 94, 30);
            MarketBadge(impact, rule.Impact, rule.Direction, rule.StrongImpact, 131);
            Para(parent, rule.Consequence, 16);
            string prepared = S.CompetitionPreparations(e);
            if (prepared.Length > 0) Para(parent, prepared, 16, Ui.Dim);
            if (e.Ended) return;
            ReportText(parent, "你可以这样准备", 19, Ui.TextColor, 26);
            var boss = S.CompetitionOwner(e);
            var secondary = rule.Methods.Where(method => method.Id is "feature" or "match" or "talk" or "reply").ToArray();
            var primary = rule.Methods.Except(secondary).ToArray();
            int budget = prepared.Length == 0 ? 376 : 350;
            if (secondary.Length > 0) budget -= 39;
            int estimatedHeight = (boss != null && !e.Preparations.Any(item => item.Id == "boss") ? 163 : 0)
                + primary.Sum(method => e.Preparations.Any(item => item.Id == method.Id) ? 65 : 105);
            Transform methods = estimatedHeight > budget ? Ui.Scroll(parent, budget) : parent;
            if (boss != null && !e.Preparations.Any(item => item.Id == "boss")) BuildCompetitionBossCard(methods, e, boss);
            foreach (var method in primary) BuildCompetitionMethod(window, methods, e, method);
            if (secondary.Length == 0) return;
            var extras = Ui.Row(parent, 36, 5);
            Ui.Size(Ui.Label(extras, "还可以", 15, color: Ui.Dim), 58, 36);
            foreach (var method in secondary)
            {
                string blocker = S.CompetitionMethodBlocker(e, method, 0);
                var button = Ui.Size(Ui.Button(extras, method.Name, () => ConfirmBusiness(method.Name,
                    method.Description + "\n确定生效：" + S.CompetitionMethodLevel(e, method, 0),
                    () => { S.PrepareCompetition(e, method.Id, 0); window.Rebuild(); }),
                    15, interactable: blocker == null), 0, 36, 1);
                button.Tip(blocker ?? method.Description);
            }
        }

        private void BuildCompetitionBossCard(Transform parent, CityCompetition e, GameSession.CompetitionBoss boss)
        {
            bool known = S.IsMet(boss.Id);
            var shell = CompetitionCard(parent, "CompetitionBossCard", 158);
            var title = Ui.Row(shell, 27, 6);
            Ui.Size(Ui.Label(title, "找老板谈", 18), 92, 27);
            MarketBadge(title, "人脉", 0, width: 54);
            var row = Ui.Row(shell, 105, 8);
            var person = ReportPanel(row, "CompetitionBossPerson", 105, 1.15f);
            person.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(7, 7, 4, 4);
            string name = known ? S.CityPerson(boss.Id)?.Name ?? "老板" : "还没认识这位老板";
            string work = S.City.HasPlace(boss.PlaceId) ? S.City.GetPlace(boss.PlaceId).Name : S.CompetitionCounterparty(e);
            if (known) PersonSummary(person, boss.Id, name + " · " + boss.Trait, work + " · 下午多在店里", 44);
            else ReportText(person, name + " · " + work, 16, Ui.TextColor, 30);
            int familiarity = known ? S.Relation(boss.Id) : 0;
            bool ready = known && S.CityInviteBlocker(boss.Id) == null;
            var relation = Ui.Row(person, 21, 3);
            var gauge = Ui.Size(Ui.FlatPanel(relation, "BossFamiliarityGauge", NeutralSurface), 90, 11);
            Ui.Panel(gauge.transform, "BossFamiliarityFill", Ui.SelectionSurface).rectTransform
                .Anchor(0, 0, Mathf.Clamp01(familiarity / 100f), 1);
            float invite = GameSession.MinInviteRelation / 100f;
            Ui.Panel(gauge.transform, "BossInvitationThreshold", Ui.Dim).rectTransform.Anchor(invite, 0, invite, 1, -1, 0, -1, 0);
            Ui.Size(Ui.Label(relation, ready ? $"熟悉度 {familiarity} · 够约他了" :
                $"熟悉度 {familiarity} / {GameSession.MinInviteRelation}", 14, color: Ui.Dim), 0, 21, 1);
            bool hobbyKnown = known && S.CityPersonState(boss.Id)?.KnownTopics?.Contains("interest") == true;
            ReportText(person, "爱好：" + (hobbyKnown ? CityLifeCatalog.Activity(boss.Hobby)?.Name ?? "还没摸清" : "还没摸清"),
                14, Ui.Dim, 22);
            var prospect = ReportPanel(row, "CompetitionBossProspect", 105);
            prospect.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(8, 8, 4, 4);
            if (!known)
            {
                Para(prospect, "先去店里当面聊，熟悉后用「邀请活动」约他。", 15, Ui.Dim);
                return;
            }
            var odds = S.CompetitionProspects(e);
            ReportText(prospect, $"他看重 · {odds.Stat} {odds.Value}", 15, Ui.TextColor, 23);
            ReportText(prospect, GameText.Translate(odds.Impression), 14, Ui.Dim, 19);
            CompetitionOddsBar(prospect, odds.Odds);
            ReportText(prospect, CompetitionOutingProspect(odds.Odds), 15, Ui.Dim, 22);
        }

        private void BuildCompetitionMethod(Window window, Transform parent, CityCompetition e, CompetitionMethod method)
        {
            string key = e.Id + ":" + method.Id;
            _competitionLevels.TryGetValue(key, out int level);
            var record = e.Preparations.FirstOrDefault(item => item.Id == method.Id);
            var shell = CompetitionCard(parent, "CompetitionMethod_" + method.Id, record == null ? 100 : 60);
            var head = Ui.Row(shell, 25, 6);
            Ui.Size(Ui.Label(head, method.Name, 17), 0, 25, 1);
            MarketBadge(head, method.Paid ? "花钱" : "自己", 0, width: 54);
            if (record != null)
            {
                ReportText(shell, method.Name + "：" + CityCompetitionRules.GradeName(record.Grade), 15, Ui.Dim, 21);
                return;
            }
            ReportText(shell, method.Description, 15, Ui.Dim, 22);
            var actions = Ui.Row(shell, 32, 6);
            if (method.Levels.Length > 1)
                Ui.Size(Ui.Choice(actions, Enumerable.Range(0, method.Levels.Length).Select(index => S.CompetitionMethodLevel(e, method, index)),
                    level, index => { _competitionLevels[key] = index; window.RequestRebuild(); }), 0, 31, 1);
            else Ui.Size(Ui.Label(actions, "确定生效：" + S.CompetitionMethodLevel(e, method, level), 15), 0, 32, 1);
            string blocker = S.CompetitionMethodBlocker(e, method, level);
            var button = Ui.Size(Ui.Button(actions, method.Paid ? "投入" : "提前安排", () =>
            {
                string detail = method.Description + "\n确定生效：" + S.CompetitionMethodLevel(e, method, level);
                ConfirmBusiness(method.Name, detail, () => { S.PrepareCompetition(e, method.Id, level); window.Rebuild(); });
            }, 15, interactable: blocker == null), 96, 31);
            if (blocker != null) button.Tip(blocker);
        }

        private static RectTransform CompetitionCard(Transform parent, string name, int height)
        {
            var card = Ui.Size(Ui.FlatPanel(parent, name, Ui.FlatWell, Ui.FlatCardEdge), -1, height).rectTransform;
            Ui.VList(card, 3, 8);
            return card;
        }

        private static void CompetitionOddsBar(Transform parent, int[] odds)
        {
            var bar = Ui.Row(parent, 15, 2);
            Color[] fills = { Ui.FlatCardEdge, Ui.ButtonSecondary, Ui.TextColor };
            for (int index = 0; index < odds.Length; index++)
            {
                if (odds[index] == 0) continue;
                Ui.Size(Ui.FlatPanel(bar, "CompetitionOdds", fills[index], fills[index]), 0, 14, odds[index])
                    .Tip(GameText.Translate(CityCompetitionRules.GradeName(index + 1)));
            }
        }

        private void OpenCompetitionOuting(CityActivity activity, CityCompetition topic, Action onClosed)
        {
            var session = S;
            if (!session.CompetitionOutingTopics(activity).Contains(topic) || !_openCompetitionOutings.Add(activity.Id)) return;
            var owner = session.CompetitionOwner(topic);
            var person = session.CityPerson(owner.Id);
            var definition = session.CityActivityService(activity);
            string activityName = GameText.Translate(definition?.Name ?? "活动");
            string title = GameText.Format("{0} · 临走聊两句", activityName);
            bool favorite = InvitationInterest(definition, person, owner.Id) != null || definition?.LogicalId == owner.Hobby;
            int result = 0;
            OpenWindow(title, 880, 470, window =>
            {
                var frame = Ui.FlatPanel(window.Content, "CompetitionOutingConversation", Ui.FlatWell, Ui.FlatCardEdge).rectTransform;
                Ui.VList(frame, 6, 14);
                PersonSummary(frame, owner.Id, GameText.Translate(person?.Name ?? owner.Role),
                    ProfileRoleText(person?.Role ?? owner.Role), 58);
                if (result > 0)
                {
                    Para(frame, GameText.Translate(CompetitionTalkResult(topic)), 21);
                    Para(frame, GameText.Translate(CityCompetitionRules.GradeName(result)), 17, Ui.Good);
                    var done = Ui.Row(window.Content, 44);
                    Ui.Size(Ui.Rect(done, "Space"), 0, 44, 1);
                    Ui.FitButtonWidth(Ui.Button(done, GameText.Translate("继续"), window.Close, 18, Ui.ButtonHot), 44);
                    return;
                }

                Para(frame, GameText.Translate(CompetitionOutingLine(topic.Kind)), 21);
                int startsIn = topic.StartDay - session.Clock.Today.TotalDays;
                int duration = topic.EndDay - topic.StartDay;
                string eventTiming = startsIn == 0 ? GameText.Format("今天开始 · 持续 {0} 天", duration)
                    : GameText.Format("{0} 天后开始 · 持续 {1} 天", startsIn, duration);
                Para(frame, GameText.Format("{0} · {1}", GameText.Translate(session.CityCompetitionTitle(topic)), eventTiming), 16, Ui.Dim);

                var odds = session.CompetitionProspects(topic, activity, favorite);
                var prospect = Ui.FlatPanel(window.Content, "CompetitionTalkOption", Ui.FlatWell, Ui.FlatCardEdge).rectTransform;
                Ui.VList(prospect, 7, 14);
                var stat = Ui.Row(prospect, 38, 8);
                stat.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                var statIcon = odds.Stat == "见识" ? UiIcon.Intelligence : odds.Stat == "魅力" ? UiIcon.Charm : UiIcon.Cash;
                var artwork = Ui.Artwork(stat, statIcon);
                if (artwork != null) Ui.Size(artwork, 32, 32);
                string attribute = statIcon == UiIcon.Cash
                    ? GameText.Format("请客 {0} · 魅力 {1}",
                        GameText.Amount(Money.FromYuan(activity.PlayerTreat ? Math.Max(0, activity.EntryCostCents / 100) : 0)), session.Player.Charm)
                    : GameText.Format("你的{0} {1}", GameText.Translate(odds.Stat), odds.Value);
                Ui.Size(Ui.Label(stat, attribute, 21), 0, 38, 1).fontStyle = FontStyle.Bold;
                DialoguePill(stat, GameText.Translate(odds.Impression), 16, Ui.FlatBand, Ui.Dim);
                CompetitionOddsBar(prospect, odds.Odds);
                Para(prospect, CompetitionOutingProspect(odds.Odds), 16, Ui.Dim);

                var footer = Ui.Row(window.Content, 48, 10);
                Ui.FitButtonWidth(Ui.Button(footer, GameText.Translate("下次再说"), window.Close, 17, Ui.ButtonSecondary), 46);
                Ui.Size(Ui.Rect(footer, "Space"), 0, 46, 1);
                int gain = Math.Min(CityCompetitionRules.OutingFriendshipGain, Npcs.MaxRelation - session.Relation(owner.Id));
                string friend = gain > 0 ? GameText.Format("聊聊近况 · 熟悉度 +{0}", gain) : GameText.Translate("聊聊近况");
                Ui.FitButtonWidth(Ui.Button(footer, friend, () =>
                {
                    session.FinishCompetitionOuting(activity, topic, true);
                    window.Close();
                }, 17), 46);
                Ui.FitButtonWidth(Ui.Button(footer, GameText.Translate(topic.Kind == "rent" ? "谈谈租金" : "商量一下"), () =>
                {
                    result = session.TalkCompetition(activity, topic, favorite);
                    if (result > 0) window.Rebuild();
                }, 18, Ui.ButtonHot), 46);
            }, onClosed: () =>
            {
                _openCompetitionOutings.Remove(activity.Id);
                if (!activity.CompetitionTalkRead) session.FinishCompetitionOuting(activity, topic, false);
                onClosed?.Invoke();
            }, fitContent: true);
        }

        private static string CompetitionOutingProspect(int[] odds)
        {
            int[] order = Enumerable.Range(0, odds.Length).OrderByDescending(index => odds[index]).ToArray();
            string likely = GameText.Translate(CityCompetitionRules.GradeName(order[0] + 1));
            return odds[order[0]] > 50
                ? GameText.Format("估计能{0}。", likely)
                : GameText.Format("可能{0}，也可能{1}。", likely, GameText.Translate(CityCompetitionRules.GradeName(order[1] + 1)));
        }

        private static string CompetitionOutingLine(string kind) => kind switch
        {
            "promotion" => "对了，我们想给这款货做几天促销。",
            "opening" => "新店快开张了，我想给头几天上门的客人一点优惠。",
            "poach" => "我想找你店里那位聊聊，问问有没有换个地方做事的打算。",
            "quota" => "这批货我想早点订，多拿一点。",
            "reviews" => "最近有人问起你的店，我打算跟他们说说我的看法。",
            "terms" => "这款货下次得多订一点，我们才接单。",
            "price" => "这款货的进货价过几天会往上调。",
            "shortage" => "这批货赶不上原先说好的日子，我先跟你打个招呼。",
            "rent" => "对了，跟你说一声，这间铺子的租金过阵子得往上调一点。",
            _ => ""
        };

        private static string CompetitionTalkResult(CityCompetition e) => e.Kind switch
        {
            "promotion" => "行，这回折扣我收一收。",
            "opening" => "行，开业那几天的优惠我少给一些。",
            "poach" => "知道了，这事我先缓一缓。",
            "quota" => "行，我少订一点，给你留些货。",
            "reviews" => "行，往后谁问起你那间店，我也少说两句。",
            "terms" => "行，这回你少订一点，我们也接。",
            "price" => "行，这批货的进价我少涨一点。",
            "shortage" => "好，下一批货到了，我先给你留一些。",
            "rent" => "行，这回租金少涨一点。",
            _ => ""
        };

        public void OpenCityModelExpo()
        {
            if (!S.CityComicExpoOpen) { Toast("请在漫展开放时到会展中心现场选购。"); return; }
            var place = S.CurrentPlace;
            CloseStoreWindows();
            OpenPlaceWindow(place, (w, p) => BuildCarryCatalog(w, p, "expo"), StoreWindowWidth, 960, holds: true, leaveOnClose: false);
        }
    }
}
