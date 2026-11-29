using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    // The approved 1672 × 941 artboard. Scale its controls and typography together at both entry points.
    internal sealed class StockExchangeLayout : UIBehaviour
    {
        internal const float Width = 1672, Height = 941;
        private RectTransform _artboard;

        internal static RectTransform Create(RectTransform viewport)
        {
            var fit = viewport.gameObject.AddComponent<StockExchangeLayout>();
            var board = fit._artboard = Ui.Rect(viewport, "StockArtboard");
            board.anchorMin = board.anchorMax = board.pivot = new Vector2(.5f, .5f);
            board.sizeDelta = new Vector2(Width, Height);
            fit.OnRectTransformDimensionsChange();
            return board;
        }

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            if (_artboard == null) return;
            var bounds = ((RectTransform)transform).rect;
            float scale = Mathf.Min(bounds.width / Width, bounds.height / Height);
            if (scale > 0) _artboard.localScale = new Vector3(scale, scale, 1);
        }

        internal static RectTransform Place(Component item, float x, float y, float width, float height)
        {
            var rect = (RectTransform)item.transform;
            rect.Anchor(0, 1, 0, 1, x, -y - height, -x - width, y);
            return rect;
        }

        internal enum Plate
        {
            Tab, TabActive, Paper, Selected, Key, KeyOff, Quantity, QuantityActive, Secondary, Execute,
            Pane, Plot, Accounts, Columns, Header, History, Loss, Gain, GainLarge, Disabled
        }

        private const int Tile = 56;
        private static readonly int[] Corners = { 16,16,12,12,9,8,7,7,11,11,14,9,7,10,13,12,10,10,6,10 };
        private static readonly Sprite[] Plates = new Sprite[Corners.Length];
        private static Texture2D _atlas;

        private static Sprite SpriteFor(Plate plate)
        {
            int i = (int)plate;
            if (Plates[i] != null) return Plates[i];
            if (_atlas == null) _atlas = Resources.Load<Texture2D>("UiArt/StockExchangePlates");
            int radius = Corners[i];
            var region = new Rect(i % 5 * Tile, _atlas.height - (i / 5 + 1) * Tile, Tile, Tile);
            Plates[i] = Sprite.Create(_atlas, region, new Vector2(.5f, .5f), 100, 0,
                SpriteMeshType.FullRect, Vector4.one * radius);
            Plates[i].name = "Securities " + plate;
            return Plates[i];
        }

        internal static void Button(Button button, Plate plate)
        {
            Ui.SetButtonPlate(button, SpriteFor(plate), SpriteFor(plate == Plate.Key ? Plate.KeyOff : Plate.Disabled));
            var caption = button.GetComponentInChildren<Text>();
            caption.rectTransform.Anchor(0, 0, 1, 1, 4, 7, 4, 0);
            bool lightKey = plate == Plate.Paper || plate == Plate.Key || plate == Plate.Selected || plate == Plate.Tab || plate == Plate.TabActive;
            var weight = caption.GetComponent<Shadow>();
            if (lightKey)
            {
                Ui.UseCaptionInk(button, new Color32(23, 20, 16, 255));
                // A fractional overprint gives the light keys the medium-weight ink of the reference.
                if (weight == null)
                {
                    weight = caption.gameObject.AddComponent<Shadow>();
                    weight.effectColor = new Color(.09f, .08f, .06f, .55f);
                    weight.effectDistance = new Vector2(.35f, 0);
                }
            }
            if (weight != null) weight.enabled = lightKey;
        }

        internal static Image Surface(Transform parent, Plate plate)
        {
            if (parent.TryGetComponent<Outline>(out var outline)) outline.enabled = false;
            var rt = Ui.Rect(parent, "Plate").Fill();
            rt.SetAsFirstSibling();
            rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = SpriteFor(plate);
            image.type = Image.Type.Sliced;
            image.raycastTarget = false;
            return image;
        }

        internal static void SurfaceImage(Image image, Plate plate)
        {
            image.sprite = SpriteFor(plate);
            image.type = Image.Type.Sliced;
            image.color = Color.white;
        }
    }
}
