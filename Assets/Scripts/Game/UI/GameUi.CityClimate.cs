using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private string LocalizedWeatherSummary() => GameText.Format("{0} · {1} · {2:0}℃",
            GameText.Translate(CityWeather.Season(S.Clock.Now.TotalMinutes)),
            GameText.Translate(S.CityIsRaining ? "小雨" : "晴"), S.CityAirTemperature);

        private string LocalizedComfortSummary() => GameText.Translate(S.CityComfortSummary);

        public void OpenCityClimate()
        {
            OpenWindow("天气与穿衣",700,490,w=>
            {
                Line(w.Content,LocalizedWeatherSummary(),23,Ui.Accent);
                Para(w.Content,S.FormatCityWeatherForecast(GameText.Render),19);
                Para(w.Content,LocalizedComfortSummary(),19);
                Para(w.Content,GameText.Translate("厚薄衣物按适温和场合选择，价格不决定保暖。已安装且可用的风扇在热天改善舒适；空调改善所在室内冷暖，自动发挥作用。"),17,Ui.Dim);
                if(S.CurrentPlace!=null)Para(w.Content,S.CityShopClimateSummary(S.CurrentPlace.Id, GameText.Translate),18);
                Para(w.Content,GameText.Translate("家具水电沿用固定月费，无额外运行电费；坏风扇修好后才有效。"),17,Ui.Dim);
            });
        }
    }
}
