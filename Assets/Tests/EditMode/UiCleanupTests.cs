using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;
using PCShopSell.Game;
using PCShopSell.Game.Runtime;
using PCShopSell.Game.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PCShopSell.Tests
{
    public class UiCleanupTests
    {
        [Test]
        public void SharedButtonSkinKeepsFillBorderAndCaptionInSync()
        {
            var root = new GameObject("ButtonSkinTest");
            try
            {
                var button = Ui.Button(root.transform, "测试", () => { });
                var caption = button.GetComponentInChildren<Text>();
                var border = button.GetComponent<Outline>();
                Assert.AreEqual(Ui.ButtonBg, button.image.color);
                Assert.AreEqual(Ui.PaperBorder, border.effectColor);
                Assert.AreEqual(Ui.TextColor, caption.color);

                Ui.SetButtonFill(button, Ui.SelectedButton(true));
                var underline = button.transform.Find("SelectionUnderline").GetComponent<Image>();
                Assert.AreEqual(Ui.SelectionSurface, button.image.color);
                Assert.AreEqual(Ui.SelectionEdge, border.effectColor);
                Assert.AreEqual(Ui.TextColor, caption.color);
                Assert.AreEqual(new Color32(136, 96, 44, 255), (Color32)underline.color);
                Assert.True(underline.enabled);
                Assert.False(underline.raycastTarget);

                button.interactable = false;
                Assert.AreEqual(Ui.SelectionSurface, button.image.color);
                Assert.AreEqual(Ui.TextColor, caption.color);
                Assert.True(underline.enabled);
                button.interactable = true;

                Ui.SetButtonFill(button, Ui.ButtonHot, amberSelected: true);
                Assert.AreEqual(Ui.ButtonHot, button.image.color);
                Assert.AreEqual(new Color32(255, 241, 201, 255), (Color32)underline.color);
                Assert.True(underline.enabled);
                Ui.SetButtonFill(button, Ui.ButtonHot);
                Assert.AreEqual(Ui.ButtonHot, button.image.color);
                Assert.False(underline.enabled);

                Ui.SetButtonFill(button, Ui.SelectedButton(false));
                Assert.AreEqual(Ui.ButtonBg, button.image.color);
                Assert.AreEqual(Ui.PaperBorder, border.effectColor);
                Assert.AreEqual(Ui.TextColor, caption.color);

                var option = Ui.Button(root.transform, "平价服装 ✓\n在库 6 件 · 1 个货架", null, 17, Ui.SelectedButton(true));
                Assert.AreEqual(Ui.SelectionSurface, option.image.color);
                Assert.AreEqual(Ui.SelectionEdge, option.GetComponent<Outline>().effectColor);
                Assert.IsNull(option.transform.Find("SelectionUnderline"), "双行库存说明保留完整的可读空间");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test] public void HudCanBeConstructedBeforeSessionStarts()
        {
            var root = new GameObject("HudStartupTest");
            root.SetActive(false);
            var controller = root.AddComponent<GameController>();
            var previous = UnityEngine.EventSystems.EventSystem.current;
            GameUi ui = null;
            try
            {
                Assert.IsNull(controller.Session);
                ui = new GameUi(controller);
                var brand = ui.Canvases.SelectMany(c => c.GetComponentsInChildren<Button>(true))
                    .Single(b => b.name == "HudBrand");
                Assert.True(brand.gameObject.activeSelf);
            }
            finally
            {
                if (ui != null)
                    foreach (var canvas in ui.Canvases) UnityEngine.Object.DestroyImmediate(canvas.gameObject);
                UnityEngine.Object.DestroyImmediate(root);
                if (previous == null && UnityEngine.EventSystems.EventSystem.current != null)
                    UnityEngine.Object.DestroyImmediate(UnityEngine.EventSystems.EventSystem.current.gameObject);
            }
        }

        [TestCase(GameLanguage.Chinese, 999_999_999L, "¥9,999,999.99", "¥9,999,999.99")]
        [TestCase(GameLanguage.Chinese, 1_000_000_000L, "¥1000万", "¥10,000,000")]
        [TestCase(GameLanguage.Chinese, 9_999_999_999L, "¥9999万", "¥99,999,999.99")]
        [TestCase(GameLanguage.Chinese, 12_500_000_000L, "¥1.25亿", "¥125,000,000")]
        [TestCase(GameLanguage.Chinese, 100_000_000_000_000L, "¥1兆", "¥1,000,000,000,000")]
        [TestCase(GameLanguage.Chinese, long.MinValue, "-¥9.22京", "-¥92,233,720,368,547,758.08")]
        [TestCase(GameLanguage.TraditionalChinese, 12_500_000_000L, "¥1.25億", null)]
        [TestCase(GameLanguage.Japanese, 12_500_000_000L, "¥1.25億", null)]
        [TestCase(GameLanguage.Korean, 12_500_000_000L, "¥1.25억", null)]
        [TestCase(GameLanguage.English, 12_500_000_000L, "¥125M", "¥125,000,000")]
        [TestCase(GameLanguage.Spanish, 12_500_000_000L, "¥125\u00a0M", null)]
        [TestCase(GameLanguage.BrazilianPortuguese, 12_500_000_000L, "¥125\u00a0mi", null)]
        [TestCase(GameLanguage.French, 12_500_000_000L, "¥125\u00a0M", null)]
        public void HudCashAbbreviatesLargeBalancesWithoutChangingTheFullAmount(GameLanguage language,
            long cents, string displayed, string fullAmount)
        {
            bool hadLanguage = PlayerPrefs.HasKey(MenuLocalization.PreferenceKey);
            string previousLanguage = PlayerPrefs.GetString(MenuLocalization.PreferenceKey);
            try
            {
                MenuLocalization.Current = language;
                using var rig = new Rig();
                rig.S.Ledger.Restore(Money.FromCents(cents), null);
                rig.Call("UpdateHudCashMotion");
                Assert.AreEqual(displayed, rig.Components<Text>().Single(t => t.name == "HudCashAmount").text);
                if (fullAmount != null)
                    Assert.That(rig.Button("HudCash").GetComponent<TipTarget>().Text(), Does.Contain(fullAmount + "\n"));
            }
            finally
            {
                if (hadLanguage) PlayerPrefs.SetString(MenuLocalization.PreferenceKey, previousLanguage);
                else PlayerPrefs.DeleteKey(MenuLocalization.PreferenceKey);
                PlayerPrefs.Save();
            }
        }

        private sealed class Rig : IDisposable
        {
            public readonly GameSession S;
            public readonly GameUi Ui;
            public readonly GameController Controller;
            private readonly GameObject _root;
            private readonly UnityEngine.EventSystems.EventSystem _previous;
            public Rig(GameSession session = null)
            {
                S = session ?? GameSessionTests.Make(5000000, 600);
                S.EventsEnabled = false; S.Clock.Restore(new GameDate(15), 600); S.PlayerShop.Reputation = 100;
                GameSessionTests.Teleport(S, S.PlayerShopPlace.Id);
                _root = new GameObject("UiCleanupTest"); _root.SetActive(false);
                Controller = _root.AddComponent<GameController>();
                typeof(GameController).GetProperty("Session").SetValue(Controller, S);
                typeof(GameController).GetProperty("City").SetValue(Controller, S.City);
                _previous = UnityEngine.EventSystems.EventSystem.current;
                Ui = new GameUi(Controller);
            }
            public T[] Components<T>() where T : Component => Ui.Canvases.SelectMany(c => c.GetComponentsInChildren<T>()).ToArray();
            public string Text => string.Join("\n", Components<Text>().Select(t => t.text));
            public Button Button(string name) => Components<Button>().Single(b => b.name == name);
            public Transform Workspace(string group) => Components<Transform>().Single(t => t.name == "Workspace_" + group);
            public void ClickCaption(string caption) => Components<Button>().Single(b => b.GetComponentInChildren<Text>()?.text == caption).onClick.Invoke();
            public object Call(string method, params object[] args)
            {
                var target=typeof(GameUi).GetMethod(method,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
                var parameters=target.GetParameters();
                if(args.Length>parameters.Length)throw new TargetParameterCountException(method);
                var supplied=new object[parameters.Length];
                for(int i=0;i<supplied.Length;i++)
                    supplied[i]=i<args.Length?args[i]:parameters[i].HasDefaultValue?parameters[i].DefaultValue
                        :throw new TargetParameterCountException(method+" 缺少必需参数 "+parameters[i].Name);
                return target.Invoke(Ui,supplied);
            }
            public void RentSecond()
            {
                S.DebugAddListing("tea", 0, 60, Money.FromYuan(1000)); GameSessionTests.Teleport(S, "agency");
                Assert.True(S.SignLease("tea", true)); GameSessionTests.Teleport(S, "tea");
            }
            public void Dispose()
            {
                Ui.CloseAllWindows(); foreach (var canvas in Ui.Canvases) UnityEngine.Object.DestroyImmediate(canvas.gameObject);
                UnityEngine.Object.DestroyImmediate(_root);
                if (_previous == null && UnityEngine.EventSystems.EventSystem.current != null)
                    UnityEngine.Object.DestroyImmediate(UnityEngine.EventSystems.EventSystem.current.gameObject);
                S.Dispose();
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SleepTransitionOwnsItsFadeAndReleasesInput(bool sleepThrows)
        {
            using var rig = new Rig();
            bool previousEffects = UiFx.ForceEnabled;
            bool? bedResult = null;
            bool Sleep()
            {
                if (sleepThrows) throw new InvalidOperationException("睡眠请求异常");
                return false;
            }

            var transition = (System.Collections.IEnumerator)rig.Call("PlaySleepTransition",
                (Func<bool>)Sleep, (Action<bool>)(slept => bedResult = slept));
            UiFx.ForceEnabled = true;
            try
            {
                Assert.True(transition.MoveNext());
                Assert.True(rig.S.Time.IsHeld);
                var screen = rig.Components<Transform>().Single(t => t.name == "Window_睡眠转场");
                var fade = screen.GetComponents<CanvasGroup>().Single();
                UiFx.Tick(.1f);
                Assert.AreEqual(0f, fade.alpha, "遮罩透明度应由睡眠协程控制");

                if (sleepThrows)
                    Assert.Throws<InvalidOperationException>(() => transition.MoveNext());
                else
                {
                    Assert.True(transition.MoveNext());
                    Assert.False(transition.MoveNext());
                }

                Assert.AreEqual(false, bedResult);
                Assert.False(fade.blocksRaycasts);
                Assert.False(rig.Ui.AnyModalOpen);
                Assert.False(rig.S.Time.IsHeld);
            }
            finally
            {
                ((IDisposable)transition).Dispose();
                UiFx.ForceEnabled = previousEffects;
            }
        }

        [Test]
        public void SpaceIsReservedFromUiSubmitWhileEnterAndControllerStillSubmit()
        {
            var settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/InputManager.asset").Single();
            using var inputManager = new SerializedObject(settings);
            var axes = inputManager.FindProperty("m_Axes");
            var keys = Enumerable.Range(0, axes.arraySize).Select(axes.GetArrayElementAtIndex)
                .Where(axis => axis.FindPropertyRelative("m_Name").stringValue == "Submit")
                .SelectMany(axis => new[]
                {
                    axis.FindPropertyRelative("positiveButton").stringValue,
                    axis.FindPropertyRelative("altPositiveButton").stringValue
                }).ToArray();
            CollectionAssert.DoesNotContain(keys, "space");
            CollectionAssert.IsSubsetOf(new[] { "return", "enter", "joystick button 0" }, keys);
        }

        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator OpeningEmployeePurchaseClearsTheOpenerSelection()
        {
            yield return new UnityEngine.TestTools.EnterPlayMode();
            using (var r = new Rig())
            {
                r.S.CurrentShop.Buyer = new Employee { Name = "乔禾", DailyWageYuan = 120 };
                r.Ui.OpenDock();
                r.Ui.DebugSelectTab(5);
                yield return null;
                var arrange = r.Components<Button>().Single(b => b.GetComponentInChildren<Text>()?.text == "安排进货");
                var events = EventSystem.current;
                Assert.NotNull(events);
                events.SetSelectedGameObject(arrange.gameObject);
                Assert.AreSame(arrange.gameObject, events.currentSelectedGameObject);
                ExecuteEvents.Execute(events.currentSelectedGameObject, new BaseEventData(events), ExecuteEvents.submitHandler);

                Assert.IsTrue(r.S.Time.IsHeld);
                Assert.IsNull(events.currentSelectedGameObject);
                Assert.AreEqual(1, r.Components<Transform>().Count(t => t.name.StartsWith("Window_定期采购清单")));
                Assert.IsTrue(r.Ui.CloseTopWindow());
                Assert.IsFalse(r.S.Time.IsHeld);
            }
            yield return new UnityEngine.TestTools.ExitPlayMode();
        }

        [Test]
        public void HudScalesStatusAndFunctionRowsTogether()
        {
            using var rig = new Rig();
            var top = (RectTransform)rig.Components<Transform>().Single(t => t.name == "TopBar");
            var canvas = top.GetComponentInParent<Canvas>();
            canvas.GetComponent<CanvasScaler>().enabled = false;
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.scaleFactor = 1;
            var viewport = (RectTransform)canvas.transform;
            var row = (RectTransform)top.Find("Row");
            var statusRow = (RectTransform)top.Find("HudStatusRow");
            var shortcuts = (RectTransform)rig.Components<Transform>().Single(t => t.name == "HudFunctionBar");
            shortcuts.gameObject.SetActive(true);
            var functions = (RectTransform)rig.Button("HudManagement").transform.parent;
            var contacts = rig.Button("HudContacts");
            var price = (RectTransform)rig.Button("HudPrices").transform;
            var menu = (RectTransform)rig.Button("HudMenu").transform;
            var timeControls = (RectTransform)row.Find("HudTimeControls");
            var speeds = TimeController.Speeds.Select(speed => rig.Button("HudSpeed_" + speed)).ToArray();
            var pause = rig.Button("HudPauseTime");
            Assert.AreSame(functions, price.parent);
            Assert.AreSame(statusRow, menu.parent);
            Assert.AreEqual("物价", price.GetComponentInChildren<Text>().text);
            Assert.AreSame(functions, contacts.transform.parent);
            Assert.AreEqual("K", contacts.transform.Find("NavigationShortcut").GetComponent<Text>().text);
            Assert.AreEqual(Ui.ButtonHot, rig.Button("ShortcutGo_0").image.color);

            speeds[0].onClick.Invoke();
            Assert.AreEqual(TimeController.Speeds[0], rig.S.Time.Speed);
            pause.onClick.Invoke();
            Assert.True(rig.S.Time.IsUserPaused);
            rig.Call("RefreshHudTimeControls");
            Assert.AreEqual("继续", pause.GetComponentInChildren<Text>().text);
            Assert.AreEqual(Ui.SelectionSurface, speeds[0].image.color);
            rig.S.Time.Hold();
            rig.Call("RefreshHudTimeControls");
            Assert.AreEqual("窗口暂停", pause.GetComponentInChildren<Text>().text);

            Rect Bounds(RectTransform target)
            {
                var corners = new Vector3[4];
                target.GetWorldCorners(corners);
                Vector3 min = viewport.InverseTransformPoint(corners[0]);
                Vector3 max = viewport.InverseTransformPoint(corners[2]);
                return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            }

            const int referenceWidth = 2352;
            float referenceMenuWidth = 0;
            float referencePriceWidth = 0;
            foreach (int width in new[] { referenceWidth, 2016, 1920, 1280, 1024, 2560 })
            {
                viewport.sizeDelta = new Vector2(width, 1080);
                rig.Call("FitHudLayout");
                LayoutRebuilder.ForceRebuildLayoutImmediate(row);
                LayoutRebuilder.ForceRebuildLayoutImmediate(statusRow);
                LayoutRebuilder.ForceRebuildLayoutImmediate(shortcuts);
                float scale = Mathf.Min(1f, (float)width / referenceWidth);
                Rect topRect = Bounds(top);
                Rect menuRect = Bounds(menu);
                Rect priceRect = Bounds(price);
                if (width == referenceWidth)
                {
                    referenceMenuWidth = menuRect.width;
                    referencePriceWidth = priceRect.width;
                }
                Assert.AreEqual(58 * scale, topRect.height, .1);
                Assert.AreEqual(referenceMenuWidth * scale, menuRect.width, .1);
                Assert.AreEqual(referencePriceWidth * scale, priceRect.width, .1);
                Assert.That(topRect.xMin, Is.GreaterThan(viewport.rect.xMin));
                Assert.That(topRect.xMax, Is.LessThan(viewport.rect.xMax));
                Assert.AreEqual(Bounds(timeControls).center.y, menuRect.center.y, .1);
                Assert.That(Bounds(timeControls).xMax, Is.LessThan(menuRect.xMin));
                Assert.That(menuRect.xMax, Is.LessThanOrEqualTo(topRect.xMax));
                Assert.That(menuRect.yMin, Is.GreaterThanOrEqualTo(topRect.yMin));
                Assert.That(menuRect.yMax, Is.LessThanOrEqualTo(topRect.yMax));
                Assert.AreEqual(4 * scale, topRect.yMin - Bounds(shortcuts).yMax, .1);
                Assert.That(priceRect.yMax, Is.LessThan(topRect.yMin));
                foreach (Button button in functions.GetComponentsInChildren<Button>())
                {
                    Assert.AreEqual(priceRect.center.y, Bounds((RectTransform)button.transform).center.y, .1);
                    Assert.That(Bounds((RectTransform)button.transform).xMax, Is.LessThanOrEqualTo(Bounds(shortcuts).xMax));
                }

                var firstSpeedRect = (RectTransform)speeds[0].transform;
                foreach (var button in speeds)
                {
                    var rect = (RectTransform)button.transform;
                    var caption = button.GetComponentInChildren<Text>();
                    Assert.AreEqual(firstSpeedRect.rect.width, rect.rect.width, .1);
                    Assert.AreEqual(Bounds(firstSpeedRect).center.y, Bounds(rect).center.y, .1);
                    Assert.AreEqual(HorizontalWrapMode.Overflow, caption.horizontalOverflow);
                    Assert.That(caption.preferredWidth, Is.LessThanOrEqualTo(caption.rectTransform.rect.width + 1));
                }
                Assert.That(Bounds((RectTransform)speeds.Last().transform).xMax, Is.LessThan(Bounds(timeControls).xMax));
            }
            rig.S.Time.Release();

            rig.Button("HudPrices").onClick.Invoke();
            Assert.That(rig.Workspace("market").GetComponentsInChildren<Text>().Select(label => label.text), Does.Contain("价格走势"));
            rig.Ui.CloseAllWindows();
            Assert.True(rig.Ui.TryHotkey(KeyCode.I));
            Assert.NotNull(rig.Workspace("market"));
            rig.Ui.CloseAllWindows();
            contacts.onClick.Invoke();
            Assert.IsTrue(rig.Button("CallTruck").transform.IsChildOf(rig.Workspace("people")));
            rig.Ui.CloseAllWindows();
            Assert.True(rig.Ui.TryHotkey(KeyCode.K));
            Assert.IsTrue(rig.Button("CallTruck").transform.IsChildOf(rig.Workspace("people")));
        }

        [TestCase(0)]
        [TestCase(1)]
        public void SoloParkWalkHasFreeRoutesAndNoPurchaseOrConversationControls(int route)
        {
            using var rig = new Rig(DistrictProgressionTests.Make());
            var park = rig.S.City.GetPlace("life_hike");
            GameSessionTests.Teleport(rig.S, park.Id);
            rig.Ui.OpenCityVenue(park);
            var routes = rig.Components<Button>().Where(b => b.GetComponentInChildren<Text>()?.text == "选这条路线").ToArray();
            Assert.AreEqual(2, routes.Length);
            StringAssert.Contains("公园步道", rig.Text);
            Money before = rig.S.Ledger.Balance;

            routes[route].onClick.Invoke();
            var walk = rig.S.RunningCityActivity;
            Assert.NotNull(walk, rig.S.VenueServiceBlocker("hike", route));
            Assert.AreEqual(route, walk.ServiceChoice);
            Assert.AreEqual(0, walk.EntryCostCents);
            Assert.AreEqual(before, rig.S.Ledger.Balance);
            rig.Ui.UpdateCityLifeHud(1);
            StringAssert.Contains("散步详情", rig.Text);
            rig.Ui.OpenCityVenue(park);
            StringAssert.Contains("散步路线", rig.Text);
            Assert.That(rig.Text, Does.Not.Contain("本次消费").And.Not.Contain("打开场所菜单")
                .And.Not.Contain("打开菜单 / 服务").And.Not.Contain("聊生活").And.Not.Contain("分享经历"));
            rig.Ui.CloseAllWindows();
            rig.S.AdvanceClock(walk.Duration);
            Assert.AreEqual(CityActivityPhase.Completed, walk.State, walk.EndReason);
            rig.Ui.OpenCityActivitySettlement(walk.Id);
            Assert.That(rig.Text, Does.Not.Contain("本次支出").And.Not.Contain("参考费用"));
        }

        [Test]
        public void ParkWalkTopicsOpenDialogueAndReturnToTheUnsettledWalk()
        {
            using var rig = new Rig(DistrictProgressionTests.Make());
            const string park = "life_hike";
            const string personId = "landlady";
            rig.S.Clock.Restore(rig.S.Clock.Today, 14 * 60);
            GameSessionTests.Teleport(rig.S, park);
            var companion = rig.S.CityPersonState(personId);
            companion.LocationPlaceId = park;
            companion.Route = null;
            companion.ActivityId = null;
            companion.VisitId = null;
            companion.Task = CityPersonTask.Leisure;
            rig.S.Meet(personId, 35);
            Assert.True(rig.S.SelectVenueService("hike", 0, walkInCompanions: new[] { personId }));
            var walk = rig.S.RunningCityActivity;
            var before = rig.S.Clock.Now.TotalMinutes;
            rig.S.CityActivitySettled += rig.Ui.OpenCityActivitySettlement;
            Assert.True((bool)rig.Call("TryOpenVenueActivityCg", walk));
            Assert.True(rig.Components<Transform>().Any(t => t.name == "ParkTrail"));
            Assert.False(rig.Components<Transform>().Any(t => t.name == "WalkingCompanion"));

            Text Reply() => rig.Components<Text>().Single(t => t.name == "DialogueReplyText");
            rig.ClickCaption("去湖边聊聊");
            string firstLine = Reply().text;
            Assert.IsNotEmpty(firstLine);
            Assert.False(rig.Components<Button>().Any(b => b.name == "DialogueEnd"));
            var question = rig.Button("SuggestNextOuting");
            var cash = rig.S.Ledger.Balance;
            string idea = question.GetComponentInChildren<Text>().text;
            Canvas.ForceUpdateCanvases();
            Assert.Greater(((RectTransform)question.transform).rect.width, 140f);
            Assert.False(question.GetComponentInChildren<Text>().resizeTextForBestFit);
            question.onClick.Invoke();
            Assert.AreEqual(cash, rig.S.Ledger.Balance);
            Assert.False(rig.S.SuggestNextOuting(walk, personId, "bar"));
            Assert.AreNotEqual(firstLine, Reply().text);
            Assert.AreEqual("回到步道", rig.Button("DialogueEnd").GetComponentInChildren<Text>().text);
            rig.ClickCaption("回到步道");
            Assert.False(rig.Components<Text>().Any(t => t.name == "DialogueReplyText"));
            rig.ClickCaption("坐下听故事");
            StringAssert.Contains(rig.S.CityPerson(personId).Stories[0], Reply().text);
            Assert.False(rig.Components<Button>().Any(b => b.name == "DialogueEnd"));
            rig.ClickCaption("后来呢？");
            rig.ClickCaption("回到步道");
            Assert.AreEqual(walk.Id, rig.S.RunningCityActivity.Id);
            Assert.AreEqual(before, rig.S.Clock.Now.TotalMinutes);
            var cg = (Window)typeof(GameUi).GetField("_venueActivityCgWindow", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(rig.Ui);
            rig.Call("CompleteVenueActivityCg", cg, walk);
            StringAssert.Contains(idea, rig.S.SharedMemory(personId));
            Assert.IsTrue(cg.Closed);
            Assert.AreEqual(1, rig.Components<Transform>().Count(t => t.name == "Window_相处结算"));
            StringAssert.Contains("关系变化", rig.Text);
            StringAssert.Contains("个人状态", rig.Text);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MealCgOpensOneSettlementAndLeavesThePlayerInControl(bool withLin)
        {
            using var rig = new Rig(DistrictProgressionTests.Make());
            const string restaurant = "life_restaurant";
            if (withLin) rig.S.Clock.Restore(rig.S.Clock.Today, 19 * 60);
            var employee = rig.S.CityPersonState("life_chef");
            employee.WorkPlaceId = restaurant;
            employee.LocationPlaceId = restaurant;
            employee.Route = null;
            employee.Task = CityPersonTask.Working;
            GameSessionTests.Teleport(rig.S, restaurant);
            rig.S.CityActivitySettled += rig.Ui.OpenCityActivitySettlement;
            string[] guests = Array.Empty<string>();
            if (withLin)
            {
                var friend = rig.S.CityPersonState(Npcs.Lin);
                friend.LocationPlaceId = restaurant;
                friend.Route = null;
                friend.ActivityId = friend.VisitId = null;
                friend.Task = CityPersonTask.Leisure;
                rig.S.Meet(friend.PersonId, 35);
                guests = new[] { friend.PersonId };
            }

            Assert.IsTrue(rig.S.SelectVenueService(withLin ? "dinner" : "snack", 0, walkInCompanions: guests));
            var meal = rig.S.RunningCityActivity;
            Assert.NotNull(meal);
            Assert.IsTrue((bool)rig.Call("TryOpenVenueActivityCg", meal));
            var cg = (Window)typeof(GameUi).GetField("_venueActivityCgWindow", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(rig.Ui);
            Assert.NotNull(cg);
            rig.Call("CompleteVenueActivityCg", cg, meal);

            Assert.IsTrue(cg.Closed);
            Assert.AreEqual(CityActivityPhase.Completed, meal.State);
            string settlement = withLin ? "Window_相处结算" : "Window_活动结算";
            Assert.AreEqual(1, rig.Components<Transform>().Count(item => item.name == settlement));
            StringAssert.Contains("本次支出", rig.Text);
            StringAssert.Contains("个人状态", rig.Text);
            Assert.IsFalse(rig.Components<Button>().Any(button => button.GetComponentInChildren<Text>()?.text == "点这份餐"));
            if (withLin)
            {
                var friend = meal.Participants.Single();
                Assert.Greater(friend.RelationAfter, friend.RelationBefore);
                StringAssert.Contains("林远航", rig.Text);
                StringAssert.Contains("关系变化", rig.Text);
                Assert.IsFalse(rig.Components<Text>().Any(t => t.name == "DialogueReplyText"));
                rig.ClickCaption("和同行者道别");
                Assert.NotNull(rig.Components<Text>().SingleOrDefault(t => t.name == "DialogueReplyText"));
                rig.ClickCaption("结束对话");
            }
            else rig.ClickCaption("完成");
            Assert.IsFalse(rig.Components<Transform>().Any(item => item.name == settlement));
            Assert.False(rig.Ui.AnyModalOpen);
            Assert.AreEqual(restaurant, rig.S.CurrentPlace?.Id);
            Assert.IsFalse(rig.Components<Button>().Any(button => button.GetComponentInChildren<Text>()?.text == "点这份餐"));
            rig.Ui.OpenCityVenue(rig.S.CurrentPlace);
            Assert.IsTrue(rig.Components<Button>().Any(button => button.GetComponentInChildren<Text>()?.text == "点这份餐"));
        }

        [Test]
        public void TastingArrivalAndCompletionUseTheAppointmentInsteadOfTheRestaurantMenu()
        {
            using var rig = new Rig(DistrictProgressionTests.Make());
            var session = rig.S;
            session.Meet("res_cook", 20);
            session.RaiseEvent("act_dinner_cook");
            Assert.AreEqual("act_dinner_cook", session.PendingEvent?.Id);
            Assert.True(session.ResolveEvent(0));
            var appointment = session.CityActivities.Single(a => a.DefinitionId == "social_44");
            var venue = session.City.GetPlace(appointment.VenueId);
            long early = appointment.ScheduledStart - GameSession.CityArrivalWindowMinutes - 1;
            session.Clock.Restore(new GameDate((int)(early / 1440)), (int)(early % 1440));
            session.ArriveAtNode(venue.NodeId);
            typeof(GameSession).GetProperty("CurrentPlace").SetValue(session, venue);
            rig.Ui.OnEnteredPlace(venue, appointment.Id);
            Assert.False(rig.Ui.AnyModalOpen);

            // 已经在店里时，双方到齐就可能提前入座。手动试吃开始后，游戏时间必须暂停。
            for (int i = 0; i < 2 * GameSession.CityArrivalWindowMinutes + 2 && !session.ManualActivityClockPaused; i++)
            {
                if (session.Clock.Now.TotalMinutes >= appointment.ScheduledStart && session.VenueAppointmentStartBlocker(appointment) == null) break;
                session.AdvanceClock(1);
            }
            session.CityActivitySettled += rig.Ui.OpenCityActivitySettlement;
            rig.Ui.OnEnteredPlace(venue, appointment.Id);
            if (appointment.State != CityActivityPhase.Running) rig.ClickCaption("入座试吃");
            Assert.AreSame(appointment, session.RunningCityActivity);
            Assert.True(session.ManualActivityClockPaused);
            for (int dish = 0; dish < GameSession.CookTastingDishes.Count; dish++)
            {
                rig.Button("CookTastingTaste").onClick.Invoke();
                rig.Button($"CookTastingReview_{dish}_0").onClick.Invoke();
                StringAssert.Contains(GameSession.CookTastingDishes[dish].Replies[0], rig.Text);
                Assert.False(rig.Components<Text>().Any(label => label.name == "DialogueReplyText"));
                if (dish + 1 < GameSession.CookTastingDishes.Count)
                    rig.Button("ServeNextCookTastingDish").onClick.Invoke();
            }
            rig.Button("FinishCookTasting").onClick.Invoke();
            Assert.AreEqual(CityActivityPhase.Completed, appointment.State);
            Assert.AreEqual(1, rig.Components<Transform>().Count(t => t.name == "Window_相处结算"));
            rig.ClickCaption("继续游戏");
            Assert.False(rig.Ui.AnyModalOpen);
            Assert.AreSame(venue, session.CurrentPlace);
            Assert.False(rig.Components<Button>().Any(button => button.GetComponentInChildren<Text>()?.text == "点这份餐"));
        }

        [Test]
        public void PachinkoSettlementOpensOnceAndCanBeViewedAgain()
        {
            using var rig = new Rig(DistrictProgressionTests.Make());
            GameSessionTests.Teleport(rig.S, CityLifeCatalog.PachinkoVenue);
            Assert.IsTrue(rig.S.StartPachinkoMachine(0));
            string activityId = rig.S.RunningCityActivity.Id;
            rig.S.CityActivitySettled += rig.Ui.OpenCityActivitySettlement;
            Assert.IsTrue(rig.S.FinishLeisure());

            int SettlementWindows() => rig.Components<Transform>().Count(t => t.name == "Window_活动结算");
            Assert.AreEqual(1, SettlementWindows());
            rig.Ui.OpenCityActivitySettlement(activityId);
            Assert.AreEqual(1, SettlementWindows());
            rig.ClickCaption("完成");
            Assert.AreEqual(0, SettlementWindows());
            Assert.IsFalse(rig.Ui.AnyModalOpen);

            rig.Ui.OpenCityActivitySettlement(activityId);
            Assert.AreEqual(1, SettlementWindows());
        }

        [TestCase(CityLifeCatalog.PokerVenue, "life_leisure_staff_poker", "Leisure_leisure_poker")]
        [TestCase(CityLifeCatalog.ClawVenue, "life_leisure_staff_claw", "Leisure_leisure_claw")]
        [TestCase(GameSession.OldMarketVenueId, GameSession.OldMarketAttendantId, "BuyMarketHuntPass")]
        public void LeisureReceptionShowsTheEmployeeAndAVisitorWhoIsActuallyThere(string venueId, string personId, string serviceButton)
        {
            using var rig = new Rig(DistrictProgressionTests.Make());
            var venue = rig.S.City.GetPlace(venueId);
            // 验证的是到店后的接待面板，不能让预约、营业时间或进门事件把用例切换成远程预览。
            rig.S.StopTrip();
            rig.S.ArriveAtNode(venue.NodeId);
            typeof(GameSession).GetProperty("CurrentPlace").SetValue(rig.S, venue);
            var employee = rig.S.CityPersonState(personId);
            employee.LocationPlaceId = venueId;
            employee.Route = null;
            employee.Task = CityPersonTask.Working;
            var visitor = rig.S.CityPersonState("zhou");
            visitor.LocationPlaceId = venueId;
            visitor.Route = null;
            visitor.Task = CityPersonTask.Waiting;

            rig.Ui.OpenCityVenue(venue);
            var roster = rig.Components<Transform>().Single(t => t.name == "People");
            var portraits = roster.GetComponentsInChildren<Button>().Where(b => b.targetGraphic is RawImage).ToArray();
            var portrait = GameUi.PortraitOf(personId);
            Assert.NotNull(portrait);
            var portraitButton = portraits.Single(b => ((RawImage)b.targetGraphic).texture == portrait);
            var visitorPortrait = GameUi.PortraitOf(visitor.PersonId);
            Assert.NotNull(visitorPortrait);
            Assert.IsTrue(portraits.Any(b => ((RawImage)b.targetGraphic).texture == visitorPortrait));
            Assert.IsTrue(rig.Button(serviceButton).transform.IsChildOf(roster.parent.Find("Goods")));
            portraitButton.onClick.Invoke();
            Assert.IsTrue(rig.Components<Transform>().Any(t => t.name.StartsWith("Window_" + rig.S.CityPerson(personId).Name)));
        }

        [Test]
        public void FirstSponsorshipGuideRemainsRequiredAfterOpeningGuidesFinish()
        {
            using var cityFixture = DistrictProgressionTests.Make();
            using var rig = new Rig(new GameSession(cityFixture.City, 921, Money.FromYuan(50_000),
                GameTimestamp.From(new GameDate(15), 600), starterStock: false));
            var session = rig.S;
            rig.Ui.QuestPopups = false;
            session.Flags.Add("tutorial:issued:second_shop");
            session.Flags.Add("tutorial:second_shop");
            session.Flags.Add("tutorial:third_shop");
            session.Flags.Add("tutorial:issued:venue_sponsorship");
            Assert.True(session.OpeningGuidesFinished);
            Assert.False(session.VenueSponsorGuidePaused);

            var venue = session.City.GetPlace(GameSession.VenueSponsorGuidePlaceId);
            GameSessionTests.Teleport(session, venue.Id);
            var chef = session.CityPersonState(GameSession.VenueSponsorGuidePersonId);
            chef.Task = CityPersonTask.Working;
            chef.LocationPlaceId = venue.Id;
            chef.Route = null;
            chef.ActivityId = null;
            chef.VisitId = null;
            Assert.True(session.IsOnDutyVenueNpc(venue, chef));
            Assert.True(session.RequiredTutorialPaused);
            Assert.NotNull(session.LeaveBlocker);

            void ClickRequired(string name)
            {
                rig.Call("UpdateFirstUseGuide");
                var control = rig.Button(name);
                Assert.True(rig.Ui.RequiredTutorialControlVisible);
                Assert.AreSame(control.gameObject, EventSystem.current.currentSelectedGameObject);
                control.onClick.Invoke();
            }

            ClickRequired("VenueSponsorGuidePortrait");
            ClickRequired("VenueSponsorGuideChat");
            ClickRequired("DialogueEnd");
            ClickRequired("VenueRecentActivities");
            ClickRequired("VenueSponsorActivity");
            rig.Call("UpdateFirstUseGuide");
            Assert.True(session.QuestCompleted("venue_sponsorship"));
            Assert.False(session.RequiredTutorialPaused || rig.Ui.RequiredTutorialControlVisible);
            Assert.IsNull(session.LeaveBlocker);
            Assert.IsEmpty(session.VenueSponsorships);
            Assert.True(session.VenueSponsorSideQuestAvailable);
            Assert.False(session.QuestCompleted(Quests.VenueSponsorSideQuest.Id));
        }

        [TestCase(CityLifeCatalog.PenaltyVenueId, 1, false)]
        [TestCase(CityLifeCatalog.FiveAsideVenueId, 0, true)]
        [TestCase(GameSession.LifeFitnessPlace, 0, false)]
        [TestCase(CityLifeCatalog.GolfVenueId, 4, false)]
        public void SportVenueOffersLocalPracticeAndPeople(string venueId, int expectedPasses, bool hasFiveAside)
        {
            using var seed = DistrictProgressionTests.Make();
            var save = seed.CreateSave();
            save.districtProgress = new DistrictProgress { UnlockedTier = 2 };
            using var rig = new Rig(GameSession.Load(seed.City, save));
            var venue = rig.S.City.GetPlace(venueId);
            GameSessionTests.Teleport(rig.S, venueId);
            rig.Ui.OpenCityVenue(venue);
            var buttons = rig.Components<Button>().ToArray();
            Assert.AreEqual(expectedPasses, buttons.Count(button => button.name.StartsWith("SportPass_")));
            Assert.AreEqual(hasFiveAside, buttons.Any(button => button.name == "KickOffFiveAside"));
            Assert.True(rig.Components<Text>().Any(label => label.text == "在场人物"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SecondShopTaskAnnouncesOnceWithoutLockingTravelOrTime(bool bankRewardPending)
        {
            using var rig = new Rig();
            var session = rig.S;
            rig.Ui.QuestPopups = false;
            rig.Ui.DebugRefreshQuests();
            rig.Ui.QuestPopups = true;
            session.DebugAddListing("tea", 0, 60, Money.FromYuan(1000));
            foreach (var quest in Quests.All.TakeWhile(quest => quest.Id != "second_shop"))
                session.Flags.Add("tutorial:" + quest.Id);
            session.Flags.Add("tutorial:completion-pending:bank_securities");
            if (bankRewardPending)
                session.Ledger.Credit(session.Clock.Today, "任务奖励", Quests.CompletionCashReward,
                    Quests.Get("bank_securities").Title,
                    new LedgerAttribution(LedgerBusinessKind.Personal, sourceEventId: "quest-reward:bank_securities"));
            session.FocusOpeningTravelTutorial(true);
            session.Time.SetPaused(false);
            Assert.True(session.RequiredTutorialPaused);

            rig.Ui.DebugRefreshQuests();
            rig.Call("UpdateFirstUseGuide");

            Assert.AreEqual("second_shop", session.CurrentQuest()?.Id);
            Assert.True(session.OpeningGuidesFinished);
            Assert.False(session.RequiredTutorialPaused || rig.Ui.RequiredTutorialControlVisible);
            if (bankRewardPending)
            {
                Assert.AreEqual("bank_securities", session.PendingQuestCompletion()?.Id);
                var reward = rig.Components<Transform>().Single(t => t.name == "Window_任务完成");
                Assert.That(reward.GetComponentsInChildren<Text>().Any(t => t.text.Contains("获得：现金 " + Quests.CompletionCashReward)));
                var balance = session.Ledger.Balance;
                rig.ClickCaption("继续游戏");
                Assert.AreEqual(balance, session.Ledger.Balance);
            }
            Assert.IsNull(session.PendingQuestCompletion());
            var announcement = rig.Components<Transform>().Single(t => t.name == "Window_新任务");
            Assert.That(announcement.GetComponentsInChildren<Text>().Any(t => t.text.Contains("开第二家店")));
            Assert.True(session.Time.IsRunning);
            Assert.True(rig.Ui.CloseTopWindow());
            rig.Ui.DebugRefreshQuests();
            Assert.False(rig.Ui.AnyModalOpen);

            using var restored = GameSession.Load(session.City, session.CreateSave());
            restored.FocusOpeningTravelTutorial(true);
            Assert.True(restored.OpeningGuidesFinished);
            Assert.False(restored.RequiredTutorialPaused);

            rig.Button("QuestPrimaryAction").onClick.Invoke();
            Assert.AreEqual("agency", session.CityIntent?.TargetPlaceId);
        }

        [Test]
        public void QuestJournalCanOpenParallelTasksAndCompletedGuides()
        {
            using var world = DistrictProgressionTests.Make();
            using var rig = new Rig(new GameSession(world.City, 7, Money.FromYuan(99_999), world.Clock.Now));
            rig.Ui.QuestPopups = false;
            foreach (var quest in Quests.All.TakeWhile(q => q.Id != "racing_enrollment"))
                rig.S.Flags.Add("tutorial:" + quest.Id);

            rig.Ui.OpenQuests();
            rig.Button("QuestJournal_three_shop_sponsorships").onClick.Invoke();
            StringAssert.Contains("由 3 家不同门店各赞助", rig.Text);
            Assert.AreEqual("racing_enrollment", rig.S.CurrentQuest()?.Id);

            rig.Button("QuestJournalHistory").onClick.Invoke();
            rig.Button("QuestJournal_venue_sponsorship").onClick.Invoke();
            StringAssert.Contains("到街坊餐厅与杜建川交谈", rig.Text);
            Assert.False(rig.Components<Button>().Any(b => b.name == "QuestJournal_racing_enrollment"));
            rig.Button("QuestJournalActive").onClick.Invoke();
            Assert.NotNull(rig.Button("QuestJournal_racing_enrollment"));
        }

        [Test]
        public void RacingQuestAndMenuOnlyOfferTravelWhenEligibleAndGarageShowsRegistrationFirst()
        {
            using var world = DistrictProgressionTests.Make();
            using var rig = new Rig(new GameSession(world.City, 7, Money.FromYuan(59_999), world.Clock.Now));
            foreach (var quest in Quests.All.TakeWhile(q => q.Id != "racing_enrollment"))
                rig.S.Flags.Add("tutorial:" + quest.Id);
            Assert.That(rig.S.CurrentQuest()?.Id, Is.EqualTo("racing_enrollment"));
            Assert.That(rig.S.BuyEventScratchTicket(), Is.True);
            rig.S.Flags.Add("life:library-invited");

            Transform CheckQuest()
            {
                var window = rig.Components<Transform>().Single(t => t.name == "Window_任务");
                string text = string.Join("\n", window.GetComponentsInChildren<Text>().Select(label => label.text));
                StringAssert.Contains("当前任务", text);
                StringAssert.Contains("办理赛车登记", text);
                Assert.That(text, Does.Not.Contain("经营待办").And.Not.Contain("社区生活"));
                return window;
            }

            rig.Ui.OpenQuests();
            var blocked = CheckQuest();
            StringAssert.Contains("现金需达到", rig.Ui.QuestTrackerText);
            Assert.That(blocked.GetComponentsInChildren<Button>().Any(button =>
                button.GetComponentInChildren<Text>()?.text == "前往旧塔赛场车库"), Is.False);
            rig.Ui.CloseAllWindows();
            rig.Ui.OpenRacingDestinations();
            StringAssert.Contains("现金需达到", rig.Text);
            Assert.That(rig.Components<Button>().Any(button =>
                button.GetComponentInChildren<Text>()?.text == "前往旧塔赛场车库"), Is.False);
            rig.Ui.CloseAllWindows();

            rig.S.DebugAddCash(1000);
            rig.Ui.OpenQuestWindow();
            CheckQuest().GetComponentsInChildren<Button>()
                .Single(button => button.GetComponentInChildren<Text>()?.text == "前往旧塔赛场车库").onClick.Invoke();
            var garage = rig.S.City.GetPlace(GameSession.StarterRaceGarageId);
            Assert.That(rig.S.Trip?.TargetNode, Is.EqualTo(garage.NodeId));
            Assert.That(rig.S.CityIntent.EnterOnArrival, Is.False);

            rig.S.StopTrip();
            rig.S.ArriveAtNode(garage.NodeId);
            Assert.That(rig.S.Enter(garage), Is.True);
            rig.Ui.OnEnteredPlace(garage);
            StringAssert.Contains("车库负责人 · 赛车登记", rig.Text);
            Assert.That(rig.S.RacingUnlocked, Is.False);
            Assert.That(rig.Components<RectTransform>().Any(rect => rect.name == "GarageParking"), Is.False);
            rig.ClickCaption("办理赛车登记");
            Assert.That(rig.S.RacingUnlocked, Is.True);
            Assert.That(rig.Components<RectTransform>().Any(rect => rect.name == "GarageParking"), Is.True);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ScheduleShowsEventActionsWithoutTheRemovedShortcuts(bool smartphone)
        {
            using var rig = new Rig(DistrictProgressionTests.Make());
            rig.S.SetSmartphone(smartphone);
            rig.Ui.OpenSchedulePanel();
            Assert.That(rig.Text, Does.Not.Contain("经营待办").And.Not.Contain("社区生活"));
            rig.Ui.CloseAllWindows();

            Assert.That(rig.S.BuyEventScratchTicket(), Is.True);
            rig.S.Flags.Add("life:library-invited");
            rig.Ui.OpenSchedulePanel();
            var calendar = rig.Workspace("calendar");
            var captions = calendar.GetComponentsInChildren<Button>()
                .Select(button => button.GetComponentInChildren<Text>()?.text).ToArray();
            Assert.That(captions, Has.None.EqualTo("经营待办").And.None.EqualTo("社区生活").And.None.EqualTo("社区生活待办"));
            rig.ClickCaption("图书");
            StringAssert.Contains("桥东图书角", rig.Text);
            rig.ClickCaption("刮开");
            Assert.That(rig.Components<RectTransform>().Any(rect => rect.name == "ScratchTicketSurface"), Is.True);
        }

        [Test]
        public void FurnitureBuyback_UsesSelectedShopAndShowsArrivalWithoutClosingWindow()
        {
            using var rig = new Rig(HomeTests.Make(500000, 600));
            rig.RentSecond();
            var second = rig.S.CurrentShop;
            string id = FurnitureCatalog.Fridge;
            second.Locker.AddFurniture(id, 2);
            rig.S.MainShop.Locker.AddFurniture(FurnitureCatalog.RackHeavy, 1);
            GameSessionTests.Teleport(rig.S, "mall");
            rig.Ui.OnEnteredPlace(rig.S.CurrentPlace);
            rig.Button("OpenFurnitureBuyback").onClick.Invoke();
            Assert.That(rig.S.Time.IsHeld, Is.True);
            var windows = (System.Collections.Generic.List<Window>)typeof(GameUi)
                .GetField("_windows", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(rig.Ui);
            var buyback = windows.Last();
            void UpdateBuybackWindow()
            {
                const BindingFlags state = BindingFlags.Instance | BindingFlags.NonPublic;
                ((Action)typeof(Window).GetField("RefreshContent", state).GetValue(buyback))?.Invoke();
                if ((bool)typeof(Window).GetField("RebuildPending", state).GetValue(buyback))
                    typeof(Window).GetMethod("ApplyPendingRebuild", state).Invoke(buyback, null);
            }
            Assert.That(rig.Button("ConfirmFurnitureBuyback").interactable, Is.False);
            var picker = rig.Components<Dropdown>().Single(control => control.name == "FurnitureBuybackShop");
            picker.value = rig.S.MyShops.ToList().IndexOf(second);
            UpdateBuybackWindow();
            Assert.That(rig.Components<InputField>().Any(control => control.name == "QuantityValue_Buyback_" + FurnitureCatalog.RackHeavy), Is.False);
            rig.Components<InputField>().Single(control => control.name == "QuantityValue_Buyback_" + id).onEndEdit.Invoke("2");
            UpdateBuybackWindow();
            var confirm = rig.Button("ConfirmFurnitureBuyback");
            Assert.That(confirm.interactable, Is.True);
            confirm.onClick.Invoke();
            confirm.onClick.Invoke();
            UpdateBuybackWindow();
            var order = rig.S.FurnitureBuybacks.Single();
            Assert.That(order.ShopId, Is.EqualTo(second.Place.Id));
            Assert.That(order.Count, Is.EqualTo(2));
            Assert.That(second.Locker.FurnitureCount(id), Is.Zero);
            Assert.That(rig.S.MainShop.Locker.FurnitureCount(FurnitureCatalog.RackHeavy), Is.EqualTo(1));
            Assert.That(rig.S.Time.IsHeld, Is.False);
            StringAssert.Contains("货车在途", rig.Text);
            StringAssert.Contains("1 辆面包车 · 96 千克", rig.Text);

            rig.S.Clock.Advance((int)(order.DueMinute - rig.S.Clock.Now.TotalMinutes));
            UpdateBuybackWindow();
            StringAssert.Contains("回收已完成", rig.Text);
            StringAssert.Contains("回收款 · 已到账", rig.Text);
            rig.Button("ConfirmFurnitureBuyback").onClick.Invoke();
            UpdateBuybackWindow();
            Assert.That(rig.S.Time.IsHeld, Is.True);
            buyback.Close();
            Assert.That(rig.S.Time.IsHeld, Is.True);
        }

        [Test]
        public void PhoneAppsUseTheSameCenteredFrameFromDesktopAndStore()
        {
            using var rig = new Rig();
            rig.S.SetSmartphone(true);

            void CheckAppFrame(string buttonName)
            {
                rig.Button(buttonName).onClick.Invoke();
                var panel = rig.Components<RectTransform>().Last(rect => rect.name == "Panel"
                    && (rect.parent.name.StartsWith("Window_") || rect.parent.name.StartsWith("Workspace_")));
                Assert.That(panel.sizeDelta, Is.EqualTo(new Vector2(1500, 880)), buttonName);
                Assert.That(panel.anchoredPosition, Is.EqualTo(Vector2.zero), buttonName);
                Assert.That(rig.S.Time.IsHeld, Is.EqualTo(buttonName != "PhoneApp_live" && buttonName != "PhoneDownload_live"), buttonName);
            }

            foreach (var app in PhoneApps.All)
            {
                rig.Ui.OpenPhone();
                CheckAppFrame("PhoneApp_" + app.Id);
                rig.Ui.CloseAllWindows();
                if (app.Id == PhoneApps.Store) continue;
                rig.Ui.OpenPhoneStore();
                CheckAppFrame("PhoneDownload_" + app.Id);
                rig.Ui.CloseAllWindows();
            }
        }

        [Test]
        public void PhoneDeliveryOrdersAndConfiguresAutomaticMealsIndependently()
        {
            using var rig = new Rig();
            var session = rig.S;
            session.SetSmartphone(true);
            session.Player.Hunger = 40;
            var cash = session.Ledger.Balance;
            var order = GameSession.DeliveryMeals[2];

            rig.Ui.OpenPhone();
            rig.Button("PhoneApp_" + PhoneApps.FoodDelivery).onClick.Invoke();
            rig.Button("MealDeliveryAutoTab").onClick.Invoke();
            rig.Button("MealDeliveryAutoTier_1").onClick.Invoke();
            Assert.AreEqual(1, session.MealDeliveryTier);
            Assert.False(session.MealDeliveryEnabled);
            Assert.AreEqual(cash, session.Ledger.Balance);

            rig.Button("MealDeliveryOrderTab").onClick.Invoke();
            rig.Button("MealDeliveryOrder_2").onClick.Invoke();
            Assert.AreEqual(cash - Money.FromYuan(order.Price), session.Ledger.Balance);
            Assert.AreEqual(100, session.Player.Hunger);
            Assert.False(session.MealDeliveryEnabled);
            Assert.AreEqual(1, session.MealDeliveryTier);
            StringAssert.Contains(order.Name, rig.Components<Text>().Single(t => t.name == "MealDeliveryReceipt").text);
            Assert.False(rig.Button("MealDeliveryOrder_2").interactable);

            rig.Button("MealDeliveryAutoTab").onClick.Invoke();
            rig.Button("MealDeliveryAutoToggle").onClick.Invoke();
            Assert.True(session.MealDeliveryEnabled);
            Assert.AreEqual(cash - Money.FromYuan(order.Price), session.Ledger.Balance);
            using var loaded = GameSession.Load(session.City, session.CreateSave());
            Assert.True(loaded.MealDeliveryEnabled);
            Assert.AreEqual(1, loaded.MealDeliveryTier);
        }

        [Test]
        public void RacingAndNoticeHudShortcutsOpenTheirPanels()
        {
            var session = GameSessionTests.Make(5000000, 600);
            if (!GameSession.FirstChapterTrial) session.Flags.Add("racing:access");
            using (var r = new Rig(session))
            {
                if (GameSession.FirstChapterTrial)
                    Assert.False(r.Ui.TryHotkey(KeyCode.T));
                else
                {
                    var racing = r.Button("HudRacing");
                    Assert.AreEqual("赛车", racing.GetComponentInChildren<Text>().text);
                    Assert.NotNull(racing.transform.Find("Artwork").GetComponent<Image>().sprite);
                    Assert.True(r.Ui.TryHotkey(KeyCode.T));
                    Assert.True(r.Components<Transform>().Any(t => t.name == "Window_赛车"));
                    Assert.False(r.Ui.TryHotkey(KeyCode.N));
                    Assert.True(r.Ui.CloseTopWindow());
                }
                Assert.True(r.Ui.TryHotkey(KeyCode.N));
                Assert.True(r.Components<Transform>().Any(t => t.name == "Window_通知记录"));
            }
        }

        [Test]
        public void FurnitureMallKeepsVariantsTogetherAcrossShopTabs()
        {
            using var r = new Rig(HomeTests.Make(200000, 10 * 60));
            GameSessionTests.Teleport(r.S, "mall");
            r.Ui.OnEnteredPlace(r.S.CurrentPlace);
            const string fieldPrefix = "QuantityValue_furn:";

            void AssertAdjacent(params string[] ids)
            {
                var rows = r.Components<InputField>().Where(input => input.name.StartsWith(fieldPrefix))
                    .Select(input => input.name.Substring(fieldPrefix.Length)).ToArray();
                int first = Array.IndexOf(rows, ids[0]);
                Assert.That(first, Is.GreaterThanOrEqualTo(0), ids[0]);
                CollectionAssert.AreEqual(ids, rows.Skip(first).Take(ids.Length).ToArray());
            }

            var shelves = new[] { FurnitureCatalog.Shelf, FurnitureCatalog.RackStrong, FurnitureCatalog.RackHeavy };
            void AssertOnlyDoubleDoorFridge()
            {
                AssertAdjacent(FurnitureCatalog.Fridge);
                Assert.False(r.Components<InputField>().Any(input => input.name == fieldPrefix + FurnitureCatalog.FridgeSmall));
            }
            r.Button("ShopTab_全部").onClick.Invoke();
            AssertAdjacent(shelves);
            AssertOnlyDoubleDoorFridge();
            r.Button("ShopTab_purpose_冷暖").onClick.Invoke();
            var climate = r.Components<InputField>().Where(input => input.name.StartsWith(fieldPrefix)).Select(input => input.name).ToArray();
            CollectionAssert.AreEquivalent(new[] { fieldPrefix + "fan_new", fieldPrefix + FurnitureCatalog.AirConditioner }, climate);
            r.Button("ShopTab_家里").onClick.Invoke();
            r.Button("ShopTab_purpose_睡眠").onClick.Invoke();
            var sleep = r.Components<InputField>().Where(input => input.name.StartsWith(fieldPrefix)).Select(input => input.name).ToArray();
            Assert.That(sleep[0], Is.EqualTo(fieldPrefix + "bed_good"));
            Assert.That(sleep, Does.Contain(fieldPrefix + FurnitureCatalog.Curtain));
            Assert.That(sleep, Does.Not.Contain(fieldPrefix + FurnitureCatalog.Shelf));
            r.Button("ShopTab_" + RetailShopTypes.Name(PetShopCatalog.ShopKind)).onClick.Invoke();
            AssertAdjacent(shelves);
            var search = r.Components<InputField>().Single(input => input.name == "StoreProductSearch");
            search.text = "重型货架";
            CollectionAssert.AreEqual(new[] { fieldPrefix + FurnitureCatalog.RackHeavy },
                r.Components<InputField>().Where(input => input.name.StartsWith(fieldPrefix)).Select(input => input.name).ToArray());
            search.text = "";
            foreach (var kind in FurnitureShops.AllKinds)
            {
                r.Button("ShopTab_" + RetailShopTypes.Name(kind)).onClick.Invoke();
                AssertAdjacent(shelves);
                if (kind == "restaurant") AssertOnlyDoubleDoorFridge();
                if (kind == PetShopCatalog.ShopKind)
                {
                    AssertAdjacent(PetShopCatalog.SmallHouse, PetShopCatalog.MediumHouse, PetShopCatalog.LargeHouse);
                    AssertAdjacent(PetShopCatalog.ToyFixture(false, 0), PetShopCatalog.ToyFixture(false, 1), PetShopCatalog.ToyFixture(false, 2));
                    AssertAdjacent(PetShopCatalog.ToyFixture(true, 0), PetShopCatalog.ToyFixture(true, 1), PetShopCatalog.ToyFixture(true, 2));
                }
            }
        }

        [Test]
        public void FurniturePurposeFollowsPlacementAndOpeningRequirements()
        {
            var beds = FurnitureCatalog.Get("bed_good");
            var fridge = FurnitureCatalog.Get(FurnitureCatalog.Fridge);
            Assert.True(FurnitureFunctions.Of(beds, null).HasFlag(FurnitureFunction.Sleep));
            Assert.True(FurnitureFunctions.Of(fridge, null).HasFlag(FurnitureFunction.Fridge));
            Assert.True(FurnitureFunctions.Of(fridge, "restaurant").HasFlag(FurnitureFunction.Opening));
            Assert.True(FurnitureFunctions.AtHome(fridge));
            Assert.True(FurnitureFunctions.InShop(fridge, "restaurant"));
            var aircon = FurnitureCatalog.Get("aircon_large");
            Assert.AreSame(FurnitureCatalog.Get(FurnitureCatalog.AirConditioner), aircon);
            Assert.False(FurnitureFunctions.Of(aircon, null).HasFlag(FurnitureFunction.Traffic));
            Assert.True(FurnitureFunctions.Of(aircon, "restaurant").HasFlag(FurnitureFunction.Traffic));
            Assert.True(FurnitureFunctions.Of(FurnitureCatalog.Get("shop_sofa"), "clothing").HasFlag(FurnitureFunction.PurchaseIntent));
            foreach (var item in FurnitureCatalog.Purchasable(false).Concat(FurnitureCatalog.Purchasable(true)))
                Assert.True(FurnitureFunctions.Of(item, null) != FurnitureFunction.None
                    || FurnitureShops.AllKinds.Any(kind => FurnitureFunctions.Of(item, kind) != FurnitureFunction.None), item.Id);
        }

        [Test]
        public void FurnitureFilterRoutesSharedCounterToMatchingShopAtCheckout()
        {
            using (var r = new Rig(HomeTests.Make(200000, 10 * 60)))
            {
                r.S.MainShop.RetailKind = PetShopCatalog.ShopKind;
                r.S.DebugAddListing("tea", 0, 60, Money.FromYuan(3000));
                GameSessionTests.Teleport(r.S, "agency");
                Assert.True(r.S.SignLease("tea", true, "secondhand"));
                var branch = r.S.ShopAt("tea");

                GameSessionTests.Teleport(r.S, "mall");
                r.S.SetCourierDest(r.S.MainShop);
                Assert.True(r.S.CartAddFurniture(FurnitureCatalog.Shelf));
                Assert.True(r.S.Checkout(false));
                GameSessionTests.Teleport(r.S, "mall");
                Assert.AreSame(r.S.MainShop, r.S.LastPurchaseDeliveryShop);

                r.Ui.OnEnteredPlace(r.S.CurrentPlace);
                r.Button("ShopTab_二手旧物店").onClick.Invoke();
                string counterKey = "furn:" + FurnitureCatalog.ShopCounter;
                var add = r.Button("QuantityPlus_" + counterKey);
                var amount = r.Components<InputField>().Single(input => input.name == "QuantityValue_" + counterKey);
                var owner = add.GetComponent<HoldRepeat>().Owner;
                var refresh = typeof(Window).GetMethod("ApplyPendingRebuild", BindingFlags.Instance | BindingFlags.NonPublic);

                add.onClick.Invoke();
                refresh.Invoke(owner, null);
                Assert.AreSame(add, r.Button(add.name), "增减商品时保留商品按钮");
                Assert.AreEqual("1", amount.text);
                r.ClickCaption("移除");
                refresh.Invoke(owner, null);
                Assert.AreSame(amount, r.Components<InputField>().Single(input => input.name == amount.name), "移除后保留数量输入框");
                Assert.AreEqual("0", amount.text);
                add.onClick.Invoke();
                refresh.Invoke(owner, null);
                StringAssert.Contains(r.S.ShopTitle(branch) + "  ▼", r.Text);
                Assert.AreEqual(Ui.ButtonBg, r.Button("CourierDestination").image.color);
                Assert.AreEqual(Ui.SelectionEdge, r.Button("CourierDestination").GetComponent<Outline>().effectColor);
                Canvas.ForceUpdateCanvases();
                Assert.AreEqual(Ui.ButtonHot, r.Button("CartCheckout").image.color);
                var work = r.Components<Button>().Single(button => button.GetComponentInChildren<Text>()?.text == "在这里打工");
                Assert.AreEqual(Ui.ButtonHot, work.image.color);
                foreach (string name in new[] { "CartPackWhatFits", "CartShipAll" })
                {
                    var delivery = r.Button(name);
                    Assert.AreEqual(Ui.PendingSurface, delivery.image.color);
                    Assert.AreEqual(Ui.FlatHotEdge, delivery.GetComponent<Outline>().effectColor);
                }

                r.Button("ShopTab_全部").onClick.Invoke();
                StringAssert.Contains(r.S.ShopTitle(branch) + "  ▼", r.Text,
                    "Browsing another tab should not reroute the counter already in the cart.");
                r.Button("CartCheckout").onClick.Invoke();
                Assert.AreEqual(branch.Place.Id, r.S.Couriers.Last().ShopId);
            }
        }

        [Test]
        public void TruckItemFilterUsesTheSameTypeForBackpackAndStockAndKeepsTheLoad()
        {
            using (var r = new Rig())
            {
                const string highFood = "pet:high:catfood";
                string carried = "bag|gift:" + PetShopCatalog.CatFood;
                string stocked = "shop|goods:" + PetShopCatalog.CatFood;
                string premium = "shop|goods:" + highFood;
                r.S.Backpack.AddGift(PetShopCatalog.CatFood, 1);
                r.S.PlayerShop.Stock.ForceAddGoods(PetShopCatalog.CatFood, 2);
                r.S.PlayerShop.Stock.ForceAddGoods(highFood, 1);
                r.Ui.OpenTruckWindow();
                Assert.AreEqual(Ui.ButtonHot, r.Button("CourierDestination").image.color);

                Dropdown Filter() => r.Components<Dropdown>().Single(dropdown => dropdown.name == "TruckItemCategory");
                Transform Item(string key) => r.Components<Transform>().SingleOrDefault(t => t.name == "TruckLoad_" + key);
                void Choose(string label)
                {
                    var filter = Filter();
                    int index = filter.options.FindIndex(option => option.text == label);
                    Assert.GreaterOrEqual(index, 0);
                    filter.value = index;
                }

                Assert.NotNull(Item(premium));
                Choose("基础宠物用品");
                Assert.NotNull(Item(carried));
                Assert.NotNull(Item(stocked));
                Assert.IsNull(Item(premium));
                Item(carried).GetComponentInChildren<Button>().onClick.Invoke();
                r.Ui.RebuildWindows();
                Assert.AreEqual("基础宠物用品", Filter().captionText.text);
                Assert.IsNull(Item(carried), "The only carried unit is already on the loading list.");

                Choose("高档宠物用品");
                Assert.NotNull(Item(premium));
                Assert.IsNull(Item(stocked));
                Assert.AreEqual(1, r.S.TruckAmount(carried));
                Assert.True(r.Components<Transform>().Any(t => t.name.StartsWith("CartLine_" + carried + "_to_")));
                Choose("全部物品");
                Assert.NotNull(Item(stocked));
                Assert.NotNull(Item(premium));
            }
        }

        [Test]
        public void BusinessPagesReuseOneWindowAndReleaseTheirSinglePauseHold()
        {
            using (var r = new Rig())
            {
                Assert.False(r.S.Time.IsHeld);
                r.Ui.OpenBusinessPanel(); var window = r.Workspace("business");
                r.Ui.OpenCityProcurement(); Assert.AreSame(window, r.Workspace("business"));
                r.Ui.OpenCityProperties(); Assert.AreSame(window, r.Workspace("business"));
                r.Ui.OpenCityInvestments(); Assert.AreSame(window, r.Workspace("business"));
                Assert.AreEqual(1, r.Components<Transform>().Count(t => t.name == "Workspace_business"));
                Assert.True(r.S.Time.IsHeld);
                Assert.True(r.Ui.CloseTopWindow()); Assert.False(r.S.Time.IsHeld);
            }
        }

        [Test]
        public void StockDraftCyclesLotsAndConfirmsBeforeUsingReserve()
        {
            using (var r = new Rig())
            {
                r.S.InstallApp(PhoneApps.Securities);
                r.S.RestockReserveYuan = r.S.Ledger.Balance.Cents / 100;
                r.Ui.OpenCityInvestments();
                var cash = r.S.Ledger.Balance;

                Assert.False(r.Button("StockDraftMinus_city_chip").interactable);
                foreach (var lots in new[] { 5, 25, 100, 200, 500, 1 })
                {
                    var cycle = r.Button("StockLotCycle");
                    cycle.onClick.Invoke();
                    Assert.AreEqual($"×{lots} 股", cycle.GetComponentInChildren<Text>().text);
                    r.Button("StockDraftPlus_city_chip").onClick.Invoke();
                    var draft = r.Components<Text>().Single(t => t.name == "StockDraft_city_chip");
                    Assert.AreEqual($"+{lots * GameSession.StockLotSize:N0}", draft.text);
                    r.Button("StockDraftMinus_city_chip").onClick.Invoke();
                    Assert.AreEqual("—", draft.text);
                }
                r.Button("StockDraftPlus_city_chip").onClick.Invoke();
                r.Button("StockPage_Charts").onClick.Invoke();
                Assert.True(r.Button("StockChartSeries_city_chip").transform.Find("Checkbox/Text").gameObject.activeSelf);
                r.Button("StockChartSeries_city_chip").onClick.Invoke();
                Assert.False(r.Button("StockChartSeries_city_chip").transform.Find("Checkbox/Text").gameObject.activeSelf);
                r.Button("StockPage_Exchange").onClick.Invoke();
                Assert.That(r.Components<Text>().Single(t => t.name == "StockDraft_city_chip").text, Is.EqualTo("+1"));
                Assert.AreEqual(cash, r.S.Ledger.Balance);
                r.Button("StockBatchExecute").onClick.Invoke();
                StringAssert.Contains("成交会动用预留资金", r.Text);
                Assert.AreEqual(cash, r.S.Ledger.Balance);
                Assert.Zero(r.S.CityInvestmentUnits("city_chip"));

                r.Button("StockReserveConfirm").onClick.Invoke();
                Assert.AreEqual(GameSession.StockLotSize, r.S.CityInvestmentUnits("city_chip"));
                StringAssert.Contains("已完成", r.Components<Text>().Single(t => t.name == "StockTradeFeedback").text);
                r.Button("StockTradeHistory_city_chip").onClick.Invoke();
                StringAssert.Contains("买入 1股", r.Text);
            }
        }

        [Test]
        public void QuickStockBulkOrdersUseAllAffordableLotsAndLiquidateThePosition()
        {
            using var r = new Rig();
            var s = r.S;
            const string id = "city_chip";
            s.SetSmartphone(true);
            var cost = s.CityInvestmentTradeTotal(id, 200, buy: true);
            var cash = s.CityInvestmentTradeTotal(id, 300, buy: true) - Money.FromCents(1);
            s.Ledger.ForceDebit(s.Clock.Today, "测试", s.Ledger.Balance - cash);
            s.RestockReserveYuan = cash.Cents / 100;
            r.Ui.OpenCityInvestments();

            Text Amount(string name) => r.Components<Text>().Single(text => text.name == name);
            Assert.AreEqual(cash.ToString(), Amount("StockAvailableCash").text);
            Assert.AreEqual(Money.Zero.ToString(), Amount("StockBatchNet").text);
            foreach (string amountName in new[] { "StockAvailableCash", "StockBatchNet" })
            {
                Assert.AreEqual(FontStyle.Bold, Amount(amountName).fontStyle);
                Assert.GreaterOrEqual(Amount(amountName).fontSize, 28);
            }
            Assert.IsEmpty(r.Components<InputField>());
            Assert.That(r.Components<Transform>().Any(item => item.name == "StockQuote_hardware"), Is.False);
            r.Button("StockDraftMore_" + id).onClick.Invoke();
            Assert.That(r.Components<InputField>(), Has.Length.EqualTo(1));
            Assert.That(r.Button("StockQuickSellAll_" + id).interactable, Is.False);
            r.Button("StockQuickBuyMax_" + id).onClick.Invoke();
            Assert.That(s.Ledger.Balance, Is.EqualTo(cash));
            Assert.AreEqual((Money.Zero - cost).ToString(), Amount("StockBatchNet").text);
            Assert.AreEqual(Ui.ChromeWarn, Amount("StockBatchNet").color);
            r.Button("StockBatchExecute").onClick.Invoke();
            r.Button("StockReserveConfirm").onClick.Invoke();
            Assert.That(s.CityInvestmentUnits(id), Is.EqualTo(200));
            Assert.That(s.Ledger.Balance, Is.EqualTo(cash - cost));
            Assert.AreEqual((cash - cost).ToString(), Amount("StockAvailableCash").text);
            var proceeds = s.CityInvestmentTradeTotal(id, 200, buy: false);
            r.Button("StockDraftMore_" + id).onClick.Invoke();
            Assert.That(r.Button("StockQuickBuyMax_" + id).interactable, Is.False);
            r.Button("StockQuickSellAll_" + id).onClick.Invoke();
            Assert.That(s.CityInvestmentUnits(id), Is.EqualTo(200));
            Assert.AreEqual("+" + proceeds, Amount("StockBatchNet").text);
            Assert.AreEqual(Ui.ChromeGood, Amount("StockBatchNet").color);
            r.Button("StockBatchExecute").onClick.Invoke();
            Assert.That(s.CityInvestmentUnits(id), Is.Zero);
            Assert.That(s.CityInvestmentCost(id), Is.EqualTo(Money.Zero));
            Assert.That(s.Ledger.Balance, Is.EqualTo(cash - cost + proceeds));
        }

        [Test]
        public void BrandWindowIsIndependentFromBusinessNavigation()
        {
            using (var r = new Rig())
            {
                r.Ui.OpenBrandBusiness();
                var brand = r.Workspace("brands");
                Assert.False(brand.GetComponentsInChildren<Button>(true).Any(b => b.name.StartsWith("BusinessNav_")));
                Assert.IsEmpty(r.Components<InputField>());
                StringAssert.DoesNotContain("创建电脑店品牌", r.Text);
                r.ClickCaption("＋ 创建品牌");
                Assert.IsEmpty(r.Components<InputField>());
                StringAssert.Contains("创建电脑店品牌", r.Text);
                Assert.False(r.Button("BrandCreate_computer").interactable);
                r.ClickCaption("收起行业资格");
                Assert.IsEmpty(r.Components<InputField>());
                r.Ui.OpenBrandBusiness();
                Assert.AreSame(brand, r.Workspace("brands"));
                Assert.True(r.Ui.CloseTopWindow());
                Assert.False(r.S.Time.IsHeld);
                r.Ui.OpenBusinessPanel();
                Assert.False(r.Components<Button>().Any(b => b.name == "BusinessNav_brands"));
                Assert.True(r.Ui.CloseTopWindow());
                Assert.False(r.S.Time.IsHeld);
            }
        }

        [Test]
        public void CasualChatShowsTheWholeReplyAndKeepsTheNormalActions()
        {
            using var r = new Rig(DistrictProgressionTests.Make());
            const string personId = "life_ming";
            var person = r.S.CityPersonState(personId);
            person.Route = null;
            person.LocationPlaceId = r.S.CurrentPlace.Id;
            r.S.Meet(personId, 10);
            r.S.CasualConversation(personId, false, out _);
            var story = r.S.CityPerson(personId).Stories[0];
            r.Ui.OpenPersonDialogue(personId);

            r.ClickCaption("聊一聊");

            var reply = r.Components<Text>().Single(t => t.name == "DialogueReplyText").text;
            StringAssert.Contains("\n\n" + story, reply);
            Assert.False(r.Components<Button>().Any(b => b.name == "DialogueContinue"));
            Assert.True(r.Button("DialogueEnd").interactable);
            Assert.AreEqual(1, person.StoryChapter);

            r.ClickCaption("聊一聊");
            Assert.AreEqual(1, person.StoryChapter);
        }

        [Test]
        public void LuDialogueUsesTheActivityPickerInTheLegacyFishingStage()
        {
            using var r = new Rig(DistrictProgressionTests.Make());
            const string personId = "life_creator";
            var venue = r.S.City.GetPlace(GameSession.FishingVenueId);
            r.S.StopTrip();
            r.S.ArriveAtNode(venue.NodeId);
            typeof(GameSession).GetProperty("CurrentPlace").SetValue(r.S, venue);
            var person = r.S.CityPersonState(personId);
            person.Route = null;
            person.LocationPlaceId = venue.Id;
            r.S.CityStory("romance").Stage = 2;

            r.Ui.OpenPersonDialogue(personId);

            Assert.NotNull(r.Button("DialogueInviteActivity"));
            StringAssert.DoesNotContain("约去河岸钓鱼", r.Text);
            StringAssert.DoesNotContain("查看河岸邀约", r.Text);
        }

        [Test]
        public void AmbassadorActionsAppearOnlyAfterUnlockingTheCommunity()
        {
            if (GameSession.FirstChapterTrial) Assert.Ignore("需要验证社区解锁前后。");
            var city = CityLayout.FromData(JsonUtility.FromJson<CityLayoutData>(Resources.Load<TextAsset>("Data/city_layout").text));
            var session = GameSession.CreateCityLifePreset(city, "brand_ready_two");
            Assert.True(session.FoundBrand("computer", "测试品牌", "value"));
            using var r = new Rig(session);
            const string singer = "life_singer";
            session.Meet(singer, 21);
            var district = new DistrictProgress();
            typeof(GameSession).GetField("_district", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(session, district);
            bool HasButton(string caption) => r.Components<Button>().Any(b => b.GetComponentInChildren<Text>()?.text == caption);

            r.Ui.OpenKolManagement();
            Assert.That(r.Ui.AnyModalOpen, Is.False);
            r.Ui.OpenBrandBusiness();
            Assert.That(HasButton("代言人（KOL）"), Is.False);
            Assert.That(HasButton("查看品牌代言人"), Is.False);
            r.Ui.CloseAllWindows();
            r.Ui.OpenPersonDialogue(singer, remote: true);
            Assert.That(r.Ui.AnyModalOpen, Is.True);
            StringAssert.Contains(">KOL<", r.Text);
            Assert.That(HasButton("聊聊"), Is.True);
            Assert.That(HasButton("谈品牌代言与直播"), Is.False);
            var cash = session.Ledger.Balance;
            Assert.That(session.KolSigningBlocker(singer, 90, 1, remote: true), Does.Contain("解锁桥东片区"));
            Assert.That(session.SignKolAmbassador(singer, 90, 1, remote: true), Is.False);
            Assert.That(session.Ledger.Balance, Is.EqualTo(cash));
            Assert.That(session.ActiveKolAmbassador(singer), Is.Null);

            district.UnlockedTier = 1;
            r.Ui.RebuildWindows();
            r.ClickCaption("谈品牌代言与直播");
            var confirm = r.Button("KolConfirmSign_" + singer);
            Assert.That(confirm.interactable, Is.True);
            confirm.onClick.Invoke();
            Assert.That(session.ActiveKolAmbassador(singer), Is.Not.Null);
            r.Ui.CloseAllWindows();
            r.Ui.OpenBrandBusiness();
            Assert.That(HasButton("代言人（KOL）"), Is.True);
        }

        [Test]
        public void BrandOverviewExpandsStoresAndOpensTheAmbassadorMarket()
        {
            var city = CityLayout.FromData(JsonUtility.FromJson<CityLayoutData>(Resources.Load<TextAsset>("Data/city_layout").text));
            var session = GameSession.CreateCityLifePreset(city, "brand_ready_two");
            Assert.True(session.FoundBrand("computer", "卫星", "value"));
            Assert.True(session.FoundBrand("clothing", "衣坊", "quality"));
            using (var r = new Rig(session))
            {
                r.Ui.OpenBrandBusiness();
                StringAssert.Contains("近7天营收", r.Text);
                StringAssert.Contains("近7天支出", r.Text);
                StringAssert.Contains("知名度", r.Text);
                r.Button("BrandRename_brand:computer").onClick.Invoke();
                StringAssert.Contains("50 → 25", r.Text);
                r.ClickCaption("取消");
                Assert.AreEqual("卫星", session.BrandBusiness.Brands.First().Name);
                r.Button("BrandRename_brand:computer").onClick.Invoke();
                r.Components<InputField>().Single().text = "新卫星";
                r.ClickCaption("确认改名");
                StringAssert.Contains("新卫星 · 电脑店", r.Text);
                Assert.AreEqual(25, session.BrandBusiness.Brands.First().Reputation);
                Assert.False(r.Text.Contains("调整门店归属"));
                r.Button("BrandExpand_brand:computer").onClick.Invoke();
                StringAssert.Contains("调整门店归属", r.Text);
                r.Call("OpenBrandShopMembership", "brand:computer");
                r.ClickCaption("返回品牌总览");
                r.Components<Button>().First(b => b.GetComponentInChildren<Text>()?.text == "查看品牌代言人").onClick.Invoke();
                StringAssert.DoesNotContain("短期推广", r.Text);
                r.ClickCaption("前往代言人市场");
                StringAssert.Contains("衣见文化", r.Text);
                Assert.True(r.Components<RawImage>().Any(p => p.name == "KolPortrait_momo" && p.texture != null));
                Assert.True(r.Components<RawImage>().Any(p => p.name == "KolPortrait_ake" && p.texture != null));
            }
        }

        [Test]
        public void BrandCreationAndMcnContractFollowSeparateDialogs()
        {
            var city = CityLayout.FromData(JsonUtility.FromJson<CityLayoutData>(Resources.Load<TextAsset>("Data/city_layout").text));
            using (var r = new Rig(GameSession.CreateCityLifePreset(city, "brand_ready_two")))
            {
                r.Ui.OpenBrandBusiness();
                r.ClickCaption("＋ 创建品牌");
                Assert.IsEmpty(r.Components<InputField>());
                r.Button("BrandCreate_computer").onClick.Invoke();
                r.Components<InputField>().Single().text = "星桥电脑";
                r.ClickCaption("实惠定位");
                Assert.AreEqual("星桥电脑", r.Components<InputField>().Single().text);
                r.Button("BrandConfirmCreation").onClick.Invoke();
                Assert.AreEqual("value", r.S.BrandBusiness.Brands.Single().Position);
                Assert.True(r.S.FoundBrand("clothing", "星桥服装", "value"));
                r.Ui.CloseAllWindows();

                typeof(GameSession).GetProperty("CurrentPlace").SetValue(r.S, city.GetPlace(GameSession.CommunityMcnId));
                r.S.Flags.Remove(GameSession.MetFlag("momo"));
                var person = r.S.CityPersonState("momo");
                person.Route = null;
                person.LocationPlaceId = person.HomePlaceId;
                r.Ui.OpenCommunityMcn();
                StringAssert.DoesNotContain("星桥电脑", r.Text);
                StringAssert.DoesNotContain("人事洽谈", r.Text);
                r.Button("McnIntroduce_momo").onClick.Invoke();
                r.ClickCaption("确定办理");
                r.Button("McnContact_momo").onClick.Invoke();
                r.ClickCaption("谈品牌代言与直播");
                StringAssert.Contains("合约期限", r.Text);
                StringAssert.Contains("直播频率", r.Text);
                StringAssert.DoesNotContain("表达心意", r.Text);
                r.ClickCaption("60天");
                r.ClickCaption("隔天");
                r.Button("KolConfirmSign_momo").onClick.Invoke();
                var contract = r.S.ActiveKolAmbassador("momo");
                Assert.IsNull(contract.BrandId);
                Assert.AreEqual(2, contract.FrequencyDays);
                r.Ui.CloseAllWindows();
                r.Ui.OpenBrandBusiness();
                r.ClickCaption("代言人（KOL）");
                StringAssert.Contains("我的代言人", r.Text);
                StringAssert.DoesNotContain("星桥电脑  ·  知名度", r.Text);
                StringAssert.Contains("已一次付清", r.Text);
                StringAssert.Contains("每场直播费", r.Text);
                var brands = r.Components<Dropdown>().Single(d => d.name == "KolBrandChoice_" + contract.Id);
                CollectionAssert.AreEqual(new[] { "未分配", "星桥电脑", "星桥服装" }, brands.options.Select(o => o.text));
                brands.value = 1;
                r.Ui.RebuildWindows();
                var save = r.Button("KolSaveSchedule_" + contract.Id);
                Assert.True(save.interactable);
                save.onClick.Invoke();
                var configured = r.S.ActiveKolAmbassador("momo");
                Assert.AreEqual("brand:computer", configured.BrandId);
                Assert.AreEqual(2, configured.FrequencyDays);
                Assert.True(configured.Enabled);

                var switchBrand = r.Components<Dropdown>().Single(d => d.name == "KolBrandChoice_" + contract.Id);
                switchBrand.value = 2;
                r.Ui.RebuildWindows();
                r.Button("KolSaveSchedule_" + contract.Id).onClick.Invoke();
                Assert.AreEqual(0, r.S.BrandKolCount("brand:computer"));
                Assert.AreEqual(1, r.S.BrandKolCount("brand:clothing"));
                using (var loaded = GameSession.Load(city, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(r.S.CreateSave()))))
                {
                    Assert.AreEqual(1, loaded.KolStreaming.Contracts.Length);
                    Assert.AreEqual("brand:clothing", loaded.BrandBusiness.Deals.Single(d => !d.Ended).BrandId);
                    Assert.AreEqual(configured.FeeCents, loaded.ActiveKolAmbassador("momo").FeeCents);
                    Assert.AreEqual(configured.SessionFeeCents, loaded.ActiveKolAmbassador("momo").SessionFeeCents);
                }
            }
        }

        [Test]
        public void ProcurementUsesCurrentBranchAndBackKeepsSearchAndDestination()
        {
            using (var r = new Rig())
            {
                r.RentSecond(); r.Ui.OpenCityProcurementFor(r.S.CurrentShop);
                string title = r.S.ShopTitle(r.S.CurrentShop);
                StringAssert.Contains(title, r.Components<Text>().Single(t => t.name == "ProcurementDestination").text);
                var input = r.Components<InputField>().Single(); input.onEndEdit.Invoke("显卡"); r.Ui.RebuildWindows();
                r.Ui.OpenCityProperties(); r.Button("WorkspaceBack").onClick.Invoke();
                Assert.AreEqual("显卡", r.Components<InputField>().Single().text);
                StringAssert.Contains(title, r.Components<Text>().Single(t => t.name == "ProcurementDestination").text);
                r.Ui.OpenCityProcurementFor(r.S.MainShop);
                StringAssert.Contains(r.S.ShopTitle(r.S.MainShop), r.Components<Text>().Single(t => t.name == "ProcurementDestination").text);
            }
        }

        [Test]
        public void OperatingTrendFiltersShopAndExcludesPersonalFinancingAndInternalTransfers()
        {
            var ledger = new Ledger(Money.FromYuan(5000)); var day = new GameDate(0);
            ledger.Credit(day, "零售", Money.FromYuan(120), attribution: LedgerAttribution.ForShop("a"));
            ledger.Credit(day, "零售", Money.FromYuan(900), attribution: LedgerAttribution.ForShop("b"));
            ledger.TryDebit(day, "进货", Money.FromYuan(40), attribution: LedgerAttribution.ForShop("a"));
            ledger.TryDebit(day, "生活", Money.FromYuan(300), attribution: new LedgerAttribution(LedgerBusinessKind.Personal));
            ledger.Credit(day, "贷款", Money.FromYuan(10000), attribution: new LedgerAttribution(LedgerBusinessKind.Financing));
            ledger.Credit(day, "转回", Money.FromYuan(700), attribution: new LedgerAttribution(LedgerBusinessKind.InternalTransfer));
            var one = FinanceReport.OperatingDaily(ledger, day, 14, "a").Single();
            Assert.AreEqual(120, one.Revenue.Yuan); Assert.AreEqual(40, one.Expense.Yuan); Assert.AreEqual(80, one.CashChange.Yuan);
            var all = FinanceReport.OperatingDaily(ledger, day, 14).Single();
            Assert.AreEqual(1020, all.Revenue.Yuan); Assert.AreEqual(980, all.CashChange.Yuan);
            Assert.AreEqual(6, ledger.Entries.Count, "读取趋势不写账");
        }

        [Test]
        public void StoreTrendNamesSelectedBranchAndKeepsOnlyItsOperatingSales()
        {
            using (var r = new Rig())
            {
                r.RentSecond(); var shop = r.S.CurrentShop;
                r.S.Ledger.Credit(r.S.Clock.Today, "零售", Money.FromYuan(123), attribution: LedgerAttribution.ForShop(shop.Place.Id));
                r.Ui.OpenReportWindow();
                StringAssert.Contains("经营趋势 · " + r.S.ShopTitle(shop), r.Text);
                StringAssert.Contains("123", r.Text);
                StringAssert.DoesNotContain("含退押金", r.Text);
            }
        }

        [TestCase("restaurant")] [TestCase("secondhand")]
        public void SpecialStoreCounterPricingAndOrdersOrRecordsHaveDistinctControls(string kind)
        {
            using (var r = new Rig())
            {
                Assert.True(r.S.SetShopMainCategory(kind)); r.Ui.OpenDock(); r.Ui.DebugSelectTab(0);
                if (kind == "restaurant") Assert.False(r.Components<Button>().Any(b => b.name == "ChillKitchenIngredients"));
                else StringAssert.Contains("每日收购预算", r.Text);
                r.Ui.DebugSelectTab(2);
                Assert.False(r.Components<Button>().Any(b => b.name == "ChillKitchenIngredients"));
                StringAssert.DoesNotContain("每日收购预算", r.Text);
                if (kind == "restaurant") Assert.NotNull(r.Button("SaveMenuMarkup"));
                if (kind == "restaurant")
                {
                    var state = r.S.SpecialBusiness(r.S.CurrentShop.Place.Id);
                    state.Paid = 334;
                    state.Revenue = 15092;
                    state.Lost = 89;
                    state.Orders.Add(new DiningOrder { Id = 1, Table = 0, Recipe = 0, Price = 36, Stage = DiningStage.Waiting });
                    state.Orders.Add(new DiningOrder { Id = 2, Table = 1, Recipe = 0, Price = 36, Stage = DiningStage.Left });
                    state.Orders.Add(new DiningOrder { Id = 3, Table = 2, Recipe = 0, Price = 36, Stage = DiningStage.Completed, TableCleared = true });
                }
                r.ClickCaption(kind == "restaurant" ? "订单" : "记录");
                Assert.False(r.Components<Button>().Any(b => b.name == "SaveMenuMarkup" || b.name == "ChillKitchenIngredients"));
                StringAssert.DoesNotContain("每日收购预算", r.Text);
                if (kind == "restaurant")
                {
                    StringAssert.Contains("当前桌单 2 单", r.Text);
                    StringAssert.Contains("1号桌 · 青菜炒饭 · ¥36 · 待备料", r.Text);
                    StringAssert.Contains("2号桌 · 青菜炒饭 · ¥36 · 顾客已离开 · 待收桌", r.Text);
                    StringAssert.DoesNotContain("3号桌", r.Text);
                    StringAssert.DoesNotContain("累计成交", r.Text);
                    StringAssert.DoesNotContain("营业收入", r.Text);
                    StringAssert.DoesNotContain("累计流失", r.Text);
                    r.ClickCaption("返回柜台处理桌单");
                    Assert.NotNull(r.Button("ShopMainCategory"));
                }
                else
                {
                    StringAssert.Contains("收购与售出记录", r.Text);
                    StringAssert.Contains("累计成交", r.Text);
                }
            }
        }

        [Test]
        public void RestaurantCounterKeepsTableRowsAndScrollPositionWhenOrdersChange()
        {
            using var r = new Rig();
            Assert.True(r.S.SetShopMainCategory("restaurant"));
            var shop = r.S.CurrentShop;
            for (int i = GameSession.RestaurantTablesPlaced(shop); i < 8; i++)
                shop.Layout.Add(new PlacedFurniture { Id = "restaurant_table", X = 1 + i % 4, Z = 2 + i / 4 });

            var state = r.S.SpecialBusiness(shop.Place.Id);
            long now = r.S.Clock.Now.TotalMinutes;
            var first = new DiningOrder { Id = 1, Table = 0, Stage = DiningStage.Checkout };
            var last = new DiningOrder { Id = 2, Table = 7, Stage = DiningStage.Cooking, ReadyAt = now + 1, BurnAt = now + 30 };
            state.Orders.AddRange(new[] { last, first });
            r.Ui.OpenDock();
            r.Ui.DebugSelectTab(0);

            RectTransform Row(int table) => r.Components<RectTransform>().Single(rect => rect.name == "RestaurantTable_" + table);
            var firstRow = Row(0);
            var lastRow = Row(7);
            var lastAction = lastRow.GetComponentInChildren<Button>();
            var scroll = firstRow.GetComponentInParent<ScrollRect>();
            Canvas.ForceUpdateCanvases();
            scroll.verticalNormalizedPosition = .5f;
            var offset = scroll.content.anchoredPosition;
            var actionPosition = lastAction.transform.position;
            Assert.Less(firstRow.GetSiblingIndex(), lastRow.GetSiblingIndex());
            Assert.False(lastAction.interactable);

            last.ReadyAt = now;
            r.Call("RefreshDock");
            Assert.True(lastAction.interactable);
            first.TableCleared = true;
            last.Stage = DiningStage.Checkout;
            state.Orders.Add(new DiningOrder { Id = 3, FishId = "test-fish", Table = -1 });
            r.Call("RefreshDock");
            Canvas.ForceUpdateCanvases();

            Assert.AreSame(firstRow, Row(0));
            Assert.AreSame(lastAction, Row(7).GetComponentInChildren<Button>());
            Assert.AreEqual(offset, scroll.content.anchoredPosition);
            Assert.AreEqual(actionPosition, lastAction.transform.position);
            Assert.That(firstRow.GetComponentsInChildren<Text>().Select(label => label.text), Does.Contain("空桌"));
            Assert.AreEqual("收桌并收款", lastAction.GetComponentInChildren<Text>().text);
            StringAssert.Contains("查看鱼餐预订 · 1 单", r.Text);
        }

        [Test]
        public void UsedDelegationIsAlwaysVisibleAndCanBeEditedOnTheCounter()
        {
            using var r = new Rig();
            Assert.True(r.S.SetShopMainCategory("secondhand"));
            var state = r.S.SpecialBusiness(r.S.CurrentShop.Place.Id);
            r.Ui.OpenDock();
            r.Ui.DebugSelectTab(0);

            var budget = r.Components<InputField>().Single(input => input.name == "UsedDailyBudgetInput");
            var offer = r.Components<InputField>().Single(input => input.name == "UsedMaxOfferInput");
            Assert.AreSame(budget.transform.parent.parent.parent, offer.transform.parent.parent.parent);
            Assert.False(r.Ui.AnyModalOpen);
            Assert.False(r.Button("UsedDelegationToggle").interactable);
            Assert.False(r.Components<Button>().Any(button => button.GetComponentInChildren<Text>()?.text == "代管设置"));
            budget.text = "1200";
            budget.onEndEdit.Invoke(budget.text);
            offer.text = "350";
            offer.onEndEdit.Invoke(offer.text);
            r.Button("UsedRisk_积极").onClick.Invoke();

            Assert.AreEqual(1200, state.DailyBudget);
            Assert.AreEqual(350, state.MaxOffer);
            Assert.AreEqual(.8, state.Risk);
            Assert.AreEqual(Ui.SelectionSurface, r.Button("UsedRisk_积极").image.color);
            Assert.False(r.Ui.AnyModalOpen);
            Assert.False(r.S.Time.IsHeld);
        }

        [Test]
        public void UsedDeskButtonShowsAWarningDotWhileSellersAreWaiting()
        {
            using var r = new Rig();
            Assert.True(r.S.SetShopMainCategory("secondhand"));
            var shop = r.S.CurrentShop;
            shop.Layout.Clear();
            var furniture = GameSession.OpeningFurniture("secondhand");
            for (int i = 0; i < furniture.Length; i++)
                shop.Layout.Add(new PlacedFurniture { Id = furniture[i], X = i + 1, Z = 2 });
            shop.Sim.ForcedClosed = false;
            var state = r.S.SpecialBusiness(shop.Place.Id);
            state.NextVisit = long.MaxValue;
            r.Ui.OpenDock();
            r.Ui.DebugSelectTab(0);

            Transform WaitingDot() => r.Button("OpenUsedDesk").transform.Find("UsedSellerWaitingDot");
            Assert.AreEqual(Ui.ButtonHot, r.Button("OpenUsedDesk").image.color);
            Assert.IsNull(WaitingDot());

            var seller = new UsedItem { Id = 1, Minimum = 20, ExpiresAt = r.S.Clock.Now.TotalMinutes + 60 };
            state.Used.Add(seller);
            r.Call("RefreshDock");
            Assert.IsNotNull(WaitingDot());
            Assert.False(WaitingDot().GetComponent<Text>().raycastTarget);

            Assert.True(r.S.OfferUsedPrice(seller.Id, 40));
            r.Call("RefreshDock");
            Assert.IsNull(WaitingDot());
            StringAssert.Contains("待鉴定 1", r.Text);

            state.Used.Add(new UsedItem { Id = 2, ExpiresAt = seller.ExpiresAt });
            r.Call("RefreshDock");
            Assert.IsNotNull(WaitingDot());
            Assert.True(r.S.DeclineUsedSeller(2));
            r.Call("RefreshDock");
            Assert.IsNull(WaitingDot());

            state.Used.Add(new UsedItem { Id = 3, ExpiresAt = r.S.Clock.Now.TotalMinutes + 1 });
            r.Call("RefreshDock");
            Assert.IsNotNull(WaitingDot());
            r.S.AdvanceClock(2);
            r.Call("RefreshDock");
            Assert.IsNull(WaitingDot());
        }

        [Test]
        public void GlobalPriceSliderOnlyCommitsOnExplicitConfirmation()
        {
            using (var r = new Rig())
            {
                r.Ui.OpenDock(); r.Ui.DebugSelectTab(2); double original = r.S.PlayerShop.Markup;
                r.Components<Slider>().Single(s => s.name == "GlobalMarkupSlider").value = 1.75f;
                Assert.AreEqual(original, r.S.PlayerShop.Markup);
                r.Button("Save_GlobalMarkupSlider").onClick.Invoke(); Assert.AreEqual(1.75, r.S.PlayerShop.Markup, 1e-9);
            }
        }

        [Test]
        public void PricingKeepsItsButtonsDuringStockUpdatesAndPriceConfirmation()
        {
            using var r = new Rig();
            var shop = r.S.PlayerShop;
            var part = PartCatalog.Get("cpu0");
            var other = PartCatalog.Get("cpu1");
            shop.Stock.Clear();
            shop.SetShelfCapacity(new System.Collections.Generic.Dictionary<string, double> { { "cpu", 60 } });
            shop.Stock.ForceAdd(part, 2);
            r.Ui.OpenDock();
            r.Ui.DebugSelectTab(2);
            var slider = r.Components<Slider>().Single(s => s.name == "GlobalMarkupSlider");
            var save = r.Button("Save_GlobalMarkupSlider");
            var edit = r.Button("EditPrice_cpu0");
            double original = shop.Markup;
            slider.value = 1.75f;

            shop.Stock.ForceAddGoods(Gifts.Soda, 1);
            r.Call("RefreshDock");
            Assert.That(r.Button("Save_GlobalMarkupSlider"), Is.SameAs(save));
            Assert.That(r.Button("EditPrice_cpu0"), Is.SameAs(edit));

            Assert.That(shop.Stock.TryRemove(part, 1), Is.True);
            shop.Stock.ForceAdd(other, 1);
            r.Call("RefreshDock");
            Assert.That(r.Components<Slider>().Single(s => s.name == "GlobalMarkupSlider"), Is.SameAs(slider));
            Assert.That(r.Button("EditPrice_cpu0"), Is.SameAs(edit));
            Assert.That(r.Button("EditPrice_cpu1"), Is.Not.Null);
            Assert.That(edit.transform.parent.GetComponentsInChildren<Text>().Any(label => label.text.Contains("已陈列 1 件")), Is.True);
            Assert.That(slider.value, Is.EqualTo(1.75f));
            Assert.That(shop.Markup, Is.EqualTo(original));
            Assert.That(save.interactable, Is.True);

            save.onClick.Invoke();
            Assert.That(shop.Markup, Is.EqualTo(1.75).Within(1e-9));
            Assert.That(r.Button("Save_GlobalMarkupSlider"), Is.SameAs(save));
            Assert.That(save.interactable, Is.False);
            Assert.That(shop.Stock.TryRemove(other, 1), Is.True);
            r.Call("RefreshDock");
            Assert.That(r.Components<Button>().Any(button => button.name == "EditPrice_cpu1"), Is.False);
            Assert.That(r.Button("EditPrice_cpu0"), Is.SameAs(edit));

            long price = shop.PriceOf(part).Yuan;
            edit.onClick.Invoke();
            r.Button("PricePlus_cpu0").onClick.Invoke();
            r.Button("ConfirmPrice_cpu0").onClick.Invoke();
            Assert.That(shop.PriceOf(part).Yuan, Is.EqualTo(price + 1));
            Assert.That(r.Button("EditPrice_cpu0"), Is.SameAs(edit));
        }

        [Test]
        public void DeferredWindowRefreshKeepsThePressedButtonAndHoverDoesNotChangeItsTint()
        {
            using var r = new Rig();
            var window = r.Ui.OpenWindow("刷新测试", 440, 280, w =>
                Ui.Button(w.Content, "测试操作", null).name = "RefreshTestAction");
            var action = r.Button("RefreshTestAction");
            Assert.AreEqual(action.colors.normalColor, action.colors.highlightedColor);
            Assert.AreEqual(0, action.colors.fadeDuration);
            Assert.AreNotEqual(action.colors.normalColor, action.colors.pressedColor);
            Assert.AreNotEqual(action.colors.normalColor, action.colors.disabledColor);

            var canRefresh = typeof(Window).GetMethod("CanApplyPendingRebuild", BindingFlags.Instance | BindingFlags.NonPublic);
            window.RequestRebuild();
            Assert.False((bool)canRefresh.Invoke(window, new object[] { true }));
            Assert.AreSame(action, r.Button("RefreshTestAction"));
            Assert.True((bool)canRefresh.Invoke(window, new object[] { false }));
            typeof(Window).GetMethod("ApplyPendingRebuild", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, null);
            Assert.AreNotSame(action, r.Button("RefreshTestAction"));
        }

        [Test]
        public void FishChoicesAndPreordersShowTheirEffectsAndDeadline()
        {
            using var r = new Rig(HomeTests.Make());
            GameSessionTests.Teleport(r.S, r.S.Home.Id);
            var fish = FishingCatalog.Get("fish_mandarin");
            r.S.Backpack.Food.AddIngredient(fish.Id, 1);
            r.Ui.OpenCookerWindow();
            r.Button("CookFishPickerToggle").onClick.Invoke();
            var choice = r.Button("CookFishSlot_" + fish.Id);
            StringAssert.Contains("鳜鱼", choice.GetComponentInChildren<Text>().text);
            choice.onClick.Invoke();
            StringAssert.Contains("白米饭 + 鳜鱼", r.Text);
            StringAssert.Contains("本锅用 鳜鱼 1 条", r.Text);
            StringAssert.Contains("首次吃这锅 · 智力 +1", r.Text);
            Assert.AreEqual(1, r.S.Backpack.Food.IngredientCount(fish.Id));
            r.Ui.CloseAllWindows();

            GameSessionTests.Teleport(r.S, "pc");
            Assert.True(r.S.SetShopMainCategory("restaurant"));
            var due = r.S.Clock.Now.AddMinutes(7 * GameTimestamp.MinutesPerDay);
            r.S.SpecialBusiness("pc").Orders.Add(new DiningOrder
            {
                Id = 1, Recipe = 0, Table = -1, FishId = fish.Id, DueAt = due.TotalMinutes,
                Stage = DiningStage.Waiting, Price = 2 * (36 + fish.DinnerSurcharge)
            });
            r.Ui.OpenDock();
            r.Ui.DebugSelectTab(3);
            StringAssert.Contains("鱼餐预订 1 / 2", r.Text);
            StringAssert.Contains("青菜炒饭 + 鳜鱼", r.Text);
            StringAssert.Contains($"¥{2 * (36 + fish.DinnerSurcharge):N0}", r.Text);
            StringAssert.Contains("交付名望 +0.65", r.Text);
            StringAssert.Contains("交期 " + due, r.Text);
        }

        [Test]
        public void MenuPriceSliderOnlyCommitsOnExplicitConfirmation()
        {
            using (var r = new Rig())
            {
                Assert.True(r.S.SetShopMainCategory("restaurant")); var state = r.S.SpecialBusiness("pc");
                r.Ui.OpenDock(); r.Ui.DebugSelectTab(2); double original = state.MenuMarkup;
                StringAssert.Contains("青菜炒饭 · ¥36", r.Text);
                StringAssert.Contains("鸡蛋炒饭 · ¥44", r.Text);
                StringAssert.Contains("肉末炒饭 · ¥56", r.Text);
                var slider = r.Components<Slider>().Single(s => s.name == "MenuMarkupSlider");
                var save = r.Button("SaveMenuMarkup");
                slider.value = 1.7f;
                r.S.PlayerShop.Stock.ForceAddGoods(Gifts.Soda, 1);
                r.Call("RefreshDock");
                Assert.AreSame(slider, r.Components<Slider>().Single(s => s.name == "MenuMarkupSlider"));
                Assert.AreSame(save, r.Button("SaveMenuMarkup"));
                Assert.True(save.interactable);
                Assert.AreEqual(original, state.MenuMarkup);
                save.onClick.Invoke(); Assert.AreEqual(1.7, state.MenuMarkup, 1e-9);
                Assert.AreSame(save, r.Button("SaveMenuMarkup"));
                Assert.False(save.interactable);
                StringAssert.Contains("青菜炒饭 · ¥61", r.Text);
            }
        }

        [TestCase(false)] [TestCase(true)]
        public void ScheduleUsesMonthGridWithSmartphoneAndNotebookWithoutIt(bool smartphone)
        {
            using (var r = new Rig())
            {
                r.S.SetSmartphone(smartphone);
                if (smartphone)
                {
                    Assert.True(r.S.OrderOnline(ParcelKind.Rice, "rice"));
                    Assert.True(r.S.OrderOnline(ParcelKind.Rice, "rice"));
                }
                r.Ui.OpenSchedulePanel(); var window = r.Workspace("calendar");
                Assert.False(window.GetComponentsInChildren<Button>().Any(b => b.GetComponentInChildren<Text>().text == "城市活动"));
                Assert.False(window.GetComponentsInChildren<Button>().Any(b => b.name == "CalendarWeather"));
                if (smartphone)
                {
                    int today = r.S.Clock.Today.TotalDays;
                    int due = r.S.Parcels[0].DueDay;
                    Assert.AreEqual(GameDate.DaysPerMonth, window.GetComponentsInChildren<Button>().Count(b => b.name.StartsWith("CalendarDay_")));
                    var captions = r.Button("CalendarDay_" + due).GetComponentsInChildren<Text>().Select(t => t.text).ToArray();
                    CollectionAssert.Contains(captions, "快递到货");
                    CollectionAssert.Contains(captions, "+1");
                    r.Button("CalendarDay_" + due).onClick.Invoke();
                    StringAssert.Contains("2 项安排", r.Text);
                    StringAssert.Contains("快递到家：大米", r.Text);
                    r.Button("CalendarNextMonth").onClick.Invoke();
                    Assert.NotNull(r.Button("CalendarDay_" + GameDate.DaysPerMonth));
                    r.Button("CalendarToday").onClick.Invoke();
                    StringAssert.Contains("今", r.Button("CalendarDay_" + today).GetComponentInChildren<Text>().text);
                }
                else
                {
                    Assert.False(window.GetComponentsInChildren<Button>().Any(b => b.name.StartsWith("CalendarDay_")));
                    StringAssert.Contains("笔记本", r.Text);
                }
                r.Ui.OpenSchedulePanel();
                Assert.AreSame(window, r.Workspace("calendar"));
                r.Ui.CloseAllWindows(); Assert.False(r.S.Time.IsHeld);
            }
        }

        [Test]
        public void MarketOpensCurrentPriceReportAndCanBrowseHistoryAndGroups()
        {
            using var r = new Rig();
            var clock = r.S.Clock;
            clock.Restore(new GameDate(0), 600);
            Assert.True(r.Ui.TryHotkey(KeyCode.I));
            StringAssert.Contains("本期只有一份报价", r.Text);
            Assert.False(r.Button("EconomicPrevPeriod").interactable);
            r.Ui.CloseAllWindows();

            for (int day = 1; day <= 8; day++)
            {
                clock.Restore(new GameDate(day - 1), GameTimestamp.MinutesPerDay - 1);
                clock.Advance(1);
            }
            int food = Array.IndexOf(GameSession.PriceGroups, "米与食材");
            r.S.PriceDays.Last().Prices[food] = r.S.PriceDays.Single(day => day.Day == 6).Prices[food] * 1.12;
            r.Button("HudPrices").onClick.Invoke();
            var market = r.Workspace("market");
            string Range() => market.GetComponentsInChildren<Text>().Single(label => label.name == "EconomicPeriodRange").text;
            StringAssert.Contains("进行中", Range());
            StringAssert.Contains("最新报价", r.Text);
            StringAssert.Contains("+12.00%", r.Text);
            StringAssert.Contains("住宅与商铺", r.Text);
            StringAssert.DoesNotContain("币圈热度", r.Text);
            Assert.True(market.GetComponentsInChildren<RectTransform>().Any(rect => rect.name == "PriceTrend"));
            Assert.True(r.S.EconomicReportPending);
            Assert.False(r.Button("EconomicNextPeriod").interactable);

            r.Button("EconomicPriceGroup_" + food).onClick.Invoke();
            StringAssert.Contains("返回综合走势", r.Text);
            r.Button("EconomicPrevPeriod").onClick.Invoke();
            StringAssert.DoesNotContain("进行中", Range());
            StringAssert.Contains("期末报价", r.Text);
            r.Button("MarketTab_1").onClick.Invoke();
            StringAssert.Contains("硬件新闻", r.Text);
            StringAssert.Contains("小道消息", r.Text);
            r.Button("MarketTab_0").onClick.Invoke();
            Assert.AreSame(market, r.Workspace("market"));
            StringAssert.DoesNotContain("进行中", Range());
            r.Button("EconomicNextPeriod").onClick.Invoke();
            StringAssert.Contains("进行中", Range());
            r.ClickCaption("返回综合走势");
            StringAssert.DoesNotContain("返回综合走势", r.Text);

            r.Button("MarketOpenEconomicReport").onClick.Invoke();
            StringAssert.Contains("现金收支", r.Text);
            r.ClickCaption("物价涨跌");
            var report = r.Components<Transform>().Single(t => t.name == "Window_经济简报");
            Assert.True(report.GetComponentsInChildren<RectTransform>().Any(rect => rect.name == "PriceTrend"));
            StringAssert.DoesNotContain("进行中", report.GetComponentsInChildren<Text>().Single(label => label.name == "EconomicPeriodRange").text);
        }

        [Test]
        public void MarketAndPeopleNavigationNeverStackDuplicateRootWindows()
        {
            using (var r = new Rig())
            {
                r.Ui.OpenMarketPanel(); var market = r.Workspace("market");
                r.Button("MarketTab_1").onClick.Invoke(); r.Button("MarketTab_2").onClick.Invoke(); r.Button("MarketTab_3").onClick.Invoke();
                Assert.AreSame(market, r.Workspace("market"));
                StringAssert.DoesNotContain("市场变化与原创模型", r.Text);
                r.Ui.CloseAllWindows(); r.Ui.OpenContactsPanel(); var people = r.Workspace("people");
                var peoplePanel = (RectTransform)people.Find("Panel");
                var peopleSize = peoplePanel.sizeDelta;
                var peoplePosition = peoplePanel.anchoredPosition;
                r.Button("PeopleTab_relations").onClick.Invoke();
                Assert.AreEqual(peopleSize, peoplePanel.sizeDelta);
                Assert.AreEqual(peoplePosition, peoplePanel.anchoredPosition);
                r.Button("PeopleTab_contacts").onClick.Invoke();
                Assert.AreSame(people, r.Workspace("people"));
                r.Ui.CloseAllWindows(); Assert.False(r.S.Time.IsHeld);
            }
        }

        [Test]
        public void ClosingLocationMenuStaysInside_LeavingIsAnExplicitAction()
        {
            using (var r = new Rig())
            {
                GameSessionTests.Teleport(r.S, "agency"); var place = r.S.CurrentPlace;
                void Open() => r.Call("OpenPlaceWindow", place, new Action<Window, Place>((w, p) => { }), 640f, 520f, true, true);
                Open(); Assert.True(r.Ui.CloseTopWindow()); Assert.AreSame(place, r.S.CurrentPlace);
                Open(); r.Button("LeavePlace").onClick.Invoke(); Assert.IsNull(r.S.CurrentPlace); Assert.False(r.S.Time.IsHeld);
            }
        }

        [Test]
        public void HomeWorkbenchButtonExplainsMissingEquipmentAndLocation()
        {
            using (var r = new Rig())
            {
                r.Ui.OpenMyPanel(); StringAssert.Contains("到新桥数码购买居家办公台", r.Button("MyHomeWorkbench").GetComponentInChildren<Text>().text);
                r.S.HomeBox.AddFurniture(GameSession.HomeWorkbenchId, 1); r.Ui.RebuildWindows();
                StringAssert.Contains("在任一可入住的自家住宅摆放居家办公台", r.Button("MyHomeWorkbench").GetComponentInChildren<Text>().text);
                HomeWorkbenchTests.MoveAndInstallWorkbench(r.S);
                GameSessionTests.Teleport(r.S, r.S.MainShop.Place.Id); r.Ui.RebuildWindows();
                StringAssert.Contains("回家后可用", r.Button("MyHomeWorkbench").GetComponentInChildren<Text>().text);
                GameSessionTests.Teleport(r.S, r.S.Home.Id); r.Ui.RebuildWindows(); Assert.True(r.Button("MyHomeWorkbench").interactable);
            }
        }

        [Test]
        public void MiHomeStoreShowsUpgradeBlockersAndSellsCheckoutEquipmentWithLowReputation()
        {
            using var fixture = DistrictProgressionTests.Make();
            using var r = new Rig(new GameSession(fixture.City, 7, Money.FromYuan(2_000_000), fixture.Clock.Now));
            r.Ui.QuestPopups = false;
            r.S.PlayerShop.Reputation = 2;
            var place = r.S.City.Places.Single(p => p.Business == GameSession.PhoneBusiness);
            Assert.AreEqual("新桥数码", place.Name);
            Assert.IsFalse(GameSession.IsCommercialPremises(place));
            GameSessionTests.Teleport(r.S, place.Id);
            r.Ui.OnEnteredPlace(place);
            Assert.IsFalse(r.Controller.InRoom);
            const string plus = "QuantityPlus_upgrade:selfcheck";
            Assert.IsFalse(r.Button(plus).interactable);
            StringAssert.Contains("需要先买：开通收款码", r.Text);
            Assert.True(r.S.BuyUpgrade(PCShopSell.Core.Shop.ShopUpgrades.Qr));
            r.Ui.RebuildWindows();
            Assert.IsTrue(r.Button(plus).interactable);
            var hold = r.Button(plus).GetComponent<HoldRepeat>();
            hold.Commit(1);
            r.Ui.RebuildWindows();
            r.Button("CartCheckout").onClick.Invoke();
            Assert.True(r.S.HasUpgrade(PCShopSell.Core.Shop.ShopUpgrades.SelfCheckout));
            Assert.IsTrue(r.Button("QuantityPlus_furn:" + GameSession.HomeWorkbenchId).interactable);
            StringAssert.Contains(Money.FromYuan(1_080_000).ToString(), r.Text);
            Assert.IsTrue(r.Ui.CloseTopWindow());
            Assert.IsNull(r.S.CurrentPlace);
            Assert.IsFalse(r.S.Time.IsHeld);
        }

        [Test]
        public void PersonalPanelKeepsTheSameWindowAndSharesPhoneContacts()
        {
            using (var r = new Rig())
            {
                r.S.Meet(Npcs.Zhou, 40);
                r.Ui.OpenMyPanel(); StringAssert.Contains("饱腹", r.Text);
                Assert.That(r.Components<RawImage>().Any(image => image.name == "MyPortrait"), Is.True);
                var window = r.Workspace("personal");
                var size = ((RectTransform)window.Find("Panel")).sizeDelta;
                var currentPlace = r.S.CurrentPlace;
                for (int i = 0; i < 5; i++)
                {
                    r.Button("MyTab_" + i).onClick.Invoke();
                    Assert.AreSame(window, r.Workspace("personal"));
                    Assert.AreEqual(size, ((RectTransform)window.Find("Panel")).sizeDelta);
                    Assert.IsFalse(r.Components<Transform>().Any(item => item.name == "Workspace_people"));
                    StringAssert.DoesNotContain("物品与包裹", r.Text);
                    StringAssert.DoesNotContain("摆放家中家具", r.Text);
                    StringAssert.DoesNotContain("去中介管理", r.Text);
                }
                r.Button("MyTab_2").onClick.Invoke();
                r.Button("MyLeaseDetails").onClick.Invoke();
                StringAssert.Contains("下次扣租", r.Text);
                Assert.AreSame(currentPlace, r.S.CurrentPlace);
                Assert.IsNull(r.S.Trip);

                string[] ContactActions() => r.Components<Button>().Select(button => button.GetComponentInChildren<Text>()?.text)
                    .Where(text => text == "人物资料" || text == "发消息" || text == "联系司机").ToArray();
                r.Button("MyTab_3").onClick.Invoke();
                var personalActions = ContactActions();
                CollectionAssert.AreEqual(new[] { "联系司机", "人物资料", "发消息" }, personalActions);
                r.Ui.CloseTopWindow();
                r.Ui.OpenContactsPanel();
                CollectionAssert.AreEqual(personalActions, ContactActions());
            }
        }

        [Test]
        public void HomeDockListsOnlyFurnitureInStorageAndOpensItsOwnResidenceTab()
        {
            using var r = new Rig();
            void Refresh() => r.Call("RefreshHomeDockVisibility", false);
            bool Visible(string name) => r.Components<RectTransform>().Any(item => item.name == name);
            Refresh();
            Assert.False(Visible("HomeDockToggle"));
            GameSessionTests.Teleport(r.S, r.S.Home.Id);
            Refresh();
            Assert.True(Visible("HomeDock"));
            r.Button("HomeDockToggle").onClick.Invoke();
            Assert.False(Visible("HomeDock"));
            r.Button("HomeDockToggle").onClick.Invoke();
            Assert.True(Visible("HomeDock"));
            Assert.NotNull(r.Button("HomeDockBeginPlacement"));

            string id = r.S.HomeLayout[0].Id;
            int count = r.S.HomeLayout.Count;
            int stored = r.S.FurnitureToPlace(false, id);
            Assert.AreEqual(0, stored);
            Assert.False(Visible("HomeDockPlace_" + id));
            StringAssert.DoesNotContain("已摆放", r.Text);
            StringAssert.DoesNotContain("收回", r.Text);
            Assert.True(r.S.StoreFurniture(false, 0));
            r.Call("RefreshHomeDock", false);
            Assert.AreEqual(count - 1, r.S.HomeLayout.Count);
            Assert.AreEqual(stored + 1, r.S.FurnitureToPlace(false, id));
            Assert.NotNull(r.Button("HomeDockPlace_" + id));
            Assert.False(r.S.Time.IsHeld);
            r.Button("HomeDockResidence").onClick.Invoke();
            StringAssert.Contains("我的租约与产权", r.Text);
            Assert.AreSame(r.S.Home, r.S.CurrentPlace);
            r.Ui.CloseTopWindow();
            GameSessionTests.Teleport(r.S, r.S.MainShop.Place.Id);
            Refresh();
            Assert.False(Visible("HomeDock"));
            Assert.False(Visible("HomeDockToggle"));
        }

        [Test]
        public void RestaurantFoodStorageShowsAllThreeSourcesAndTransfersWarehouseRice()
        {
            using var r = new Rig();
            Assert.True(r.S.SetShopMainCategory("restaurant"));
            var shop = r.S.CurrentShop;
            if (!r.S.HasWarehouseHere) shop.Layout.Add(new PlacedFurniture { Id = FurnitureCatalog.ShopBox });
            if (!r.S.CanOpenFridge) shop.Layout.Add(new PlacedFurniture { Id = FurnitureCatalog.Fridge });
            PackTests.EmptyBag(r.S);
            r.S.Backpack.Food.RiceKg = 1;
            shop.Locker.Food.RiceKg = 121.5;
            shop.Fridge.Food.Ingredient.Add(new FoodBatch { Id = "tofu", Count = 1, ExpireDay = FoodBatch.NoExpiry });
            r.Ui.OpenDock();
            r.Ui.DebugSelectTab(1);
            var warehouseRice = r.Components<RectTransform>().Single(row => row.name == "WarehouseItem_rice");
            Assert.That(warehouseRice.GetComponentsInChildren<Text>().Any(label => label.text.Contains("121.5")), Is.True);
            Assert.That(r.Components<RectTransform>().Any(row => row.name == "FridgeItem_rice"), Is.False);

            r.Ui.OpenFridgeWindow();
            Button Item(string column, string key) => r.Components<RectTransform>()
                .Single(panel => panel.name == "FoodStorageColumn_" + column)
                .GetComponentsInChildren<Button>().Single(b => b.name == "FoodStorageItem_" + key);
            Assert.NotNull(Item("冰箱", "ing:tofu"));
            Assert.NotNull(Item("背包", "rice"));
            Item("本店后仓", "rice").onClick.Invoke();
            r.ClickCaption("全部存入冰箱");
            Assert.AreEqual(1, r.S.Backpack.Food.RiceKg);
            Assert.That(shop.Fridge.Food.RiceKg, Is.EqualTo(121.5));
            Assert.That(shop.Locker.Food.RiceKg, Is.Zero);
        }

        [Test]
        public void GoodsIntakeFeedbackSeparatesDisplayedQuantityFromWarehouseRemainder()
        {
            using (var r = new Rig())
            {
                r.S.PlayerShop.Stock.Clear(); r.S.CurrentShop.Layout.Clear();
                r.S.CurrentShop.Layout.Add(new PlacedFurniture { Id = FurnitureCatalog.Shelf });
                Assert.True(r.S.SetShelfKind(0, "smoke")); r.S.Backpack.AddGift(Gifts.Cig, 25);
                r.Call("StoreRetailGoods", Gifts.Cig, 25);
                Assert.AreEqual(25, r.S.PlayerShop.Stock.GoodsCount(Gifts.Cig)); Assert.AreEqual(20, r.S.PlayerShop.OnShelfGoods(Gifts.Cig));
                StringAssert.Contains("本品陈列 20 件 · 后仓 5 件", r.Text);
            }
        }

        [Test]
        public void ParkShortcutOpensParkSectionInsteadOfFinanceOverview()
        {
            using (var r = new Rig())
            {
                r.Call("OpenBusinessSection", 6, null);
                Assert.NotNull(r.Button("BusinessSection_6"));
                Assert.False(r.Workspace("business").GetComponentsInChildren<Button>().Any(b => b.name == "ProcurementDestination"));
                StringAssert.DoesNotContain("统计日期：", r.Text);
            }
        }

        [Test]
        public void PropertyShortcutFiltersTheActualSelectedUnit()
        {
            using (var r = new Rig())
            {
                r.RentSecond(); r.Ui.OpenCityProperty(r.S.CurrentShop.Place);
                var cards = r.Workspace("business").GetComponentsInChildren<RectTransform>().Where(t => t.name == "BusinessCard").ToArray();
                Assert.AreEqual(1, cards.Length);
                StringAssert.Contains(r.S.CityPropertyAddress(r.S.CurrentShop.Place), string.Join("\n", cards[0].GetComponentsInChildren<Text>().Select(t => t.text)));
                r.ClickCaption("查看全部物业");
                Assert.Greater(r.Workspace("business").GetComponentsInChildren<RectTransform>().Count(t => t.name == "BusinessCard"), 1);
            }
        }

        [Test]
        public void PropertyAgencyUsesTheResponsibleDistrictInsteadOfFirstAgency()
        {
            var city = CityLayout.FromData(JsonUtility.FromJson<CityLayoutData>(Resources.Load<TextAsset>("Data/city_layout").text));
            var session = new GameSession(city, 7, Money.FromYuan(5000000), GameTimestamp.From(new GameDate(15), 600), startWithShop: true);
            using (var r = new Rig(session))
            {
                var first = city.FirstOfKind(PlaceKind.Agency);
                var property = city.OfKind(PlaceKind.Shop).First(p => r.S.AgencyFor(p) != first);
                var destination = (Place)r.Call("PreferredAgency", property);
                Assert.AreNotEqual(first.Id, destination.Id);
                Assert.True(r.S.AgencyServes(destination, property));
            }
        }

        [Test]
        public void PriceDraftSurvivesAViewRebuildWithoutChangingTheActualPrice()
        {
            using (var r = new Rig())
            {
                r.Ui.OpenDock(); r.Ui.DebugSelectTab(2); double original = r.S.PlayerShop.Markup;
                r.Components<Slider>().Single(s => s.name == "GlobalMarkupSlider").value = 2.2f;
                r.Call("RebuildDock");
                Assert.AreEqual(original, r.S.PlayerShop.Markup);
                Assert.AreEqual(2.2, r.Components<Slider>().Single(s => s.name == "GlobalMarkupSlider").value, 1e-5);
                r.Button("Save_GlobalMarkupSlider").onClick.Invoke(); Assert.AreEqual(2.2, r.S.PlayerShop.Markup, 1e-9);
            }
        }

        [Test]
        public void UnifiedProcurementKeepsBudgetControlsAndOnlySavesOnConfirmation()
        {
            using (var r = new Rig())
            {
                r.Ui.OpenCityProcurement(); r.Button("ProcurementBudget").onClick.Invoke();
                long old = r.S.RestockDailyBudgetYuan;
                r.Button("QuantityPlus_dailyBudget").onClick.Invoke(); r.Ui.RebuildWindows();
                Assert.AreEqual(old, r.S.RestockDailyBudgetYuan);
                r.Button("SaveProcurementBudget").onClick.Invoke(); Assert.AreEqual(old + 100, r.S.RestockDailyBudgetYuan);
            }
        }

        [Test]
        public void OpeningFacilityTaskOnlyShowsRemainingItemsAndKeepsAmberAction()
        {
            var layout = GameSessionTests.Layout();
            layout.places = layout.places.Append(new LayoutPlaceData
            {
                id = "mall", name = "宜居家具城", kind = "shop", node = "dl", business = GameSession.MallBusiness,
            }).ToArray();
            var session = new GameSession(CityLayout.FromData(layout), 7, Money.FromYuan(30000),
                GameTimestamp.From(new GameDate(0), 10 * 60), startWithShop: false);
            using var rig = new Rig(session);
            rig.Ui.QuestPopups = false;
            GameSessionTests.Teleport(session, "agency");
            Assert.True(session.SignRetailLease("pc", false, "restaurant"));
            rig.Ui.DebugRefreshQuests();
            var action = rig.Button("QuestPrimaryAction");
            Assert.True(action.IsInteractable());
            Assert.AreEqual(Ui.ButtonHot, action.image.color);
            Assert.AreEqual(Ui.FlatHotEdge, action.GetComponent<Outline>().effectColor);
            Assert.AreEqual(Color.white, action.GetComponentInChildren<Text>().color);
            int required = GameSession.OpeningFurniture("restaurant").Length;
            StringAssert.Contains($"已备 0/{required} 项", rig.Ui.QuestTrackerText);
            StringAssert.Contains("还需购买 收银台、餐馆炒锅灶台", rig.Ui.QuestTrackerText);

            session.DebugGiveFurniture(FurnitureCatalog.ShopCounter, 1);
            rig.Ui.OpenQuestWindow();
            Canvas.ForceUpdateCanvases();
            Assert.AreEqual(Ui.ButtonHot, action.image.color, "任务卡的主操作不参与前台窗口的强调分配");
            var guide = rig.Components<Transform>().Single(item => item.name == "Window_任务");
            string guideText = string.Join("\n", guide.GetComponentsInChildren<Text>().Select(item => item.text));
            StringAssert.Contains($"已备 1/{required} 项", guideText);
            StringAssert.Contains("餐馆炒锅灶台", guideText);
            StringAssert.DoesNotContain("收银台", guideText);
            rig.Ui.CloseTopWindow();

            foreach (string id in GameSession.OpeningFurniture("restaurant").Where(id => id != FurnitureCatalog.ShopCounter))
                session.DebugGiveFurniture(id, 1);
            session.CurrentShop.Layout.Add(new PlacedFurniture { Id = FurnitureCatalog.ShopCounter });
            rig.Ui.DebugRefreshQuests();
            Assert.AreEqual("place", session.CurrentQuest().Id);
            StringAssert.Contains($"已摆 1/{required} 项", rig.Ui.QuestTrackerText);
            StringAssert.Contains("在店里摆放餐馆炒锅灶台", rig.Ui.QuestTrackerText);
            StringAssert.DoesNotContain("收银台", rig.Ui.QuestTrackerText);
            StringAssert.DoesNotContain("收银台", session.CurrentQuest().Hint);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ConfirmingFirstShopKindRequiresMallTravelFromTheAvailableEntry(bool savedShortcut)
        {
            var layout = GameSessionTests.Layout();
            layout.places = layout.places.Append(new LayoutPlaceData
            {
                id = "mall", name = "宜居家具城", kind = "shop", node = "dl",
                size = "large", business = GameSession.MallBusiness,
            }).ToArray();
            using var rig = new Rig(new GameSession(CityLayout.FromData(layout), 7, Money.FromYuan(30000),
                GameTimestamp.From(new GameDate(0), 10 * 60), startWithShop: false));
            var session = rig.S;
            rig.Ui.QuestPopups = false;
            GameSessionTests.Teleport(session, "agency");
            if (savedShortcut) session.SetCityDefault("mall");
            Assert.True(session.SignLeaseThenChooseKind("pc", false));
            rig.Call("RefreshOpeningKindChoice");
            rig.Button("OpeningKind_clothing").onClick.Invoke();

            rig.Button("ConfirmOpeningKind").onClick.Invoke();

            Assert.False(rig.Ui.AnyModalOpen);
            Assert.True(rig.Ui.RequiredTravelGuideVisible && session.RequiredTutorialPaused);
            var taskAction = rig.Button("QuestPrimaryAction");
            Assert.AreEqual("前往家具城", taskAction.GetComponentInChildren<Text>().text);
            var travelAction = savedShortcut ? rig.Button("ShortcutGo_3") : taskAction;
            Assert.AreSame(travelAction.gameObject, EventSystem.current.currentSelectedGameObject);
            if (savedShortcut)
            {
                taskAction.onClick.Invoke();
                Assert.IsNull(session.CityIntent);
            }

            travelAction.onClick.Invoke();

            Assert.AreEqual("mall", session.CityIntent?.TargetPlaceId);
            Assert.False(session.RequiredTutorialPaused);
            Assert.False(rig.Ui.RequiredTravelGuideVisible);
        }

        [TestCase(true, false)]
        [TestCase(false, false)]
        [TestCase(true, true)]
        public void FirstClothingPurchaseGuidesToWholesaleOrHome(bool matchingShortcut, bool marketClosed)
        {
            var layout = GameSessionTests.Layout();
            layout.places.Single(place => place.id == "stall").id = "stall_cpu";
            layout.places = layout.places.Append(new LayoutPlaceData
            {
                id = "clothing_wholesale", name = "四季服装批发行", kind = "shop", node = "dl",
                size = "small", business = "服装", explicitEntrance = true,
            }).ToArray();
            using var rig = new Rig(new GameSession(CityLayout.FromData(layout), 7, Money.FromYuan(30000),
                GameTimestamp.From(new GameDate(0), 10 * 60), startWithShop: false));
            var session = rig.S;
            rig.Ui.QuestPopups = false;
            GameSessionTests.Teleport(session, "agency");
            Assert.True(session.SignRetailLease("pc", false, "clothing"));
            foreach (string id in GameSession.OpeningFurniture("clothing")) session.DebugGiveFurniture(id, 1);
            Assert.AreEqual("place", session.CurrentQuest().Id);
            GameSessionTests.Teleport(session, "pc");
            foreach (string id in GameSession.OpeningFurniture("clothing")) session.CurrentShop.Layout.Add(new PlacedFurniture { Id = id });
            session.CurrentShop.Layout.Add(new PlacedFurniture { Id = FurnitureCatalog.Shelf });
            Assert.AreEqual("shelf", session.CurrentQuest().Id);
            if (!matchingShortcut) session.SetCityShortcut("stall_cpu", agencySlot: false);
            if (marketClosed) session.Clock.Restore(new GameDate(18), 21 * 60 + 52); // 周五打烊
            rig.Ui.DebugRefreshQuests();
            session.VisitOpeningShelfStock();
            var shelfKind = session.OpeningShelfTutorialKind();
            Assert.NotNull(shelfKind);
            var shelves = session.ShelfIndexes();
            rig.Ui.OpenShelfKindChooser(shelves[1]);
            rig.Button("ShelfKind_" + shelfKind.Id).onClick.Invoke();
            Assert.AreEqual("shelf", session.CurrentQuest().Id);
            Assert.False(rig.Ui.RequiredTravelGuideVisible);
            Assert.AreEqual((1, 2, true), session.OpeningShelfProgress());

            rig.Ui.OpenShelfKindChooser(shelves[0]);
            rig.Button("ShelfKind_" + shelfKind.Id).onClick.Invoke();

            Assert.AreEqual("stock", session.CurrentQuest().Id);
            if (marketClosed)
            {
                Assert.AreEqual(QuestTarget.Bed, session.CurrentQuest().Target);
                StringAssert.Contains("1月22日 6:00 开门", rig.Ui.QuestTrackerText);
                Assert.AreEqual("回家睡觉", rig.Button("QuestPrimaryAction").GetComponentInChildren<Text>().text);
                Assert.True(rig.Ui.RequiredTravelGuideVisible && session.RequiredTutorialPaused);
                Assert.AreSame(rig.Button("ShortcutGo_4").gameObject, EventSystem.current.currentSelectedGameObject);
                Assert.False(session.BeginCityTravel("clothing_wholesale"));
                Assert.IsNull(session.CityIntent);
                rig.Button("ShortcutGo_4").onClick.Invoke();
                Assert.AreEqual(session.Home.Id, session.CityIntent?.TargetPlaceId);
                Assert.False(session.RequiredTutorialPaused);
                rig.Ui.DebugRefreshQuests();
                Assert.AreEqual("回家睡觉", rig.Button("QuestPrimaryAction").GetComponentInChildren<Text>().text);

                session.StopTrip();
                session.CancelCityTravel();
                GameSessionTests.Teleport(session, session.Home.Id);
                session.Clock.Restore(new GameDate(21), 6 * 60);
                rig.Ui.DebugRefreshQuests();
                rig.Call("UpdateFirstUseGuide");
                Assert.AreEqual(QuestTarget.Market, session.CurrentQuest().Target);
                Assert.True(rig.Ui.RequiredTravelGuideVisible && session.RequiredTutorialPaused);
                Assert.AreSame(rig.Button("ShortcutGo_1").gameObject, EventSystem.current.currentSelectedGameObject);
                return;
            }
            Assert.AreEqual("clothing_wholesale", session.CurrentQuest().GuideDestination.Id);
            Assert.True(rig.Button("QuestPrimaryAction").IsInteractable());
            Assert.AreEqual(matchingShortcut, rig.Ui.RequiredTravelGuideVisible);
            Assert.AreEqual(matchingShortcut, session.RequiredTutorialPaused);
            if (matchingShortcut)
            {
                Assert.AreSame(rig.Button("ShortcutGo_1").gameObject, EventSystem.current.currentSelectedGameObject);
                rig.Button("QuestPrimaryAction").onClick.Invoke();
                Assert.IsNull(session.CityIntent, "强制教学只接受底栏批发入口");
            }
            var travelCaption = rig.Button("QuestPrimaryAction").GetComponentInChildren<Text>().text;
            rig.Button(matchingShortcut ? "ShortcutGo_1" : "QuestPrimaryAction").onClick.Invoke();
            Assert.AreEqual("clothing_wholesale", session.CityIntent?.TargetPlaceId);
            Assert.False(session.RequiredTutorialPaused);

            var route = session.CityIntent;
            var trip = session.Trip;
            rig.Ui.DebugRefreshQuests();
            var actionWhileTraveling = rig.Button("QuestPrimaryAction");
            Assert.AreEqual(travelCaption, actionWhileTraveling.GetComponentInChildren<Text>().text);
            session.Time.SetPaused(true);
            actionWhileTraveling.onClick.Invoke();
            Assert.AreSame(route, session.CityIntent);
            Assert.AreSame(trip, session.Trip);
            Assert.False(session.Time.IsUserPaused);
        }

        [Test]
        public void FarmMarketOpensWholesaleAndAcceptsExactBagCounts()
        {
            using var r = new Rig(HomeTests.Make(5000000, 600));
            GameSessionTests.Teleport(r.S, "farm");
            r.Ui.OnEnteredPlace(r.S.CurrentPlace);
            const string key = "wholesale:produce:rice";
            var field = r.Components<InputField>().Single(f => f.name == "QuantityValue_" + key);
            Assert.That(field.contentType, Is.EqualTo(InputField.ContentType.IntegerNumber));
            var captions = r.Components<Text>().Select(text => text.text).ToArray();
            Assert.That(captions.Any(text => text.Contains("批发采购")), Is.True);
            Assert.That(captions.Any(text => text.Contains("切回零售")), Is.False);
            var cash = r.S.Ledger.Balance;

            field.onEndEdit.Invoke("5");
            Assert.That(r.S.CartAmount(key), Is.EqualTo(5));
            Assert.That(r.S.CartGoods, Is.EqualTo(Money.FromCents(975)));
            r.Button("QuantityPlus_" + key).onClick.Invoke();
            Assert.That(r.S.CartAmount(key), Is.EqualTo(6));
            r.Button("QuantityMinus_" + key).onClick.Invoke();
            Assert.That(r.S.CartAmount(key), Is.EqualTo(5));
            Assert.That(r.S.Ledger.Balance, Is.EqualTo(cash));

            var windows = (System.Collections.Generic.List<Window>)typeof(GameUi)
                .GetField("_windows", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(r.Ui);
            var apply = typeof(Window).GetMethod("ApplyPendingRebuild", BindingFlags.Instance | BindingFlags.NonPublic);
            apply.Invoke(windows.Last(), null);
            Assert.AreSame(field, r.Components<InputField>().Single(f => f.name == "QuantityValue_" + key),
                "更新购物车时保留左侧商品输入框");
            Assert.That(r.Text, Does.Contain("货款 ¥9.75"));
            r.Button("QuantityMax_" + key).onClick.Invoke();
            Assert.AreEqual(r.S.CitySupplierRemaining("farm", "produce:rice"), r.S.CartAmount(key));
            field.onEndEdit.Invoke("5");

            string[] FishFields() => r.Components<InputField>()
                .Select(input => input.name).Where(name => name.StartsWith("QuantityValue_wholesale:produce:fish_"))
                .ToArray();
            var availableFish = FishFields();
            Assert.AreEqual(5, availableFish.Length);
            r.Button("ShopTab_鱼类").onClick.Invoke();
            CollectionAssert.AreEquivalent(availableFish, r.Components<InputField>().Select(input => input.name));
            Assert.AreEqual(5, r.S.CartAmount(key), "切换鱼类页签时保留已选的大米");
            r.Button("ShopTab_米与生鲜").onClick.Invoke();
            Assert.IsEmpty(FishFields());
            Assert.AreEqual("5", r.Components<InputField>().Single(input => input.name == "QuantityValue_" + key).text);

            r.Button("ShopTab_饮料").onClick.Invoke();
            string sodaKey = "wholesale:" + Gifts.Soda;
            var drinks = r.Components<InputField>();
            CollectionAssert.AreEquivalent(new[] { "QuantityValue_" + sodaKey, "QuantityValue_wholesale:" + Gifts.Beer },
                drinks.Select(input => input.name));
            drinks.Single(input => input.name == "QuantityValue_" + sodaKey).onEndEdit.Invoke("10");
            Assert.AreEqual(10, r.S.CartAmount(sodaKey));
            Assert.AreEqual(5, r.S.CartAmount(key));
            Assert.That(r.Text, Does.Contain("/瓶").And.Not.Contain("/箱"));
            r.Button("ShopTab_米与生鲜").onClick.Invoke();

            r.S.Clock.Restore(r.S.Clock.Today, 23 * 60);
            r.Ui.RebuildWindows();
            field = r.Components<InputField>().Single(f => f.name == "QuantityValue_" + key);
            field.onEndEdit.Invoke("12");
            Assert.That(r.S.CartAmount(key), Is.EqualTo(5));
            Assert.NotNull(r.S.CheckoutBlocker(false));
        }

        [Test]
        public void OnlineOrdersUseTypedQuantitiesForPartsAndParcels()
        {
            using var r = new Rig();
            r.S.SetSmartphone(true);
            r.S.InstallApp(PhoneApps.Shop);
            r.Ui.OpenWholesaleApp();
            var delivery = r.Components<Dropdown>().Single(dropdown => dropdown.name == "OnlineDeliveryDestination");
            Assert.AreEqual(Ui.ButtonHot, delivery.targetGraphic.color);
            r.Components<InputField>().Single(f => f.name == "QuantityValue_wholesale_cpu0").onEndEdit.Invoke("8");
            Assert.That(r.S.Online.Pending, Is.Empty);
            r.Ui.RebuildWindows();
            r.Button("OnlineOrder").onClick.Invoke();
            Assert.That(r.S.Online.Pending.Single().Lines.Single().Count, Is.EqualTo(8));

            r.ClickCaption("大米");
            var parcel = r.Components<InputField>().Single(f => f.name == "QuantityValue_parcel_rice");
            parcel.onEndEdit.Invoke("2");
            r.Ui.RebuildWindows();
            // Clicking the existing order button after editing must use the new amount.
            r.Components<InputField>().Single(f => f.name == "QuantityValue_parcel_rice").onEndEdit.Invoke("3");
            r.Button("OnlineOrder").onClick.Invoke();
            Assert.That(r.S.Parcels.Single().Count, Is.EqualTo(3));
        }

        [Test]
        public void EmployeePurchaseAcceptsTypedCountAndKeepsMaximumMode()
        {
            using var r = new Rig();
            var buyer = new Employee { Name = "进货员", DailyWageYuan = 150 };
            r.S.MainShop.Buyer = buyer;
            r.Ui.OpenEmployeePurchase(buyer.Id);
            if (r.Components<Button>().Any(b => b.name == "BuyerUseShelf") && !r.Components<InputField>().Any(f => f.name.StartsWith("QuantityValue_")))
                r.Button("BuyerUseShelf").onClick.Invoke();
            var field = r.Components<InputField>().First(f => f.name.StartsWith("QuantityValue_"));
            string key = field.name.Substring("QuantityValue_".Length);
            var offer = r.S.EmployeePurchaseCatalog().Single(item => item.Key == key);
            int count = r.S.PurchaseMinimum(offer) + 1;
            field.onEndEdit.Invoke(count.ToString());
            Assert.That(field.text, Is.EqualTo(count.ToString()));
            Assert.That(buyer.PurchasePlan.Items, Is.Empty);
            r.Button("PurchaseFrequency_Wednesday").onClick.Invoke();
            Assert.That(buyer.PurchasePlan.Schedule, Is.EqualTo(PurchaseFrequency.Daily));
            StringAssert.Contains("待保存频率 · 每周三", r.Components<Text>().Single(t => t.name == "BuyerStatus").text);
            r.Button("PurchaseDone").onClick.Invoke();
            Assert.That(buyer.PurchasePlan.Items.Single().Count, Is.EqualTo(count));
            Assert.That(buyer.PurchasePlan.Items.Single().BuyMaximum, Is.False);
            Assert.That(buyer.PurchasePlan.Schedule, Is.EqualTo(PurchaseFrequency.Wednesday));

            r.Ui.OpenEmployeePurchase(buyer.Id);
            r.Button("PurchaseMaximum_" + key).onClick.Invoke();
            r.Button("PurchaseDone").onClick.Invoke();
            Assert.That(buyer.PurchasePlan.Items.Single().BuyMaximum, Is.True);
        }

        [Test]
        public void HouseMoveShowsFullCostAndDoesNotChargeBeforeConfirmation()
        {
            using (var r = new Rig())
            {
                GameSessionTests.Teleport(r.S, "agency"); r.Call("OpenCityResidence");
                Money before = r.S.Ledger.Balance; r.ClickCaption("改善住宅…");
                Assert.AreEqual(before, r.S.Ledger.Balance); Assert.AreEqual(0, r.S.HomeTier);
                StringAssert.Contains("搬家费 ¥500", r.Text);
                r.ClickCaption("确认搬家"); Assert.AreEqual(1, r.S.HomeTier);
                Assert.AreEqual(r.S.HomeTierRentQuote(1) + Money.FromYuan(500), before - r.S.Ledger.Balance);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void InsuranceTermsExpandInTheSameOfferAndPurchaseOnlyChargesOnce(bool renew)
        {
            using var r = new Rig();
            if (renew)
            {
                Assert.That(r.S.BuyHospitalPolicy(), Is.True);
                var nearExpiry = new GameTimestamp(r.S.HospitalPolicyUntil - 10 * 1440);
                r.S.Clock.Restore(nearExpiry.Date, nearExpiry.MinuteOfDay);
            }
            long oldExpiry = r.S.HospitalPolicyUntil;
            long now = r.S.Clock.Now.TotalMinutes;
            Money cash = r.S.Ledger.Balance;
            int premiums = r.S.Ledger.Entries.Count(entry => entry.Category == "住院保险");
            r.S.RaiseEvent("money_insurance_agent");
            var offer = r.S.PendingEvent;
            Assert.That(offer, Is.Not.Null);
            int terms = offer.Choices.FindIndex(choice => choice.Text == "查看条款");
            Assert.That(terms, Is.GreaterThanOrEqualTo(0));
            Assert.That(r.S.ResolveEvent(terms), Is.False, "查看条款不能结算事件");
            r.Ui.ShowEvent(offer);
            string windowName = "Window_" + offer.Title;
            var window = r.Components<Transform>().Single(t => t.name == windowName);

            string purchase = renew ? "续保一年 · ¥3,000" : "投保一年 · ¥3,000";
            for (int i = 0; i < 2; i++)
            {
                r.ClickCaption("查看条款");
                var termsPanel = r.Components<Transform>().Single(t => t.name == "EventInlineDetails");
                Assert.That(termsPanel.IsChildOf(window), Is.True);
                StringAssert.Contains("报销80%", termsPanel.GetComponentInChildren<Text>().text);
                StringAssert.Contains(purchase, r.Text);
                StringAssert.Contains("暂不购买", r.Text);
                Assert.That(r.S.PendingEvent, Is.SameAs(offer));
                Assert.That(r.S.Ledger.Balance, Is.EqualTo(cash));
                Assert.That(r.S.HospitalPolicyUntil, Is.EqualTo(oldExpiry));
                Assert.That(r.S.Time.IsHeld, Is.True);
                r.ClickCaption("收起详情");
                Assert.That(r.Components<Transform>().Any(t => t.name == "EventInlineDetails"), Is.False);
                StringAssert.Contains(purchase, r.Text);
                StringAssert.Contains("暂不购买", r.Text);
                Assert.That(r.S.PendingEvent, Is.SameAs(offer));
            }

            r.ClickCaption(purchase);
            Assert.That(r.S.PendingEvent, Is.Null);
            Assert.That(r.S.Ledger.Balance, Is.EqualTo(cash - Money.FromYuan(3000)));
            Assert.That(r.S.Ledger.Entries.Count(entry => entry.Category == "住院保险"), Is.EqualTo(premiums + 1));
            Assert.That(r.S.HospitalPolicyUntil, Is.EqualTo(Math.Max(now, oldExpiry) + GameDate.DaysPerYear * 1440L));
            Assert.That(r.Ui.AnyModalOpen, Is.False);
        }

        [Test]
        public void RenovationDefersDailyEventsAndPresentsQueuedWindowsOnceAfterExit()
        {
            using var rig = new Rig();
            var placing = typeof(GameController).GetProperty(nameof(GameController.Placing));
            placing.SetValue(rig.Controller, true);
            rig.S.BeginLayoutHistory(true);
            rig.S.Time.Hold();
            rig.S.Clock.Restore(new GameDate(15), GameSession.EventMinutes.Last() - 1);
            rig.S.EventsEnabled = true;
            rig.S.AdvanceClock(1);
            Assert.Null(rig.S.PendingEvent);
            Assert.AreEqual(15, rig.S.CreateSave().deferredRandomEventDay);

            rig.Ui.Popup("到货通知", "货已送到后仓。");
            rig.S.EventRaised += rig.Ui.ShowEvent;
            rig.S.RaiseEvent("wallet");
            Assert.AreEqual("wallet", rig.S.PendingEvent?.Id);
            rig.Call("ShowDeferredPlacementAnnouncement");
            Assert.False(rig.Ui.AnyModalOpen);

            placing.SetValue(rig.Controller, false);
            rig.S.EndLayoutHistory();
            rig.S.Time.Release();
            rig.Call("ShowDeferredPlacementAnnouncement");
            Assert.True(rig.Ui.AnyModalOpen);
            StringAssert.DoesNotContain("货已送到后仓。", rig.Text);
            rig.ClickCaption("留下现金");
            Assert.Null(rig.S.PendingEvent);
            rig.Call("ShowDeferredPlacementAnnouncement");
            StringAssert.Contains("货已送到后仓。", rig.Text);
            rig.Ui.CloseAllWindows();
            rig.Call("ShowDeferredPlacementAnnouncement");
            Assert.False(rig.Ui.AnyModalOpen);
        }

        [Test]
        public void WalletStationKeepsTimeRunningAndEnablesHandoffAfterWaiting()
        {
            using var r = new Rig();
            r.S.EventRaised += r.Ui.ShowEvent;
            r.S.CityPlaceEntered += r.Ui.OnEnteredPlace;
            r.S.RaiseEvent("wallet");
            r.ClickCaption("送到地铁站服务台");
            var station = r.S.WalletReturnStation;
            Assert.That(r.Ui.AnyModalOpen, Is.False);
            Assert.That(r.S.Trip?.TargetNode, Is.EqualTo(station.NodeId));
            Assert.That(r.S.CurrentPlace, Is.Not.EqualTo(station));
            for (int frame = 0; frame < 2000 && r.S.CurrentPlace != station; frame++) r.S.Tick(.05);
            Assert.That(r.S.CurrentPlace, Is.EqualTo(station));
            Assert.That(r.S.WalletWaitLeft, Is.EqualTo(30));
            r.S.Time.SetPaused(true);
            r.Ui.RebuildWindows();
            Assert.That(r.S.Time.IsHeld, Is.False);
            Assert.That(r.Button("WalletReturnDesk").interactable, Is.False);
            r.S.Time.SecondsPerMinuteAt1x = .5;
            r.Button("WalletResumeWait").onClick.Invoke();
            Assert.That(r.S.Time.IsRunning, Is.True);
            for (int i = 0; i < 30; i++) r.S.Tick(.25);
            r.Ui.RebuildWindows();
            var handoff = r.Button("WalletReturnDesk");
            Assert.That(handoff.interactable, Is.True);
            handoff.onClick.Invoke();
            Assert.That(r.S.WalletReturnStation, Is.Null);
            Assert.That(r.S.Time.IsHeld, Is.True);
            using var loaded = GameSession.Load(r.S.City, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(r.S.CreateSave())));
            Assert.AreEqual(station.Id, loaded.WalletReturns.Single().StationId);
            r.Ui.CloseAllWindows();
            r.Ui.QuestPopups = false;
            r.Ui.OpenQuests();
            Assert.False(r.Components<Button>().Any(button => button.name == "QuestJournal_event:wallet"));
            r.Button("QuestJournalHistory").onClick.Invoke();
            var wallet = r.Components<Button>().Single(button => button.name.StartsWith("QuestJournal_event:wallet:"));
            wallet.onClick.Invoke();
            StringAssert.Contains("钱包已交到服务台", r.Text);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void WalletTravelCanResumeFromEitherScheduleView(bool smartphone)
        {
            using var r = new Rig();
            r.S.SetSmartphone(smartphone);
            r.S.RaiseEvent("wallet");
            Assert.That(r.S.ResolveEvent(0), Is.True);
            var station = r.S.WalletReturnStation;
            r.S.StopTrip();
            Assert.That(r.S.CityIntent, Is.Null);
            r.Ui.OpenSchedulePanel();
            r.ClickCaption("前往地铁站");
            Assert.That(r.S.CityIntent?.TargetPlaceId, Is.EqualTo(station.Id));
            Assert.That(r.S.Trip?.TargetNode, Is.EqualTo(station.NodeId));
            Assert.That(r.S.CurrentPlace, Is.Not.EqualTo(station));
            Assert.That(r.S.WalletWaitLeft, Is.EqualTo(30));
            r.Ui.CloseAllWindows();
            r.Ui.QuestPopups = false;
            r.Ui.DebugRefreshQuests();
            StringAssert.Contains("归还钱包", r.Ui.QuestTrackerText);
            r.Ui.OpenQuests();
            Assert.NotNull(r.Button("QuestJournal_event:wallet"));
            var original = r.S.CurrentQuest();
            Assert.NotNull(original);
            r.Button("QuestJournal_" + original.Id).onClick.Invoke();
            r.Button("QuestJournalTrack").onClick.Invoke();
            StringAssert.Contains(original.Title, r.Ui.QuestTrackerText);
            r.Button("QuestJournal_event:wallet").onClick.Invoke();
            r.Button("QuestJournalTrack").onClick.Invoke();
            StringAssert.Contains("归还钱包", r.Ui.QuestTrackerText);
        }

        [Test]
        public void UnsavedPriceFromOneBranchCannotLeakIntoAnotherBranch()
        {
            using (var r = new Rig())
            {
                r.Ui.OpenDock(); r.Ui.DebugSelectTab(2);
                r.Components<Slider>().Single(s => s.name == "GlobalMarkupSlider").value = 2.5f;
                r.RentSecond(); r.Ui.OpenDock(); r.Ui.DebugSelectTab(2);
                Assert.AreEqual(r.S.PlayerShop.Markup, r.Components<Slider>().Single(s => s.name == "GlobalMarkupSlider").value, 1e-5);
                Assert.False(r.Button("Save_GlobalMarkupSlider").interactable);
            }
        }
    }
}
