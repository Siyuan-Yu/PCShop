using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        /// <summary>目标与人脉：三年路线、各检查点进度、结局、认识的人和送礼。</summary>
        public void OpenGoalsPanel()
        {
            OpenWindow("三年目标", 940, 800, w =>
            {
                RectTransform list = Ui.Scroll(w.Content, 700);


                Ui.Size(Ui.Label(list, GameText.Translate("三年之路"), 22), -1, 34);
                string shops = S.MyShopCount > 1 ? GameText.Format("自营 {0} 家店，店租合计 {1}/周", S.MyShopCount, S.TotalShopRent)
                    : S.HasShop ? GameText.Format("店面 {0}，店租 {1}/周", GameText.Translate(GameSession.SizeName(S.PlayerShop.Size)), S.CurrentShopRent)
                    : GameText.Translate("还没有店铺（去房产中介租）");
                string overview = GameText.Format("现在是第 {0} 天。身家 {1}，{2}", S.Clock.Today.TotalDays + 1, S.NetWorth(), shops);
                if (S.RentHikes > 0) overview += GameText.Format("（已涨租 {0} 次）", S.RentHikes);
                Para(list, overview, 16, Ui.Dim);
                foreach (GoalLine g in S.Goals(GameText.Render))
                {
                    string mark = g.State == GoalState.Passed ? "<color=#386047>✔ " + GameText.Translate("达成") + "</color>" :
                        g.State == GoalState.Failed ? "<color=#9C4634>✘ " + GameText.Translate("未达成") + "</color>"
                        : "<color=#655E52>" + GameText.Translate("进行中") + "</color>";
                    Text t = Ui.Label(list, $"<b>{g.Title}</b>  {mark}\n<size=15>{g.Goal}</size>\n<size=15><color=#655E52>{g.Progress}</color></size>", 18);
                    Ui.Size(t, -1, 82);
                }
                if (S.EndingId != null)
                {
                    EndingDef e = new[] { Campaign.Scrape, Campaign.Steady, Campaign.Star, Campaign.Boss }.First(x => x.Id == S.EndingId);
                    Ui.Size(Ui.Button(list, $"回看三年结局：{e.Title}", () => Popup("三年之后：" + e.Title, S.ComposeEpilogue(e)), 18, Ui.ButtonHot), -1, 44);
                }

                Para(list, GameText.Translate("人物关系和邀约在顶栏“人脉”中查看；已约行程在“日程”中查看。"), 16, Ui.Dim);
            });
        }
    }
}
