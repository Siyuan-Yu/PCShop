using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using PCShopSell.Core.World;
using UnityEngine.UI;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private sealed class ShortcutMenu
        {
            public int Kind;
            public ChoiceDropdown Dropdown;
            public Button Main;
            public Text Caption;
            public Text Category;
            public RectTransform Group;
            public Text Arrow;
            public Image Icon;
            public string Label;
            public Place[] Places=System.Array.Empty<Place>();
            public Place Destination;
            public string Stamp;
        }
        private readonly List<ShortcutMenu> _shortcutMenus=new List<ShortcutMenu>();
        private bool _shortcutSelectionExplained;
        private const int OwnedShopShortcut = 0;
        private const int WholesaleShortcut = 1;
        private const int AgencyShortcut = 2;
        private const int CustomShortcut = 3;
        private const int SleepShortcut = 4;
        private const string SleepShortcutLabel = "回家睡觉";
        private const int DefaultShortcutWidth = 184;
        private const int ShortcutArrowWidth = 36;
        private static int ShortcutBaseWidth(int kind) => kind switch
        {
            WholesaleShortcut => 268,
            AgencyShortcut => 198,
            _ => DefaultShortcutWidth
        };
        private ShortcutMenu _openingTravelShortcut;
        // 0: owned shop, 1: wholesale sources, 2: agencies, 3: custom destination, 4: residence.
        private Place[] ShortcutPlaces(int kind)
        {
            if(S==null)return System.Array.Empty<Place>();
            if (kind == SleepShortcut)
                return new[] { S.Home }.Concat(S.RentedResidences)
                    .Concat(S.OwnedProperties.Where(p => S.City.HasPlace(p.PlaceId)).Select(p => S.City.GetPlace(p.PlaceId)))
                    .Where(p => p.Kind == PlaceKind.Home).Distinct()
                    .OrderBy(p => p == S.Home ? -1 : S.DistrictTierOf(p))
                    .ThenBy(p => p.StreetId).ThenBy(p => p.Name).ToArray();
            if(kind==3)return S.City.PublicPlaces.ToArray();
            if (kind == OwnedShopShortcut)
                return S.MyShops.Select(shop => shop.Place)
                    .Concat(S.ManagedVentures.Where(venture => S.City.HasPlace(venture.PlaceId)).Select(venture => S.City.GetPlace(venture.PlaceId)))
                    .Distinct().OrderBy(place => S.DistrictTierOf(place)).ThenBy(place => place.StreetId).ThenBy(place => place.Name).ToArray();
            if(kind==AgencyShortcut)return S.City.Places.Where(p=>p.Kind==PlaceKind.Agency).ToArray();
            return S.City.Places.Where(p=>p.Id=="stall_cpu"||p.Business==GameSession.FarmBusiness||S.HasRetailWholesale(p)).ToArray();
        }
        private string ShortcutSelection(int kind) => kind switch
        {
            OwnedShopShortcut => S.CityShopShortcut,
            WholesaleShortcut => S.CityMarketShortcut,
            3 => S.CityDefaultDestination,
            SleepShortcut => S.CityHomeShortcut,
            _ => S.CityAgencyShortcut
        };
        private Place SelectedShortcut(int kind, Place[] places = null)
        {
            places ??= ShortcutPlaces(kind);
            string id = ShortcutSelection(kind);
            if (kind == CustomShortcut && S.City.HasPlace(id) && S.City.GetPlace(id) is Place counter && counter.IsElectronicsCounter)
                return places.FirstOrDefault(p => p.Kind == PlaceKind.Wholesaler && p.NodeId == counter.NodeId);
            if (kind == SleepShortcut) return places.FirstOrDefault(p => p?.Id == id && S.CanSleepAt(p)) ?? S.Home;
            if (kind == OwnedShopShortcut && !places.Any(p => p?.Id == id) && S.MainShop.Rented && S.DistrictAccessBlocker(S.MainShop.Place) == null)
                return S.MainShop.Place;
            return places.FirstOrDefault(p => p != null && p.Id == id)
                ?? (kind == CustomShortcut ? null : places.FirstOrDefault(p => p != null && S.DistrictAccessBlocker(p) == null));
        }
        // Already being inside still allows reopening the service or walking to the bed.
        private string ShortcutTravelBlocker(Place place) =>
            S.CityDestinationTravelBlocker(place, out _, out _, allowCurrentPlace: true);
        private string HomeShortcutBlocker(Place place) =>
            S.DistrictAccessBlocker(place) ?? (!S.CanSleepAt(place) ? "有租户，当前不可入住"
                : S.IsTravelingToResidence(place) ? null : ShortcutTravelBlocker(place));

        private string ShortcutBlocker(int kind, Place place) =>
            kind == SleepShortcut ? HomeShortcutBlocker(place) : ShortcutTravelBlocker(place);
        private void SelectShortcut(int kind,Place place)
        {
            if(kind==OwnedShopShortcut)S.SetCityShopShortcut(place.Id);
            else if(kind==SleepShortcut)S.SetCityHomeShortcut(place);
            else S.SetCityShortcut(place.Id,kind==AgencyShortcut);
            RefreshShortcutMenus();
            if(!_shortcutSelectionExplained)
            {
                _shortcutSelectionExplained=true;
                Toast("已选目的地："+ShortcutPlaceName(kind,place)+"。点击底栏主按钮出发。");
            }
        }
        private void TravelShortcut(int kind)
        {
            var target=SelectedShortcut(kind);
            if(target==null&&kind==CustomShortcut){OpenCustomDestinationPicker();return;}
            if(ShortcutBlocker(kind,target) is string blocker){Toast(blocker);return;}
            if (kind == OwnedShopShortcut && S.CurrentPlace == target)
            {
                Toast("已经在店里了");
                return;
            }
            bool guidedTravel = _openingTravelShortcut?.Kind == kind;
            string travelLesson = _trackedQuestTravelDestination == target ? _trackedQuestTravelLesson : null;
            if (kind == SleepShortcut) TravelHomeShortcut(target);
            else if (!HandleOpeningPlaceTravel(target)) _ctrl.GoToPlace(target);
            if (travelLesson != null && (S.CityIntent?.TargetPlaceId == target.Id || S.CurrentPlace == target))
                S.Flags.Add(travelLesson);
            if (guidedTravel) UpdateFirstUseGuide();
        }

        private void TravelHomeShortcut(Place target)
        {
            bool firstStaffReturn = S.OpeningStaffTravelHomePending;
            if (_ctrl.GoHomeToSleep(target) && firstStaffReturn)
                S.ConfirmOpeningStaffHomeShortcut();
        }

        private bool HandleOpeningPlaceTravel(Place target)
        {
            if (S.OpeningAgencyGuidePending && target.Id == "agency") S.StartOpeningAgencyTravel();
            else if (S.OpeningMallTravelPending && target == S.OpeningFurnitureMall) S.StartOpeningMallTravel();
            else if (target == S.OpeningRenovationTravelDestination) S.StartOpeningRenovationTravel();
            else return false;
            return true;
        }

        private ShortcutMenu FindQuestShortcut(Place destination)
        {
            if (destination == null || destination == S.CurrentPlace || S.CityIntent != null) return null;
            foreach (var menu in _shortcutMenus)
            {
                if (menu.Destination == destination && menu.Main.gameObject.activeInHierarchy
                    && menu.Main.IsInteractable() && ShortcutBlocker(menu.Kind, destination) == null)
                    return menu;
            }
            return null;
        }

        private void SetOpeningTravelShortcut(ShortcutMenu menu)
        {
            if (_openingTravelShortcut == menu) return;
            _openingTravelShortcut = menu;
            if (menu == null) return;
            HoldRepeat.CancelActiveHold();
            foreach (var entry in _shortcutMenus)
                if (entry.Dropdown?.IsChoiceOpen == true) entry.Dropdown.Hide();
            FitHudLayout();
            Canvas.ForceUpdateCanvases();
        }
        private void BuildShortcutButton(Transform parent, string label, int kind)
        {
            const int height = HudTravelButtonHeight;
            int width = ShortcutBaseWidth(kind);
            var group = Ui.Row(parent, height, 1);
            group.name = "Shortcut_" + kind;
            Ui.Size(group, width, height);
            var main = Ui.Size(Ui.Button(group, GameText.Translate(label), () => TravelShortcut(kind), HudActionCaptionSize, Ui.HudTile),
                width - ShortcutArrowWidth - 1, height);
            main.name = "ShortcutGo_" + kind;
            Ui.UseCaptionWeight(main, FontStyle.Normal);
            var caption = main.GetComponentInChildren<Text>();
            caption.name = "ShortcutDestinationCaption";
            caption.horizontalOverflow = HorizontalWrapMode.Overflow;
            caption.verticalOverflow = VerticalWrapMode.Truncate;
            caption.supportRichText = false;
            var icon = Ui.Rect(main.transform, "PlaceArtwork").gameObject.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.enabled = false;
            icon.rectTransform.Anchor(0, .5f, 0, .5f, 8, -18, -44, -18);
            Ui.UseCaptionIcon(main, icon);
            main.Tip(() =>
            {
                var place = SelectedShortcut(kind);
                if (place == null) return GameText.Translate(kind == OwnedShopShortcut ? "尚无经营中的商铺。" : label);
                string address = GameText.Dialogue(ShortcutPlaceAddress(kind, place));
                string district = GameText.Format("{0}片区", GameText.Translate(GameSession.DistrictName(S.DistrictTierOf(place))));
                string blocker = GameText.Dialogue(ShortcutBlocker(kind, place));
                if (blocker != null) return $"{address}\n{district} · {blocker}";
                string sleep = "\n" + GameText.Translate("走到床边后选择睡多久");
                if (kind == SleepShortcut && (place == S.CurrentPlace || S.IsTravelingToResidence(place)))
                    return $"{address}\n{district}{sleep}";
                if (place == S.CurrentPlace) return $"{address}\n{district} · " + GameText.Translate("已到达");
                S.CityDestinationTravelBlocker(place, out int minutes, out _, allowCurrentPlace: true);
                return $"{address}\n{district} · " + GameText.Format("{0}约 {1} 分钟",
                    GameText.Translate(S.CurrentVehicle.Name), minutes) + (kind == SleepShortcut ? sleep : "");
            });
            var category = Ui.Label(main.transform, "", 16, TextAnchor.MiddleLeft, Ui.Dim);
            category.name = "ShortcutActionHint";
            category.horizontalOverflow = HorizontalWrapMode.Overflow;
            category.verticalOverflow = VerticalWrapMode.Truncate;
            var menu = new ShortcutMenu
            {
                Kind = kind, Main = main, Caption = caption, Category = category, Group = group, Icon = icon, Label = label
            };
            _shortcutMenus.Add(menu);
            if (kind == CustomShortcut)
            {
                var arrow = Ui.Size(Ui.Button(group, "▾", OpenCustomDestinationPicker, HudActionCaptionSize, Ui.HudTile), ShortcutArrowWidth, height);
                arrow.name = "ShortcutArrow_" + kind;
                arrow.Tip(() => GameText.Translate("搜索目的地、立即前往或保存到底栏。"));
                return;
            }

            var dropdown = Ui.Size(Ui.Choice(group, new[] { GameText.Translate("暂无目的地") }, 0, index =>
            {
                if (index < 0 || index >= menu.Places.Length || menu.Places[index] is not Place place) return;
                if (ShortcutBlocker(kind, place) == null) SelectShortcut(kind, place);
                else menu.Dropdown.SetValueWithoutNotify(ShortcutOptionIndex(menu.Places, SelectedShortcut(kind)));
            }), ShortcutArrowWidth, height);
            dropdown.OptionHeader = index => index < menu.Places.Length && menu.Places[index] == null;
            dropdown.OptionBlocker = index => index < menu.Places.Length && menu.Places[index] is Place place
                ? GameText.Dialogue(ShortcutBlocker(kind, place)) : null;
            menu.Dropdown = dropdown;
            dropdown.name = "ShortcutArrow_" + kind;
            dropdown.captionText.gameObject.SetActive(false);
            Ui.SteadyButtonFeedback(dropdown);
            menu.Arrow = dropdown.transform.Find("ChoiceArrow").GetComponent<Text>();
            menu.Arrow.fontSize = HudActionCaptionSize;
            menu.Arrow.alignment = TextAnchor.MiddleCenter;
            menu.Arrow.rectTransform.Fill(6);
            dropdown.image.color = Ui.ButtonBg;
            Ui.FlatBorder(dropdown.image, Ui.HudPaperBorder, 2);

            var item = dropdown.itemText;
            item.fontSize = 17;
            item.rectTransform.Anchor(0, 0, 1, 1, 60, 6, 14, 6);
            var artwork = Ui.Rect(item.transform.parent, "PlaceArtwork").gameObject.AddComponent<Image>();
            artwork.preserveAspect = true;
            artwork.raycastTarget = false;
            artwork.rectTransform.Anchor(0, .5f, 0, .5f, 8, -22, -52, -22);
            dropdown.itemImage = artwork;
            var itemRect = (RectTransform)item.transform.parent;
            itemRect.sizeDelta = new Vector2(0, 62);
            ((RectTransform)itemRect.parent).sizeDelta = new Vector2(0, 62);

            var template = dropdown.template;
            template.anchorMin = template.anchorMax = new Vector2(1, 1);
            template.pivot = new Vector2(1, 0);
            template.anchoredPosition = new Vector2(0, 4);
            template.sizeDelta = new Vector2(520, 366);
            dropdown.Tip(() => GameText.Translate("选择目的地（只切换，不立即出发）"));
        }

        private string ShortcutPlaceName(int kind,Place place)
        {
            if (place == S.Home && kind is (SleepShortcut or CustomShortcut)) return S.HomeTitle;
            if (kind == SleepShortcut) return place?.Name ?? SleepShortcutLabel;
            if(place==null)return kind==3?"自定目的地":kind==OwnedShopShortcut?"我的店铺":kind==WholesaleShortcut?"批发市场":"中介";
            if(S.ShopAt(place) is OwnedShop shop)return S.ShopTitle(shop, GameText.Render);
            if (kind == OwnedShopShortcut && S.VentureAt(place.Id) != null) return LocalizedPlaceTitle(place);
            return place.Id=="stall_cpu"?"电子批发市场":place.Name;
        }
        private string ShortcutPlaceAddress(int kind, Place place)
        {
            string name = ShortcutPlaceName(kind, place);
            string street = S.City.StreetName(place.StreetId);
            if (!S.IsMyShop(place) && name != place.Name) name += "\n" + place.Name;
            return name.Contains(street) ? name : name + "\n" + street;
        }

        private static string NameWithoutStreetPrefix(string name, string street)
        {
            string prefix = street + " · ";
            return name.StartsWith(prefix, System.StringComparison.Ordinal) ? name.Substring(prefix.Length) : name;
        }

        private string DisplayPlaceAddressCode(Place place)
        {
            string street = S.City.StreetName(place.StreetId);
            bool numbered = street.Length >= 2 && char.IsDigit(street[0]) && char.IsDigit(street[1]);
            if (!numbered) return place.DoorNumber > 0 ? GameText.Format("{0}号", place.DoorNumber) : GameText.Translate(street);
            string streetCode = GameText.Format("{0}街", street.Substring(0, 2));
            return place.DoorNumber > 0 ? GameText.Format("{0} {1}号", streetCode, place.DoorNumber) : streetCode;
        }

        private string[] ShortcutOptionLabels(int kind, Place[] places) => places.Select((place, index) =>
        {
            if (place == null)
                return GameText.Format("{0}片区", GameText.Translate(GameSession.DistrictName(S.DistrictTierOf(places[index + 1]))));

            string name = NameWithoutStreetPrefix(ShortcutPlaceName(kind, place), S.City.StreetName(place.StreetId));
            string status = S.DistrictAccessBlocker(place) != null ? "片区未开放"
                : kind == SleepShortcut ? place == S.Home ? "主住所" : !S.CanSleepAt(place) ? "有租户"
                    : S.HasResidentialLease(place) ? "已租" : "已购"
                : S.ShopAt(place) is OwnedShop shop ? shop.OwnsProperty ? "已购" : "已租" : null;
            return $"<b>{DisplayPlaceAddressCode(place)}</b> · {GameText.Translate(name)}" + (status == null ? "" : $"\n<size=15>{GameText.Translate(status)}</size>");
        }).ToArray();

        private static int ShortcutOptionIndex(Place[] places, Place destination) =>
            Mathf.Max(0, System.Array.IndexOf(places, destination));

        private void SetShortcutCaption(ShortcutMenu menu, Place destination, string name)
        {
            var category = S.PlaceCategoryOf(destination);
            var icon = destination == null ? null : Ui.PlaceSprite(category, S.PlaceTierOf(destination));
            bool showAddress = destination != null && menu.Kind == SleepShortcut;
            menu.Icon.sprite = icon;
            menu.Icon.enabled = icon != null;
            int left = icon != null ? 50 : 10;
            const int right = 8;
            menu.Caption.alignment = icon != null ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            menu.Caption.fontSize = showAddress ? menu.Category.fontSize : HudActionCaptionSize;
            menu.Caption.rectTransform.Anchor(0, 0, 1, showAddress ? .5f : 1, left, showAddress ? 0 : 4, right, showAddress ? 0 : 4);
            menu.Category.rectTransform.Anchor(0, .5f, 1, 1, left, 0, right, 0);
            bool highlighted = menu.Kind == OwnedShopShortcut && menu.Main.interactable;
            if (menu.Arrow != null)
            {
                var fill = highlighted ? Ui.ButtonHot : Ui.ButtonBg;
                menu.Dropdown.image.color = fill;
                menu.Arrow.color = highlighted ? Ui.AmberInk : Ui.Chrome;
                Ui.FlatBorder(menu.Dropdown.image, highlighted ? Ui.FlatHotEdge : Ui.HudPaperBorder, 1);
            }
            menu.Category.color = highlighted ? Ui.AmberInk : menu.Main.interactable ? Ui.Dim : Ui.ChromeDim;
            menu.Category.gameObject.SetActive(showAddress);
            menu.Category.font = menu.Caption.font = Ui.Font;
            menu.Category.text = GameText.Translate(menu.Label);
            menu.Category.alignment = menu.Caption.alignment;
            menu.Caption.text = showAddress ? DisplayPlaceAddressCode(destination) : name;
            float textWidth = Mathf.Max(menu.Caption.preferredWidth, showAddress ? menu.Category.preferredWidth : 0);
            float width = Mathf.Max(ShortcutBaseWidth(menu.Kind), Mathf.Ceil(textWidth) + left + right + 4 + ShortcutArrowWidth + 1);
            if (Mathf.Approximately(LayoutUtility.GetPreferredWidth(menu.Group), width)) return;
            Ui.Size(menu.Group, width);
            Ui.Size(menu.Main, width - ShortcutArrowWidth - 1);
            _fittedTravelWidth = 0;
        }

        private void RefreshShortcutMenus()
        {
            if(S==null)return;
            foreach(var menu in _shortcutMenus)
            {
                bool choosing = S.PendingShopKindPlaceId != null && (menu.Kind == OwnedShopShortcut || menu.Kind == WholesaleShortcut);
                var places = choosing ? System.Array.Empty<Place>() : ShortcutPlaces(menu.Kind);
                var destination = choosing ? null : SelectedShortcut(menu.Kind, places);
                menu.Destination = destination;
                if (menu.Dropdown != null)
                    places = places.GroupBy(S.DistrictTierOf).OrderBy(group => group.Key)
                        .SelectMany(group => new Place[] { null }.Concat(group.OrderBy(p => S.City.StreetName(p.StreetId))))
                        .ToArray();
                bool canTravel = destination == null ? menu.Kind == 3 : ShortcutBlocker(menu.Kind, destination) == null;
                if (menu.Stamp == null || menu.Main.interactable != canTravel)
                {
                    menu.Main.interactable = canTravel;
                    if (menu.Kind == OwnedShopShortcut)
                        Ui.SetButtonFill(menu.Main, canTravel ? Ui.ButtonHot : Ui.HudTile);
                }
                string selected=destination?.Id;
                string name = GameText.Translate(destination == null ? menu.Label : ShortcutPlaceName(menu.Kind, destination));
                var labels = menu.Dropdown == null ? System.Array.Empty<string>() : ShortcutOptionLabels(menu.Kind, places);
                string stamp=string.Join("|",places.Select(p=>p?.Id))+"/"+string.Join("|",labels)+"/"+selected+"/"+name+"/"+menu.Main.interactable;
                if (menu.Stamp == stamp)
                {
                    menu.Dropdown?.RefreshOptionAvailability();
                    continue;
                }
                menu.Stamp=stamp;menu.Places=places;
                SetShortcutCaption(menu, destination, name);
                if(menu.Dropdown==null)continue;
                menu.Dropdown.ClearOptions();
                menu.Dropdown.AddOptions(places.Length == 0
                    ? new List<Dropdown.OptionData> { new(GameText.Translate("暂无目的地")) }
                    : places.Select((place, index) => new Dropdown.OptionData(labels[index], place == null ? null
                        : Ui.PlaceSprite(S.PlaceCategoryOf(place), S.PlaceTierOf(place)))).ToList());
                menu.Dropdown.SetValueWithoutNotify(ShortcutOptionIndex(places, destination));
                menu.Dropdown.RefreshShownValue();
                menu.Dropdown.interactable = places.Length > 0;
                if (places.Length == 0)
                {
                    menu.Dropdown.image.color = Ui.HudDisabledFill;
                    menu.Arrow.color = Ui.DisabledInk;
                    menu.Dropdown.GetComponent<Outline>().enabled = false;
                }
                else menu.Dropdown.GetComponent<Outline>().enabled = true;
                menu.Dropdown.RefreshOptionAvailability();
            }
        }
        private void OpenCityPlacePeople(PCShopSell.Core.World.Place place)
        {
            OpenWindow(GameText.Format("{0} · 在场人物", LocalizedPlaceTitle(place)),760,650,w=>
            {
                var people=S.PeopleInPlace(place.Id).ToArray();
                if(people.Length==0)Para(w.Content,"当前无人可交谈。到场人员随日程和活动变化。",20);
                foreach(var p in people){string id=p.PersonId;var def=S.CityPerson(id);if(def==null)continue;
                    OrgNode(w.Content, id, def.Name, S.CityPersonRole(id), p.WorkPlaceId == place.Id, false, () => OpenCityPerson(id),
                        tooltip: CanTalkToScenePerson(id) ? "当面交谈" : "查看人物资料");}
            });
        }
    }
}
