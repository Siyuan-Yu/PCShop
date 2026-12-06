using System.IO;
using System.Linq;
using System.Reflection;
using PCShopSell.Core.Session;
using PCShopSell.Core.Home;
using PCShopSell.Core.Time;
using PCShopSell.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.EditorTools
{
    public static partial class GameSceneBuilder
    {
        public static void DistrictCommerceFromBatch()=>RunSmokeBatch(()=>
        {
            _outDir=Path.GetFullPath("docs/previews/district-commerce");Directory.CreateDirectory(_outDir);
            ShaderUtil.allowAsyncCompilation=false;UrpSetup.Ensure();EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);BuildRig();
            _game=new GameObject("Game").AddComponent<GameController>();_game.Bootstrap(false,7);_game.Ui.QuestPopups=false;
            var s=_game.Session;s.EventsEnabled=false;s.Time.SetPaused(true);s.DebugPrepareDistrictPrerequisites(1);s.DebugAddCash(1000000);
            s.Flags.Remove("tutorial:opening-meal-pending");
            void Set(string field,object value)=>typeof(GameSession).GetField(field,BindingFlags.NonPublic|BindingFlags.Instance).SetValue(s,value);
            void Capture(string name){_game.Ui.CloseAllWindows();_game.Ui.OpenDistrictStory();Frame(0);_game.SnapCamera();Shot(name,1600,900);}
            var shop=s.MyShops.First();shop.RetailKind="clothing";string product=ClothingProducts.All.First().Id;shop.Sim.Stock.ForceAddGoods(product,100);
            Set("_brands",new BrandBusinessState{Brands=new[]{new BrandRecord{Id="demo",Name="棉风衣坊",Kind="clothing",Position="quality",Influence=100,ShopIds=new[]{shop.Place.Id}}}});
            Set("_district",new DistrictProgress{UnlockedTier=1,Chapter=2,CommerceBrandId="demo",NodeId="expo.prepare",Completed=new[]{"expo.invitation"}});
            foreach(var canvas in _game.Ui.Canvases){canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=_game.Cam;canvas.planeDistance=1;}
            const string endorser = "momo";
            s.Meet(endorser, 0);
            if (!s.SignKolAmbassador(endorser, 90, 1, remote: true))
                throw new System.Exception("验收展会代言签约失败");
            var contract = s.ActiveKolAmbassador(endorser);
            if (contract.BrandId != "demo" && !s.AssignKolBrand(contract.Id, "demo"))
                throw new System.Exception("验收展会代言未关联品牌");
            var bookingBlocker = s.ExpoBookingBlocker("demo", shop.Place.Id, 0, new[] { product }, new[] { endorser });
            if (bookingBlocker != null || !s.RegisterBrandExpo("demo", shop.Place.Id, product, "design"))
                throw new System.Exception(bookingBlocker ?? "验收展会报名失败");
            Capture("expo-progress");
            Set("_district", new DistrictProgress
            {
                UnlockedTier = 2, Chapter = 3, NodeId = "capital.holdings", Completed = new[] { "capital.invitation" }
            });
            var transfer = typeof(GameSession).GetMethod("MoveShares", BindingFlags.NonPublic | BindingFlags.Instance);
            foreach (var company in CityInvestments.All.Take(DistrictNarrativeCatalog.CapitalCompanyCount))
            {
                var governance = s.GovernanceOf(company.Id);
                long missing = s.CapitalStakeProgress().Single(stake => stake.Company.Id == company.Id).MissingShares;
                if (missing > 0)
                    transfer.Invoke(s, new object[] { governance, GameSession.PublicShareholderId, GameSession.PlayerShareholderId, missing });
            }
            s.RefreshDistrictNarrative();
            if (s.CurrentDistrictNode?.Id != "capital.review") throw new System.Exception("未达到云庭会见条件");
            _game.Ui.CloseAllWindows(); _game.Ui.OpenDistrictCapitalGameplay(); Frame(0); _game.SnapCamera(); Shot("capital-holdings", 1600, 900);
            var stockLinks = _game.Ui.Canvases.SelectMany(canvas => canvas.GetComponentsInChildren<Button>())
                .Where(button => button.name.StartsWith("CapitalViewStock_", System.StringComparison.Ordinal)).ToArray();
            if (stockLinks.Length != CityInvestments.All.Length)
                throw new System.Exception("持股进度面板应展示全部城市上市公司，实际显示 " + stockLinks.Length + " 家");
            stockLinks[0].onClick.Invoke(); Frame(0); _game.SnapCamera(); Shot("capital-stock", 1600, 900);
            Capture("capital-review");
            _game.Ui.CloseAllWindows(); _game.Ui.OpenBrandBusiness(); Frame(0); _game.SnapCamera(); Shot("brand-tabs", 1600, 900);
            Log("DISTRICT COMMERCE GRAPHICS COMPLETE");
        });
    }
}
