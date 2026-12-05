using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private GameObject _travelBar, _worldHintStrip;
        private RectTransform _petFocusHud, _petRoster, _petTodo, _petCard, _petSceneLabels;
        private Text _petFocusTitle, _petNextReason, _petAttentionCount, _petOwner, _petDetailName, _petSettlement, _petPlayReason;
        private Button _petNextAttention, _petPatButton, _petToyButton, _petFurniture, _petKeeperButton, _petRosterHiring;
        private Button _petPreviousButton, _petNextButton;
        private Text _petKeeperCaption, _petRosterKeeper;
        private PetMeter _petCondition, _petHappiness;
        private RectTransform _petCareBubble, _petIntro;
        private readonly List<PetRosterCell> _petCells = new();
        private readonly List<(int group, Button button, Text caption, Image bracket)> _petKeeperGroups = new();
        private readonly Dictionary<PetCareAction, (Button chip, Button badge)> _petCareChips = new();
        private readonly Dictionary<bool, Button> _petToyStations = new();
        private Button _openingPetIntakeButton;
        private const string PetIntakeLabel = "接单并入住";
        private const float PetRosterHeight = 100, PetTodoHeight = 54;
        private int _petRosterCapacity, _petRosterSlotsPerRow;
        private float _nextPetFocusRefresh, _petIntroUntil, _petCareBubbleUntil;
        private bool _petToastWasVisible;

        private sealed class PetMeter
        {
            public Text Caption;
            public Image Fill;
            public RectTransform Cap;
            public Text CapValue;
        }

        private sealed class PetRosterCell
        {
            public long Id;
            public Button Button, SceneLabel;
            public Image Condition, Attention, SceneCondition, SceneHappiness, SceneUnstaffed, SceneSelected;
        }
        private static readonly Color PetUnattended = Ui.Warn;
        private readonly List<string> _petCareReminders = new List<string>(5);
        private readonly List<string> _missingPetSupplies = new List<string>(3);

        private void AddPetHouseReminder()
        {
            if (!_ctrl.InInterior || _ctrl.PetFocusActive || _ctrl.Placing || AnyModalOpen || !_ctrl.Interior.PetHousePresent)
                return;
            var shop = S.CurrentShop;
            if (!S.IsPetShop(shop)) return;
            var pets = S.PetGuests(shop);
            if (pets.Count == 0) return;

            _petCareReminders.Clear();
            _missingPetSupplies.Clear();
            foreach (var action in GameSession.PetCareActions)
            {
                if (!S.HasPetsForCare(shop, action) || S.PetCareDoneToday(shop, action)) continue;
                if (action == PetCareAction.Water || S.PetCareStock(shop, action) > 0)
                    _petCareReminders.Add(GameSession.PetCareName(action));
                else
                    _missingPetSupplies.Add(action == PetCareAction.Litter ? "猫砂" : action == PetCareAction.CatFood ? "猫粮" : "狗粮");
            }

            int today = S.Clock.Today.TotalDays;
            int waitingForPlay = pets.Count(pet => pet.LastPlayDay != today);
            if (waitingForPlay > 0) _petCareReminders.Add($"陪玩 {waitingForPlay} 只");
            if (_petCareReminders.Count == 0 && _missingPetSupplies.Count == 0) return;

            string text = _petCareReminders.Count == 0 ? "" : "<b>待照料</b>　" + string.Join(" · ", _petCareReminders) + "\n";
            if (_missingPetSupplies.Count > 0)
                text += "<color=#A44824><b>缺货</b>　" + string.Join(" · ", _missingPetSupplies) + "</color>\n";
            _emoteBuf.Add(new ShopInteriorView.EmoteInfo
            {
                Pos = _ctrl.Interior.PetHouseWorld + Vector3.up * 1.6f,
                Text = text + "<size=15>靠近宠物屋按 F</size>",
                Color = new Color32(62, 44, 32, 255),
                Size = 17,
                Bubble = true,
            });
        }

        public void OpenPetOrders()
        {
            if (!S.InPlayerShop || !S.IsPetShop(S.CurrentShop)) return;
            OpenDock();
            SelectTab(ShopTab.Orders);
        }

        private static string PetReputationText(PetStay pet = null) =>
            $"结算时状态高于 {GameSession.PetReputationConditionThreshold}% · 名望 +{GameSession.PetReputationReward:0.#}/周"
            + (pet == null ? "" : $" · 按当前状态 +{GameSession.PetWeeklyReputation(pet):0.#}");

        private static string PetPaymentTerms(PetStay pet) =>
            $"入住先收 {GameSession.PetFirstWeekAdvance(pet)}（首周基础价的 {GameSession.PetFirstWeekAdvancePercent}%），一周后按状态结清首周余款。"
            + (pet.Weeks > 1 ? "之后每周结算一次。" : "");

        private static string PetSettlementAmountText(PetStay pet, bool showAdvance = false)
        {
            var amount = GameSession.PetWeeklyPayment(pet);
            if (pet.PaidWeeks != 0 || pet.FirstWeekAdvanceCents <= 0) return $"本周待收 {amount}";
            return (showAdvance ? $"已收预付款 {Money.FromCents(pet.FirstWeekAdvanceCents)} · " : "")
                + $"首周余款 {amount}";
        }

        public void OpenPetOwnerVisit(long id)
        {
            var shop = S.CurrentShop;
            var state = S.PetBoarding(shop);
            bool dropOff = state?.Offer?.Id == id;
            var pet = dropOff ? state.Offer : S.PetGuests(shop).FirstOrDefault(p=>p.Id==id);
            if (!S.PetOwnerHere(shop,pet)) return;
            string owner = S.CityPerson(pet.OwnerId)?.Name ?? "宠物主人";
            OpenWindow(owner+" · "+(dropOff?"送养":"探望"),670,430,w=>
            {
                PersonSummary(w.Content, pet.OwnerId, owner, pet.Name + (pet.Dog ? " · 狗" : " · 猫"));
                string reason = PetCounterBlocker(dropOff ? S.PetAcceptBlocker(shop) : S.PetVisitBlocker(shop, pet));
                string action = dropOff ? PetIntakeLabel : pet.PaidWeeks+1 >= pet.Weeks ? "结算并接回" : "结算本周代养";
                Para(w.Content, dropOff ? $"代养 {pet.Weeks} 周 · 基础价 ¥{pet.WeeklyPrice}/周\n{PetPaymentTerms(pet)}"
                    : $"状态 {pet.Condition}/100 · 快乐 {pet.Happiness}/100\n第 {pet.PaidWeeks+1}/{pet.Weeks} 周 · {PetSettlementAmountText(pet, showAdvance: true)}", 18);
                Line(w.Content, PetReputationText(dropOff ? null : pet), 16, Ui.Good);
                Ui.Size(Ui.Button(w.Content,reason??action,()=>
                {
                    w.Close();
                    _ctrl.HandlePetCounterOrder(shop, id, dropOff);
                },18,Ui.ButtonHot,reason == null && !_ctrl.CheckoutPending),-1,42);
            });
        }

        private PetStay ArrivedPetOffer(OwnedShop shop)
        {
            var offer = S.PetBoarding(shop)?.Offer;
            return offer != null && S.PetOwnerHere(shop, offer) ? offer : null;
        }

        private IEnumerable<PetStay> ArrivedPetVisits(OwnedShop shop) =>
            S.PetGuests(shop).Where(pet => S.Clock.Now.TotalMinutes >= pet.NextVisitAt && S.PetOwnerHere(shop, pet));

        private string PetCounterSignature(OwnedShop shop)
        {
            var offer = ArrivedPetOffer(shop);
            string blocker = offer == null ? null : S.PetAcceptBlocker(shop);
            return $"{S.PetCapacity(shop)}|{S.PetGuests(shop).Count}|{offer?.Id}|{blocker}|"
                + string.Join(",", ArrivedPetVisits(shop).Select(pet => $"{pet.Id}:{pet.PaidWeeks}:{pet.Condition}"));
        }

        private string PetOrdersSignature(OwnedShop shop)
        {
            var state = S.PetBoarding(shop);
            var offer = ArrivedPetOffer(shop);
            string blocker = offer == null ? null : S.PetAcceptBlocker(shop);
            return $"{S.PetCapacity(shop)}|{offer?.Id}|{blocker}|{state?.LastPickup}"
                + "|" + string.Join(",",S.PetGuests(shop).Select(p => p.Id + ":" + S.PetVisitBlocker(shop,p)
                    + ":" + p.Condition + ":" + p.Happiness + ":" + p.PaidWeeks + ":" + PetCareStatus(shop,p).text));
        }

        private void BuildPetBoardingCounter(OwnedShop shop)
        {
            int capacity = S.PetCapacity(shop);
            if (capacity == 0)
            {
                Para(C, "宠物代养需摆放宠物屋", 15, Ui.Dim);
                return;
            }

            var panel = Ui.Panel(C, "PetBoardingCounter", Ui.PanelBg2).rectTransform;
            Ui.VList(panel, 4, 8);
            var header = Ui.Row(panel, 40, 8);
            Ui.Size(Ui.Label(header, $"宠物寄养 · 已入住 {S.PetGuests(shop).Count}/{capacity} 只", 17, color: Ui.Accent), -1, 40, 1);
            Ui.Size(Ui.Button(header, "查看寄养订单", OpenPetOrders, 17), 144, 40);

            if (ArrivedPetOffer(shop) is PetStay offer)
            {
                string species = offer.Dog ? "狗" : "猫";
                _openingPetIntakeButton = AddPetCounterOrder(panel,
                    $"{offer.Name} · {species}", $"{offer.Weeks} 周 · ¥{offer.WeeklyPrice}/周",
                    $"入住预收 {GameSession.PetFirstWeekAdvance(offer)}",
                    PetIntakeLabel, S.PetAcceptBlocker(shop), () => _ctrl.HandlePetCounterOrder(shop, offer.Id, dropOff: true));
            }

            foreach (var pet in ArrivedPetVisits(shop))
            {
                bool finalVisit = pet.PaidWeeks + 1 >= pet.Weeks;
                AddPetCounterOrder(panel, $"{(finalVisit ? "接回" : "探望")} · {pet.Name}", $"第 {pet.PaidWeeks + 1}/{pet.Weeks} 周", PetSettlementAmountText(pet),
                    finalVisit ? "结算并接回" : "结算本周代养", S.PetVisitBlocker(shop, pet),
                    () => _ctrl.HandlePetCounterOrder(shop, pet.Id, dropOff: false));
            }
        }

        private Button AddPetCounterOrder(Transform parent, string title, string detail, string amount,
            string action, string blocker, System.Action onClick)
        {
            var row = Ui.Row(parent, 64, 8);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            var receipt = Ui.Size(Ui.PaperPanel(row, "PetCounterReceipt", lifted: true, torn: true), 0, 60, 1);
            Ui.VList(receipt.rectTransform, 0, 5);
            var description = Ui.Size(Line(receipt.transform, title + "  <size=15>" + detail + "</size>", 17), -1, 26);
            description.fontStyle = FontStyle.Bold;
            description.resizeTextForBestFit = true;
            description.resizeTextMinSize = 15;
            description.resizeTextMaxSize = 16;
            description.verticalOverflow = VerticalWrapMode.Truncate;
            description.Tip(title + " · " + detail);
            Ui.Size(Ui.Panel(receipt.transform, "ReceiptTotalRule", Ui.FlatCardEdge), -1, 1).raycastTarget = false;
            Ui.Size(Line(receipt.transform, "主人已到店 · " + amount, 15, Ui.Good), -1, 23).fontStyle = FontStyle.Bold;
            return Ui.Size(PetCounterButton(row, action, blocker, onClick, 16), 154, 38);
        }

        private string PetCounterBlocker(string blocker) => blocker
            ?? (_ctrl.Interior?.HasCounter == true ? null : "请先摆放收银台");

        private Button PetCounterButton(Transform parent, string label, string blocker, System.Action onClick, int fontSize)
        {
            string reason = PetCounterBlocker(blocker);
            var button = Ui.Button(parent, reason ?? label, onClick, fontSize, Ui.ButtonHot,
                interactable: reason == null && _ctrl.CanRequestCheckout);
            if (reason == null) _counterRefresh.Add(() => button.interactable = _ctrl.CanRequestCheckout);
            return button;
        }

        private (string text, bool covered) PetCareStatus(OwnedShop shop, PetStay pet)
        {
            var keeper = S.PetKeeperOf(shop, pet);
            if (keeper == null) return (GameText.Translate("饲养员空缺"), false);
            bool onDuty = S.CityEmployeeAvailable(keeper, shop);
            return (GameText.Format(onDuty ? "饲养员 {0} · 在岗" : "饲养员 {0} · 未在岗",
                GameText.Translate(keeper.Name)), onDuty);
        }

        private string PetSettlementCountdown(OwnedShop shop, PetStay pet) =>
            S.Clock.Now.TotalMinutes < pet.NextVisitAt
                ? "结算 · " + S.Clock.OrderDeadlineText(pet.NextVisitAt)
                : S.PetVisitBlocker(shop, pet) ?? "可以结算";

        private void BuildPetOrders()
        {
            var shop = S.CurrentShop;
            int capacity = S.PetCapacity(shop);
            var state = S.PetBoarding(shop);
            var guests = S.PetGuests(shop);
            Line(C,"宠物代养 · " + guests.Count + " / " + capacity + " 只",21,Ui.Accent);
            if (capacity == 0)
            {
                Line(C,"在「装修」摆好宠物屋后开始接单。",17,Ui.Dim);
                Ui.Size(Ui.Button(C,GameText.Translate("打开装修"),() => SelectTab(ShopTab.Renovate),17),-1,40);
                return;
            }
            if (ArrivedPetOffer(shop) is PetStay offer)
            {
                PersonSummary(C, offer.OwnerId, "送养 · " + offer.Name + (offer.Dog ? " · 狗" : " · 猫"),
                    (S.CityPerson(offer.OwnerId)?.Name ?? "主人") + $" · {offer.Weeks} 周 · 基础价 ¥{offer.WeeklyPrice}/周");
                Para(C, PetPaymentTerms(offer), 16);
                Line(C, PetReputationText(), 16, Ui.Good);
                Ui.Size(PetCounterButton(C, PetIntakeLabel, S.PetAcceptBlocker(shop),
                    () => _ctrl.HandlePetCounterOrder(shop, offer.Id, dropOff: true), 18), -1, 40);
            }
            else Line(C, guests.Count >= capacity ? "寄养已满员" : "暂无送养订单", 16, Ui.Dim);

            foreach (var pet in guests)
            {
                var visit = new GameTimestamp(pet.NextVisitAt);
                var card = Ui.FlatPanel(C, "PetStay_" + pet.Id, Ui.FlatWell).rectTransform;
                Ui.VList(card, 2, 0).padding = new RectOffset(16, 16, 8, 12);
                var header = PersonSummary(card, pet.OwnerId, pet.Name + (pet.Dog ? " · 狗" : " · 猫"),
                    (S.CityPerson(pet.OwnerId)?.Name ?? "主人") + $" · {pet.PaidWeeks+1}/{pet.Weeks} 周 · {visit.Date.Month}/{visit.Date.Day} {Ui.Hm(visit.MinuteOfDay)} 探望");
                var countdown = Ui.Size(Ui.Label(header, PetSettlementCountdown(shop, pet), 15, TextAnchor.MiddleRight, Ui.Accent), 208, 54);
                _counterRefresh.Add(() => countdown.text = PetSettlementCountdown(shop, pet));
                Line(card, $"状态 {pet.Condition}/100 · 快乐 {pet.Happiness}/100 · {PetSettlementAmountText(pet, showAdvance: true)}", 16);
                var details = Ui.Row(card, 32, 8);
                Ui.Size(Line(details, PetReputationText(pet), 15, Ui.Good), 0, 32, 1);
                var care = PetCareStatus(shop,pet);
                Ui.Size(Line(details, care.text, 15, care.covered ? Ui.Good : PetUnattended), 0, 32, 1);
                if (S.PetVisitBlocker(shop, pet) != null) continue;
                string label = pet.PaidWeeks+1 >= pet.Weeks ? "接回并结算本周" : "接待主人并结算本周";
                Ui.Size(PetCounterButton(card, label, null,
                    () => _ctrl.HandlePetCounterOrder(shop, pet.Id, dropOff: false), 17), -1, 40);
            }
            if (!string.IsNullOrEmpty(state?.LastPickup))
                Para(C,"最近结算 · " + state.LastPickup,16,Ui.Good);
        }

        private void BuildPetRenovation()
        {
            var shop = S.CurrentShop;
            int capacity = S.PetCapacity(shop), maximum = PetShopCatalog.MaximumCapacity(shop.Place.Size);
            Line(C,"宠物屋 · 当前 " + capacity + " 只 / 商铺上限 " + maximum + " 只",18,Ui.Accent);
            string next = capacity == 0 ? PetShopCatalog.SmallHouse
                : capacity == 4 ? PetShopCatalog.MediumHouse : capacity == 8 ? PetShopCatalog.LargeHouse : null;
            if (next != null && PetShopCatalog.HouseCapacity(next) <= maximum && S.FurnitureToPlace(true,next) == 0)
            {
                var def = FurnitureCatalog.Get(next);
                Ui.Size(Ui.Button(C,"购置" + def.Name + " · " + def.Price,() =>
                {
                    ConfirmBusiness("购置" + def.Name,"购置后可在装修中摆放。新宠物屋摆好时会替换原有宠物屋。",() =>
                    {
                        if (S.BuyPetHouse(next)) RebuildDock();
                    });
                },17),-1,38);
            }
            var mall = S.OpeningFurnitureMall;
            Ui.Size(Ui.Button(C, "前往家具城购买代养玩具", () => _ctrl.GoToPlace(mall), 17, interactable: mall != null), -1, 38);
        }

        public void OpenPetFocusHud()
        {
            CloseDock();
            _travelBar.SetActive(false);
            _worldHintStrip.SetActive(false);
            _labelCanvas.enabled = false;
            _petToastWasVisible = _toastList.gameObject.activeSelf;
            _toastList.gameObject.SetActive(false);

            var canvas = _modalCanvas.transform;
            _petSceneLabels = Ui.Rect(canvas, "PetSceneLabels").Fill();
            _petFocusHud = Ui.Rect(canvas, "PetFocusHud");
            Ui.VList(_petFocusHud, 6, 0);
            _petRoster = Ui.FlatPanel(_petFocusHud, "PetRoster", Ui.PanelBg).rectTransform;
            _petTodo = Ui.FlatPanel(_petFocusHud, "PetTodo", Ui.PanelBg).rectTransform;
            Ui.Size(_petTodo, -1, PetTodoHeight);
            BuildPetFocusDetails(canvas);
            _petIntro = Ui.FlatPanel(_petSceneLabels, "PetIntro", Ui.Chrome).rectTransform;
            _petIntro.GetComponent<Image>().raycastTarget = false;
            _petIntro.sizeDelta = new Vector2(246, 34);
            Ui.Label(_petIntro, GameText.Translate("点一只宠物看详情"), 16, TextAnchor.MiddleCenter, Ui.ChromeInk)
                .rectTransform.Fill(3);
            _petIntro.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            _petIntroUntil = UnityEngine.Time.unscaledTime + 5;
            _petRosterCapacity = -1;
            RefreshPetFocusHud();
        }

        public void ClosePetFocusHud()
        {
            foreach (var root in new[] { _petFocusHud, _petSceneLabels, _petCard })
            {
                if (root == null) continue;
                root.gameObject.SetActive(false);
                Kill.It(root.gameObject);
            }
            _petFocusHud = _petSceneLabels = _petCard = _petCareBubble = null;
            _petCells.Clear();
            _petCareChips.Clear();
            _petToyStations.Clear();
            _petKeeperGroups.Clear();
            _toastList.gameObject.SetActive(_petToastWasVisible);
            _travelBar.SetActive(true);
            _worldHintStrip.SetActive(true);
            _labelCanvas.enabled = !ExpoHudOpen;
            RefreshShopDockVisibility();
        }

        public void RefreshPetFocusHud(bool immediate = true)
        {
            if (_petFocusHud == null) return;
            var shop = S.CurrentShop;
            var pets = S.PetGuests(shop);
            int capacity = Mathf.Max(pets.Count, S.PetCapacity(shop));
            float now = UnityEngine.Time.unscaledTime;
            if (immediate || now >= _nextPetFocusRefresh)
            {
                _nextPetFocusRefresh = now + .15f;
                int rowSize = capacity > 8 && Screen.width < 1460 ? 6 : Mathf.Max(1, capacity);
                if (capacity != _petRosterCapacity || rowSize != _petRosterSlotsPerRow ||
                    !_petCells.Select(cell => cell.Id).SequenceEqual(pets.Select(pet => pet.Id)))
                {
                    RebuildPetRoster(pets, capacity, rowSize);
                    BuildPetTodo(shop);
                }

                bool playing = _ctrl.Interior.PetActionPlaying;
                _petFocusTitle.text = GameText.Format("宠物屋 {0}/{1} 只", pets.Count, capacity);
                int attentionCount = 0;
                for (int i = 0; i < _petCells.Count; i++)
                {
                    var cell = _petCells[i];
                    var pet = pets[i];
                    bool attention = S.PetNeedsAttention(shop, pet);
                    if (attention) attentionCount++;
                    bool selected = _ctrl.SelectedPet == pet.Id;
                    cell.Button.interactable = cell.SceneLabel.interactable = !playing;
                    Ui.SetButtonFill(cell.Button, Ui.SelectedButton(selected), selected);
                    cell.Attention.enabled = attention;
                    cell.SceneSelected.enabled = selected;
                    cell.SceneUnstaffed.enabled = !PetCareStatus(shop, pet).covered;
                    FillPetGauge(cell.Condition, pet.Condition, PetConditionColor(pet.Condition));
                    FillPetGauge(cell.SceneCondition, pet.Condition, PetConditionColor(pet.Condition));
                    FillPetGauge(cell.SceneHappiness, pet.Happiness, Ui.ButtonHot);
                }
                _petNextAttention.interactable = !playing && attentionCount > 0;
                _petAttentionCount.transform.parent.gameObject.SetActive(attentionCount > 0);
                _petAttentionCount.text = attentionCount.ToString();
                _petNextReason.text = playing ? GameText.Translate("互动进行中") :
                    attentionCount == 0 ? GameText.Translate("都处理好了") : "";
                RefreshPetKeepers(shop, pets.Count);
                RefreshPetTodo(shop, playing);
                RefreshPetFocusDetails(shop, pets.FirstOrDefault(p => p.Id == _ctrl.SelectedPet), playing);
            }
            PositionPetSceneLabels(now, pets.Count > 0);
        }

        private void RebuildPetRoster(IReadOnlyList<PetStay> pets, int capacity, int rowSize)
        {
            Ui.Clear(_petRoster);
            foreach (var cell in _petCells) Kill.It(cell.SceneLabel.gameObject);
            _petCells.Clear();
            _petKeeperGroups.Clear();
            _petRosterCapacity = capacity;
            _petRosterSlotsPerRow = rowSize;
            int rows = Mathf.Max(1, (capacity + rowSize - 1) / rowSize);
            float rosterHeight = PetRosterHeight * rows;
            Ui.Size(_petRoster, -1, rosterHeight);
            _petFocusHud.Anchor(0, 0, 1, 0, 20, 16, 20, -(16 + rosterHeight + PetTodoHeight + 6));
            var row = Ui.Row(_petRoster, rosterHeight, 12).Fill(5);
            var heading = Ui.Size(Ui.Rect(row, "PetRosterHeading"), 180, -1);
            Ui.VList(heading, 2, 6).childAlignment = TextAnchor.MiddleLeft;
            _petFocusTitle = Ui.Size(Ui.Label(heading, "", 20, color: Ui.Accent), -1, 30);
            _petFocusTitle.fontStyle = FontStyle.Bold;
            Ui.Size(Ui.Label(heading, GameText.Translate("点击或 ← → / A D 切换"), 15, color: Ui.Dim), -1, 23);

            var grid = Ui.Size(Ui.Rect(row, "PetRosterCells"), 0, -1, 1);
            Ui.VList(grid, 4, 0);
            for (int first = 0; first < capacity; first += rowSize)
            {
                var tier = Ui.Row(grid, 90, 14);
                int end = Mathf.Min(first + rowSize, capacity);
                for (int slot = first; slot < end;)
                {
                    int group = slot / GameSession.PetsPerKeeper;
                    int next = Mathf.Min(end, (group + 1) * GameSession.PetsPerKeeper);
                    var block = Ui.Size(Ui.Rect(tier, "KeeperGroup_" + group), 0, -1, next - slot);
                    Ui.VList(block, 1, 0);
                    var cells = Ui.Row(block, 62, 5);
                    for (; slot < next; slot++)
                    {
                        if (slot < pets.Count) BuildPetRosterCell(cells, pets[slot]);
                        else BuildEmptyPetSlot(cells);
                    }
                    var bracket = PetFill(block, "KeeperBracket", Ui.FlatCardEdge);
                    Ui.Size(bracket, -1, 1);
                    var leftEnd = PetFill(bracket.transform, "LeftBracketEnd", Ui.FlatCardEdge);
                    leftEnd.rectTransform.Anchor(0, 1, 0, 1, 0, 0, -1, -3);
                    var rightEnd = PetFill(bracket.transform, "RightBracketEnd", Ui.FlatCardEdge);
                    rightEnd.rectTransform.Anchor(1, 1, 1, 1, -1, 0, 0, -3);
                    var keeper = Ui.Button(block, "", OpenPetHiring, 15);
                    Ui.Size(keeper.transform, -1, 24);
                    var caption = keeper.GetComponentInChildren<Text>();
                    var plain = Ui.Label(keeper.transform, "", 15, TextAnchor.MiddleCenter);
                    plain.rectTransform.Fill(1);
                    caption.rectTransform.Fill(1);
                    _petKeeperGroups.Add((group, keeper, plain, bracket));
                }
            }

            var jump = Ui.Size(Ui.Rect(row, "PetAttentionNavigation"), 180, -1);
            Ui.VList(jump, 2, 4).childAlignment = TextAnchor.MiddleCenter;
            _petNextAttention = Ui.Size(Ui.Button(jump, GameText.Translate("下一只待处理"),
                () => _ctrl.SelectNextBoardedPet(1, attentionOnly: true), 16, Ui.ButtonHot), -1, 38);
            var badge = Ui.FlatPanel(_petNextAttention.transform, "PetAttentionCount", Ui.Warn, Ui.Warn);
            badge.raycastTarget = false;
            badge.rectTransform.Anchor(1, 1, 1, 1, -26, -14, 3, -9);
            _petAttentionCount = Ui.Label(badge.transform, "", 15, TextAnchor.MiddleCenter, Ui.ChromeInk);
            _petAttentionCount.rectTransform.Fill();
            _petNextReason = Ui.Size(Ui.Label(jump, "", 15, TextAnchor.MiddleCenter, Ui.Dim), -1, 22);
        }

        private void BuildPetRosterCell(Transform parent, PetStay pet)
        {
            Action select = () => _ctrl.SelectBoardedPet(pet.Id);
            var button = Ui.Size(Ui.Button(parent, "", select, 16), 0, 62, 1);
            button.name = "PetRoster_" + pet.Id;
            Ui.DisableButtonScaleFeedback(button);
            var avatar = Ui.Rect(button.transform, "SpeciesPortrait").Anchor(.5f, 1, .5f, 1, -18, -36, -18, 2);
            var portrait = avatar.gameObject.AddComponent<RawImage>();
            portrait.texture = Resources.Load<Texture2D>(pet.Dog ? "EventCg/prop_straydog" : "EventCg/prop_straycat");
            portrait.raycastTarget = false;
            var name = Ui.Label(button.transform, GameText.Translate(pet.Name), 16, TextAnchor.MiddleCenter);
            name.rectTransform.Anchor(0, 0, 1, 0, 4, 7, 4, -28);
            name.verticalOverflow = VerticalWrapMode.Truncate;
            button.Tip(name.text);
            var track = PetFill(button.transform, "ConditionTrack", Ui.FlatCardEdge);
            track.rectTransform.Anchor(0, 0, 1, 0, 7, 4, 7, -9);

            var scene = Ui.Button(_petSceneLabels, "", select, 15, Ui.Chrome);
            scene.name = "PetName_" + pet.Id;
            scene.GetComponent<RectTransform>().sizeDelta = new Vector2(Mathf.Clamp(name.preferredWidth + 34, 64, 126), 32);
            Ui.Label(scene.transform, name.text, 15, TextAnchor.MiddleCenter, Ui.ChromeInk)
                .rectTransform.Anchor(0, 0, 1, 1, 6, 10, 6, 1);
            var conditionTrack = PetFill(scene.transform, "ConditionTrack", Ui.ButtonSecondary);
            conditionTrack.rectTransform.Anchor(0, 0, 1, 0, 6, 7, 6, -10);
            var happinessTrack = PetFill(scene.transform, "HappinessTrack", Ui.ButtonSecondary);
            happinessTrack.rectTransform.Anchor(0, 0, 1, 0, 6, 2, 6, -5);
            var selected = PetFill(scene.transform, "SelectedUnderline", Ui.ButtonHot);
            selected.rectTransform.Anchor(0, 0, 1, 0, 13, -3, 13, 0);
            _petCells.Add(new PetRosterCell
            {
                Id = pet.Id, Button = button, SceneLabel = scene, Attention = PetAttentionDot(button.transform),
                SceneUnstaffed = PetAttentionDot(scene.transform), SceneSelected = selected,
                Condition = PetFill(track.transform, "Condition", Ui.Good),
                SceneCondition = PetFill(conditionTrack.transform, "Condition", Ui.Good),
                SceneHappiness = PetFill(happinessTrack.transform, "Happiness", Ui.ButtonHot)
            });
        }

        private static void BuildEmptyPetSlot(Transform parent)
        {
            var slot = Ui.Size(Ui.Rect(parent, "PetRosterVacancy"), 0, 62, 1);
            const int dashes = 5;
            const float fraction = 1f / dashes;
            for (int i = 0; i < dashes; i++)
            {
                float a = i * fraction + .035f, b = (i + 1) * fraction - .035f;
                PetFill(slot, "TopDash", Ui.FlatCardEdge).rectTransform.Anchor(a, 1, b, 1, 0, -2);
                PetFill(slot, "BottomDash", Ui.FlatCardEdge).rectTransform.Anchor(a, 0, b, 0, 0, 0, 0, -2);
                PetFill(slot, "LeftDash", Ui.FlatCardEdge).rectTransform.Anchor(0, a, 0, b, 0, 0, -2);
                PetFill(slot, "RightDash", Ui.FlatCardEdge).rectTransform.Anchor(1, a, 1, b, -2);
            }
            Ui.Label(slot, GameText.Translate("空位"), 15, TextAnchor.MiddleCenter, Ui.Dim).rectTransform.Fill(3);
        }

        private static Image PetAttentionDot(Transform parent)
        {
            var dot = Ui.FlatPanel(parent, "AttentionDot", Ui.Warn, Ui.Warn);
            dot.raycastTarget = false;
            dot.rectTransform.Anchor(1, 1, 1, 1, -13, -13, 4, 4);
            return dot;
        }

        private void RefreshPetKeepers(OwnedShop shop, int count)
        {
            foreach (var (group, button, caption, bracket) in _petKeeperGroups)
            {
                var keeper = S.PetKeeperForGroup(shop, group);
                bool onDuty = keeper != null && S.CityEmployeeAvailable(keeper, shop);
                string text = keeper == null ? GameText.Translate("饲养员空缺 · 去招聘")
                    : GameText.Format(onDuty ? "饲养员 {0} · 在岗" : "饲养员 {0} · 未在岗", GameText.Translate(keeper.Name));
                var buttonText = button.GetComponentInChildren<Text>();
                buttonText.text = keeper == null ? text : "";
                button.image.enabled = keeper == null;
                button.interactable = keeper == null;
                caption.text = keeper == null ? "" : text;
                caption.color = bracket.color = onDuty ? Ui.Good : PetUnattended;
                for (int i = 0; i < bracket.transform.childCount; i++)
                    bracket.transform.GetChild(i).GetComponent<Image>().color = bracket.color;
            }

            int required = (count + GameSession.PetsPerKeeper - 1) / GameSession.PetsPerKeeper;
            int onShift = 0;
            for (int group = 0; group < required; group++)
            {
                var keeper = S.PetKeeperForGroup(shop, group);
                if (keeper != null && S.CityEmployeeAvailable(keeper, shop)) onShift++;
            }
            _petRosterKeeper.text = GameText.Format("饲养员 {0}/{1} 在岗", onShift, required);
            _petRosterKeeper.color = onShift < required ? PetUnattended : Ui.Good;
            _petRosterKeeper.gameObject.SetActive(required > 0);
            _petRosterHiring.gameObject.SetActive(onShift < required);
        }

        private void BuildPetTodo(OwnedShop shop)
        {
            Ui.Clear(_petTodo);
            foreach (var (_, badge) in _petCareChips.Values) Kill.It(badge.gameObject);
            foreach (var badge in _petToyStations.Values) Kill.It(badge.gameObject);
            _petCareChips.Clear();
            _petToyStations.Clear();
            var row = Ui.Row(_petTodo, PetTodoHeight, 6).Fill(6);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            if (S.PetGuests(shop).Count == 0)
                Ui.Size(Ui.Label(row, GameText.Translate("宠物屋空着 · 可在柜台或订单页接单"), 16, color: Ui.Dim), 0, 38, 1);
            foreach (var action in GameSession.PetCareActions)
            {
                if (!S.HasPetsForCare(shop, action)) continue;
                var chip = Ui.Size(Ui.Button(row, "", () => UsePetCareChip(action), 15), 0, 38, 1);
                chip.name = "PetCare_" + action;
                var icon = FillItemPortrait(chip.transform, PetCarePortrait(action));
                icon.Anchor(0, 0, 0, 1, 6, 4, -36, 4);
                chip.GetComponentInChildren<Text>().rectTransform.Anchor(0, 0, 1, 1, 35, 0, 4);
                var badge = Ui.Button(_petSceneLabels, "", () => _ctrl.UsePetCareStation(action), 16);
                badge.name = "PetCareBadge_" + action;
                badge.GetComponent<RectTransform>().sizeDelta = new Vector2(34, 29);
                badge.GetComponentInChildren<Text>().rectTransform.Fill(1);
                badge.Tip(GameText.Translate(GameSession.PetCareName(action)));
                _petCareChips.Add(action, (chip, badge));
            }
            var staffing = Ui.Row(row, 38, 5);
            _petRosterKeeper = Ui.Size(Ui.Label(staffing, "", 16, TextAnchor.MiddleCenter), 156, 38);
            _petRosterHiring = Ui.FitButtonWidth(Ui.Button(staffing, GameText.Translate("去招聘"), OpenPetHiring, 15), 38);
            Ui.Size(Ui.Rect(row, "Space"), 0, -1, .35f);
            Ui.FitButtonWidth(Ui.Button(row, GameText.Translate("返回店铺 · Esc"), _ctrl.ExitPetFocus, 16, Ui.ButtonSecondary), 38);
            foreach (bool dog in S.PetGuests(shop).Select(pet => pet.Dog).Distinct())
            {
                var badge = Ui.Button(_petSceneLabels, GameText.Translate(dog ? "拿软球" : "拿逗猫棒"),
                    () => _ctrl.PickUpFocusPetToy(S.PetToy(S.CurrentShop, dog), dog), 15, Ui.ButtonHot);
                ((RectTransform)badge.transform).sizeDelta = new Vector2(92, 28);
                badge.GetComponentInChildren<Text>().rectTransform.Fill(2);
                _petToyStations.Add(dog, badge);
            }
        }

        private static string PetCarePortrait(PetCareAction action) => action switch
        {
            PetCareAction.Water => "pet:mid:bowl",
            PetCareAction.Litter => "pet:litter",
            PetCareAction.CatFood => "pet:catfood",
            _ => "pet:dogfood"
        };

        private bool PetCareOutOfStock(OwnedShop shop, PetCareAction action) =>
            action != PetCareAction.Water && S.PetCareStock(shop, action) <= 0;

        private void UsePetCareChip(PetCareAction action)
        {
            if (!S.PetCareDoneToday(S.CurrentShop, action) && PetCareOutOfStock(S.CurrentShop, action))
                LeavePetFocusFor(S.City.GetPlace(PetShopCatalog.SupplierId));
            else _ctrl.UsePetCareStation(action);
        }

        private void RefreshPetTodo(OwnedShop shop, bool playing)
        {
            foreach (var (action, (chip, badge)) in _petCareChips)
            {
                bool done = S.PetCareDoneToday(shop, action);
                bool missing = !done && PetCareOutOfStock(shop, action);
                string name = GameText.Translate(GameSession.PetCareName(action));
                string status = GameText.Translate(done ? "已完成" : missing ? "缺货 · 去进货" : "待办");
                chip.GetComponentInChildren<Text>().text = GameText.Format("{0} · {1}", name, status);
                badge.GetComponentInChildren<Text>().text = done ? "✓" : missing ? "×" : "!";
                Color fill = done ? Ui.FlatBand : missing ? Color.Lerp(Ui.PanelBg, Ui.Warn, .21f) : Ui.SelectedButton(true);
                chip.interactable = !done && !playing;
                badge.interactable = !playing;
                Ui.SetButtonFill(chip, fill, !done && !missing);
                Ui.SetButtonFill(badge, done ? Ui.StatusGreen : fill, !done && !missing);
                if (chip.image.TryGetComponent<Outline>(out var outline))
                {
                    outline.enabled = !done && !playing;
                    outline.effectColor = missing ? Ui.Warn : Ui.SelectionEdge;
                }
            }
        }

        public void ShowPetCareStatus(PetCareAction action)
        {
            if (_petCareBubble != null) Kill.It(_petCareBubble.gameObject);
            bool done = S.PetCareDoneToday(S.CurrentShop, action);
            _petCareBubble = Ui.FlatPanel(_petSceneLabels, "PetCareFeedback", Ui.PanelBg).rectTransform;
            _petCareBubble.Anchor(.5f, 1, .5f, 1, -170, -182, -170, 136);
            var row = Ui.Row(_petCareBubble, 40, 8).Fill(5);
            string name = GameText.Translate(GameSession.PetCareName(action));
            Ui.Size(Ui.Label(row, done ? GameText.Format("今天已完成{0}", name) : GameText.Translate("库存不足"),
                16, TextAnchor.MiddleCenter, done ? Ui.Good : Ui.Warn), 0, 34, 1);
            if (!done)
                Ui.FitButtonWidth(Ui.Button(row, GameText.Translate("去进货"), () =>
                    LeavePetFocusFor(S.City.GetPlace(PetShopCatalog.SupplierId)), 15, Ui.ButtonHot), 34);
            _petCareBubbleUntil = UnityEngine.Time.unscaledTime + 5;
        }

        private void OpenPetHiring()
        {
            _ctrl.ExitPetFocus();
            OpenDock(ShopTab.Staff);
        }

        private void LeavePetFocusFor(PCShopSell.Core.World.Place place)
        {
            if (place == null) return;
            _ctrl.ExitPetFocus();
            _ctrl.GoToPlace(place);
        }

        private void BuildPetFocusDetails(Transform parent)
        {
            _petCard = Ui.FlatPanel(parent, "SelectedPetDetails", Ui.PanelBg).rectTransform;
            Ui.VList(_petCard, 6, 8);
            var header = Ui.FlatPanel(_petCard, "PetDetailHeader", Ui.Chrome, Ui.Chrome).rectTransform;
            Ui.Size(header, -1, 44);
            var title = Ui.Row(header, 42, 4).Fill(3);
            _petPreviousButton = Ui.Size(Ui.Button(title, "‹", () => _ctrl.SelectNextBoardedPet(-1), 21, Ui.ButtonSecondary), 36);
            _petDetailName = Ui.Size(Ui.Label(title, "", 21, TextAnchor.MiddleCenter, Ui.ChromeInk), 0, 40, 1);
            _petDetailName.fontStyle = FontStyle.Bold;
            _petNextButton = Ui.Size(Ui.Button(title, "›", () => _ctrl.SelectNextBoardedPet(1), 21, Ui.ButtonSecondary), 36);
            _petOwner = Ui.Size(Ui.Label(_petCard, "", 16, TextAnchor.MiddleCenter, Ui.Dim), -1, 24);
            _petCondition = BuildPetMeter(_petCard, Ui.Good, false);
            _petHappiness = BuildPetMeter(_petCard, Ui.ButtonHot, true);
            _petSettlement = Ui.Size(Ui.Label(_petCard, "", 16, TextAnchor.MiddleCenter), -1, 48);
            var controls = Ui.Row(_petCard, 40, 6);
            _petToyButton = Ui.Size(Ui.Button(controls, "", _ctrl.PlayWithSelectedPet, 17, Ui.ButtonHot), 0, 40, 1.7f);
            _petPatButton = Ui.Size(Ui.Button(controls, GameText.Translate("摸摸"), () => _ctrl.InteractWithPet(false), 16), 0, 40, 1);
            _petPlayReason = Ui.Size(Ui.Label(_petCard, "", 15, TextAnchor.MiddleCenter, Ui.Dim), -1, 32);
            _petFurniture = Ui.Size(Ui.Button(_petCard, GameText.Translate("去家具城"), () =>
                LeavePetFocusFor(S.OpeningFurnitureMall), 15), -1, 32);
            var staffing = Ui.Row(_petCard, 32, 4);
            _petKeeperCaption = Ui.Size(Ui.Label(staffing, "", 15, TextAnchor.MiddleCenter), 0, 32, 1);
            _petKeeperButton = Ui.FitButtonWidth(Ui.Button(staffing, GameText.Translate("去招聘"), OpenPetHiring, 15), 32);
        }

        private void RefreshPetFocusDetails(OwnedShop shop, PetStay pet, bool playing)
        {
            _petCard.gameObject.SetActive(pet != null);
            if (pet == null) return;
            _petDetailName.text = GameText.Format("{0} · {1}", GameText.Translate(pet.Name), GameText.Translate(pet.Dog ? "狗" : "猫"));
            _petOwner.text = GameText.Format("主人 {0} · 第 {1}/{2} 周", GameText.Translate(S.CityPerson(pet.OwnerId)?.Name ?? "主人"),
                pet.PaidWeeks + 1, pet.Weeks);
            _petPreviousButton.interactable = _petNextButton.interactable = !playing && _petCells.Count > 1;
            Color condition = PetConditionColor(pet.Condition);
            _petCondition.Caption.text = GameText.Format("状态 {0}/100", pet.Condition);
            _petHappiness.Caption.text = GameText.Format("快乐 {0}/100", pet.Happiness);
            FillPetGauge(_petCondition.Fill, pet.Condition, condition);
            FillPetGauge(_petHappiness.Fill, pet.Happiness, Ui.ButtonHot);

            string fixture = _ctrl.HeldPetToy ?? S.PetToy(shop, pet.Dog)?.Id;
            int cap = PetShopCatalog.ToyHappinessLimit(fixture);
            _petHappiness.Cap.Anchor(cap / 100f, 0, cap / 100f, 1, -1, -2, -1, 2);
            _petHappiness.CapValue.text = cap.ToString();
            string result = pet.Condition > GameSession.PetReputationConditionThreshold
                ? GameText.Format("状态高于 {0}，名望 +{1:0.#}", GameSession.PetReputationConditionThreshold, GameSession.PetReputationReward)
                : GameText.Translate(pet.Condition >= 80 ? "主人会满意" : pet.Condition < 50 ? "状态低于 50，店铺口碑 −0.6" : "状态达到 80 后主人会满意");
            _petSettlement.text = GameText.Format("本周结算预估 {0}", GameSession.PetWeeklyPayment(pet)) + "\n" + result;
            _petSettlement.color = condition;

            string toy = GameText.Translate(pet.Dog ? "软球" : "逗猫棒");
            bool atCap = pet.LastPlayDay == S.Clock.Today.TotalDays && pet.Happiness >= cap;
            _petPatButton.interactable = !playing;
            _petToyButton.interactable = !playing && !atCap;
            _petToyButton.GetComponentInChildren<Text>().text = GameText.Format("陪玩 · {0}",
                fixture == null ? GameText.Translate("徒手") : toy);
            _petPlayReason.text = playing ? GameText.Translate("互动进行中") :
                atCap ? GameText.Translate(cap < 100 ? "快乐已达上限。换更好的玩具可继续提升。" : "今天已陪玩，快乐已达上限。") :
                fixture == null ? GameText.Format("尚未摆放{0}", toy) : "";
            _petPlayReason.gameObject.SetActive(!string.IsNullOrEmpty(_petPlayReason.text));
            _petFurniture.gameObject.SetActive(fixture == null || atCap && cap < 100);

            var keeper = S.PetKeeperOf(shop, pet);
            bool onDuty = keeper != null && S.CityEmployeeAvailable(keeper, shop);
            _petKeeperCaption.text = keeper == null ? GameText.Translate("饲养员空缺")
                : GameText.Format(!onDuty ? "饲养员 {0} · 未在岗" :
                    pet.LastKeeperDay == S.Clock.Today.TotalDays ? "饲养员 {0} · 今天已照料" : "饲养员 {0} · 在岗",
                    GameText.Translate(keeper.Name));
            _petKeeperCaption.color = onDuty ? Ui.Good : PetUnattended;
            _petKeeperButton.gameObject.SetActive(keeper == null);

            float top = Mathf.Max(80, 124 + HudFunctionOffset);
            float height = 326 + (_petPlayReason.gameObject.activeSelf ? 38 : 0) + (_petFurniture.gameObject.activeSelf ? 38 : 0);
            _petCard.Anchor(1, 1, 1, 1, -360, -top - height, 20, top);
        }

        private static PetMeter BuildPetMeter(Transform parent, Color color, bool happiness)
        {
            var section = Ui.Size(Ui.Rect(parent, happiness ? "PetHappiness" : "PetCondition"), -1, 43);
            var caption = Ui.Label(section, "", 16);
            caption.rectTransform.Anchor(0, 1, 1, 1, 0, -23);
            var track = PetFill(section, "Track", Ui.FlatCardEdge);
            track.rectTransform.Anchor(0, 0, 1, 0, 0, 4, 16, -12);
            var meter = new PetMeter { Caption = caption, Fill = PetFill(track.transform, "Fill", color) };
            if (happiness)
            {
                meter.Cap = Ui.Rect(track.transform, "ToyLimit");
                for (int i = 0; i < 3; i++)
                    PetFill(meter.Cap, "Dash", Ui.TextColor).rectTransform.Anchor(0, i / 3f, 1, (i + .7f) / 3f);
                meter.CapValue = Ui.Label(meter.Cap, "", 15, TextAnchor.MiddleCenter, Ui.Dim);
                meter.CapValue.rectTransform.Anchor(.5f, 1, .5f, 1, -16, 1, -16, -19);
                track.Tip(GameText.Translate("玩具越好，快乐上限越高"));
            }
            else foreach (int tick in new[] { 50, 80, GameSession.PetReputationConditionThreshold })
            {
                var marker = PetFill(track.transform, "Threshold", Ui.TextColor);
                marker.rectTransform.Anchor(tick / 100f, 0, tick / 100f, 1, -1, -1, -1, 1);
                Ui.Label(marker.transform, tick.ToString(), 15, TextAnchor.MiddleCenter, Ui.Dim)
                    .rectTransform.Anchor(.5f, 1, .5f, 1, -16, 1, -16, -19);
            }
            return meter;
        }

        private static Image PetFill(Transform parent, string name, Color color)
        {
            var rect = Ui.Rect(parent, name);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static void FillPetGauge(Image fill, int value, Color color)
        {
            fill.color = color;
            fill.rectTransform.Anchor(0, 0, Mathf.Clamp01(value / 100f), 1);
        }

        private static Color PetConditionColor(int condition) =>
            condition >= 80 ? Ui.Good : condition >= 50 ? Ui.Accent : PetUnattended;

        private void PositionPetSceneLabels(float now, bool occupied)
        {
            var room = _ctrl.Interior;
            foreach (var cell in _petCells)
                PlacePetSceneLabel((RectTransform)cell.SceneLabel.transform, room.TryPetNamePoint(cell.Id, out var point), point);
            var ray = _ctrl.Cam.ScreenPointToRay(Input.mousePosition);
            bool hovering = room.TryPickPetCare(ray, out var hovered, out float propDistance);
            if (hovering && room.PickPet(ray, out float petDistance) >= 0 && petDistance < propDistance) hovering = false;
            foreach (var (action, (_, badge)) in _petCareChips)
            {
                var rect = (RectTransform)badge.transform;
                PlacePetSceneLabel(rect, room.TryPetCarePoint(action, out var point), point);
                if (!badge.gameObject.activeSelf) continue;
                rect.localScale = hovering && action == hovered ? Vector3.one * 1.16f : Vector3.one;
            }
            foreach (var (dog, badge) in _petToyStations)
            {
                var toy = _ctrl.HeldPetToy == null && !room.PetActionPlaying ? S.PetToy(S.CurrentShop, dog) : null;
                PlacePetSceneLabel((RectTransform)badge.transform, toy != null, toy != null ? room.PetToyPoint(toy) : default);
            }
            bool intro = occupied && _ctrl.SelectedPet < 0 && now < _petIntroUntil;
            PlacePetSceneLabel(_petIntro, intro, room.PetHouseWorld + Vector3.up * 1.2f);
            if (intro) _petIntro.GetComponent<CanvasGroup>().alpha = Mathf.Clamp01(_petIntroUntil - now);
            if (_petCareBubble != null && now >= _petCareBubbleUntil)
            {
                Kill.It(_petCareBubble.gameObject);
                _petCareBubble = null;
            }
        }

        private void PlacePetSceneLabel(RectTransform label, bool show, Vector3 world)
        {
            if (show)
            {
                Vector3 point = _ctrl.Cam.WorldToScreenPoint(world);
                show = RectTransformUtility.ScreenPointToLocalPointInRectangle(_petSceneLabels, point, null, out var local) && point.z > 0;
                if (show)
                    label.anchoredPosition = local;
            }
            if (label.gameObject.activeSelf != show) label.gameObject.SetActive(show);
        }

    }
}
