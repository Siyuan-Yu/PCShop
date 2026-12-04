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
        private static readonly string[] KolGiftTiers = { "一档", "二档", "三档", "四档", "五档", "六档" };
        private static readonly Color[] KolGiftTierColors =
        {
            ArtDirection.Hex("8C9286"), ArtDirection.Hex("689E76"), ArtDirection.Hex("6092C4"),
            ArtDirection.Hex("CE7092"), ArtDirection.Hex("D69428"), ArtDirection.Hex("C4403A")
        };
        private static readonly (float Seconds, string Subtitle, string[] Reactions)[] KolGiftFeedback =
        {
            (1.6f, "谢谢你的加油牌！", new[] { "收到加油牌", "+1", "一起加油！" }),
            (2f, "谢谢你的热奶茶，正好润润嗓子！", new[] { "喝茶喝茶", "老板好细心", "主播喝口茶" }),
            (2.5f, "应援灯亮起来了，今晚更有劲了！", new[] { "应援灯 get", "灯亮了", "一起亮灯！" }),
            (3f, "哇，收到花束了，谢谢你！", new[] { "老板送花了", "好浪漫", "花瓣好漂亮" }),
            (3.5f, "哇，星光礼盒！谢谢你，今晚的答疑我全力以赴！", new[] { "老板大气！！", "这也太豪了", "666666", "主播快谢谢老板" }),
            (5f, "夜空烟花？！老板！我现在就站起来给你鞠一躬！",
                new[] { "榜一大哥", "烟花雨！！", "主播站起来了", "全场起立", "有生之年见到烟花雨" })
        };

        private static string KolGiftName(int yuan) => KolGiftCatalog.Find(yuan)?.Name ?? "礼物";

        private static KolGift RecentKolGift(KolRoomStatus room, long now, int minutes)
        {
            var session = room.Session;
            return session != null && now >= session.LastTipAt && now - session.LastTipAt <= minutes
                ? KolGiftCatalog.Find(session.LastGiftYuan) : null;
        }

        private static string KolChatLine(string name, string text) => $"<b><color=#79532B>{name}：</color></b>{text}";

        private void OpenKolGift(Window viewer, string person, string sessionId, KolWatch watch)
        {
            int selection = 100;
            float height = Mathf.Min(880, viewer.Root.rect.height * .85f);
            if (height < 710) height = 710;
            CenterPhoneApp(OpenWindow("送礼物 · " + S.CityPerson(person).Name, 1300, height, w =>
            {
                var header = Ui.Row(w.Content, 34, 10);
                var balance = S.Ledger.Balance;
                Ui.Size(Ui.Label(header, GameText.Format("现金 {0}", GameText.CompactAmount(balance)), 19, color: Ui.Good),
                    240, 34).FullAmountTip(balance);
                Ui.Size(Ui.Label(header, "共 6 档礼物 · 档位越高，送出后的直播间反馈越华丽", 17, TextAnchor.MiddleRight, Ui.Accent),
                    0, 34, 1);
                for (int row = 0; row < 2; row++)
                {
                    var cards = Ui.Row(w.Content, 210, 14);
                    var layout = cards.GetComponent<LayoutElement>();
                    layout.minHeight = 202;
                    layout.flexibleHeight = 1;
                    foreach (var gift in KolGiftCatalog.All.Skip(row * 3).Take(3))
                    {
                        bool affordable = S.Ledger.CanAfford(Money.FromYuan(gift.Yuan));
                        BuildKolGiftCard(cards, gift, selection == gift.Yuan, affordable, () =>
                        {
                            if (selection == gift.Yuan) return;
                            selection = gift.Yuan;
                            w.Rebuild();
                        });
                    }
                }

                var selected = KolGiftCatalog.Find(selection);
                var summary = Ui.FlatPanel(w.Content, "KolGiftEstimate", ArtDirection.Hex("F8F0DA"), ArtDirection.Hex("D7C398"));
                Ui.Size(summary, -1, 62);
                var estimate = Bold(Ui.Label(summary.transform,
                    $"预计效果 · 人气 +{selected.Heat} · 粉丝 +{selected.Followers} · 临时在线加成 +{selected.Audience} · 特效：{selected.Effect}",
                    19, color: Ui.Accent));
                estimate.rectTransform.Anchor(0, 0, 1, 1, 16, 0, 16, 0);
                Ui.Size(Ui.Label(w.Content, "在线加成随时间衰减，每个直播间每 15 游戏分钟可送一次，效果受上限限制。", 16, color: Ui.Dim), -1, 25);
                var actions = Ui.Row(w.Content, 52, 10);
                Ui.Size(Ui.Button(actions, "取消", w.Close, 18, Ui.ButtonSecondary), 180, 52);
                var send = Ui.Size(Ui.Button(actions, $"确认送出 · 扣除 ¥{selection:N0}", () =>
                {
                    if (!S.TipKolRoom(person, selected.Yuan, sessionId)) return;
                    w.Close();
                    viewer.Rebuild();
                    PlayKolGiftFx(viewer, watch, selected);
                }, 20, Ui.ButtonHot, S.Ledger.CanAfford(Money.FromYuan(selection))), 0, 52, 1);
                send.name = "KolConfirmGift";
            }, scrollContent: false));
        }

        private static void BuildKolGiftCard(Transform parent, KolGift gift, bool selected, bool affordable, System.Action select)
        {
            Color fill = selected ? Ui.SelectedButton(true) : ArtDirection.Hex("F8F4EC");
            var button = Ui.Size(Ui.Button(parent, "", affordable ? select : null, 17, fill, affordable), 0, -1, 1);
            button.name = "KolGift_" + gift.Yuan;
            Ui.FlatBorder(button.image, selected ? ArtDirection.Hex("A97527") : ArtDirection.Hex("C9BFAC"), selected ? 2 : 1);
            var plate = Ui.Rect(button.transform, "KolGiftCardContents").Fill();
            if (!affordable) plate.gameObject.AddComponent<CanvasGroup>().alpha = .58f;
            var tierTint = KolGiftTierColors[gift.Tier - 1];
            var tier = Ui.FlatPanel(plate, "Tier", tierTint, tierTint);
            tier.raycastTarget = false;
            tier.rectTransform.Anchor(0, 1, 0, 1, 12, -40, -72, 12);
            Bold(Ui.Label(tier.transform, KolGiftTiers[gift.Tier - 1], 16, TextAnchor.MiddleCenter, Color.white)).rectTransform.Fill();

            Color circleInk = selected ? ArtDirection.Hex("FAE5AA") : ArtDirection.Hex("EDE8DC");
            var circle = Ui.Rect(plate, "GiftMedallion").Anchor(0, 1, 0, 1, 12, -138, -102, 48);
            var disk = AddGiftParticles(circle, KolGiftParticles.DiscStyle);
            disk.color = circleInk;
            disk.Progress = 1;
            AddKolGiftArtwork(circle, gift)?.Fill(2);

            var title = Bold(Ui.Label(plate, gift.Name, 24));
            title.rectTransform.Anchor(0, 1, 1, 1, 115, -46, 10, 10);
            string price = $"¥{gift.Yuan:N0}" + (affordable ? "" : "  <size=16>现金不足</size>");
            Bold(Ui.Label(plate, price, 22, color: ArtDirection.Hex("A66520")))
                .rectTransform.Anchor(0, 1, 1, 1, 115, -79, 10, 46);

            var values = Ui.Row(plate, 30, 4).Anchor(0, 1, 1, 1, 115, -116, 8, 86);
            values.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            AddStat($"人气 +{gift.Heat}");
            AddStat($"粉丝 +{gift.Followers}");
            AddStat($"在线 +{gift.Audience}");

            var divider = Ui.Panel(plate, "GiftDivider", ArtDirection.Hex("C9BFAC"));
            divider.raycastTarget = false;
            divider.rectTransform.Anchor(0, 1, 1, 1, 12, -146, 12, 145);
            var effect = Ui.Label(plate, $"<b><color=#A66520>★ 特效：</color></b>{gift.Effect}", 16, TextAnchor.UpperLeft);
            effect.verticalOverflow = VerticalWrapMode.Truncate;
            effect.rectTransform.Anchor(0, 0, 1, 1, 12, 5, 12, 151);

            void AddStat(string text)
            {
                Color bg = selected ? ArtDirection.Hex("FFF1CE") : ArtDirection.Hex("EAE4D9");
                var stat = Ui.FlatPanel(values, "GiftStat", bg, bg);
                stat.raycastTarget = false;
                Ui.Size(stat, 0, 28, 1);
                var label = Ui.Label(stat.transform, text, 16, TextAnchor.MiddleCenter, Ui.Accent);
                label.rectTransform.Fill();
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
            }
        }

        private static RectTransform AddKolGiftArtwork(Transform parent, KolGift gift)
        {
            var texture = Resources.Load<Texture2D>("KolStudio/Gifts/" + gift.IconKey);
            if (texture == null) return null;
            var art = Ui.Rect(parent, "GiftArtwork").gameObject.AddComponent<RawImage>();
            art.texture = texture;
            art.raycastTarget = false;
            return art.rectTransform;
        }
    }
}
