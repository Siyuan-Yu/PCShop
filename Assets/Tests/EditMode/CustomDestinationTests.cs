using System.Linq;
using NUnit.Framework;
using PCShopSell.Core.Session;
using PCShopSell.Game;
using PCShopSell.Game.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Tests
{
    public sealed class CustomDestinationTests
    {
        private static void WithUi(GameSession session,System.Action<GameUi> action)
        {
            var root=new GameObject("CustomDestinationRegression");root.SetActive(false);
            var controller=root.AddComponent<GameController>();
            typeof(GameController).GetProperty("Session").SetValue(controller,session);
            typeof(GameController).GetProperty("City").SetValue(controller,session.City);
            var existing=UnityEngine.EventSystems.EventSystem.current;
            var ui=new GameUi(controller);
            typeof(GameController).GetProperty("Ui").SetValue(controller,ui);
            try{action(ui);}
            finally
            {
                ui.CloseAllWindows();
                foreach(var canvas in ui.Canvases)Object.DestroyImmediate(canvas.gameObject);
                Object.DestroyImmediate(root);
                if(existing==null&&UnityEngine.EventSystems.EventSystem.current!=null)
                    Object.DestroyImmediate(UnityEngine.EventSystems.EventSystem.current.gameObject);
            }
        }
        private static Button Button(GameUi ui,string name)=>ui.Canvases
            .SelectMany(c=>c.GetComponentsInChildren<Button>()).Single(b=>b.name==name);
        private static string Caption(GameUi ui)=>Button(ui,"ShortcutGo_3").GetComponentInChildren<Text>().text;
        private static T Control<T>(GameUi ui, string name) where T : Component =>
            ui.Canvases.SelectMany(c => c.GetComponentsInChildren<T>()).Single(control => control.name == name);

        [Test]
        public void SavingUpdatesTheShortcutWithoutTravelAndPersistsAcrossReload()
        {
            using(var s=GameSessionTests.Make())
            {
                WithUi(s,ui=>
                {
                    Assert.AreEqual("选择目的地",Caption(ui));
                    var now=s.Clock.Now;var balance=s.Ledger.Balance;var position=s.PlayerPosition;
                    Button(ui,"ShortcutGo_3").onClick.Invoke();
                    Button(ui,"DestinationRow_dealer").onClick.Invoke();
                    Assert.IsNull(s.CityDefaultDestination);
                    Button(ui,"DestinationSave").onClick.Invoke();
                    Assert.AreEqual("dealer",s.CityDefaultDestination);
                    Assert.AreEqual(s.City.GetPlace("dealer").Name,Caption(ui));
                    Assert.False(Button(ui,"DestinationSave").interactable);
                    Assert.True(ui.AnyModalOpen);Assert.IsNull(s.CityIntent);Assert.IsNull(s.Trip);
                    Assert.AreEqual(now,s.Clock.Now);Assert.AreEqual(balance,s.Ledger.Balance);Assert.AreEqual(position,s.PlayerPosition);
                    Button(ui,"DestinationRow_tea").onClick.Invoke();
                    ui.CloseAllWindows();
                    Assert.AreEqual("dealer",s.CityDefaultDestination,"关闭窗口保留上一次明确保存的地点");
                });
                var save=JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(s.CreateSave()));
                using(var loaded=GameSession.Load(s.City,save))WithUi(loaded,ui=>
                {
                    Assert.AreEqual("dealer",loaded.CityDefaultDestination);
                    Assert.AreEqual(loaded.City.GetPlace("dealer").Name,Caption(ui));
                    Button(ui,"ShortcutGo_3").onClick.Invoke();
                    Assert.AreEqual("dealer",loaded.CityIntent?.TargetPlaceId);
                    Assert.NotNull(loaded.Trip);
                });
            }
        }

        [Test]
        public void GoingNowUsesTheSelectedDestinationAndLeavesTheShortcutAlone()
        {
            using var s = GameSessionTests.Make();
            s.SetCityDefault("dealer");
            Assert.True(s.SetVehicle(VehicleKind.Taxi));
            var target = s.City.GetPlace("tea");
            Assert.IsNull(s.CityDestinationTravelBlocker(target, out int minutes, out var fare));
            var balance = s.Ledger.Balance;
            WithUi(s, ui =>
            {
                Button(ui, "ShortcutArrow_3").onClick.Invoke();
                Button(ui, "DestinationRow_tea").onClick.Invoke();
                StringAssert.Contains($"约 {minutes} 分钟", Control<Text>(ui, "DestinationTravel").text);
                StringAssert.Contains(fare.ToString(), Control<Text>(ui, "DestinationTravel").text);
                Assert.AreEqual(balance, s.Ledger.Balance);
                Button(ui, "DestinationGo").onClick.Invoke();
                Assert.AreEqual("tea", s.CityIntent?.TargetPlaceId);
                Assert.NotNull(s.Trip);
                Assert.AreEqual("dealer", s.CityDefaultDestination);
                Assert.AreEqual(balance - fare, s.Ledger.Balance);
                Assert.False(ui.AnyModalOpen);
                Button(ui, "ShortcutArrow_3").onClick.Invoke();
                var list = Control<RectTransform>(ui, "DestinationResults");
                Assert.AreEqual("最近前往", list.GetChild(0).GetComponent<Text>().text);
                Assert.AreEqual("DestinationRow_tea", list.GetComponentsInChildren<Button>().First().name);
            });
        }

        [Test]
        public void SearchCombinesKeywordsTypeAndDistrictAndClearsAnEmptyResult()
        {
            using var initial = DistrictProgressionTests.Make();
            var save = initial.CreateSave();
            save.districtProgress.UnlockedTier = 3;
            using var s = GameSession.Load(initial.City, save);
            var bank = s.BankPlace;
            WithUi(s, ui =>
            {
                Button(ui, "ShortcutArrow_3").onClick.Invoke();
                var search = Control<InputField>(ui, "DestinationSearch");
                var type = Control<Dropdown>(ui, "DestinationType");
                var district = Control<Dropdown>(ui, "DestinationDistrict");
                var list = Control<RectTransform>(ui, "DestinationResults");
                foreach (var dropdown in new[] { type, district })
                {
                    var item = (RectTransform)dropdown.itemText.transform.parent;
                    Assert.AreEqual(dropdown.options.Count * item.sizeDelta.y, dropdown.template.sizeDelta.y);
                    Assert.IsNull(dropdown.template.GetComponent<ScrollRect>());
                }
                var labels = new[] { "全部片区", "旧塔片区", "桥东片区", "林荫里片区", "云庭片区" };
                CollectionAssert.AreEqual(labels.Take(s.DistrictAccessTier + 2), district.options.Select(option => option.text));
                int bankDistrict = s.DistrictTierOf(bank);
                district.value = bankDistrict + 1;
                var places = s.City.PublicPlaces.Where(p => s.DistrictTierOf(p) == bankDistrict).ToArray();
                Assert.That(places.Select(p => p.StreetId).Distinct().Count(), Is.GreaterThan(1));
                CollectionAssert.AreEquivalent(places.Select(p => "DestinationRow_" + p.Id),
                    list.GetComponentsInChildren<Button>().Select(b => b.name));
                type.value = type.options.FindIndex(option => option.text == "公共服务");
                search.text = "还款 " + bank.Name + " " + labels[bankDistrict + 1];
                CollectionAssert.AreEqual(new[] { "DestinationRow_" + bank.Id },
                    list.GetComponentsInChildren<Button>().Select(b => b.name));
                Assert.AreEqual(bank.Name, Control<Text>(ui, "DestinationName").text);
                search.text = "还款 找不到";
                Assert.False(Button(ui, "DestinationGo").interactable);
                Assert.False(Button(ui, "DestinationSave").interactable);
                Button(ui, "DestinationClearFilters").onClick.Invoke();
                Assert.AreEqual("", search.text);
                Assert.AreEqual(0, type.value);
                Assert.AreEqual(0, district.value);
                Assert.That(list.GetComponentsInChildren<Button>().Length, Is.GreaterThan(1));
                Assert.AreSame(search, Control<InputField>(ui, "DestinationSearch"));
                Assert.IsNull(s.CityDefaultDestination);
            });
        }
    }
}
