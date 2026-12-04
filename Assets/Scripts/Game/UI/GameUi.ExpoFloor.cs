using System;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private RectTransform _expoFloorMap, _expoFloorPlayer, _expoFloorDecision;
        private Text _expoFloorClock, _expoFloorVitals, _expoFloorCountdown, _expoDecisionCountdown, _expoWalkEstimate;
        private BrandExhibit _expoHudExhibit;
        private long _expoHudMinute;
        private float _expoHudVitalsAt;
        private string _expoFloorDecisionZone;
        private bool _expoFloorPaused;
        private readonly string[] _expoDispatchZones = { "booth", "stage", "talk", "rival" };

        private bool ExpoFloorInFront => ExpoHudOpen && (_expoFloorMap != null || _ctrl.ExpoHallOverview) && !MainMenuOpen
            && !_windows.Any(window => !window.Closed && window != _quarterlyExpoWindow);
        public bool ExpoFloorInputAvailable => ExpoFloorInFront && !_expoFloorPaused;

        internal void ToggleExpoFloorPause()
        {
            if (!ExpoFloorInFront || !S.BrandExpoExclusive || S.ExpoDayClosed) return;
            _expoFloorPaused = !_expoFloorPaused;
            _quarterlyExpoWindow.RequestRebuild();
        }

        public void OpenQuarterlyExpo(string id = null)
        {
            if (S.CurrentPlace?.Id != "life_expo" || !S.CityExpoOpen(false))
            { Toast("请在展期亲自前往云帆会展中心。"); return; }
            if (id != null && !S.SelectExpoBrand(id)) { Toast("这届展会当前不在展期内。"); return; }
            var selected = S.ExpoAtVenue;
            if (selected is { Attending: true, FlowVersion: 0 }) { OpenExpoClassicHud(id); return; }
            if (selected?.Finished == true && !S.BrandExpoExclusive) { OpenExpoSettlement(selected.Id); return; }
            if (ExpoHudOpen) { _quarterlyExpoWindow.Rebuild(); return; }
            S.PrepareExpoFloor();
            _quarterlyExpoWindow = OpenWindow("云帆会展中心", 0, 0, BuildExpoFloorHud,
                holds: false, closable: false, onClosed: () =>
                {
                    _expoFloorMap = _expoFloorPlayer = _expoFloorDecision = null;
                    _expoFloorClock = _expoFloorVitals = _expoFloorCountdown = _expoDecisionCountdown = null;
                    _expoHudExhibit = null;
                    _expoWalkEstimate = null;
                    _ctrl.SetExpoHallOverview(false);
                    _expoFloorPaused = false;
                }, scrollContent: false, showTitleBar: false, fullScreen: true, animateOpen: false);
            _quarterlyExpoWindow.LiveConversation = true;
            _quarterlyExpoWindow.LiveInterval = .15f;
            _quarterlyExpoWindow.LiveKey = ExpoFloorStamp;
            _quarterlyExpoWindow.LiveStamp = ExpoFloorStamp();
        }

        private string ExpoFloorStamp()
        {
            var e = S.ExpoAtVenue;
            if (_ctrl.ExpoHallOverview) return "panorama";
            if (e == null) return "public";
            bool canAct = e.Attending && e.Decision < GameSession.ExpoRoundCount(e) && S.ExpoActionBlocker(e.Id) == null;
            long start = e.Attending ? S.ExpoMomentStart(e) : -1;
            bool alert = start >= 0 && S.Clock.Now.TotalMinutes >= start - QuarterlyExpoRules.StageReminder;
            return $"{e.Id}:{e.Decision}:{e.Attending}:{e.Finished}:{e.Missed}:{e.Dispatches.Length}:{S.Clock.Today.TotalDays}:{S.ExpoDayClosed}"
                + $":{canAct}:{alert}:{S.ExpoMomentIsOpen(e)}:{e.KolIds.Count(S.ExpoPersonArrived)}:{S.ExpoAutoplay}:{(e.Attending ? "" : S.ExpoStartBlocker(e.Id))}";
        }

        private void BuildExpoFloorHud(Window w)
        {
            w.Root.name = "ExpoSceneHud";
            var dim = w.Root.GetComponent<Image>();
            dim.color = Color.clear;
            dim.raycastTarget = false;
            var e = S.ExpoAtVenue;
            w.Closable = !S.BrandExpoExclusive;
            _expoFloorDecision = null;
            _expoFloorDecisionZone = null;
            _expoFloorCountdown = _expoDecisionCountdown = _expoWalkEstimate = null;
            _expoHudExhibit = e;
            _expoHudMinute = -1;
            _expoHudVitalsAt = 0;

            if (_ctrl.ExpoHallOverview)
            {
                _expoFloorMap = _expoFloorPlayer = null;
                var back=Ui.Button(w.Content,"返回",()=>{_ctrl.SetExpoHallOverview(false); w.RequestRebuild();},18);
                back.GetComponent<RectTransform>().Anchor(0,1,0,1,22,-60,-142,22);
                return;
            }
            var header = ExpoHudCard(w.Content, "ExpoProgress", 460, 131, false, 24);
            string heading = "季度品牌展会 · " + S.BrandExpoTheme(S.Clock.Today.TotalDays);
            if (e?.Attending == true && !S.ExpoDayClosed)
            {
                var top = Ui.Row(header, 30, 8);
                Ui.Size(Ui.Label(top, heading, 20), 0, 30, 1);
                Ui.Size(Ui.Button(top, _expoFloorPaused ? "继续" : "暂停", ToggleExpoFloorPause, 16), 76, 30)
                    .Tip("空格 · 暂停或继续展会计时").name = "ExpoFloorPause";
            }
            else ReportText(header, heading, 20);
            _expoFloorClock = ReportText(header, "", 17);
            if (e?.Attending == true)
            {
                int count = GameSession.ExpoRoundCount(e);
                var dots = Ui.Row(header, 16, 4);
                for (int i = 0; i < count; i++)
                {
                    Color fill = i < e.Decision ? Ui.Good : i == e.Decision ? Ui.ButtonHot : Ui.Edge;
                    Ui.Size(Ui.FlatPanel(dots, "ExpoRound_" + i, fill), 13, 13);
                }
                ReportText(header, $"决策 {e.Decision}/{count}  ·  热度 {e.Heat}  ·  信任 {e.Trust}", 16, Ui.Dim, 22);
            }
            else ReportText(header, "点地面或小地图走动 · WASD / 方向键", 16, Ui.Dim);

            var vital = Ui.FlatPanel(w.Content, "ExpoVital", Ui.FlatWindow, Ui.FlatCardEdge).rectTransform
                .Anchor(0, 0, 0, 0, 22, 22, -290, -102);
            Ui.VList(vital, 3, 10);
            _expoFloorVitals = ReportText(vital, "", 17);
            ReportText(vital, "休息区恢复体力 · WASD / 方向键", 15, Ui.Dim, 21);
            BuildExpoFloorMap(w, e);
            int salesHeight = e == null ? 165 : !e.Attending ? 345
                : 425 + Math.Max(0, e.Products.Length - 1) * 29 + (S.ExpoJointBrandCount(e.Day) > 1 ? 42 : 0);
            var right = ExpoHudCard(w.Content, "ExpoLiveSales", 365, salesHeight, true, 245);
            if (e == null)
            {
                ReportText(right, "参观展会", 22);
                Para(right, "本届尚未报名。下一届可在「品牌 → 展会」筹备。", 16, Ui.Dim);
                Ui.Size(Ui.Button(right, "离开展馆", () => { w.Close(); _ctrl.LeaveCurrentPlace(); }, 17), -1, 38);
                return;
            }
            BuildExpoBrandPicker(right, w, e);
            if (!e.Attending)
            {
                ReportText(right, GameSession.ExpoBoothName(e.Booth) + " · 现场报到", 20);
                ReportText(right, $"代言人到场 {e.KolIds.Count(S.ExpoPersonArrived)} / {e.KolIds.Length}", 17);
                string blocker = S.ExpoStartBlocker(e.Id, GameText.Render);
                if (blocker != null) Para(right, blocker, 16, Ui.Dim);
                Ui.Size(Ui.Button(right, "前往接待区", () => _ctrl.FocusExpo("reception"), 17), -1, 37);
                int brands = S.ExpoJointBrandCount(e.Day);
                Ui.Size(Ui.Button(right, brands > 1 ? $"联合报到 · {brands} 个品牌" : "领取展牌并开始参展", () =>
                {
                    var attendance = Money.FromYuan(e.KolDayQuotes.Sum() * QuarterlyExpoRules.Days);
                    string terms = $"连续四天，每天 3 个环节。本站台代言人四天费用约 {attendance}，按天结算。";
                    if (brands > 1) terms += $"本届 {brands} 个品牌一起报到，库存、站台费和结果各自结算。";
                    ConfirmBusiness("确认报到", terms, () => { if (S.StartQuarterlyExpo(e.Id)) w.Rebuild(); });
                }, 17, Ui.ButtonHot, blocker == null), -1, 40).name = "ExpoOnsiteStart";
                int wait = e.Day == S.Clock.Today.TotalDays ? Math.Min(10, QuarterlyExpoRules.CheckInCloses - S.Clock.MinuteOfDay) : 0;
                if (wait > 0)
                    Ui.Size(Ui.Button(right, $"等候 {wait} 分钟", () => { S.AdvanceClock(wait); w.Rebuild(); }, 16), -1, 37);
                Ui.Size(Ui.Button(right, "离开展馆", () => { w.Close(); _ctrl.LeaveCurrentPlace(); }, 16), -1, 37);
                return;
            }

            ReportText(right, $"展品 · 已售 {e.Products.Sum(p => p.Sold)} / {e.Products.Sum(p => p.Reserved)}", 20);
            foreach (var product in e.Products)
            {
                var row = Ui.Row(right, 25, 6);
                Ui.Size(Ui.Label(row, S.BrandProductName(product.ProductId), 15), 0, 25, 1);
                ReportCell(row, $"{product.Sold}/{product.Reserved}", 77, Ui.Dim);
            }
            ReportText(right, "现场营收  " + Money.FromCents(e.RevenueCents), 17, Ui.Good, 26);
            int orderLine = GameSession.ExpoOrderLine(e);
            ReportText(right, $"评分 {e.Score}  /  采购订单线 {orderLine}", 16, e.Score >= orderLine ? Ui.Good : Ui.Dim);
            ExpoProgressBar(right, e.Score / (double)GameSession.ExpoScoreMaximum(e), Ui.Good,
                orderLine / (double)GameSession.ExpoScoreMaximum(e));
            var actions = Ui.Row(right, 36);
            Ui.Size(Ui.Button(actions, "派遣代言人", () => OpenExpoDispatch(w, e.Id), 16, interactable: !S.ExpoDayClosed), 0, 36, 1);
            Ui.Size(Ui.Button(actions, "保存进度", OpenSaveMenu, 16), 0, 36, 1);
            Ui.Size(Ui.Choice(right, new[] { "手动应对", "稳健托管", "冲量托管", "观望托管" }, (int)S.ExpoAutoplay,
                option => { S.SetExpoApproach((ExpoApproach)option); w.RequestRebuild(); }), -1, 38)
                .Tip("托管会在时限结束时处理空缺环节。到场后仍可亲自决策。").name = "ExpoAutoChoice";
            if (S.ExpoDayClosed)
                Ui.Size(Ui.Button(right, "休息到次日 09:00", () => { S.ContinueExpoTomorrow(); w.Rebuild(); }, 17, Ui.ButtonHot), -1, 40);
            else
            {
                long scheduled = S.ExpoMomentStart(e);
                string zone = e.Decision < GameSession.ExpoRoundCount(e) ? GameSession.ExpoRoundZone(e) : null;
                _expoFloorCountdown = ReportText(right, "", 15, Ui.Dim, 29);
                if (zone != null && scheduled >= 0 && scheduled / 1440 == S.Clock.Today.TotalDays)
                {
                    var next = Ui.Row(right, 38, 5);
                    Ui.Size(Ui.Button(next, "前往" + QuarterlyExpoRules.ZoneName(zone), () => _ctrl.FocusExpo(zone), 16), 0, 38, 1);
                    bool hasStarted = S.Clock.Now.TotalMinutes >= scheduled;
                    Ui.Size(Ui.Button(next, hasStarted ? "等托管处理" : "等候至环节", () => { S.WaitForExpoMoment(); w.Rebuild(); }, 16,
                        interactable: !hasStarted || S.ExpoAutoplay != ExpoApproach.Manual), 0, 38, 1);
                    if (S.ExpoActionBlocker(e.Id) == null)
                        BuildExpoFloorDecision(w, e, zone);
                    else
                        _expoWalkEstimate = ReportText(right, "", 15, Ui.Dim, 22);
                }
                else Ui.Size(Ui.Button(right, "等到闭展", () => { S.WaitForExpoMoment(); w.Rebuild(); }, 16), -1, 37);
            }
            if (!string.IsNullOrWhiteSpace(e.LastFeedback))
                Para(right, LocalizedExpoFeedback(e.LastFeedback), 15, Ui.Dim);
            UpdateExpoFloorOverlay();
        }

        private static RectTransform ExpoHudCard(Transform parent, string name, int width, int height, bool right, int top)
        {
            var card = Ui.FlatPanel(parent, name, Ui.FlatWindow, Ui.FlatCardEdge).rectTransform;
            if (right) card.Anchor(1, 1, 1, 1, -width - 22, -top - height, 22, top);
            else card.Anchor(0, 1, 0, 1, 22, -top - height, -22 - width, top);
            Ui.VList(card, 4, 10);
            return card;
        }

        private void BuildExpoFloorMap(Window w, BrandExhibit e)
        {
            var frame = ExpoHudCard(w.Content, "ExpoMiniMap", 365, 209, true, 24);
            ReportText(frame, "展厅地图", 17, height: 24);
            var panorama=Ui.Button(w.Content,"总览",()=>{_ctrl.SetExpoHallOverview(true); w.RequestRebuild();},15);
            panorama.GetComponent<RectTransform>().Anchor(1,1,1,1,-106,-58,32,30);
            _expoFloorMap = Ui.Size(Ui.FlatPanel(frame, "ExpoMapFloor", Ui.FlatBand, Ui.FlatCardEdge), -1, 159).rectTransform;
            string active = null;
            if (e?.Attending == true && e.Decision < GameSession.ExpoRoundCount(e))
            {
                string nextZone = GameSession.ExpoRoundZone(e);
                long toStart = S.ExpoMomentStart(e) - S.Clock.Now.TotalMinutes;
                if (S.ExpoMomentIsOpen(e) || nextZone == "stage" && toStart is > 0 and <= QuarterlyExpoRules.StageReminder)
                    active = nextZone;
            }
            foreach (var zone in QuarterlyExpoRules.Zones)
            {
                if (zone.Id == "gate") continue;
                string label = zone.Id == "reception" ? "入口 / 接待" : zone.Name;
                var button = Ui.Button(_expoFloorMap, label, () => _ctrl.FocusExpo(zone.Id), 15,
                    Ui.SelectedButton(zone.Id == active));
                Vector2 p = ExpoMapPoint(zone.X, zone.Z);
                button.GetComponent<RectTransform>().Anchor(p.x, p.y, p.x, p.y, -43, -12, -43, -12);
                var caption = button.GetComponentInChildren<Text>();
                caption.rectTransform.Anchor(0, 0, 1, 1, 2, 0, 2, 0);
                caption.horizontalOverflow = HorizontalWrapMode.Overflow;
                if (zone.Id == active)
                {
                    var art = button.image;
                    UiFx.Loop(art, time => art.color = Color.Lerp(Ui.SelectionSurface, Ui.PendingSurface, (Mathf.Sin(time * 3) + 1) * .5f));
                }
                if (e != null)
                {
                    int n = e.Attending ? e.KolIds.Count(id => S.ExpoPersonArrived(id) && S.ExpoKolZone(e, id) == zone.Id) : 0;
                    if (n > 0)
                    {
                        var badge = Ui.Label(button.transform, n.ToString(), 13, TextAnchor.MiddleCenter, Ui.Good);
                        badge.rectTransform.Anchor(1, .5f, 1, .5f, -16, -11, 1, -11);
                        caption.rectTransform.Anchor(0, 0, 1, 1, 2, 0, 16, 0);
                        button.Tip($"{zone.Name} · {n} 位代言人");
                    }
                }
            }
            var marker = Ui.Label(_expoFloorMap, "●", 19, TextAnchor.MiddleCenter, Ui.Good);
            _expoFloorPlayer = marker.rectTransform;
        }

        private static Vector2 ExpoMapPoint(double x, double z) => new(.06f + .88f * ((float)x + 42) / 84,
            .10f + .80f * (float)z / 40);

        private static void ExpoProgressBar(Transform parent, double fraction, Color ink, double? target = null)
        {
            var track = Ui.Size(Ui.FlatPanel(parent, "ExpoProgressBar", Ui.FlatWell), -1, 8);
            Ui.Panel(track.transform, "Fill", ink).rectTransform.Anchor(0, 0, Mathf.Clamp01((float)fraction), 1);
            if (target is double mark)
            {
                float at = Mathf.Clamp01((float)mark);
                Ui.Panel(track.transform, "OrderThreshold", Ui.ButtonHot).rectTransform.Anchor(at, 0, at, 1, -1, -2, -1, -2);
            }
        }

        private void BuildExpoFloorDecision(Window w, BrandExhibit e, string zone)
        {
            _expoFloorDecision = Ui.FlatPanel(w.Content, "ExpoFloorDecision", Ui.FlatWindow, Ui.FlatCardEdge).rectTransform;
            _expoFloorDecisionZone = zone;
            Ui.VList(_expoFloorDecision, 4, 12);
            var moment = S.CurrentExpoMoment(e.Id);
            if (moment == null) return;
            ReportText(_expoFloorDecision, GameText.Translate(moment.Title), 21);
            _expoDecisionCountdown = ReportText(_expoFloorDecision, "", 15, Ui.Dim, 23);
            Para(_expoFloorDecision, GameText.Render(moment.Prompt, moment.PromptCopy), 17);
            string product = S.ExpoRoundProductName(e);
            if (!string.IsNullOrWhiteSpace(product)) ReportText(_expoFloorDecision, "涉及展品 · " + product, 15, Ui.Dim);
            for (int i = 0; i < moment.Options.Length; i++)
            {
                int choice = i;
                Ui.Size(Ui.Button(_expoFloorDecision, GameText.Translate(moment.Options[i]), () => PerformExpoChoice(e.Id, choice, w), 17),
                    -1, 39).name = "ExpoChoice_" + i;
            }
        }

        private void UpdateExpoFloorOverlay()
        {
            if (_expoFloorMap == null || !ExpoHudOpen) return;
            var (x, z) = S.ExpoFloorPosition;
            Vector2 p = ExpoMapPoint(x, z);
            _expoFloorPlayer.Anchor(p.x, p.y, p.x, p.y, -8, -9, -8, -9);
            long now = S.Clock.Now.TotalMinutes;
            if (now != _expoHudMinute)
            {
                _expoHudMinute = now;
                UpdateExpoFloorTime(now);
            }
            if (_expoFloorVitals != null && Time.unscaledTime >= _expoHudVitalsAt)
            {
                _expoHudVitalsAt = Time.unscaledTime + .1f;
                _expoFloorVitals.text = $"体力 {S.Player.Energy:0}  ·  健康 {S.Player.Health:0}";
            }
            if (_expoFloorDecision != null)
            {
                var at = _ctrl.ExpoZoneViewport(_expoFloorDecisionZone) ?? new Vector2(.48f, .4f);
                float side = _expoFloorDecisionZone == "stage" ? -.14f : 0;
                float px = Mathf.Clamp(at.x + side, .24f, .64f), py = Mathf.Clamp(at.y, .18f, .67f);
                _expoFloorDecision.Anchor(px, py, px, py, -285, 16, -285, -313);
            }
        }

        private void UpdateExpoFloorTime(long now)
        {
            var e = _expoHudExhibit;
            string time = $"{S.Clock.Now.Hour:00}:{S.Clock.Now.Minute:00}";
            if (_expoFloorClock != null)
                _expoFloorClock.text = e == null ? time
                    : $"第 {Math.Clamp(S.Clock.Today.TotalDays - e.Day + 1, 1, QuarterlyExpoRules.Days)} / {QuarterlyExpoRules.Days} 天  ·  {time}";
            if (e != null)
            {
                long start = S.ExpoMomentStart(e);
                string zone = start < 0 ? "" : QuarterlyExpoRules.ZoneName(GameSession.ExpoRoundZone(e));
                long remaining = Math.Max(0, start + QuarterlyExpoRules.ResponseMinutes - now);
                if (_expoFloorCountdown != null)
                    _expoFloorCountdown.text = start < 0 || start / 1440 != S.Clock.Today.TotalDays ? "今天的决策已结束"
                        : now >= start ? (_expoFloorDecision != null ? $"{zone} · 剩余 {remaining} 分钟" : $"请在 {remaining} 分钟内到达{zone}")
                        : $"{start % 1440 / 60:00}:{start % 60:00} · {zone}"
                            + (zone == "舞台" && start - now <= QuarterlyExpoRules.StageReminder ? " · 即将开始" : "");
                if (_expoDecisionCountdown != null) _expoDecisionCountdown.text = $"{zone}  ·  剩余 {remaining} 分钟";
                if (_expoWalkEstimate != null)
                {
                    int? eta = _ctrl.EstimateExpoWalkMinutes(GameSession.ExpoRoundZone(e));
                    bool tight = eta >= remaining;
                    _expoWalkEstimate.text = eta > 0 ? $"步行约 {eta} 分钟" + (tight ? "，可能赶不上" : "")
                        : eta == 0 ? "已到活动区域" : "";
                    _expoWalkEstimate.color = tight ? Ui.Warn : Ui.Dim;
                }
            }
            if (!S.BrandExpoExclusive && S.ExpoAtVenue is { Finished: true } completed)
                OpenExpoSettlement(completed.Id);
        }

        private void OpenExpoDispatch(Window parent, string exhibitId)
        {
            int talent = 0, area = 0, item = 0;
            OpenWindow("派遣站台代言人", 680, 405, w =>
            {
                var e = S.BrandBusiness.Exhibits.FirstOrDefault(exhibit => exhibit.Id == exhibitId);
                if (e == null || e.Products.Length == 0 || e.KolIds.Length == 0) return;
                ReportText(w.Content, "选择代言人、区域和主推展品", 19);
                Ui.Size(Ui.Choice(w.Content, e.KolIds.Select(id => (S.CityPerson(id)?.Name ?? id)
                        + (e.Dispatches.Any(d => d.Day == S.Clock.Today.TotalDays && d.PersonId == id) ? " · 已安排" : "")),
                    talent, index => { talent = index; w.RequestRebuild(); }), -1, 40);
                Ui.Size(Ui.Choice(w.Content, _expoDispatchZones.Select(QuarterlyExpoRules.ZoneName), area,
                    index => { area = index; w.RequestRebuild(); }), -1, 40);
                Ui.Size(Ui.Choice(w.Content, e.Products.Select(p => S.BrandProductName(p.ProductId)), item,
                    index => { item = index; w.RequestRebuild(); }), -1, 40);
                string person = e.KolIds[talent], zone = _expoDispatchZones[area], product = e.Products[item].ProductId;
                string blocker = S.ExpoDispatchBlocker(exhibitId, person, zone, product);
                if (blocker != null) ReportText(w.Content, blocker, 16, Ui.Dim);
                else ReportText(w.Content, "本日安排会持续到闭展。多人集中在同一区域时，额外效果递减。", 16, Ui.Dim);
                Ui.Size(Ui.Button(w.Content, "确认派遣", () =>
                {
                    if (!S.DispatchExpoKol(exhibitId, person, zone, product)) return;
                    w.Close(); parent.RequestRebuild();
                }, 17, Ui.ButtonHot, blocker == null), -1, 43);
            });
        }
    }
}
