using System;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private sealed partial class LakeMapPage
        {
            private int _revealTier = -1, _builtAccessTier;
            private float _revealStarted, _revealElapsed;
            private CanvasGroup _ribbon;
            private readonly RectTransform[] _districtLabels = new RectTransform[4];
            private DistrictMapOutline _outline;

            private string LockedDistrictCopy(int tier) => GameSession.FirstChapterTrial
                ? GameText.Translate("试玩版暂未开放") : GameText.Translate(Session.DistrictAccessBlocker(tier));

            private void PrepareUnlock()
            {
                _builtAccessTier = Session.DistrictAccessTier;
                if (_revealTier >= 0 || !Session.City.IsLakeCity || _builtAccessTier <= Session.MapFogSeenTier) return;
                _mode = _builtAccessTier;
                _selected = null;
                _centerPlayer = _showRoute = false;
                if (!_ui.CanAnimateUi)
                {
                    Session.AcknowledgeMapFog();
                    _ui.Toast(GameText.Format("{0}已开放", GameText.Translate(GameSession.DistrictName(_mode))));
                    return;
                }
                _revealTier = _mode;
                _revealStarted = Time.unscaledTime;
                _revealElapsed = 0;
            }

            private void BuildDistrictMapOverlay(RectTransform map)
            {
                var outlines = Ui.Rect(map, "DistrictOutlines").Fill();
                outlines.gameObject.AddComponent<CanvasRenderer>();
                _outline = outlines.gameObject.AddComponent<DistrictMapOutline>();
                _outline.transform.SetAsFirstSibling();
                _outline.raycastTarget = false;
                _outline.color = new Color(.91f, .73f, .37f, .20f);
                Array.Clear(_districtLabels, 0, _districtLabels.Length);
                _ribbon = null;
                for (int i = 0; i < 4; i++)
                {
                    if (_view.DistrictWorldBounds(i) == null) continue;
                    bool locked = !Session.DistrictRoadOpen(i);
                    if (_mode != WholeCityMode && !(locked && _mode == i)) continue;
                    var card = Ui.FlatPanel(_pinLayer, "DistrictLabel_" + i, Ui.ButtonBg);
                    card.raycastTarget = false;
                    Ui.Label(card.transform, GameText.Translate(GameSession.DistrictName(i)), 18,
                        TextAnchor.MiddleCenter, Ui.TextColor).rectTransform.Anchor(0, locked ? .52f : 0, 1, 1);
                    if (locked) AddMapLock(card.transform, .24f, .77f);
                    if (locked)
                        Ui.Label(card.transform, _mode == WholeCityMode ? GameText.Translate(GameSession.FirstChapterTrial
                            ? "试玩版暂未开放" : "尚未开放") : LockedDistrictCopy(i), 15,
                            TextAnchor.MiddleCenter, Ui.Dim).rectTransform.Anchor(0, 0, 1, .52f, 7, 0, 7, 0);
                    _districtLabels[i] = card.rectTransform;
                }
                if (_revealTier < 0) return;
                var ribbon = Ui.FlatPanel(map, "MapDistrictUnlocked", Ui.ButtonHot);
                ribbon.raycastTarget = false;
                ribbon.rectTransform.Anchor(.33f, 1, .67f, 1, 0, -99, 0, 18);
                Ui.Label(ribbon.transform, GameText.Format("{0}已开放", GameText.Translate(GameSession.DistrictName(_revealTier))),
                    23, TextAnchor.MiddleCenter, Ui.ChromeInk).rectTransform.Anchor(0, .47f, 1, 1);
                Ui.Label(ribbon.transform, GameText.Translate("新的地点可以前往"),
                    17, TextAnchor.MiddleCenter, Ui.ChromeInk).rectTransform.Anchor(0, 0, 1, .47f);
                _ribbon = ribbon.gameObject.AddComponent<CanvasGroup>();
                _ribbon.blocksRaycasts = false;
                _ribbon.gameObject.SetActive(false);
            }

            private void PositionDistrictMapOverlay()
            {
                for (int tier = 0; tier < 4; tier++)
                {
                    if (_view.DistrictWorldBounds(tier) is not Bounds area) continue;
                    bool open = Session.DistrictRoadOpen(tier);
                    _outline?.SetArea(tier, area, _view, open && _mode == WholeCityMode);
                    var label = _districtLabels[tier];
                    if (label == null) continue;
                    var anchor = _view.Project(new Vector3(area.center.x, 0, area.center.z));
                    bool visible = anchor.x >= 0 && anchor.y >= 0 && anchor.x <= _view.Width && anchor.y <= _view.Height
                        && (_mode != WholeCityMode || _view.Zoom < 3.6f);
                    label.gameObject.SetActive(visible);
                    if (!visible) continue;
                    float width = _mode != WholeCityMode ? 450 : open ? 95 : 178;
                    float height = open ? 31 : 58;
                    var box = new Rect(anchor.x - width / 2, anchor.y - height / 2, width, height);
                    AgencyAt(label, box.x, box.y, width, height);
                    _occupied.Add(box);
                }
                _outline?.SetVerticesDirty();
            }

            private void UpdateUnlock()
            {
                if (_builtAccessTier != Session.DistrictAccessTier)
                {
                    FinishUnlock();
                    _window.RequestRebuild();
                    return;
                }
                if (_revealTier < 0) return;
                _revealElapsed = Time.unscaledTime - _revealStarted;
                if (_revealElapsed >= 3.2f) { FinishUnlock(); return; }
                if (_revealElapsed < .87f || Time.frameCount % 3 == 0)
                    _view.ShowFogDissolve(_revealTier, _revealElapsed);
                if (_ribbon != null)
                {
                    _ribbon.gameObject.SetActive(_revealElapsed >= .5f && _revealElapsed < 3.10f);
                    float arrive = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.5f, .83f, _revealElapsed));
                    _ribbon.transform.localScale = Vector3.one * (.86f + .14f * arrive);
                    _ribbon.alpha = arrive * (1 - Mathf.InverseLerp(2.53f, 3.10f, _revealElapsed));
                }
                RefreshMap();
            }

            internal void FinishUnlock()
            {
                if (_revealTier < 0) return;
                int tier = _revealTier;
                _revealTier = -1;
                Session.AcknowledgeMapFog(tier);
                if (_view == null || _window.Closed) return;
                _view.FinishFogDissolve(tier);
                if (_ribbon != null) _ribbon.gameObject.SetActive(false);
                RefreshMap();
            }

            private float BadgeReveal(Badge badge)
            {
                if (badge.Tier != _revealTier) return 1;
                float start = 1f + Mathf.Min(1.3f, .04f * badge.RevealOrder);
                return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, start + .18f, _revealElapsed));
            }

            private static void AddMapLock(Transform parent, float x, float y)
            {
                var glyph = Ui.Rect(parent, "Locked").Anchor(x, y, x, y, -7, -8, -7, -8);
                Piece(.11f, .02f, .89f, .61f);
                Piece(.22f, .59f, .37f, .93f);
                Piece(.63f, .59f, .78f, .93f);
                Piece(.29f, .87f, .71f, 1);
                void Piece(float left, float bottom, float right, float top)
                {
                    var ink = Ui.Rect(glyph, "Lock shape").Anchor(left, bottom, right, top).gameObject.AddComponent<Image>();
                    ink.color = Ui.Accent;
                    ink.raycastTarget = false;
                }
            }
        }

        [RequireComponent(typeof(CanvasRenderer))]
        private sealed class DistrictMapOutline : MaskableGraphic
        {
            private readonly Vector2[,] _points = new Vector2[4, 4];
            private readonly bool[] _visible = new bool[4];
            internal void SetArea(int tier, Bounds b, AgencyStreetMap camera, bool visible)
            {
                _visible[tier] = visible;
                if (!visible) return;
                _points[tier, 0] = camera.Project(new Vector3(b.min.x, 1, b.min.z));
                _points[tier, 1] = camera.Project(new Vector3(b.min.x, 1, b.max.z));
                _points[tier, 2] = camera.Project(new Vector3(b.max.x, 1, b.max.z));
                _points[tier, 3] = camera.Project(new Vector3(b.max.x, 1, b.min.z));
            }
            protected override void OnPopulateMesh(VertexHelper helper)
            {
                helper.Clear();
                var rect = rectTransform.rect;
                for (int tier = 0; tier < 4; tier++)
                {
                    if (!_visible[tier]) continue;
                    for (int i = 0; i < 4; i++)
                    {
                        var a = _points[tier, i];
                        var delta = _points[tier, (i + 1) % 4] - a;
                        var unit = delta.normalized;
                        var cross = new Vector2(-unit.y, unit.x);
                        float length = delta.magnitude;
                        for (float at = 0; at < length; at += 13)
                        {
                            var p = a + unit * at;
                            if (p.x < -9 || p.y < -9 || p.x > rect.width + 9 || p.y > rect.height + 9) continue;
                            var q = p + unit * Mathf.Min(8, length - at);
                            Vector2 Local(Vector2 point) => new Vector2(rect.xMin + point.x, rect.yMax - point.y);
                            int first = helper.currentVertCount;
                            helper.AddVert(Local(p - cross), color, Vector2.zero);
                            helper.AddVert(Local(p + cross), color, Vector2.zero);
                            helper.AddVert(Local(q + cross), color, Vector2.zero);
                            helper.AddVert(Local(q - cross), color, Vector2.zero);
                            helper.AddTriangle(first, first + 1, first + 2);
                            helper.AddTriangle(first, first + 2, first + 3);
                        }
                    }
                }
            }
        }
    }
}
