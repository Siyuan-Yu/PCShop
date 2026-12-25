using System.Linq;
using PCShopSell.Core.Shop;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        // Reuse the HUD's icon sizing and fallback to the full caption in narrow layouts.
        private static Button WithArt(Button button, UiIcon icon, int size = 30)
        {
            Ui.ButtonArtwork(button, icon, size: size, centered: true);
            return button;
        }

        private static Image ScaleBar(RectTransform parent, string name, float fraction, Color ink)
        {
            var track = Ui.Meter(parent, name, ink, out var fill);
            fill.rectTransform.Anchor(0, 0, Mathf.Clamp01(fraction), 1);
            track.GetComponent<Image>().raycastTarget = fill.raycastTarget = false;
            return fill;
        }

        private static void TrafficBars(RectTransform box, int visits, int lost, int peak)
        {
            // These are independent counts. Someone can leave after midnight.
            void Lane(float y, int n, Color ink)
            {
                var bar = ScaleBar(box, "Volume", n / (float)Mathf.Max(1,peak), ink);
                ((RectTransform)bar.transform.parent).Anchor(0,y,1,y,0,-7,46,-7);
                Ui.Label(box, n.ToString("N0"), 17, TextAnchor.MiddleRight, ink)
                    .rectTransform.Anchor(1,y,1,y,-48,-14,0,-14);
            }
            Lane(.72f, visits, Ui.Good);
            Lane(.28f, lost, Ui.Warn);
        }

        private static readonly Color[] LossTints =
        {
            new Color32(184,84,56,255), new Color32(209,152,58,255),
            new Color32(65,119,109,255), new Color32(120,99,143,255),
            new Color32(90,114,145,255), new Color32(160,114,79,255)
        };

        // Fixed-height readings keep signed amounts aligned across columns.
        private static Text Reading(Transform row, UiIcon icon, string title, string value, Color ink, float height = 77)
        {
            var tile = Ui.Size(Ui.FlatPanel(row, "Reading", Ui.FlatWell), 0, height, 1).rectTransform;
            Ui.Artwork(tile,icon)?.rectTransform.Anchor(0,.5f,0,.5f,10,-20,-50,-20);
            var caption = Ui.Label(tile, GameText.Translate(title),16,TextAnchor.MiddleLeft,Ui.Dim);
            caption.rectTransform.Anchor(0,.53f,1,1,60,0,7,4);
            FitText(caption,14,16);
            var figure = Ui.Label(tile,value,21,TextAnchor.MiddleLeft,ink);
            figure.fontStyle = FontStyle.Bold;
            figure.rectTransform.Anchor(0,0,1,.56f,60,5,7,0);
            FitText(figure,14,21);
            return figure;
        }

        private static void KeyDot(Transform parent,Color tint)
        {
            var slot = Ui.Size(Ui.Rect(parent,"Key"),16,16);
            var key = Ui.Panel(slot,"Tint",tint);
            key.raycastTarget = false;
            key.rectTransform.Anchor(0,.5f,1,.5f,0,-8,0,-8);
            Ui.Round(key);
        }

        private static void ReadBar(Transform parent, string title, string amount, double ratio, Color tint,
            int left = 155, int right = 165)
        {
            var row = Ui.Row(parent,34,9);
            var label = Ui.Size(Ui.Label(row,GameText.Translate(title),17),left,34);
            FitText(label,14,17);
            var lane = Ui.Size(Ui.Rect(row,"ValueScale"),0,34,1);
            var fill = ScaleBar(lane,"Value",(float)ratio,tint);
            ((RectTransform)fill.transform.parent).Anchor(0,.5f,1,.5f,0,-7,0,-7);
            var figure = Ui.Size(Ui.Label(row,amount,17,TextAnchor.MiddleRight),right,34);
            FitText(figure,14,17);
        }

        // Sectors share the same palette as their rows. Reuse the images while dragging.
        private static Image[] AccountRing(RectTransform host, string title, Color[] colors, Color paper)
        {
            var sectors = new Image[colors.Length];
            ChartSlice(host,0,1,Ui.FlatCardEdge);
            for (int i=0; i<colors.Length; i++) sectors[i] = ChartSlice(host,0,1,colors[i]);
            var middle = Ui.Rect(host,"Centre").Fill(20);
            ChartSlice(middle,0,1,paper);
            var text = Ui.Label(middle, title,20,TextAnchor.MiddleCenter,Ui.Accent);
            text.rectTransform.Fill(8);
            text.fontStyle = FontStyle.Bold;
            FitText(text,14,20);
            return sectors;
        }

        private static void SetRing(Image[] sectors, params long[] parts)
        {
            double total = parts.Sum(value => System.Math.Max(0d,value));
            float start = 0;
            for (int i=0; i<sectors.Length; i++)
            {
                float fraction = total > 0 && i<parts.Length ? (float)(System.Math.Max(0,parts[i])/total) : 0;
                sectors[i].rectTransform.localRotation = Quaternion.Euler(0,0,-360*start);
                sectors[i].fillAmount = fraction;
                start += fraction;
            }
        }

        private static Image ChartSlice(Transform parent, float start, float fraction, Color tint)
        {
            if (fraction <= 0) return null;
            var sector = Ui.Rect(parent,"Sector").Fill().gameObject.AddComponent<Image>();
            sector.sprite = CircleSprite();
            sector.type = Image.Type.Filled;
            sector.fillMethod = Image.FillMethod.Radial360;
            sector.fillOrigin = (int)Image.Origin360.Top;
            sector.fillClockwise = true;
            sector.fillAmount = Mathf.Clamp01(fraction);
            sector.rectTransform.localRotation = Quaternion.Euler(0,0,-360*start);
            sector.color = tint;
            sector.raycastTarget = false;
            return sector;
        }

        private static void LossBreakdown(Transform parent, ShopVisitDetail[] lost)
        {
            var reasons = lost.GroupBy(v => v.Reason).OrderByDescending(g => g.Count()).ToArray();
            if (reasons.Length == 0) return;
            var card = Ui.Size(Ui.FlatPanel(parent,"LossBreakdown", Ui.FlatWell), -1,
                Mathf.Max(134, 24 + 36*((reasons.Length+1)/2))).rectTransform;
            var ring = Ui.Rect(card,"LossRing").Anchor(0,.5f,0,.5f,16,-54,-124,-54);
            float start = 0;
            for (int i=0; i<reasons.Length; ++i)
            {
                int n = reasons[i].Count();
                var tint = LossTints[i % LossTints.Length];
                float fraction = (float)n / lost.Length;
                ChartSlice(ring, start, fraction, tint);
                start += fraction;
                float dy = 18 * ((reasons.Length-1)/2) - 36*(i/2);
                var item = Ui.Rect(card,"Reason").Anchor(i%2==0 ? .20f : .60f,.5f,i%2==0 ? .60f : 1,.5f,6,dy-17,12,-dy-17);
                Ui.Panel(item,"Key",tint).rectTransform.Anchor(0,.5f,0,.5f,0,-8,-16,-8);
                var reason = Ui.Label(item, GameText.Translate(ShopLossText(reasons[i].Key)),17);
                reason.rectTransform.Anchor(0,0,1,1,24,0,62,0);
                FitText(reason,14,17);
                Ui.Label(item,$"<b>{n}</b> 人",17,TextAnchor.MiddleRight).rectTransform.Anchor(1,0,1,1,-62,0,0,0);
            }
            var hole = Ui.Rect(ring,"Centre").Fill(15);
            ChartSlice(hole,0,1,Ui.FlatWell);
            Ui.Label(hole,$"<b>{lost.Length}</b>",26,TextAnchor.MiddleCenter).rectTransform.Fill();
        }
    }
}
