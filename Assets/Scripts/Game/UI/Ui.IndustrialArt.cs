using System.Collections.Generic;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    internal enum UiIcon
    {
        None,
        Shop, Home, Agency, Wholesale, Leisure, PublicServices, Station, Garage,
        Hunger, Energy, Health, Stress, Prestige, Cash, Clock, Load, Intelligence, Charm, Hands, Fitness,
        AppStore, Contacts, Settings, Calendar, MealDelivery, OnlineShopping, Loans, Live, Stocks,
        Counter, Stock, Pricing, Orders, Renovate, Employees, Shelves, Display, Assembly, Report, Procurement, Brand,
        Sleep, Cooker, Fridge, Wardrobe, Repair, Workbench, Parcel, Weather, Notice, Quests, Relations, Ledger,
        Backpack, Phone, Racing, Walk, Car, Truck, Profile, Play, Save, Folder, Help, About, Door, Power,
        Taxi, EBike, Tricycle, Football,
    }

    public static partial class Ui
    {
        private static readonly Dictionary<UiIcon, Sprite> Icons = new Dictionary<UiIcon, Sprite>();

        private static readonly Dictionary<(PlaceCategory Category, int Tier), Sprite> PlaceIcons = new();

        internal static Sprite PlaceSprite(PlaceCategory category, int tier)
        {
            if (category == PlaceCategory.None) return null;
            var key = (category, tier);
            if (PlaceIcons.TryGetValue(key, out var sprite)) return sprite;
            sprite = Resources.Load<Sprite>($"UiArt/PlaceTiers/{category.ToString().ToLowerInvariant()}_{tier}");
            PlaceIcons.Add(key, sprite);
            return sprite;
        }

        internal static Image PlaceArtwork(Transform parent, PlaceCategory category, int tier, int size = 44)
        {
            var sprite = PlaceSprite(category, tier);
            if (sprite == null) return null;
            var image = Rect(parent, "PlaceArtwork").gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.rectTransform.Anchor(0, .5f, 0, .5f, 8, -size / 2f, -8 - size, -size / 2f);
            return image;
        }

        internal static UiIcon PhoneIcon(string id) => id switch
        {
            PhoneApps.Store => UiIcon.AppStore,
            PhoneApps.Contacts => UiIcon.Contacts,
            PhoneApps.Settings => UiIcon.Settings,
            PhoneApps.Map => UiIcon.Walk,
            PhoneApps.Schedule => UiIcon.Calendar,
            PhoneApps.FoodDelivery => UiIcon.MealDelivery,
            PhoneApps.Shop => UiIcon.OnlineShopping,
            PhoneApps.Loans => UiIcon.Loans,
            PhoneApps.Live => UiIcon.Live,
            PhoneApps.Securities => UiIcon.Stocks,
            _ => UiIcon.None
        };

        internal static UiIcon WindowIcon(string title)
        {
            int separator = title.IndexOf('·');
            string name = separator >= 0 ? title.Substring(0, separator).TrimEnd() : title;
            return name switch
            {
                "我的" or "个人资料" => UiIcon.Profile,
                "成就" or "Achievements" => UiIcon.Prestige,
                "背包" => UiIcon.Backpack, "手机" or "按键手机" => UiIcon.Phone,
                "应用商店" => UiIcon.AppStore, "联系人" or "通讯录" => UiIcon.Contacts,
                "人物" or "关系" or "关系图" or "邀请活动" or "一起玩" => UiIcon.Relations, "日程" or "日历" => UiIcon.Calendar,
                "地图" or "青湾地图" => UiIcon.Walk,
                "任务" or "当前任务" => UiIcon.Quests, "通知" or "通知记录" => UiIcon.Notice,
                "经营" or "经营趋势" or "经营报表" or "经营周报" => UiIcon.Report, "员工" => UiIcon.Employees,
                "物价" or "定价" => UiIcon.Pricing, "品牌" => UiIcon.Brand, "赛车" => UiIcon.Racing,
                "足球" or "青湾五人制联赛" or "赛前阵容" or "俱乐部经营" or "成立俱乐部" or "预约主场赛" or "赛后账" => UiIcon.Football,
                "今日流失明细" => UiIcon.Door, "今日进店明细" => UiIcon.Walk, "今日营业额" => UiIcon.Cash,
                "补货预算" or "采购清单" => UiIcon.Procurement, "排班" or "营业时间" => UiIcon.Clock,
                "商铺" or "我的门店" => UiIcon.Shop, "公司" or "股市" or "证券" => UiIcon.Stocks,
                "现金流水" or "账本" => UiIcon.Ledger, "叫货车" => UiIcon.Truck,
                "睡觉" => UiIcon.Sleep, "电饭锅" or "电饭煲" => UiIcon.Cooker, "冰箱" => UiIcon.Fridge,
                "工作台" or "居家工作台" or "创意工坊" => UiIcon.Workbench, "衣柜" => UiIcon.Wardrobe, "维修" => UiIcon.Repair,
                "装机台" => UiIcon.Assembly, "车站" => UiIcon.Station, "车库" or "车行" => UiIcon.Garage,
                "房产中介" => UiIcon.Agency, "设置" => UiIcon.Settings, "帮助" => UiIcon.Help, "关于" => UiIcon.About,
                "读档" or "加载存档" => UiIcon.Folder, "保存游戏" or "存档" => UiIcon.Save,
                _ => UiIcon.None
            };
        }

        private static Sprite IconSprite(UiIcon key)
        {
            if (key == UiIcon.None) return null;
            if (Icons.TryGetValue(key, out var icon)) return icon;
            icon = Resources.Load<Sprite>("UiArt/Icons/" + key);
            Icons[key] = icon;
            return icon;
        }

        internal static Image Artwork(Transform parent, UiIcon key)
        {
            var sprite = IconSprite(key);
            if (sprite == null) return null;
            var image = Rect(parent, "Artwork").gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        internal static void ButtonArtwork(Button button, UiIcon key, string shortcut = null, bool stacked = false,
            int size = 40, int trailingSpace = 6, bool centered = false)
        {
            var caption = button.GetComponentInChildren<Text>();
            var icon = Artwork(button.transform, key);
            if (icon != null) UseCaptionIcon(button, icon);
            float right = trailingSpace;
            if (!string.IsNullOrEmpty(shortcut))
            {
                float keyWidth = shortcut.Length == 1 ? 20f : 30f;
                var hint = Label(button.transform, shortcut, 17, TextAnchor.MiddleCenter,
                    button.image.color == ChromeButton ? ChromeDim : Dim);
                hint.name = "NavigationShortcut";
                if (button is FlatStyledButton styled) styled.SetShortcutHint(hint);
                hint.rectTransform.Anchor(1, .5f, 1, .5f, -keyWidth - 4, -11, 4, -11);
                right = keyWidth + 6;
            }

            caption.verticalOverflow = VerticalWrapMode.Truncate;
            caption.resizeTextForBestFit = true;
            caption.resizeTextMinSize = Mathf.Min(17, caption.fontSize);
            caption.resizeTextMaxSize = caption.fontSize;
            button.gameObject.AddComponent<ButtonArtworkLayout>().Setup(caption, icon, Mathf.Max(24, size), right, stacked, centered);
        }
    }

    [ExecuteAlways]
    internal sealed class ButtonArtworkLayout : MonoBehaviour
    {
        private Text _caption;
        private Image _icon;
        private int _size;
        private float _right;
        private bool _stacked;
        private bool _centered;

        internal void Setup(Text caption, Image icon, int size, float right, bool stacked, bool centered)
        {
            _caption = caption;
            _icon = icon;
            _size = size;
            _right = right;
            _stacked = stacked;
            _centered = centered;
            Arrange();
        }

        private void OnRectTransformDimensionsChange() => Arrange();
        private void OnEnable() => Arrange();

        private void Arrange()
        {
            if (_caption == null) return;
            var bounds = ((RectTransform)transform).rect.size;
            int textHeight = Mathf.Max(20, _caption.fontSize + 3);
            bool show = _icon != null && (_stacked
                ? bounds.x >= _size + 8 && bounds.y >= _size + textHeight + 9
                : bounds.x >= _size + _right + 50 && bounds.y >= _size + 4);
            if (_icon != null) _icon.rectTransform.localScale = show ? Vector3.one : Vector3.zero;
            if (show && _stacked)
            {
                _icon.rectTransform.Anchor(.5f, 1, .5f, 1, -_size * .5f, -4 - _size, -_size * .5f, 4);
                _caption.rectTransform.Anchor(0, 0, 1, 1, 8, 7, 8, _size + 3);
                _caption.verticalOverflow = VerticalWrapMode.Overflow;
                _caption.alignment = TextAnchor.MiddleCenter;
            }
            else if (show && _centered)
            {
                const float gap = 8;
                float contentWidth = Mathf.Min(bounds.x - 24, _size + gap + Mathf.Ceil(_caption.preferredWidth) + 2);
                float left = (bounds.x - contentWidth) * .5f;
                _icon.rectTransform.Anchor(0, .5f, 0, .5f, left, -_size * .5f, -left - _size, -_size * .5f);
                _caption.rectTransform.Anchor(0, 0, 1, 1, left + _size + gap, 5, left, 5);
                _caption.alignment = TextAnchor.MiddleLeft;
            }
            else
            {
                if (show) _icon.rectTransform.Anchor(0, .5f, 0, .5f, 7, -_size * .5f, -7 - _size, -_size * .5f);
                _caption.rectTransform.Anchor(0, 0, 1, 1, show ? _size + 12 : 14, 5, Mathf.Max(12, _right), 5);
                _caption.alignment = show ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            }
        }
    }
}
