using System;
using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private const int AchievementCardHeight = 97;

        private void OpenAchievements()
        {
            int selected = 0;
            var categories = GameSession.AchievementCategories;
            int total = categories.Sum(category => category.Achievements.Count);
            S.RefreshAchievements(notify: false);
            OpenWindow("成就", 1480, 770, w =>
            {
                w.TitleText.text = GameText.Translate("成就");
                var heading = Ui.Row(w.Content, 36);
                Line(heading, GameText.Format("本存档已解锁 · {0} / {1}", S.EarnedAchievements.Count, total), 22, Ui.Accent);
                for (int start = 0; start < categories.Count; start += 5)
                {
                    var tabs = Ui.Row(w.Content, 38, 7);
                    for (int i = start; i < Math.Min(start + 5, categories.Count); i++)
                    {
                        int index = i;
                        var group = categories[index];
                        var button = Ui.Size(Ui.Button(tabs, GameText.Translate(group.Name), () =>
                        {
                            if (index == selected) return;
                            selected = index;
                            w.Rebuild();
                        }, 17, Ui.SelectedButton(index == selected)), 0, 38, 1);
                        Ui.UseCaptionWeight(button, index == selected ? FontStyle.Bold : FontStyle.Normal);
                    }
                }

                var achievements = categories[selected].Achievements;
                for (int i = 0; i < achievements.Count; i += 2)
                {
                    var row = Ui.Row(w.Content, AchievementCardHeight, 12);
                    BuildAchievementCard(row, achievements[i]);
                    if (i + 1 < achievements.Count) BuildAchievementCard(row, achievements[i + 1]);
                }
            });
        }

        private void BuildAchievementCard(Transform parent, AchievementDefinition achievement)
        {
            bool earned = S.HasAchievement(achievement.Id);
            var card = Ui.Size(Ui.FlatPanel(parent, achievement.Id, earned ? Ui.SelectionSurface : Ui.FlatWell, Ui.PaperBorder),
                0, AchievementCardHeight, 1);
            var row = Ui.Row(card.transform, AchievementCardHeight - 12, 11).Fill(6);
            if (achievement.Icon.StartsWith("item:", StringComparison.Ordinal))
                ItemPortrait(row, achievement.Icon.Substring(5), 53);
            else if (achievement.Icon.StartsWith("venue:", StringComparison.Ordinal)
                && Enum.TryParse(achievement.Icon.Substring(6), out VenueActivityIcon venue))
            {
                _venueActivityAtlas ??= Resources.Load<Texture2D>("UiArt/VenueActivities");
                var slot = Ui.Size(Ui.Rect(row, "AchievementVenue"), 53, 53);
                if (_venueActivityAtlas != null)
                {
                    int index = (int)venue;
                    var art = EventCgImage(slot, venue.ToString(), _venueActivityAtlas);
                    art.uvRect = new Rect(index % 4 * .25f, 1 - (index / 4 + 1) * .25f, .25f, .25f);
                }
            }
            else if (Enum.TryParse(achievement.Icon, out UiIcon icon))
            {
                var art = Ui.Artwork(row, icon);
                if (art != null) Ui.Size(art, 53, 53);
            }

            var text = Ui.Size(Ui.Rect(row, "AchievementText"), 0, AchievementCardHeight - 12, 1);
            Ui.VList(text, 2, 0);
            var title = Ui.Row(text, 27, 8);
            var name = Ui.Size(Ui.Label(title, GameText.Translate(achievement.Name), 19), 0, 27, 1);
            name.fontStyle = FontStyle.Bold;
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 15;
            name.resizeTextMaxSize = 19;
            string difficulty = GameText.Translate(achievement.Difficulty switch
            {
                AchievementDifficulty.Easy => "容易",
                AchievementDifficulty.Progress => "进阶",
                _ => "稀有"
            });
            Color accent = achievement.Difficulty switch
            {
                AchievementDifficulty.Easy => Ui.Good,
                AchievementDifficulty.Progress => Ui.Accent,
                _ => Ui.Warn
            };
            var difficultyText = Ui.Label(title, difficulty, 15, TextAnchor.MiddleRight, accent);
            Ui.Size(difficultyText, Mathf.Max(54, difficultyText.preferredWidth + 6), 27);
            var status = Ui.Label(title, GameText.Translate(earned ? "已解锁" : "未解锁"),
                15, TextAnchor.MiddleRight, earned ? Ui.Good : Ui.Dim);
            Ui.Size(status, Mathf.Max(72, status.preferredWidth + 6), 27);
            var description = Ui.Size(Ui.Label(text, GameText.Translate(achievement.Description), 16,
                TextAnchor.UpperLeft, Ui.TextColor), -1, AchievementCardHeight - 43);
            description.horizontalOverflow = HorizontalWrapMode.Wrap;
        }
    }
}
