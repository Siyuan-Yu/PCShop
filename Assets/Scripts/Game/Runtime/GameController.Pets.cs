using System.Linq;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using PCShopSell.Game.UI;
using UnityEngine;

namespace PCShopSell.Game
{
    public sealed partial class GameController
    {
        private string _petFocusShop, _petToy;
        private float _petPreviousSize, _petPreviousYaw, _petPreviousPitch;
        private long _selectedPet = -1;
        private bool _petActionWasPlaying;
        public bool PetFocusActive => _petFocusShop != null;
        public long SelectedPet => _selectedPet;
        public string HeldPetToy => _petToy;

        private void EnterPetFocus()
        {
            if (!InInterior || !Interior.NearPetHouse || PetFocusActive) return;
            _petFocusShop = Session.CurrentShop.Place.Id;
            _petPreviousSize = _rig.Size;
            _petPreviousYaw = CameraRig.Yaw;
            _petPreviousPitch = CameraRig.Pitch;
            _rig.SetPlaceAngles(CameraRig.DefaultYaw,43);
            _rig.Size = Interior.PetCameraSize;
            Interior.SetPetReachSide(CameraRig.Rotation * Vector3.back);
            _selectedPet = -1;
            Ui.OpenPetFocusHud();
        }

        public void ExitPetFocus()
        {
            if (!PetFocusActive) return;
            _petFocusShop = null;
            _petToy = null;
            _selectedPet = -1;
            _petActionWasPlaying = false;
            Interior?.EndPetInteraction();
            _rig.Size = _petPreviousSize;
            _rig.SetPlaceAngles(_petPreviousYaw,_petPreviousPitch);
            Ui.ClosePetFocusHud();
        }

        private void UpdatePetFocus()
        {
            if (!PetFocusActive) return;
            if (!InInterior || Session.IsGameOver || !Interior.PetHousePresent || Session.CurrentShop.Place.Id != _petFocusShop)
            {
                ExitPetFocus();
                return;
            }
            var pets = Session.PetGuests(Session.CurrentShop);
            var selected = pets.FirstOrDefault(p=>p.Id==_selectedPet);
            if (selected == null && _selectedPet >= 0)
                SelectBoardedPet(-1);
            else ClearIncompatiblePetToy(selected);
            Interior.MarkPet(_selectedPet);
            bool playing = Interior.PetActionPlaying;
            Ui.RefreshPetFocusHud(_petActionWasPlaying != playing);
            _petActionWasPlaying = playing;
        }

        public void SelectBoardedPet(long id)
        {
            if (!PetFocusActive || Interior.PetActionPlaying || _selectedPet == id) return;
            var pet = Session.PetGuests(Session.CurrentShop).FirstOrDefault(p=>p.Id==id);
            if (id >= 0 && pet == null) return;
            _selectedPet = id;
            ClearIncompatiblePetToy(pet);
            Interior.MarkPet(id);
            Ui.RefreshPetFocusHud();
        }

        public void SelectNextBoardedPet(int direction, bool attentionOnly = false)
        {
            if (!PetFocusActive || Interior.PetActionPlaying) return;
            var shop = Session.CurrentShop;
            var pets = Session.PetGuests(shop);
            if (pets.Count == 0) return;
            int step = direction < 0 ? -1 : 1;
            int index = step > 0 ? -1 : 0;
            for (int i = 0; i < pets.Count; i++)
                if (pets[i].Id == _selectedPet) { index = i; break; }
            for (int i = 0; i < pets.Count; i++)
            {
                index = (index + step + pets.Count) % pets.Count;
                if (attentionOnly && !Session.PetNeedsAttention(shop, pets[index])) continue;
                SelectBoardedPet(pets[index].Id);
                return;
            }
        }

        private void ClearIncompatiblePetToy(PetStay pet)
        {
            if (_petToy == null || Interior.PetActionPlaying) return;
            if (pet != null && PetShopCatalog.IsDogToy(_petToy) == pet.Dog) return;
            _petToy = null;
            Interior.HoldPetToy(null);
        }

        public void PickUpPetToy(PlacedFurniture station)
        {
            if (!PetFocusActive || Interior.PetActionPlaying || station == null) return;
            var pet = Session.PetGuests(Session.CurrentShop).FirstOrDefault(p => p.Id == _selectedPet);
            if (pet == null || !Session.PetToys(Session.CurrentShop, pet.Dog).Contains(station)) return;
            _petToy = station.Id;
            Interior.HoldPetToy(_petToy, station);
            Ui.RefreshPetFocusHud();
        }

