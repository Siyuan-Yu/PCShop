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
        private void OpenAchievements()
        {
            int selected = 0;
            var categories = GameSession.AchievementCategories;
            bool english = MenuLocalization.Current == GameLanguage.English;
            int total = categories.Sum(category => category.Achievements.Count);
            S.RefreshAchievements(notify: false);
            OpenWindow(english ? "Achievements" : "成就", 1480, 710, w =>
            {
                var heading = Ui.Row(w.Content, 36);
                Line(heading, english ? $"This save · {S.EarnedAchievements.Count} / {total}"
                    : $"本存档已解锁 · {S.EarnedAchievements.Count} / {total}", 22, Ui.Accent);
                for (int start = 0; start < categories.Count; start += 5)
                {
                    var tabs = Ui.Row(w.Content, 38, 7);
                    for (int i = start; i < Math.Min(start + 5, categories.Count); i++)
                    {
                        int index = i;
                        var group = categories[index];
                        var button = Ui.Size(Ui.Button(tabs, english ? group.EnglishName : group.Name, () =>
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
                    var row = Ui.Row(w.Content, 79, 12);
                    BuildAchievementCard(row, achievements[i], english);
                    if (i + 1 < achievements.Count) BuildAchievementCard(row, achievements[i + 1], english);
                }
            });
        }

        private void BuildAchievementCard(Transform parent, AchievementDefinition achievement, bool english)
        {
            bool earned = S.HasAchievement(achievement.Id);
            var card = Ui.Size(Ui.FlatPanel(parent, achievement.Id, earned ? Ui.SelectionSurface : Ui.FlatWell, Ui.PaperBorder),
                0, 79, 1);
            var row = Ui.Row(card.transform, 69, 11).Fill(6);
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

            var text = Ui.Size(Ui.Rect(row, "AchievementText"), 0, 66, 1);
            Ui.VList(text, 2, 0);
            var title = Ui.Row(text, 27, 8);
            var name = Ui.Size(Ui.Label(title, english ? achievement.EnglishName : achievement.Name, 19), 0, 27, 1);
            name.fontStyle = FontStyle.Bold;
            string difficulty = achievement.Difficulty switch
            {
                AchievementDifficulty.Easy => english ? "Easy" : "容易",
                AchievementDifficulty.Progress => english ? "Progress" : "进阶",
                _ => english ? "Rare" : "稀有"
            };
            Color accent = achievement.Difficulty switch
            {
                AchievementDifficulty.Easy => Ui.Good,
                AchievementDifficulty.Progress => Ui.Accent,
                _ => Ui.Warn
            };
            Ui.Size(Ui.Label(title, difficulty, 15, TextAnchor.MiddleRight, accent), 54, 27);
            Ui.Size(Ui.Label(title, earned ? (english ? "Unlocked" : "已解锁") : (english ? "Locked" : "未解锁"),
                15, TextAnchor.MiddleRight, earned ? Ui.Good : Ui.Dim), 72, 27);
            var description = Ui.Size(Ui.Label(text, english ? achievement.EnglishDescription : achievement.Description, 16,
                TextAnchor.UpperLeft, Ui.TextColor), -1, 39);
            description.horizontalOverflow = HorizontalWrapMode.Wrap;
        }
    }
}
