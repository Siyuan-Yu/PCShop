using System.Linq;
using System.Text;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    /// <summary>毛坯铺子的开店清单：货架、收银台、展示桌、操作台要自己买、自己摆。</summary>
    public sealed partial class GameUi
    {
        /// <summary>开店清单（富文本，一项一行）。</summary>
        private static string LocalizedFitGap(string gap) =>
            string.Join(GameText.Translate("、"),gap.Split('、').Select(GameText.Translate));

        private string FitChecklistText()
        {
            if(S.IsSpecialBusiness(S.CurrentShop))return S.SpecialFitGap(S.CurrentShop) is string specialGap
                ? GameText.Format("还需摆好：{0}",LocalizedFitGap(specialGap))
                : GameText.Translate("专用经营设施已摆齐。");
            var sb = new StringBuilder();
            var list = S.ShopFitList();
            string gap = S.ShopFitGap();
            sb.Append(gap == null
                ? "<color=#386047>" + GameText.Translate("开业条件满足：收银台和货架都摆好了。") + "</color>"
                : "<color=#9C4634>" + GameText.Format("还不能开业，差：{0}。",LocalizedFitGap(gap)) + "</color>");

            FixtureNeed counter = list.First(n => n.Kind == FixtureKind.Counter);
            sb.Append('\n').Append(FitLine(counter, "收银台", true));

            FixtureNeed shelf = list.First(n => n.Kind == FixtureKind.Shelf);
            string shelfState = shelf.Placed >= shelf.Want ? "<color=#386047>✓</color>" : shelf.Placed >= FurnitureCatalog.MinShelves ? "<color=#80551F>◐</color>" : "<color=#9C4634>✗</color>";
            sb.Append('\n').Append(shelfState).Append(' ').Append(S.RetailKind=="computer"
                ? GameText.Format("货架（建议 6 个：每类配件一个，至少一个）已摆 {0}/{1}",shelf.Placed,shelf.Want)
                : GameText.Format("商品货架（至少一个，按销售品类设置）已摆 {0} 个",shelf.Placed));
            if (shelf.Owned > 0) sb.Append(GameText.Format("，买了没摆 {0} 个",shelf.Owned));
            int unset = S.ShelfIndexes().Count(ix => S.ShelfKindAt(ix) == null);
            if (unset > 0) sb.Append("<color=#655E52>").Append(GameText.Format("　{0} 个货架还没设置摆什么（去“库存”页设置）",unset)).Append("</color>");

            if (S.IsPetShop(S.CurrentShop))
                sb.Append('\n').Append(FitLine(list.First(n => n.FurnitureId == PetShopCatalog.SmallHouse), "宠物屋（接代养用）", true));
            foreach (FixtureNeed n in list.Where(x => S.RetailKind == "computer" && (x.Kind == FixtureKind.Display || x.Kind == FixtureKind.Bench)))
                sb.Append('\n').Append(FitLine(n, n.Kind == FixtureKind.Display ? "展示台（可选品类：电脑整机或其他商品）" : "装机操作台（接装机订单用）", false));
            return sb.ToString();
        }

        private static string FitLine(FixtureNeed n, string label, bool required)
        {
            string mark = n.Placed >= n.Want ? "<color=#386047>✓</color>" : required ? "<color=#9C4634>✗</color>" : "<color=#80551F>○</color>";
            string s = mark + " " + GameText.Format("{0}　已摆 {1}/{2}",GameText.Translate(label),n.Placed,n.Want);
            if (n.Owned > 0) s += GameText.Format("，买了没摆 {0} 个",n.Owned);
            return s;
        }

        private const float DockContentBottom = 60;
        private const float ShopFitWarningMinHeight = 78;
        private const float ShopFitDetailTop = 34;
        private const float ShopFitDetailBottom = 8;
        private RectTransform _shopFitWarning;
        private Text _shopFitTitle, _shopFitDetail, _shopFitActionLabel;

        private void BuildShopFitWarning()
        {
            _shopFitWarning = Ui.Panel(_dock, "ShopFitWarning", Ui.WarningSurface).rectTransform
                .Anchor(0, 0, 1, 0, 12, DockContentBottom, 12, -(DockContentBottom + ShopFitWarningMinHeight));
            var highlight = Ui.Warn;
            Ui.Panel(_shopFitWarning, "Accent", highlight).rectTransform.Anchor(0, 0, 0, 1, 0, 0, -4, 0);
            _shopFitTitle = Ui.Label(_shopFitWarning, "", 21, color: highlight);
            _shopFitTitle.fontStyle = FontStyle.Bold;
            _shopFitTitle.rectTransform.Anchor(0, 1, 1, 1, 14, -31, 148, 6);
            _shopFitDetail = Ui.Label(_shopFitWarning, "", 17, TextAnchor.UpperLeft, Ui.TextColor);
            _shopFitDetail.rectTransform.Anchor(0, 0, 1, 1, 14, ShopFitDetailBottom, 148, ShopFitDetailTop);
            var action = Ui.Button(_shopFitWarning, GameText.Translate("去装修"), GoToShopFitAction, 17, Ui.ButtonHot);
            action.name = "ShopFitWarningAction";
            ((RectTransform)action.transform).Anchor(1, .5f, 1, .5f, -134, -20, 10, -20);
            _shopFitActionLabel = action.GetComponentInChildren<Text>();
            _shopFitWarning.gameObject.SetActive(false);
        }

        private void RefreshShopFitWarning()
        {
            bool fitted = S.ShopFitted;
            bool visible = _tab != ShopTab.Renovate && (!fitted || S.IsRenovating);
            bool visibilityChanged = _shopFitWarning.gameObject.activeSelf != visible;
            if (visibilityChanged) _shopFitWarning.gameObject.SetActive(visible);

            float contentBottom = DockContentBottom;
            if (visible)
            {
                string missing = fitted ? null : S.ShopFitGap();
                var action = ShopFitAction(fitted, missing);
                string detail = fitted ? GameText.Translate("今天可以继续摆放设施。") : missing == null ? GameText.Translate("请先确认经营类型。") : GameText.Format("缺少：{0}", LocalizedFitGap(missing)) + GameText.Dialogue(action.hint);
                _shopFitTitle.text = GameText.Translate(fitted ? "今日歇业装修 · 明天恢复营业" : "暂不能开业");
                _shopFitActionLabel.text = GameText.Translate(action.label);
                if (visibilityChanged || _shopFitDetail.text != detail)
                {
                    _shopFitDetail.text = detail;
                    float height = Mathf.Max(ShopFitWarningMinHeight,
                        ShopFitDetailTop + Mathf.Ceil(_shopFitDetail.preferredHeight) + ShopFitDetailBottom);
                    _shopFitWarning.offsetMax = new Vector2(_shopFitWarning.offsetMax.x, DockContentBottom + height);
                }
                contentBottom = _shopFitWarning.offsetMax.y + 8;
            }

            var viewportFrame = (RectTransform)_dockContent.parent.parent;
            if (!Mathf.Approximately(viewportFrame.offsetMin.y, contentBottom))
                viewportFrame.offsetMin = new Vector2(viewportFrame.offsetMin.x, contentBottom);
        }

        private void GoToShopFitAction()
        {
            ShopFitAction(S.ShopFitted, S.ShopFitGap()).run();
        }

        private (string label, string hint, System.Action run) ShopFitAction(bool fitted, string missing)
        {
            if (fitted)
                return (_tab == ShopTab.Renovate ? "摆放设施" : "调整布局", "",
                    () => { if (_tab == ShopTab.Renovate) StartPlacement(true); else SelectTab(ShopTab.Renovate); });
            if (missing == null) return ("选店型", "", RefreshOpeningKindChoice);
            if (S.CanPrepareBranch) return ("筹备分店", "\n可沿用老店布局或自选设施。", OpenBranchSetup);

            var requirements = GameSession.OpeningFurniture(S.RetailKind)
                .Where(id => id != PetShopCatalog.SmallHouse && !GameSession.OpeningFurniturePlaced(S.CurrentShop, id)).ToArray();
            if (requirements.Length == 0) return ("去装修", "", () => SelectTab(ShopTab.Renovate));

            var options = requirements.Select(id => FurnitureCatalog.All
                .Where(item => GameSession.MatchesOpeningFurniture(id, item)).ToArray()).ToArray();
            if (options.Any(group => !group.Any(item => S.FurnitureOwnedUnplaced(item.Id) > 0)))
            {
                var mall = QuestAction(QuestTarget.Mall);
                return ("前往家具城", "\n送货时请选择这家店。", mall.action);
            }

            foreach (var item in options.SelectMany(group => group))
            {
                if (S.FurnitureToPlace(true, item.Id) > 0)
                    return ("摆放设施", "", () => StartPlacement(true, item.Id));
                if (S.Backpack.FurnitureCount(item.Id) > 0 && S.HasWarehouseHere)
                    return ("摆放设施", "", () => { if (S.StoreInBox("furn:" + item.Id)) StartPlacement(true, item.Id); });
            }
            if (options.SelectMany(group => group).Any(item =>
                S.HomeBox.FurnitureCount(item.Id) > 0 || S.HomeTemp.FurnitureCount(item.Id) > 0))
                return ("回家取设施", "\n设施在家里，取回后可摆放。", () => S.BeginCityTravel(S.Home.Id));

            return ("查看说明", "\n设施已购，请确认送达本店。", () => Popup("设施未到本店",
                "请等设施送到本店，或从其他存放地点运来。到店后可从这里直接摆放。"));
        }

        /// <summary>“装修”页：这间店现在是什么状态、开店清单，以及进入编辑模式（俯视图）摆货架、柜台的入口。</summary>
        private void BuildRenovate()
        {
            _renovationStockSignature=RenovationStockSignature();
            Line(C,GameText.Format("{0} · 最多 {1} 个货架 · 已摆 {2} 个",GameText.Translate(GameSession.SizeName(S.PlayerShop.Size)),
                S.ShopShelfLimit,S.ShelvesPlaced),18,Ui.Accent).name="RenovationShopCapacity";
            if (S.CurrentShop.RetailKind == "restaurant")
                Line(C, GameText.Format("餐桌 {0} / {1} 张",GameSession.RestaurantTablesPlaced(S.CurrentShop),GameSession.RestaurantTableLimit(S.PlayerShop.Size)), 17, Ui.Accent);
            SectionBand(C, GameText.Translate(S.RetailKind == "restaurant" ? "堂食必需 · 货架另摆饮料" : "开业设施清单"));
            Para(C, FitChecklistText(), 17);
            if (S.IsPetShop(S.CurrentShop)) BuildPetRenovation();
            string label = S.IsRenovating ? "继续摆放" : S.ShopFitted ? "重新布置" : "开始装修";
            _openingRenovationStartButton = Ui.Size(Ui.Button(C, GameText.Translate(label), () => StartPlacement(true), 20, Ui.ButtonHot), -1, 52);
            var furniture=S.FurnitureToPlaceList(true).Where(kv=>kv.Value>0&&FurnitureCatalog.Get(kv.Key)!=null)
                .OrderBy(kv=>FurnitureCatalog.Get(kv.Key).IsFixture?0:1).ThenBy(kv=>FurnitureCatalog.Get(kv.Key).Name).ToArray();
            Line(C,GameText.Format("待摆放物品 · {0} 种",furniture.Length),18,Ui.Accent).name="RenovationInventoryHeading";
            if(furniture.Length==0)Line(C,GameText.Translate("本店暂无待摆放物品。"),16,Ui.Dim);
            foreach(var item in furniture)
            {
                string id=item.Key;var def=FurnitureCatalog.Get(id);
                var row=Ui.Row(C,56,8);row.name="RenovationItem_"+id;
                ItemPortrait(row, "furn:" + id, 48);
                Ui.Size(Ui.Label(row,GameText.Translate(def.Name)+" ×"+item.Value + (S.Backpack.FurnitureCount(id)>0 ? " · 随身" : ""),18),-1,-1,1);
                Ui.Size(Ui.Button(row,GameText.Translate("摆放"),()=>StartPlacement(true,id),18,Ui.ButtonBg),114,-1);
            }
        }

        private string _renovationStockSignature;
        private string RenovationStockSignature()=>S.PlayerShop.Size+"|"+S.ShelvesPlaced+"|"+S.IsRenovating+"|"+S.ShopFitGap()+"|"
            +string.Join(";",S.FurnitureToPlaceList(true).Where(kv=>kv.Value>0).OrderBy(kv=>kv.Key).Select(kv=>kv.Key+":"+kv.Value));
    }
}
