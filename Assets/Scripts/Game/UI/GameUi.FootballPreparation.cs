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
        private const int FootballTacticsHeight = 488;

        private void OpenFootballPreparation(bool league = false, VenueSponsorship community = null,
            FootballClub rival = null, bool clubHome = false)
        {
            var setup = S.PrepareFootball(league, community, rival, clubHome);
            var lineup = setup.Starters.ToArray();
            var formation = setup.Formation;
            int position = 2;
            string candidate = null;
            var underneath = _windows.Where(window => window.Root.gameObject.activeSelf).ToArray();
            foreach (var window in underneath) window.Root.gameObject.SetActive(false);
            var preparation = OpenWindow("赛前阵容", 1350, 714, w =>
            {
                var opponent = GameText.Translate(setup.Rival?.Name ?? "橙队");
                var team = setup.TeamName == S.MyFootballClub?.Name ? setup.TeamName : GameText.Translate(setup.TeamName ?? "青队");
                var matchup = Ui.Row(w.Content, 44, 14);
                var home = Ui.Size(Ui.Row(matchup, 44, 8), 0, 44, 1);
                home.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleRight;
                if ((clubHome || league) && S.MyFootballClub != null) LeagueBadge(home, S.MyFootballClub.Crest, 40);
                Ui.Size(Ui.Label(home, team, 23, TextAnchor.MiddleRight), -1, 44).fontStyle = FontStyle.Bold;
                Ui.Size(Ui.Label(matchup, "VS", 17, TextAnchor.MiddleCenter, Ui.Accent), 32, 44);
                var away = Ui.Size(Ui.Row(matchup, 44, 8), 0, 44, 1);
                if (setup.Rival != null) LeagueBadge(away, setup.Rival.Crest, 40);
                Ui.Size(Ui.Label(away, opponent, 23), -1, 44).fontStyle = FontStyle.Bold;
                BuildFootballTactics(w.Content, lineup, setup.Candidates, formation, position, true, candidate,
                    value => { formation = value; w.Rebuild(); },
                    slot => { position = slot; candidate = null; w.Rebuild(); },
                    id => { candidate = id; w.Rebuild(); },
                    id => { GameSession.PlaceFootballStarter(lineup, position, id); candidate = null; w.Rebuild(); });
                var blocker = S.FootballSelectionBlocker(setup, lineup, false);
                if (clubHome && S.MyFootballClub?.Booking is ClubHomeMatch booking)
                {
                    int fees = S.FootballVenueRent(booking.Venue)
                        + lineup.Count(id => !string.IsNullOrEmpty(id) && id != GameSession.FiveAsidePlayerId) * GameSession.FootballAppearanceYuan;
                    Line(w.Content, GameText.Format("球场摊位 {0} 件 · 本场固定支出 {1}", booking.StallStock.Sum(),
                        GameText.Amount(Money.FromYuan(fees))), 17, Ui.Dim);
                }
                var actions = Ui.Row(w.Content, 46, 10);
                var delegated = S.FootballSelectionBlocker(setup, lineup, true);
                var hint = candidate != null ? "请先确认换人" : blocker ?? delegated;
                Ui.Size(Ui.Label(actions, GameText.Translate(hint ?? ""), 16,
                    color: blocker != null && delegated != null ? Ui.Warn : Ui.Dim), 0, 44, 1);
                Ui.Size(Ui.Button(actions, GameText.Translate("委托比赛"),
                    () => _ctrl.StartPreparedFiveAside(setup, lineup, formation, true), 18, Ui.ButtonBg, candidate == null && delegated == null), 155, 44)
                    .Tip(() => GameText.Translate(candidate != null ? hint : delegated ?? "由首发阵容出战"));
                Ui.Size(Ui.Button(actions, GameText.Translate("亲自比赛"),
                    () => _ctrl.StartPreparedFiveAside(setup, lineup, formation, false), 19, Ui.ButtonHot, candidate == null && blocker == null), 155, 44)
                    .Tip(() => GameText.Translate(candidate != null ? hint : blocker ?? "上场控制首发球员"));
            }, scrollContent: false, onClosed: () =>
            {
                foreach (var window in underneath)
                    if (!window.Closed) window.Root.gameObject.SetActive(true);
            });
            ((RectTransform)preparation.Root.Find("Panel")).anchoredPosition = Vector2.zero;
        }

        private void BuildFootballTactics(Transform parent, string[] lineup, string[] candidates, FootballFormation formation,
            int selected, bool allowPlayer, string candidate, Action<FootballFormation> selectFormation, Action<int> selectSlot,
            Action<string> previewPlayer, Action<string> confirmPlayer)
        {
            var columns = Ui.Row(parent, FootballTacticsHeight, 12);
            var tactics = Ui.Size(Ui.Rect(columns, "阵型"), 0, FootballTacticsHeight, 1);
            Ui.VList(tactics, 8, 0);
            var formations = Ui.Row(tactics, 40, 6);
            foreach (var entry in FootballFormations.All)
                Ui.Size(Ui.Button(formations, FootballFormations.Title(entry), () => selectFormation(entry), 18,
                    Ui.SelectedButton(formation == entry)), 0, 40, 1);
            var field = Ui.Size(Ui.FlatPanel(tactics, "阵型球场", Ui.FlatWell).rectTransform, -1, FootballTacticsHeight - 48);
            SportLeagueDecoration.Add(field, SportLeagueDecoration.Part.TacticsPitch, true);
            for (int i = 0; i < lineup.Length; i++)
            {
                int slot = i;
                var spot = FootballFormations.Position(formation, i);
                AddFootballPitchPlayer(field, lineup[i], GameText.Translate(FootballFormations.Role(formation, i)), i == selected,
                    .5f + spot.Y / 29f, .137f + (spot.X + 28.05f) / 36, () => selectSlot(slot));
            }

            string role = FootballFormations.Role(formation, selected);
            string current = lineup[selected];
            var starters = lineup.Where(id => !string.IsNullOrEmpty(id)).ToArray();
            var substitutes = (allowPlayer ? candidates.Prepend(GameSession.FiveAsidePlayerId) : candidates).Except(starters).ToArray();

            var profile = Ui.Size(Ui.FlatPanel(columns, "球员能力", Ui.FlatCard).rectTransform, 288, FootballTacticsHeight, 0);
            Ui.VList(profile, 6, 10);
            BuildFootballComparison(profile, role, current, candidate, starters.Contains(candidate), previewPlayer, confirmPlayer);

            var roster = Ui.Size(Ui.FlatPanel(columns, "换人", Ui.FlatWell).rectTransform, 208, FootballTacticsHeight, 0);
            Ui.VList(roster, 2, 8);
            var headings = Ui.Row(roster, 24, 4);
            Ui.Size(Ui.Label(headings, GameText.Translate("首发"), 17), 0, 24, 1).fontStyle = FontStyle.Bold;
            Ui.Size(Ui.Label(headings, GameText.Translate("位置适配"), 15, TextAnchor.MiddleRight, Ui.Dim), 74, 24);
            AddFootballRosterRows(roster, starters, role, current, candidate, previewPlayer);
            Ui.Size(Line(roster, GameText.Translate("替补"), 17), -1, 24).fontStyle = FontStyle.Bold;
            var bench = substitutes.Length > 6 ? Ui.Scroll(roster, 222) : roster;
            AddFootballRosterRows(bench, substitutes, role, current, candidate, previewPlayer);
        }

        private void AddFootballPitchPlayer(Transform field, string id, string role, bool active, float x, float y, Action select)
        {
            var token = Ui.Rect(field, "FootballPitchPlayer").Anchor(x, y, x, y, -73, -37, -73, -37);
            var portrait = Ui.Rect(token, "头像").Anchor(.5f, 1, .5f, 1, -27, -54, -27, 0);
            FootballPortrait(portrait, id, active);
            var position = Ui.FlatPanel(token, "位置", Ui.FlatCard).rectTransform;
            var job = Ui.Label(position, role, 15, TextAnchor.MiddleCenter);
            position.Anchor(.5f, 1, .5f, 1, 25, -28, -25 - Mathf.Max(40, job.preferredWidth + 10), 4);
            job.rectTransform.Fill(1);
            var strip = Ui.FlatPanel(token, "姓名", Ui.SelectedButton(active), active ? Ui.SelectionEdge : Ui.FlatWellEdge);
            string name = string.IsNullOrEmpty(id) ? GameText.Translate("空位")
                : id == GameSession.FiveAsidePlayerId ? S.Identity.Name : FootballPlayerLabel(id);
            var label = Ui.Label(strip.transform, name, 17, TextAnchor.MiddleCenter);
            label.supportRichText = false;
            label.fontStyle = FontStyle.Bold;
            float halfWidth = Mathf.Clamp((label.preferredWidth + 14) / 2, 49, 112);
            strip.rectTransform.Anchor(.5f, 0, .5f, 0, -halfWidth, 0, -halfWidth, -27);
            label.rectTransform.Fill();
            var button = token.gameObject.AddComponent<Button>();
            button.targetGraphic = strip;
            Ui.SteadyButtonFeedback(button);
            button.onClick.AddListener(() => select());
        }

        private void FootballPortrait(RectTransform parent, string id, bool selected = false)
        {
            var ring = Ui.Panel(parent, "FootballPortraitRing", selected ? Ui.ButtonHot : Ui.FlatWellEdge);
            ring.rectTransform.Fill();
            ring.sprite = CircleSprite();
            ring.type = Image.Type.Simple;
            var mask = Ui.Rect(ring.transform, "FootballPortraitMask").Fill(2).gameObject.AddComponent<Image>();
            mask.sprite = ring.sprite;
            mask.color = Ui.PanelBg2;
            mask.raycastTarget = false;
            mask.gameObject.AddComponent<Mask>();
            var face = Ui.Rect(mask.transform, "FootballPortrait").Fill().gameObject.AddComponent<RawImage>();
            face.raycastTarget = false;
            if (id == GameSession.FiveAsidePlayerId)
            {
                face.texture = MyPortraitTexture();
                face.uvRect = new Rect(.05f, .36f, .90f, .71f * .90f);
            }
            else if (!string.IsNullOrEmpty(id))
            {
                face.texture = PortraitForPerson(id);
                CropPortraitToSquare(face);
            }
            if (face.texture != null) return;
            face.enabled = false;
            if (string.IsNullOrEmpty(id))
                Ui.Label(mask.transform, "+", 23, TextAnchor.MiddleCenter, Ui.Dim).rectTransform.Fill();
            else
                Ui.Artwork(mask.transform, UiIcon.Profile).rectTransform.Fill(5);
        }

        private void AddFootballRosterRows(Transform list, string[] players, string role, string current, string candidate, Action<string> previewPlayer)
        {
            foreach (string id in players)
            {
                var player = FootballPlayerProfile.For(id);
                var row = Ui.Size(Ui.Button(list, "", () => previewPlayer(id == current || id == candidate ? null : id), 17,
                    Ui.SelectedButton(id == (candidate ?? current))), -1, 34);
                FootballPortrait(Ui.Rect(row.transform, "头像").Anchor(0, .5f, 0, .5f, 6, -13, -32, -13), id);
                var name = Ui.Label(row.transform, id == GameSession.FiveAsidePlayerId ? S.Identity.Name : FootballPlayerLabel(id), 17);
                name.supportRichText = false;
                name.rectTransform.Anchor(0, 0, 1, 1, 38, 1, 38, 1);
                FitFootballName(name, 17);
                Ui.Label(row.transform, player.Fit(role).ToString(), 17, TextAnchor.MiddleRight)
                    .rectTransform.Anchor(1, 0, 1, 1, -38, 1, 10, 1);
                row.Tip(() => FootballAbilitySummary(player));
            }
        }

        private void BuildFootballComparison(Transform panel, string role, string current, string candidate, bool alreadyStarting,
            Action<string> previewPlayer, Action<string> confirmPlayer)
        {
            string id = candidate ?? current;
            string roleName = GameText.Translate(role);
            if (string.IsNullOrEmpty(id))
            {
                Line(panel, roleName, 21).fontStyle = FontStyle.Bold;
                Line(panel, GameText.Translate("选择一位球员填入这个位置"), 17, Ui.Dim);
                return;
            }
            var header = Ui.Row(panel, 66, 10);
            FootballPortrait(Ui.Size(Ui.Rect(header, "头像"), 62, 62), id);
            var identity = Ui.Size(Ui.Rect(header, "球员资料"), 0, 59, 1);
            Ui.VList(identity, 1, 0);
            var name = Line(identity, FootballPlayerLabel(id), 23, Ui.TextColor);
            name.supportRichText = false;
            name.fontStyle = FontStyle.Bold;
            FitFootballName(name, 23);
            Line(identity, GameText.Format("所选位置 · {0}", roleName), 16, Ui.Dim);

            var focus = FootballPlayerProfile.For(id);
            FootballPlayerProfile? baseline = candidate != null && !string.IsNullOrEmpty(current) ? FootballPlayerProfile.For(current) : null;
            FootballAbilityRadar.Add(panel, focus, baseline);
            var comparison = Ui.Row(panel, 24, 6);
            if (baseline.HasValue)
            {
                Ui.Size(Ui.Label(comparison, GameText.Translate("候选球员"), 15, TextAnchor.MiddleCenter, FootballAbilityRadar.PlayerInk), 0, 24, 1);
                Ui.Size(Ui.Label(comparison, GameText.Translate("当前首发"), 15, TextAnchor.MiddleCenter, FootballAbilityRadar.ComparisonInk), 0, 24, 1);
            }
            else Line(comparison, GameText.Translate("六项统一评分 0—100"), 15, Ui.Dim);

            var facts = Ui.Row(panel, 70, 8);
            string Metric(int value, int? before) => before.HasValue ? $"{before.Value} → {value}" : value.ToString();
            MyFact(facts, "位置适配", Metric(focus.Fit(role), baseline?.Fit(role)));
            MyFact(facts, "守门", Metric(focus.Keeping, baseline?.Keeping));
            if (candidate == null)
            {
                Line(panel, GameText.Translate("点场上选位置，点名单看球员"), 15, Ui.Dim);
                return;
            }

            var actions = Ui.Row(panel, 40, 8);
            Ui.Size(Ui.Button(actions, GameText.Translate("取消"), () => previewPlayer(null), 17), 90, 40);
            Ui.Size(Ui.Button(actions, GameText.Translate(alreadyStarting ? "对调位置" : "确认换人"),
                () => confirmPlayer(candidate), 18, Ui.ButtonHot), 0, 40, 1);
        }

        private static void FitFootballName(Text name, int maxSize)
        {
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 15;
            name.resizeTextMaxSize = maxSize;
        }

        private string FootballPlayerLabel(string id) => id == GameSession.FiveAsidePlayerId
            ? GameText.Format("{0}（你）", S.Identity.Name) : GameText.Translate(S.FootballerName(id) ?? id);

        private static (string Label, int Value)[] FootballAbilityRows(FootballPlayerProfile player) => new[]
        {
            ("跑动", player.Pace), ("控球", player.Control), ("传球", player.Passing), ("射门", player.Shooting),
            ("防守", player.Defense), ("耐力", player.Stamina), ("守门", player.Keeping)
        };

        private static string FootballAbilitySummary(FootballPlayerProfile player) => string.Join("  ·  ",
            FootballAbilityRows(player).Select(item => GameText.Translate(item.Label) + " " + item.Value));

        internal void ShowDelegatedFootballResult((int Home, int Away) score)
        {
            OpenWindow("委托比赛结果", 510, 240, w =>
            {
                Line(w.Content, GameText.Format("{0} : {1}", score.Home, score.Away), 32, Ui.Accent);
                Ui.Size(Ui.Button(w.Content, GameText.Translate("确认"), w.Close, 18, Ui.ButtonHot), -1, 44);
            }, fitContent: true);
        }
    }
}