        public void PickUpFocusPetToy(PlacedFurniture station, bool dog)
        {
            if (!PetFocusActive || Interior.PetActionPlaying || station == null) return;
            var pets = Session.PetGuests(Session.CurrentShop);
            var pet = pets.FirstOrDefault(p => p.Id == _selectedPet && p.Dog == dog)
                ?? pets.FirstOrDefault(p => p.Dog == dog);
            if (pet == null) return;
            SelectBoardedPet(pet.Id);
            PickUpPetToy(station);
        }

        public void InteractWithPet(bool useToy)
        {
            if (!PetFocusActive || Interior.PetActionPlaying || useToy && _petToy == null) return;
            string toy = useToy ? _petToy : null;
            if (!Session.PlayWithBoardedPet(_selectedPet,toy)) return;
            if (!useToy && _petToy != null)
            {
                _petToy = null;
                Interior.HoldPetToy(null);
            }
            Interior.AnimatePetAction(_selectedPet, toy == null ? null : PetShopCatalog.IsDogToy(toy) ? PetShopCatalog.Ball : PetShopCatalog.Wand);
            _petActionWasPlaying = Interior.PetActionPlaying;
            Ui.RefreshPetFocusHud();
        }

        public void PlayWithSelectedPet()
        {
            if (!PetFocusActive || Interior.PetActionPlaying) return;
            var shop = Session.CurrentShop;
            var pet = Session.PetGuests(shop).FirstOrDefault(p => p.Id == _selectedPet);
            if (pet == null) return;
            if (_petToy != null)
            {
                InteractWithPet(true);
                return;
            }
            var station = Session.PetToy(shop, pet.Dog);
            if (station == null)
            {
                InteractWithPet(false);
                return;
            }
            if (!Session.PlayWithBoardedPet(pet.Id, station.Id)) return;
            Interior.AnimatePetAction(pet.Id, pet.Dog ? PetShopCatalog.Ball : PetShopCatalog.Wand, station);
            _petActionWasPlaying = Interior.PetActionPlaying;
            Ui.RefreshPetFocusHud();
        }

        public void UsePetCareStation(PetCareAction action)
        {
            if (!PetFocusActive || Interior.PetActionPlaying) return;
            var shop = Session.CurrentShop;
            if (!Session.HasPetsForCare(shop, action)) return;
            if (Session.PetCareDoneToday(shop, action) || action != PetCareAction.Water && Session.PetCareStock(shop, action) == 0)
                Ui.ShowPetCareStatus(action);
            else
            {
                Session.CareForBoardedPets(action);
                Ui.RefreshPetFocusHud();
            }
        }

        private void HandlePetFocusKeys()
        {
            if (Ui.AnyModalOpen)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) Ui.CloseTopWindow();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape)) { ExitPetFocus(); return; }
            if (Input.GetKeyDown(KeyCode.Space)) Session.Time.TogglePause();
            HandleTimeSpeedKeys();
            Ui.HandleHudPanelKeys();
            if (Ui.AnyModalOpen) return;
            if (DirectionalInput.LeftPressed) SelectNextBoardedPet(-1);
            else if (DirectionalInput.RightPressed) SelectNextBoardedPet(1);
            if (Input.GetKeyDown(KeyCode.F)) InteractWithPet(_petToy != null);
            if (!Input.GetMouseButtonDown(0) || GameUi.PointerOverUi) return;
            var ray = Cam.ScreenPointToRay(Input.mousePosition);
            long picked = Interior.PickPet(ray,out float petDistance);
            if (Interior.TryPickPetCare(ray,out var care,out float propDistance) && propDistance < petDistance)
            {
                UsePetCareStation(care);
                return;
            }
            if (picked >= 0) { SelectBoardedPet(picked); return; }
            var shop = Session.CurrentShop;
            PlacedFurniture closest = null;
            bool forDog = false;
            float nearest = float.PositiveInfinity;
            foreach (bool dog in Session.PetGuests(shop).Select(pet => pet.Dog).Distinct())
            {
                foreach (var toy in Session.PetToys(shop, dog))
                {
                    var point = Interior.PetToyPoint(toy) - Vector3.up * .31f;
                    if (new Bounds(point, new Vector3(.44f, .48f, .44f)).IntersectRay(ray, out float distance) && distance < nearest)
                    {
                        closest = toy;
                        forDog = dog;
                        nearest = distance;
                    }
                }
            }
            if (closest != null) { PickUpFocusPetToy(closest, forDog); return; }
            SelectBoardedPet(-1);
        }
    }
}
