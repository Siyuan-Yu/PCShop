// Copy into Assets/Editor in the isolated QA project before running.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Core.Trade;
using PCShopSell.Core.World;
using PCShopSell.Game;
using PCShopSell.Game.Runtime;
using PCShopSell.Game.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class LocalizationRuntimeCapture
{
    public static void Run()
    {
        string output = Environment.GetEnvironmentVariable("PCSHOP_QA_RESULTS");
        if (string.IsNullOrWhiteSpace(output))
            throw new InvalidOperationException("Set PCSHOP_QA_RESULTS to the report directory.");

        Directory.CreateDirectory(output);
        const string key = MenuLocalization.PreferenceKey;
        bool hadPreference = PlayerPrefs.HasKey(key);
        string previous = PlayerPrefs.GetString(key);
        int errors = 0;
        try
        {
            var map = Resources.Load<TextAsset>("Data/city_layout");
            var city = CityLayout.FromData(JsonUtility.FromJson<CityLayoutData>(map.text));
            var method = typeof(MenuLocalization).Assembly.GetType("PCShopSell.Game.Runtime.GameText", true)
                .GetMethod("Render", BindingFlags.Static | BindingFlags.NonPublic);
            var render = (Func<string, FormattableString, string>)Delegate.CreateDelegate(
                typeof(Func<string, FormattableString, string>), method);
            using var report = new StreamWriter(Path.Combine(output, "events.tsv"));
            report.WriteLine("language\tslot\tevent\tfield\tcopy");
            foreach (GameLanguage language in Enum.GetValues(typeof(GameLanguage)))
            {
                MenuLocalization.Current = language;
                for (int slot = 1; slot <= GameSession.DebugLastEventNumber; slot++)
                {
                    var definition = GameSession.DebugNumberedEvent(slot);
                    if (definition == null) continue;
                    void Write(string field, string value)
                    {
                        if (string.IsNullOrEmpty(value)) return;
                        report.WriteLine($"{language}\t{slot}\t{definition.Id}\t{field}\t{Escape(value)}");
                    }
                    try { CaptureEvent(city, slot, render, Write); }
                    catch (Exception error)
                    {
                        errors++;
                        Write("error", error.ToString());
                    }
                }
                report.Flush();
            }
            errors += CaptureUi(output);
            File.WriteAllText(Path.Combine(output, "result.txt"), $"Localization capture finished. Fixture exceptions: {errors}.");
        }
        catch (Exception error)
        {
            errors++;
            Debug.LogException(error);
        }
        finally
        {
            if (hadPreference) PlayerPrefs.SetString(key, previous);
            else PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }
        EditorApplication.Exit(errors == 0 ? 0 : 1);
    }

    private static void CaptureEvent(CityLayout city, int slot, Func<string, FormattableString, string> render,
        Action<string, string> write)
    {
        using var source = Fixture();
        Listen(source, write, render, "trigger");
        bool triggered = source.DebugRaiseNumberedEvent(slot);
        var pending = source.PendingEvent;
        using var advanced = pending == null && !triggered ? Fixture(advanced: true) : null;
        if (advanced != null)
        {
            Listen(advanced, write, render, "trigger");
            triggered = advanced.DebugRaiseNumberedEvent(slot);
            pending = advanced.PendingEvent;
        }
        if (pending == null)
        {
            write("coverage", triggered ? "triggered-without-choice-window" : "unavailable-in-preset");
            return;
        }

        var state = advanced ?? source;
        if (advanced != null) write("fixture", "advanced-progress");
        write("title", render(pending.Title, pending.TitleTemplate));
        write("body", render(pending.Body, pending.BodyTemplate));
        if (pending.Cg != null) write("caption", render(pending.Cg.Caption, pending.Cg.CaptionTemplate));
        for (int index = 0; index < pending.Choices.Count; index++)
        {
            var choice = pending.Choices[index];
            string action = $"choice-{index + 1}";
            write(action, render(choice.Text, choice.TextTemplate));
            if (choice.Details != null) write(action + "/details", render(choice.Details, choice.DetailsTemplate));
            if (!state.IsChoiceEnabled(choice))
            {
                write(action + "/blocked", render(choice.DisabledReason, choice.DisabledReasonTemplate));
                continue;
            }
            if (choice.Details != null) continue;

            using var branch = Fixture(advanced != null);
            if (!branch.DebugRaiseNumberedEvent(slot) || branch.PendingEvent is not EventDef replay
                || replay.Choices.Count <= index)
            {
                write(action + "/coverage", "unavailable-on-replay");
                continue;
            }
            Listen(branch, write, render, action);
            if (replay.Choices[index].Conversation.HasValue)
            {
                if (branch.ResolveEventConversation(index, out var reply, render)) write(action + "/dialogue", reply.Text);
                else write(action + "/coverage", "unresolved-conversation");
            }
            else if (!branch.ResolveEvent(index, 1, render))
                write(action + "/coverage", "unresolved");
        }

        GameSession Fixture(bool advanced = false)
        {
            var session = GameSession.CreateCityLifePreset(city, "events");
            session.NoticeRenderer = render;
            session.EventRaised += _ => { };
            if (advanced)
            {
                PrepareAdvancedEvent(session, slot);
            }
            return session;
        }
    }

    private static FieldInfo SessionField(string name) => typeof(GameSession)
        .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);

    private static T SessionField<T>(GameSession session, string name) => (T)SessionField(name).GetValue(session);

    private static void PrepareAdvancedEvent(GameSession session, int slot)
    {
        SessionField<DistrictProgress>(session, "_district").UnlockedTier = 3;
        var shop = session.MainShop;
        var day = session.Clock.Today;
        if (slot is 78 or 79 or 86 or 91 or 98)
        {
            if (slot == 98) shop.Lease.SignedDay = day.TotalDays - 30;
            SessionField<List<EventPaidReceipt>>(session, "_eventPaidReceipts").Add(new EventPaidReceipt
            {
                Key = "qa-receipt", ShopId = shop.Place.Id, RetailKind = shop.RetailKind, SignedDay = shop.Lease.SignedDay,
                Day = day.TotalDays, PersonId = Npcs.Zhang, PaidCents = 24000, Product = PartCatalog.Get("ram0").Name, Cash = true
            });
        }
        switch (slot)
        {
            case 28:
                var motor = typeof(GameSession).GetMethod("NewMotor", BindingFlags.Instance | BindingFlags.NonPublic);
                var car = (GarageVehicle)motor.Invoke(session, new object[] { "c_su7" });
                car.Commuter = true;
                car.Condition = 72;
                SessionField<List<GarageVehicle>>(session, "_garage").Add(car);
                break;
            case 81:
                session.PlaceOnlineOrder(Online1788.Shopping.Id, new[] { (PartCatalog.Get("ram0"), 1) }, shop);
                break;
            case 82:
                var rival = session.City.Places.First(p => p.Kind == PlaceKind.Shop && p.Business == "电脑"
                    && session.ShopAt(p) == null && !session.IsVacant(p));
                SessionField<List<CityCompetition>>(session, "_cityCompetitions").Add(new CityCompetition
                {
                    Id = "qa-competitor", Kind = "promotion", ShopId = shop.Place.Id, RetailKind = shop.RetailKind,
                    RivalPlaceId = rival.Id, RivalName = rival.Name, ProductId = "ram0",
                    StartDay = day.TotalDays, EndDay = day.TotalDays + 3
                });
                break;
            case 88:
                shop.Layout.Add(new PlacedFurniture { Id = "shop_plant", X = 3, Z = 2 });
                break;
            case 90:
                session.Clock.Restore(new GameDate(170), 14 * 60);
                break;
            case 91:
                var customer = session.CityPersonState(Npcs.Zhang);
                customer.Task = CityPersonTask.Leisure;
                customer.Route = null;
                break;
            case 93:
                session.Meet("res_rider", 25);
                break;
            case 94:
                SessionField<Dictionary<string, int>>(session, "_inspectionFollowups")[shop.Place.Id] = day.TotalDays + 3;
                break;
            case 100:
                SessionField("_bankDepositCents").SetValue(session, 500000L);
                break;
            case 101:
            case 105:
                bool utilities = slot == 101;
                string property = utilities ? session.Home.Id : shop.Place.Id;
                var bill = new EventBillRecord { Id = "qa-bill", Kind = utilities ? "utilities" : "rent-shop",
                    PropertyId = property, SignedDay = shop.Lease.SignedDay, Day = day.TotalDays, ExpectedCents = 60000 };
                SessionField<List<EventBillRecord>>(session, "_eventBills").Add(bill);
                session.Ledger.ForceDebit(day, utilities ? "水电" : "房租", Money.FromYuan(720), attribution:
                    new LedgerAttribution(utilities ? LedgerBusinessKind.Personal : LedgerBusinessKind.Operating,
                        utilities ? null : shop.Place.Id, property, sourceEventId: bill.Id));
                break;
            case 109:
            case 120:
                session.Backpack.AddFurniture("rug", 2);
                break;
            case 113:
                SessionField("_noiseAt").SetValue(session, session.Clock.Now.TotalMinutes - 10);
                SessionField("_noisePlace").SetValue(session, shop.Place.Id);
                SessionField("_noisePerson").SetValue(session, Npcs.Zhang);
                SessionField("_noiseHandled").SetValue(session, false);
                break;
            case 122:
                var parent = session.CityPersonState("life_librarian");
                parent.LocationPlaceId = GameSession.LifeServicePlace;
                parent.Task = CityPersonTask.Leisure;
                parent.Route = null;
                break;
            case 123:
                long start = session.Clock.Now.TotalMinutes;
                for (long minute = start; minute < start + GameDate.DaysPerMonth * 1440L; minute += 30)
                {
                    if (!session.IsRainingAt(minute)) continue;
                    session.Clock.Restore(new GameDate((int)(minute / 1440)), (int)(minute % 1440));
                    break;
                }
                break;
        }
    }

    private static void Listen(GameSession session, Action<string, string> write,
        Func<string, FormattableString, string> render, string prefix)
    {
        session.Popup += (title, body) =>
        {
            write(prefix + "/result-title", render(title, null));
            write(prefix + "/result", render(body, null));
        };
        session.EventCgPopup += (title, body, frame) =>
        {
            write(prefix + "/result-title", render(title, null));
            write(prefix + "/result", render(body, null));
            if (frame != null) write(prefix + "/result-caption", render(frame.Caption, frame.CaptionTemplate));
        };
        session.Notice += line => write(prefix + "/notice", render(line, null));
        session.EventCgNotice += (line, frame) =>
        {
            write(prefix + "/notice", render(line, null));
            if (frame != null) write(prefix + "/notice-caption", render(frame.Caption, frame.CaptionTemplate));
        };
    }

    private static int CaptureUi(string output)
    {
        string savedDirectory = SaveStore.DirectoryOverride;
        SaveStore.DirectoryOverride = Path.Combine(output, "scratch-saves");
        int errors = 0;
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var game = new GameObject("LocalizationAudit").AddComponent<GameController>();
            game.Bootstrap(false, 11);
            var start = typeof(GameController).GetMethod("StartSession", BindingFlags.Instance | BindingFlags.NonPublic);
            var ui = game.Ui;
            var refreshHud = ui.GetType().GetMethod("RefreshHudLanguage", BindingFlags.Instance | BindingFlags.NonPublic);
            var windows = ui.GetType().GetField("_windows", BindingFlags.Instance | BindingFlags.NonPublic);
            var rebuild = typeof(Window).GetMethod("ApplyPendingRebuild", BindingFlags.Instance | BindingFlags.NonPublic);
            var rebuildPending = typeof(Window).GetField("RebuildPending", BindingFlags.Instance | BindingFlags.NonPublic);
            using var report = new StreamWriter(Path.Combine(output, "ui.tsv"));
            report.WriteLine("language\tscreen\tobject\tcopy");
            void Click(Action open, string control, bool matchPrefix = false)
            {
                open();
                var button = ui.Canvases.Where(canvas => canvas != null && canvas.gameObject.activeInHierarchy)
                    .SelectMany(canvas => canvas.GetComponentsInChildren<Button>())
                    .FirstOrDefault(candidate => candidate.interactable && (matchPrefix
                        ? candidate.name.StartsWith(control, StringComparison.Ordinal) : candidate.name == control));
                if (button == null) throw new InvalidOperationException("Could not open control " + control);
                button.onClick.Invoke();
                foreach (var window in ((IEnumerable<Window>)windows.GetValue(ui)).ToArray())
                    if (!window.Closed && (bool)rebuildPending.GetValue(window)) rebuild.Invoke(window, null);
            }
            var pages = new (string name, Action show)[]
            {
                ("map", ui.OpenLakeMap),
                ("district", ui.OpenDistrictStory),
                ("goals", ui.OpenGoalsPanel),
                ("schedule", ui.OpenSchedulePanel),
                ("phone", ui.OpenPhone),
                ("contacts", ui.OpenContactsPanel),
                ("profile", () => ui.OpenCityPersonProfile("life_singer")),
                ("relations", ui.OpenRelationsPanel),
                ("backpack", ui.OpenBackpackPanel),
                ("market", ui.OpenCityRetailPanel),
                ("online", ui.OpenOnlinePanel),
                ("property", ui.OpenCityProperties),
                ("store-management", ui.OpenStoreManagement),
                ("staff-management", ui.OpenEmployeesPanel),
                ("procurement", () => ui.OpenCityProcurementFor(game.Session.MainShop)),
                ("supplier-agreements", ui.OpenProcurementAgreement),
                ("finance", ui.OpenCityFinanceOverview),
                ("brands", ui.OpenBrandBusiness),
                ("store-tasks", ui.OpenShopEventTasks),
                ("community-life", ui.OpenLifeEventPanel),
                ("phone-app-store", ui.OpenPhoneStore),
                ("phone-invitations", () => Click(ui.OpenPhone, "PhoneApp_settings")),
                ("pay-adjustment", () => Click(ui.OpenEmployeesPanel, "EmployeePay_", matchPrefix: true)),
                ("shift-adjustment", () => Click(ui.OpenEmployeesPanel, "EmployeeShift_", matchPrefix: true)),
                ("paid-leave", () => Click(ui.OpenEmployeesPanel, "EmployeeLeave_", matchPrefix: true)),
                ("procurement-budget", () => Click(ui.OpenStoreManagement, "ProcurementBudget")),
                ("property-details", () => Click(ui.OpenCityProperties, "AssetPropertyRow_", matchPrefix: true)),
                ("residential-properties", () => Click(ui.OpenCityProperties, "AssetPage_1")),
                ("garage-assets", () => Click(ui.OpenCityProperties, "AssetPage_2")),
                ("business-cash-flow", () => Click(ui.OpenCityFinanceOverview, "AssetStore_", matchPrefix: true)),
                ("company-management", () => Click(ui.OpenStoreManagement, "ManagementCompanies"))
            };
            IEnumerable<Text> VisibleCopy() => ui.Canvases.Where(canvas => canvas != null && canvas.gameObject.activeInHierarchy)
                .SelectMany(canvas => canvas.GetComponentsInChildren<Text>())
                .Where(label => label.enabled && label.gameObject.activeInHierarchy && !string.IsNullOrWhiteSpace(label.text));
            void Load(GameSession session)
            {
                start.Invoke(game, new object[] { session, 0, null });
                session.Time.SetPaused(true);
                ui.QuestPopups = false;
                ui.CloseAllWindows();
                refreshHud.Invoke(ui, null);
                Canvas.ForceUpdateCanvases();
            }
            void OpenCompany() => Click(ui.OpenStoreManagement, "ManagementCompanies");
            foreach (GameLanguage language in Enum.GetValues(typeof(GameLanguage)))
            {
                MenuLocalization.Current = language;
                Ui.InvalidateFont();
                Load(GameSession.CreateCityLifePreset(game.City, "staff"));
                foreach (var label in VisibleCopy()) Write("hud", label);
                foreach (var page in pages) Capture(page.name, page.show);

                var business = GameSession.CreateCityLifePreset(game.City, "brand_ready_two");
                if (!business.FoundBrand("computer", "Qingwan PC", "value"))
                    throw new InvalidOperationException("Could not open the company fixture: " + business.BrandFoundBlocker("computer"));
                Load(business);
                Capture("company-overview", () => Click(OpenCompany, "CompanyPage_0"));
                Capture("company-statistics", () => Click(OpenCompany, "CompanyPage_3"));
                Capture("company-departments", () => Click(OpenCompany, "CompanyPage_1"));
                Capture("company-staff", () => Click(OpenCompany, "CompanyPage_2"));
                Capture("brands-unlocked", ui.OpenBrandBusiness);
                Capture("brand-exhibitions", () => Click(ui.OpenBrandBusiness, "BrandPage_1"));
                Capture("brand-tenders", () => Click(ui.OpenBrandBusiness, "BrandPage_2"));
                Load(GameSession.CreateCityLifePreset(game.City, "kol_live"));
                Capture("brand-ambassadors", () => Click(ui.OpenBrandBusiness, "BrandPage_3"));
                Load(GameSession.CreateCityLifePreset(game.City, "assets"));
                Capture("owned-garage-assets", () => Click(ui.OpenCityProperties, "AssetPage_2"));
                report.Flush();

                void Capture(string name, Action show)
                {
                    try
                    {
                        ui.CloseAllWindows();
                        var before = new HashSet<Text>(VisibleCopy());
                        show();
                        Canvas.ForceUpdateCanvases();
                        var labels = VisibleCopy().Where(label => !before.Contains(label)).ToArray();
                        if (labels.Length == 0) report.WriteLine($"{language}\t{name}\tcoverage\tno-new-visible-text");
                        foreach (var label in labels) Write(name, label);
                    }
                    catch (Exception error)
                    {
                        errors++;
                        report.WriteLine($"{language}\t{name}\terror\t{Escape(error.ToString())}");
                    }
                }

                void Write(string screen, Text label) =>
                    report.WriteLine($"{language}\t{screen}\t{Escape(Hierarchy(label.transform))}\t{Escape(label.text)}");
            }
            UnityEngine.Object.DestroyImmediate(game.gameObject);
        }
        finally
        {
            SaveStore.DirectoryOverride = savedDirectory;
        }
        return errors;
    }

    private static string Hierarchy(Transform node)
    {
        string path = node.name;
        for (node = node.parent; node != null; node = node.parent) path = node.name + "/" + path;
        return path;
    }

    private static string Escape(string value) => value.Replace("\\", "\\\\").Replace("\r", "\\r")
        .Replace("\n", "\\n").Replace("\t", "\\t");
}
