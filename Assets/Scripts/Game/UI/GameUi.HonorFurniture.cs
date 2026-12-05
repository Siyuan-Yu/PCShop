using System;
using System.Linq;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private void ShowHonorFurnitureAwards()
        {
            var session = S;
            var awards = session.PendingHonorFurniture.ToArray();
            if (awards.Length == 0) return;
            int columns = awards.Length >= 3 ? 2 : 1;
            int rows = (awards.Length + columns - 1) / columns;
            OpenWindow("荣誉家具", columns == 1 ? 740 : 1270, 154 + rows * 121, window =>
            {
                for (int first = 0; first < awards.Length; first += columns)
                {
                    var row = Ui.Row(window.Content, 114, 8);
                    for (int i = first; i < Mathf.Min(first + columns, awards.Length); i++)
                        BuildHonorFurnitureAward(row, awards[i]);
                    if (columns == 2 && first + 1 == awards.Length)
                        Ui.Size(Ui.Rect(row, "AwardRowSpace"), 0, -1, 1);
                }
                Para(window.Content, GameText.Translate("摆在主住宅后，每天换日时结算成长。"), 17, Ui.Dim);
                Ui.Size(Ui.Button(window.Content, GameText.Translate("收下"), () =>
                {
                    foreach (var award in awards) session.AcknowledgeHonorFurniture(award);
                    window.Close();
                }, 18, Ui.ButtonHot), -1, 44);
            }, scrollContent: false, closable: false, fitContent: true);
        }

        private void BuildHonorFurnitureAward(Transform row, HonorFurnitureAward award)
        {
            var def = FurnitureCatalog.Get(award.FurnitureId);
            var card = Ui.Size(Ui.FlatPanel(row, "HonorAward_" + def.Id, Ui.FlatWell), 0, 114, 1).rectTransform;
            var content = Ui.Row(card, 100, 12).Fill(8);
            content.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            ItemPortrait(content, "furn:" + def.Id, 88);
            var body = Ui.Size(Ui.Rect(content, "AwardDetails"), 0, -1, 1);
            Ui.VList(body, 0, 0);
            Ui.Size(Ui.Label(body, GameText.Translate(def.Name), 22, color: Ui.Accent), -1, 28).fontStyle = FontStyle.Bold;
            Para(body, HonorAwardSource(def, award), 17);
            Para(body, HonorFurnitureEffects(def), 18, Ui.Good);
            Para(body, GameText.Translate(award.InTemporaryStorage ? "已送到主住宅临时存放" : "已送到主住宅后仓"), 17, Ui.Dim);
        }

        private string HonorAwardSource(FurnitureDef definition, HonorFurnitureAward award)
        {
            if (award == null) return GameText.Translate("赛事与展会奖励");
            if (award.ExpoDay >= 0)
            {
                var date = new GameDate(award.ExpoDay);
                return GameText.Format("第 {0} 年第 {1} 季展会 · {2}", date.Year, (date.Month - 1) / 3 + 1,
                    GameText.Translate(QuarterlyExpoRules.RatingName(award.ExpoTier)));
            }
            if (definition.Id == FurnitureCatalog.HonorGoldenBoot)
                return GameText.Format("第 {0} 年五人制 · {1}进 {2} 球，队内最佳射手", award.SeasonYear,
                    GameText.Translate(S.CityPerson(award.ScorerId)?.Name ?? "球队球员"), award.ScorerGoals);
            var sport = definition.Id is FurnitureCatalog.HonorRaceCup or FurnitureCatalog.HonorRacePlate
                ? "青湾赛车锦标赛" : "青湾五人制联赛";
            return GameText.Format("第 {0} 年 · {1} · 第 {2} 名", award.SeasonYear, GameText.Translate(sport), award.Rank);
        }

        private static string HonorFurnitureEffects(FurnitureDef def)
        {
            string rates = string.Join(" · ", Enum.GetValues(typeof(HonorAttribute)).Cast<HonorAttribute>()
                .Where(attribute => def.HonorGrowthTenths(attribute) > 0)
                .Select(attribute => GameText.Format("{0} +{1:0.#}", GameText.Translate(GameSession.HonorAttributeName(attribute)),
                    def.HonorGrowthTenths(attribute) / 10d)));
            return GameText.Format("每日成长 {0} · 上限 {1}", rates, def.HonorGrowthCap);
        }

        private string HonorFurnitureTip(FurnitureDef def) => HonorAwardSource(def, S.HonorAwardFor(def.Id)) + "\n"
            + GameText.Translate(def.Description) + "\n" + HonorFurnitureEffects(def);
    }
}
