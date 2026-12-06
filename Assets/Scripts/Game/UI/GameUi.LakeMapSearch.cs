using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private sealed partial class LakeMapPage
        {
            [Flags]
            private enum MapFilter { All = 0, Shopping = 1, Leisure = 2, Service = 4, Mine = 8 }

            private static readonly (MapFilter Filter, string Label)[] MapFilters =
            {
                (MapFilter.All, "全部"), (MapFilter.Shopping, "购物"), (MapFilter.Leisure, "休闲"),
                (MapFilter.Service, "服务"), (MapFilter.Mine, "我的")
            };
            private MapFilter _filter;
            private string _searchText = "";
            private InputField _mapSearch;
            private RectTransform _searchResults, _filterDots;
            private bool _searchOpen;
            private int _searchEscapedFrame = -1;
            private static readonly HashSet<string> ExtraSearchVenues = new();

            private bool MatchesFilter(Badge badge) => _filter == MapFilter.All || (_filter & badge.Filter) != 0;

            private static UiIcon MapPlaceIcon(MapFilter filter, Place place)
            {
                if ((filter & MapFilter.Shopping) != 0) return UiIcon.OnlineShopping;
                if ((filter & MapFilter.Leisure) != 0) return UiIcon.Leisure;
                if ((filter & MapFilter.Service) != 0) return UiIcon.PublicServices;
                return (filter & MapFilter.Mine) != 0 ? (place.Kind == PlaceKind.Home ? UiIcon.Home : UiIcon.Shop) : UiIcon.None;
            }

            private string MapSearchText(Place place, MapFilter filter)
            {
                var entry = _ui.BuildDestinationEntry(place, ExtraSearchVenues);
                var labels = MapFilters.Where(f => (filter & f.Filter) != 0)
                    .SelectMany(f => new[] { f.Label, GameText.Translate(f.Label) });
                string keywords = place.Business switch
                {
                    "venue_restaurant" => "餐馆 饭店 restaurant",
                    GameSession.BankBusiness => "银行 bank",
                    GameSession.HospitalBusiness => "医院 hospital",
                    _ => ""
                };
                return string.Join(" ", _ui.LocalizedPlaceTitle(place), Session.PlaceTitle(place), entry.SearchText,
                    place.Business, keywords, string.Join(" ", labels));
            }

            private void BuildFilterChips(RectTransform map)
            {
                _filterDots = Ui.Rect(map, "MapFilteredDots").Fill();
                _filterDots.SetAsFirstSibling();
                var chips = Ui.Row(map, 38, 6).GetComponent<RectTransform>().Anchor(0, 1, 0, 1, 10, -48, -640, -10);
                var buttons = new Button[MapFilters.Length];
                for (int i = 0; i < MapFilters.Length; i++)
                {
                    var (type, label) = MapFilters[i];
                    string text = GameText.Translate(label);
                    if (type != MapFilter.All) text += " " + _badges.Count(b => (b.Filter & type) != 0);
                    buttons[i] = Ui.Tab(chips, text, () =>
                    {
                        _filter = type == MapFilter.All ? MapFilter.All : _filter ^ type;
                        ShowActiveChips();
                        RefreshMap();
                    }, false, 94);
                    FitMapButton(buttons[i], 82, 38);
                }
                ShowActiveChips();

                void ShowActiveChips()
                {
                    for (int i = 0; i < buttons.Length; i++)
                    {
                        var type = MapFilters[i].Filter;
                        bool active = type == MapFilter.All ? _filter == MapFilter.All : (_filter & type) != 0;
                        Ui.SetButtonFill(buttons[i], active ? Ui.ButtonHot : Ui.ButtonBg, amberSelected: active);
                    }
                }
            }

            private void DrawFilteredDot(Badge badge)
            {
                if (badge.Plate != null) badge.Plate.gameObject.SetActive(false);
                var at = _view.Project(badge.Roof);
                if (at.x < 3 || at.y < 3 || at.x > _view.Width - 3 || at.y > _view.Height - 3) return;
                if (badge.Dot == null)
                {
                    badge.Dot = AgencyBlock(_filterDots, "FilteredPlace", new Color(.27f, .27f, .25f, .35f), 0, 0, 7, 7);
                    badge.Dot.sprite = CircleSprite();
                    badge.Dot.raycastTarget = false;
                }
                AgencyAt(badge.Dot.rectTransform, at.x - 3.5f, at.y - 3.5f, 7, 7);
                badge.Dot.gameObject.SetActive(true);
            }

            private InputField BuildSearchBox(Transform tabs)
            {
                var field = Ui.TextInput(tabs, _searchText, GameText.Translate("搜索地点"), null);
                Ui.Size(field, 220, 40).name = "LakeMapSearch";
                var ink = Ui.Dim;
                var glass = Ui.Rect(field.transform, "MagnifyingGlass").Anchor(0, .5f, 0, .5f, 10, -8, -26, -8);
                var lens = Ui.Rect(glass, "Lens").Anchor(0, .20f, .80f, 1).gameObject.AddComponent<Image>();
                lens.sprite = CircleSprite(); lens.color = ink; lens.raycastTarget = false;
                var hole = Ui.Rect(lens.transform, "LensCentre").Anchor(.20f, .20f, .80f, .80f).gameObject.AddComponent<Image>();
                hole.sprite = CircleSprite(); hole.color = field.image.color; hole.raycastTarget = false;
                var handle = Ui.Rect(glass, "Handle").Anchor(.66f, .11f, 1, .29f).gameObject.AddComponent<Image>();
                handle.rectTransform.localRotation = Quaternion.Euler(0, 0, -42);
                handle.color = ink; handle.raycastTarget = false;
                field.textComponent.rectTransform.Anchor(0,0,1,1,33,4,8,4);
                ((RectTransform)field.placeholder.transform).Anchor(0,0,1,1,33,4,8,4);
                return field;
            }

            private void BuildSearchResults(RectTransform map, InputField field)
            {
                _mapSearch = field;
                var rect = (RectTransform)field.transform;
                const float width = 345;
                float right = map.InverseTransformPoint(rect.TransformPoint(new Vector3(rect.rect.xMax, 0))).x - map.rect.xMin;
                float left = Mathf.Clamp(right - width, 0, Mathf.Max(0, map.rect.width - width));
                _searchResults = Ui.FlatPanel(map, "LakeMapResults", Ui.PanelBg).rectTransform;
                _searchResults.anchorMin = _searchResults.anchorMax = Vector2.up;
                _searchResults.pivot = Vector2.up;
                _searchResults.anchoredPosition = new Vector2(left, -5);
                _searchResults.sizeDelta = new Vector2(width, 0);
                Ui.VList(_searchResults, 3, 5);
                field.onValueChanged.AddListener(query =>
                {
                    _searchText = query;
                    _searchOpen = !string.IsNullOrWhiteSpace(query);
                    RefreshSearchResults();
                });
                field.onEndEdit.AddListener(_ =>
                {
                    if (field.wasCanceled) { CancelSearch(); _searchEscapedFrame = Time.frameCount; return; }
                    if (_searchOpen && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
                        OpenSearchResult(SearchMatches().FirstOrDefault());
                });
                RefreshSearchResults();
            }

            private Badge[] SearchMatches()
            {
                string term = _searchText.Trim();
                if (term.Length == 0) return Array.Empty<Badge>();
                return _badges.Where(b => b.SearchText.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                    .OrderByDescending(b => b.Name.StartsWith(term, StringComparison.OrdinalIgnoreCase))
                    .ThenBy(b => b.Tier).ThenBy(b => b.Name).Take(6).ToArray();
            }

            private void RefreshSearchResults()
            {
                if (_searchResults == null) return;
                Ui.Clear(_searchResults);
                _searchResults.gameObject.SetActive(_searchOpen);
                if (!_searchOpen) return;
                var matches = SearchMatches();
                _searchResults.sizeDelta = new Vector2(_searchResults.sizeDelta.x, 10 + Mathf.Max(1, matches.Length) * 46);
                if (matches.Length == 0) Ui.Size(Ui.Label(_searchResults, GameText.Translate("未找到地点"), 16, TextAnchor.MiddleCenter), -1, 43);
                foreach (var badge in matches)
                {
                    var option = Ui.Size(Ui.Button(_searchResults, "", () => OpenSearchResult(badge), 17, Ui.ButtonBg), -1, 43);
                    var icon = Ui.PlaceArtwork(option.transform, Session.PlaceCategoryOf(badge.Place), badge.Tier + 1);
                    if (icon != null) icon.rectTransform.Anchor(0, .5f, 0, .5f, 6, -13, -32, -13);
                    var name = Ui.Label(option.transform, badge.Name, 16);
                    name.resizeTextForBestFit = true; name.resizeTextMinSize = 12; name.resizeTextMaxSize = 17;
                    name.rectTransform.Anchor(0, 0, .74f, 1, 39, 2, 4, 2);
                    var district = Ui.Label(option.transform, GameText.Translate(GameSession.DistrictName(badge.Tier)), 14, TextAnchor.MiddleRight, Ui.Dim);
                    district.resizeTextForBestFit = true; district.resizeTextMinSize = 11; district.resizeTextMaxSize = 15;
                    district.rectTransform.Anchor(.73f, 0, 1, 1, 0, 2, 7, 2);
                }
            }

            private void OpenSearchResult(Badge badge)
            {
                if (badge == null) return;
                _searchOpen = false;
                _searchResults.gameObject.SetActive(false);
                if (_mapSearch.isFocused) EventSystem.current?.SetSelectedGameObject(null);
                Select(badge.Place.Id);
                if (_mode == WholeCityMode) _view.CenterNavigator(badge.Roof, 26);
            }

            internal bool CancelSearch()
            {
                bool wasCancelled = _searchEscapedFrame == Time.frameCount;
                _searchEscapedFrame = -1;
                if (_mapSearch == null || (!_searchOpen && !_mapSearch.isFocused && _searchText.Length == 0 && !wasCancelled)) return false;
                _searchText = "";
                _searchOpen = false;
                _mapSearch.SetTextWithoutNotify("");
                _searchResults.gameObject.SetActive(false);
                if (_mapSearch.isFocused) EventSystem.current?.SetSelectedGameObject(null);
                return true;
            }
        }
    }
}
