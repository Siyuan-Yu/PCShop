using System;
using PCShopSell.Core.Common;
using PCShopSell.Core.Time;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        public void OpenSaveMenu()
        {
            if (!S.CanSave)
            {
                Toast(L("cannot_save"));
                return;
            }
            if (S.IsCityLifeTest)
            {
                Toast(L(_ctrl.SaveGame() ? "saved" : "save_failed"));
                return;
            }
            OpenSaveSlots(true, false);
        }

        public void OpenLoadMenu(bool confirmProgress = true) => OpenSaveSlots(false, confirmProgress);

        private void OpenSaveSlots(bool saving, bool confirmProgress)
        {
            string title = saving ? "save" : "load";
            const float windowWidth = 1480;
            const float cardHeight = 144;
            const float gap = 10;
            const float sidebarWidth = 250;
            var manualSlots = new SaveStore.SlotInfo[SaveStore.SlotCount + 1];
            var automatic = SaveStore.InspectSlot(automatic: true);
            int selected = 0;
            for (int slot = 1; slot <= SaveStore.SlotCount; slot++)
            {
                var info = manualSlots[slot] = SaveStore.InspectSlot(slot, automatic: false);
                if (saving)
                {
                    if (info.Exists && slot == _ctrl.ActiveSaveSlot) selected = slot;
                }
                else if (info.Readable && (selected == 0 || info.Stamp > manualSlots[selected].Stamp))
                    selected = slot;
            }

            OpenWindow(L(title), windowWidth, 780, w =>
            {
                MenuTitle(w, title);
                w.TimeStatusOverride = MainMenuOpen ? "" : null;
                float availableWidth = Mathf.Min(windowWidth, w.Root.rect.width - 32) - 28;
                bool sidebar = availableWidth >= 1210;
                float manualWidth = availableWidth - (sidebar ? sidebarWidth + gap : 0);
                int columns = Mathf.Clamp(Mathf.FloorToInt((manualWidth + gap) / (222 + gap)), 1, 5);
                int rows = (SaveStore.SlotCount + columns - 1) / columns;
                Transform manual = w.Content;
                Transform automaticParent, detailsParent;
                const float headerHeight = 34;
                float automaticHeight = automatic.Readable ? 202 : 106;
                const float detailsHeight = 274;
                int detailsSlot = selected;
                if (sidebar)
                {
                    var split = Ui.Row(w.Content, headerHeight + rows * (cardHeight + gap), gap);
                    var side = Ui.Rect(split, "SaveSidebar");
                    Ui.VList(side, gap, 0);
                    Ui.Size(side, sidebarWidth, -1, 0);
                    automaticParent = detailsParent = side;
                    var grid = Ui.Rect(split, "ManualSaves");
                    Ui.VList(grid, gap, 0);
                    Ui.Size(grid, 0, -1, 1);
                    manual = grid;
                }
                else
                {
                    var top = Ui.Row(w.Content, selected == 0 ? automaticHeight : detailsHeight, gap);
                    automaticParent = Ui.Size(Ui.Rect(top, "SaveSidebar"), 0, -1, 1);
                    detailsParent = selected == 0 ? automaticParent : Ui.Size(Ui.Rect(top, "SelectedSave"), 0, -1, 1);
                    Ui.VList((RectTransform)automaticParent, gap, 0);
                    if (detailsParent != automaticParent) Ui.VList((RectTransform)detailsParent, gap, 0);
                }
                BuildAutomaticSaveCard(automaticParent, automatic, automaticHeight, saving, confirmProgress);
                if (detailsSlot != 0)
                {
                    BuildSelectedSaveCard(detailsParent, w, manualSlots[detailsSlot], detailsHeight,
                        saving, confirmProgress, (info, position) => OpenActions(info, position, null));
                }

                var heading = Ui.Row(manual, headerHeight, gap);
                var section = Ui.Size(Ui.Label(heading, L("manual_save"), 22, TextAnchor.MiddleLeft, Ui.Accent), 0, -1, 1);
                section.fontStyle = FontStyle.Bold;
                if (Array.Exists(manualSlots, info => info?.Exists == true))
                    Ui.Size(Ui.Label(heading, L("save_slot_actions_hint"), 16, TextAnchor.MiddleRight, Ui.Dim), 0, -1, 1.6f);

                for (int firstSlot = 1; firstSlot <= SaveStore.SlotCount; firstSlot += columns)
                {
                    var row = Ui.Row(manual, cardHeight, gap);
                    for (int slot = firstSlot; slot < firstSlot + columns; slot++)
                    {
                        if (slot <= SaveStore.SlotCount)
                        {
                            var info = manualSlots[slot];
                            Ui.Size(BuildSaveSlot(row, w, info, saving, selected == slot,
                                () => { selected = info.Slot; w.Rebuild(); },
                                click => OpenActions(info, click.position, click.pressEventCamera)), 0, -1, 1);
                        }
                        else
                            Ui.Size(Ui.Rect(row, "SaveSlotSpacer"), 0, -1, 1);
                    }
                }

                void RefreshSelection(int slot)
                {
                    manualSlots[slot] = SaveStore.InspectSlot(slot, automatic: false);
                    selected = manualSlots[slot].Exists ? slot : 0;
                    w.Rebuild();
                    if (MainMenuOpen) _mainMenu.Rebuild();
                }

                void OpenActions(SaveStore.SlotInfo info, Vector2 position, Camera camera) =>
                    OpenSaveSlotActions(w, info, saving, confirmProgress, RefreshSelection, position, camera);
            }, allowDuringOpeningMeal: true, fitContent: true);
        }

        private RectTransform BuildSaveSlot(Transform row, Window window, SaveStore.SlotInfo info,
            bool saving, bool selected, Action select, Action<PointerEventData> openActions)
        {
            string number = info.Slot.ToString("00");
            string title = MenuLocalization.Format("save_slot_number", number);
            if (!info.Exists)
            {
                var empty = saving
                    ? (RectTransform)Ui.Button(row, "", () => SaveIntoSlot(window, info.Slot, number), bg: Ui.PanelBg).transform
                    : Ui.Rect(row, "EmptySaveSlot");
                var frame = Ui.Rect(empty, "SlotFrame").Fill(1).gameObject.AddComponent<SaveSlotDashedFrame>();
                frame.color = Ui.FlatButtonEdge;
                frame.raycastTarget = false;
                SaveSlotLine(empty, title, 16, 9, 23, Ui.Dim);
                if (saving)
                    SaveSlotLine(empty, "+", 30, 41, 36, Ui.Accent, TextAnchor.MiddleCenter);
                SaveSlotLine(empty, L(saving ? "save_in_empty_slot" : "empty_save_slot"), 17,
                    saving ? 81 : 56, 40, saving ? Ui.TextColor : Ui.Dim, TextAnchor.MiddleCenter);
                return empty;
            }

            var card = (RectTransform)Ui.Button(row, "", select, bg: Ui.SelectedButton(selected)).transform;
            card.gameObject.AddComponent<SaveSlotPointerClick>().Click = click =>
            {
                if (click.button == PointerEventData.InputButton.Right) openActions(click);
            };
            SaveSlotLine(card, title, 17, 9, 23, Ui.Accent);
            if (_ctrl.ActiveSaveSlot == info.Slot)
                SaveSlotLine(card, L("current_save_slot"), 15, 9, 23, Ui.Accent, TextAnchor.MiddleRight);
            if (!info.Readable)
            {
                SaveSlotLine(card, L("unreadable_save_slot"), 18, 40, 72, Ui.Warn);
                return card;
            }

            var name = SaveSlotLine(card, string.IsNullOrEmpty(info.Name) ? SaveSlotPlace(info) : info.Name, 20, 33, 47);
            name.fontStyle = FontStyle.Bold;
            FitSlotText(name, 17);
            FitSlotText(SaveSlotLine(card, SaveGameTime(info), 16, 80, 21, Ui.Dim), 15);
            FitSlotText(SaveSlotCash(card, info, 98, 38), 20);
            return card;
        }

        private void BuildAutomaticSaveCard(Transform parent, SaveStore.SlotInfo info, float height, bool saving, bool confirmProgress)
        {
            var card = Ui.Size(Ui.FlatPanel(parent, "AutomaticSave", Ui.FlatWell), -1, height).rectTransform;
            var heading = Ui.Panel(card, "AutomaticSaveTitle", Ui.ButtonHot);
            heading.raycastTarget = false;
            heading.rectTransform.Anchor(0, 1, 1, 1, 12, -50, 12, 10);
            Ui.Label(heading.transform, L("auto_save"), 19, TextAnchor.MiddleLeft, Ui.ChromeInk)
                .rectTransform.Anchor(0, 0, 1, 1, 14, 6, 14, 6);
            if (info.Readable)
            {
                FitSlotText(SaveSlotLine(card, SaveSlotPlace(info), 19, 54, 28), 17);
                FitSlotText(SaveSlotLine(card, SaveGameTime(info), 16, 83, 23, Ui.Dim), 15);
                FitSlotText(SaveSlotCash(card, info, 107, 35), 20);
            }
            else
                SaveSlotLine(card, L(info.Exists ? "unreadable_save_slot" : "empty_save_slot"), 18, 52, 45,
                    info.Exists ? Ui.Warn : Ui.Dim);

            if (!saving && info.Readable)
            {
                var load = Ui.Button(card, L("load"), () => LoadSaveVersion(SaveStore.AutomaticSlot, info, confirmProgress),
                    19, Ui.ButtonHot);
                ((RectTransform)load.transform).Anchor(0, 0, 1, 0, 14, 12, 14, -56);
            }
            else if (info.Readable)
                SaveSlotLine(card, info.SavedAt ?? "", 16, 148, 33, Ui.Dim);
        }

        private void BuildSelectedSaveCard(Transform parent, Window window, SaveStore.SlotInfo info, float height,
            bool saving, bool confirmProgress, Action<SaveStore.SlotInfo, Vector2> openActions)
        {
            var card = Ui.Size(Ui.FlatPanel(parent, "SelectedSaveDetail", Ui.FlatWell), -1, height).rectTransform;
            string number = info.Slot.ToString("00");
            SaveSlotLine(card, MenuLocalization.Format("save_slot_number", number), 17, 10, 24, Ui.Accent);
            if (info.Readable)
            {
                if (!string.IsNullOrEmpty(info.Name))
                {
                    var name = SaveSlotLine(card, info.Name, 20, 35, 48);
                    name.fontStyle = FontStyle.Bold;
                    FitSlotText(name, 17);
                }
                FitSlotText(SaveSlotLine(card, SaveSlotPlace(info), 18, string.IsNullOrEmpty(info.Name) ? 36 : 83, 36), 17);
                SaveSlotLine(card, info.SavedAt ?? "", 16, 121, 34, Ui.Dim);
            }
            else SaveSlotLine(card, L("unreadable_save_slot"), 18, 45, 48, Ui.Warn);

            var actions = Ui.Button(card, L("save_slot_actions"),
                () => openActions(info, RectTransformUtility.WorldToScreenPoint(null, card.position)));
            ((RectTransform)actions.transform).Anchor(0, 0, 1, 0, 14, 64, 14, -106);
            string action = saving ? "overwrite_save" : "load";
            var primary = Ui.Button(card, L(action), () =>
            {
                if (saving) SaveIntoSlot(window, info.Slot, number);
                else LoadSaveVersion(info.Slot, info, confirmProgress);
            }, 19, Ui.ButtonHot, interactable: saving || info.Readable);
            ((RectTransform)primary.transform).Anchor(0, 0, 1, 0, 14, 12, 14, -56);
        }

        private void OpenSaveSlotActions(Window owner, SaveStore.SlotInfo info, bool saving, bool confirmProgress,
            Action<int> refresh, Vector2 screenPosition, Camera camera)
        {
            string number = info.Slot.ToString("00");
            int emptySlot = info.Readable ? SaveStore.FirstEmptySlot : 0;
            int actionCount = info.Readable ? 4 : saving ? 2 : 1;
            var menu = OpenWindow(L("save_slot_actions"), 280, 50 + actionCount * 50, w =>
            {
                Ui.Size(Ui.Label(w.Content, MenuLocalization.Format("save_slot_number", number), 17,
                    TextAnchor.MiddleLeft, Ui.Accent), -1, 26);

                void Add(string label, Action action, Color? fill = null, bool enabled = true) =>
                    Ui.Size(Ui.Button(w.Content, label, () => { w.Close(); action(); }, 17, fill, enabled), -1, 42);

                if (saving)
                    Add(L("overwrite_save"), () => SaveIntoSlot(owner, info.Slot, number));
                else if (info.Readable)
                    Add(L("load"), () => LoadSaveVersion(info.Slot, info, confirmProgress), Ui.ButtonHot);

                if (info.Readable)
                {
                    Add(L("rename_save"), () => RenameSaveSlot(info, () => refresh(info.Slot)));
                    string copyLabel = emptySlot > 0 ? MenuLocalization.Format("copy_save_to_slot", emptySlot.ToString("00"))
                        : L("copy_save_no_slot");
                    Add(copyLabel, () =>
                    {
                        if (SaveStore.TryCopySlot(info.Slot, emptySlot))
                        {
                            refresh(emptySlot);
                            Toast(MenuLocalization.Format("copied_save", emptySlot.ToString("00")));
                        }
                        else OpenMenuMessage("save_slot_actions", "copy_save_failed");
                    }, enabled: emptySlot > 0);
                }

                Add(L("delete_save"), () => ConfirmMenuAction("delete_save", "delete_save_prompt", "delete_save", () =>
                {
                    if (_ctrl.TryDeleteSaveSlot(info.Slot))
                    {
                        refresh(info.Slot);
                        Toast(MenuLocalization.Format("deleted_save", number));
                    }
                    else OpenMenuMessage("delete_save", "delete_save_failed");
                }, number, allowDuringOpeningMeal: true), Ui.ButtonDanger);
            }, holds: false, scrollContent: false, allowDuringOpeningMeal: true, showTitleBar: false);

            var backdrop = menu.Root.GetComponent<Image>();
            backdrop.color = Color.clear;
            backdrop.gameObject.AddComponent<SaveSlotPointerClick>().Click = click =>
            {
                if (click.pointerCurrentRaycast.gameObject == backdrop.gameObject) menu.Close();
            };
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(menu.Root, screenPosition, camera, out var point))
            {
                var panel = (RectTransform)menu.Content.parent;
                var area = menu.Root.rect;
                var half = panel.rect.size * panel.localScale.x * .5f;
                const float gap = 6;
                float x = point.x + gap + half.x;
                float y = point.y - gap - half.y;
                if (x + half.x > area.xMax) x = point.x - gap - half.x;
                if (y - half.y < area.yMin) y = point.y + gap + half.y;
                panel.anchoredPosition = new Vector2(
                    Mathf.Clamp(x, area.xMin + half.x + gap, area.xMax - half.x - gap),
                    Mathf.Clamp(y, area.yMin + half.y + gap, area.yMax - half.y - gap));
            }
        }

        private void RenameSaveSlot(SaveStore.SlotInfo info, Action renamed)
        {
            OpenWindow(L("rename_save"), 560, 242, dialog =>
            {
                MenuTitle(dialog, "rename_save");
                string defaultName = MenuLocalization.Format("save_slot_number", info.Slot.ToString("00"));
                Ui.Size(Ui.Label(dialog.Content, defaultName, 19, TextAnchor.MiddleLeft, Ui.Accent), -1, 28);
                var name = Ui.Size(Ui.TextInput(dialog.Content, info.Name, defaultName, null), -1, 46);
                name.characterLimit = SaveStore.SlotNameLimit;
                name.textComponent.rectTransform.Anchor(0, 0, 1, 1, 14, 6, 14, 6);
                ((RectTransform)name.placeholder.transform).Anchor(0, 0, 1, 1, 14, 6, 14, 6);
                name.textComponent.supportRichText = false;
                var status = Ui.Size(Ui.Label(dialog.Content, L("rename_save_default"), 16, TextAnchor.MiddleLeft, Ui.Dim), -1, 30);
                var buttons = Ui.Row(dialog.Content, 46, 8);
                Ui.Size(Ui.Button(buttons, L("cancel"), dialog.Close, 18, Ui.ButtonSecondary), 0, -1, 1);
                Ui.Size(Ui.Button(buttons, L("save_slot_name"), () =>
                {
                    if (!SaveStore.TryRenameSlot(info.Slot, name.text))
                    {
                        status.text = L("rename_save_failed");
                        status.color = Ui.Warn;
                        return;
                    }
                    dialog.Close();
                    renamed();
                }, 18, Ui.ButtonHot), 0, -1, 1);
                dialog.TimeStatusOverride = MainMenuOpen ? "" : null;
                name.Select();
                name.ActivateInputField();
            }, allowDuringOpeningMeal: true, fitContent: true);
        }

        private string SaveSlotPlace(SaveStore.SlotInfo info) => _ctrl.City.HasPlace(info.Place)
            ? _ctrl.City.GetPlace(info.Place).Name : L("slot_in_town");

        private static Text SaveSlotCash(Transform parent, SaveStore.SlotInfo info, float top, float height)
        {
            var balance = Money.FromCents(info.BalanceCents);
            var cash = SaveSlotLine(parent, GameText.CompactAmount(balance), 22, top, height,
                balance.IsNegative ? Ui.Warn : Ui.Good).FullAmountTip(balance);
            cash.fontStyle = FontStyle.Bold;
            return cash;
        }

        private static Text SaveSlotLine(Transform parent, string text, int size, float top, float height,
            Color? color = null, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            var label = Ui.Label(parent, text, size, alignment, color);
            label.supportRichText = false;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.rectTransform.Anchor(0, 1, 1, 1, 14, -top - height, 14, top);
            return label;
        }

        private static void FitSlotText(Text label, int minSize)
        {
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = minSize;
            label.resizeTextMaxSize = label.fontSize;
        }

        private static string SaveGameTime(SaveStore.SlotInfo info)
        {
            var date = new GameDate(info.Day);
            return MenuLocalization.Format("slot_game_date", date.Year) + $" · {date.Month:00}/{date.Day:00} {Ui.Hm(info.Minute)}";
        }

        private void SaveIntoSlot(Window window, int slot, string number)
        {
            void Write()
            {
                if (_ctrl.SaveGame(slot))
                {
                    window.Close();
                    Toast(MenuLocalization.Format("saved_in_slot", number));
                }
                else Toast(L(S.CanSave ? "save_failed" : "cannot_save"));
            }
            if (SaveStore.IsOccupied(slot))
                ConfirmMenuAction("overwrite_save", "overwrite_save_prompt", "overwrite_save", Write, number);
            else Write();
        }

        private void LoadSaveVersion(int slot, SaveStore.SlotInfo version, bool confirmProgress)
        {
            if (!version.Readable)
            {
                OpenMenuMessage("load_failed", "load_failed_body");
                return;
            }
            void Load() => _ctrl.EnterGame(() =>
            {
                if (!_ctrl.TryLoadGame(slot, version.Automatic)) OpenMenuMessage("load_failed", "load_failed_body");
            });
            if (confirmProgress) ConfirmMenuAction("load", "load_confirm", "load", Load);
            else Load();
        }
    }

    internal sealed class SaveSlotPointerClick : MonoBehaviour, IPointerClickHandler
    {
        internal Action<PointerEventData> Click;
        public void OnPointerClick(PointerEventData eventData) => Click?.Invoke(eventData);
    }

    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class SaveSlotDashedFrame : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = GetPixelAdjustedRect();
            const float inset = 5f;
            const float line = 1.2f;
            const float dash = 5f;
            const float step = 8f;
            for (float x = rect.xMin + inset; x < rect.xMax - inset; x += step)
            {
                float right = Mathf.Min(x + dash, rect.xMax - inset);
                DrawDash(x, rect.yMin, right, rect.yMin + line);
                DrawDash(x, rect.yMax - line, right, rect.yMax);
            }
            for (float y = rect.yMin + inset; y < rect.yMax - inset; y += step)
            {
                float top = Mathf.Min(y + dash, rect.yMax - inset);
                DrawDash(rect.xMin, y, rect.xMin + line, top);
                DrawDash(rect.xMax - line, y, rect.xMax, top);
            }

            void DrawDash(float left, float bottom, float right, float top)
            {
                int start = mesh.currentVertCount;
                mesh.AddVert(new Vector3(left, bottom), color, Vector2.zero);
                mesh.AddVert(new Vector3(left, top), color, Vector2.zero);
                mesh.AddVert(new Vector3(right, top), color, Vector2.zero);
                mesh.AddVert(new Vector3(right, bottom), color, Vector2.zero);
                mesh.AddTriangle(start, start + 1, start + 2);
                mesh.AddTriangle(start, start + 2, start + 3);
            }
        }
    }
}
