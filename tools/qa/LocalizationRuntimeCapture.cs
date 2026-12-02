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
using PCShopSell.Core.Shop;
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
    private static readonly HashSet<string> ScreenshotPages = new HashSet<string>
    {
        "map", "retail-counter", "enterprise-application", "company-board", "ledger", "home-wardrobe", "racing-registration",
        "agency-residential", "restaurant-counter", "league-racing-overview", "partner-date-radio", "partner-date-lamp",
        "activity-chef-choices-0", "venue-claw-game", "racing-driving-controls"
    };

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
            errors += CaptureStories(city,output,render);
            errors += CaptureDateChapters(city, output, render);
            errors += CaptureConversations(city, output, render);
            errors += CaptureUi(output,render);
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
            CaptureCustomerSettlement(branch, slot, index, render, (field, value) => write(action + "/" + field, value));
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

    private static void CaptureCustomerSettlement(GameSession session, int slot, int index,
        Func<string, FormattableString, string> render, Action<string, string> write)
    {
        if (slot != 86 && (slot != 79 || index == 0)) return;
        session.AdvanceClock(slot == 79 && index == 1 ? 61 : slot == 79 ? 2881 : 1441);
        for (var feedback = session.TakeCustomerFeedback(); feedback != null; feedback = session.TakeCustomerFeedback())
        {
            write("follow-up-title",render(feedback.Title,null));
            if (feedback.ComplaintTaskId == null)
            {
                write("follow-up",session.CustomerFeedbackCopy(feedback,render));
                continue;
            }
            var task = session.PendingComplaint(feedback.ComplaintTaskId);
            if (task == null) continue;
            write("follow-up",session.ComplaintFeedbackCopy(task,render));
            foreach (var option in session.ComplaintChoices(task.Id))
                write("follow-up-choice",render(option.Text,option.TextTemplate));
            if (index == 0 && !task.ComplaintInvestigated)
            {
                write("follow-up-investigation",render(session.ResolveComplaint(task.Id,"investigate"),null));
                session.AdvanceClock(181);
            }
            else if (index == 3)
                write("follow-up-result",render(session.ResolveComplaint(task.Id,"reply"),null));
        }
    }

    private static FieldInfo SessionField(string name) => typeof(GameSession)
        .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);

    private static T SessionField<T>(GameSession session, string name) => (T)SessionField(name).GetValue(session);

    private static int CaptureStories(CityLayout city, string output, Func<string, FormattableString, string> render)
    {
        int errors = 0;
        using var report = new StreamWriter(Path.Combine(output,"stories.tsv"));
        report.WriteLine("language\tperson\tfield\tcopy");
        var stories = CityLifeCatalog.People.Select(person => person.Id).Where(GameSession.HasRelationshipStory).ToArray();
        foreach (GameLanguage language in Enum.GetValues(typeof(GameLanguage)))
        foreach (string personId in stories)
        {
            MenuLocalization.Current = language;
            void Write(string field, string copy)
            {
                if (string.IsNullOrWhiteSpace(copy)) throw new InvalidOperationException("No text for " + field);
                report.WriteLine($"{language}\t{personId}\t{field}\t{Escape(copy)}");
            }
            for (int option = 0; option < 2; option++)
            for (int outcome = 0; outcome < 2; outcome++)
            {
                try
                {
                    using var session = GameSession.CreateCityLifePreset(city,"events");
                    SessionField<DistrictProgress>(session,"_district").UnlockedTier = 3;
                    session.NoticeRenderer = render;
                    var npc = session.CityPersonState(personId);
                    npc.LocationPlaceId = session.CurrentPlace.Id;
                    npc.Route = null;
                    session.Meet(personId,40);
                    string intro = session.CasualConversation(personId);
                    if (option == 0 && outcome == 0)
                    {
                        Write("title",render(GameSession.RelationshipStoryTitle(personId),null));
                        Write("intro",render(intro,null));
                    }
                    var progress = SessionField<Dictionary<string, RelationshipStoryProgress>>(session,"_relationshipStories")[personId];
                    int day = session.Clock.Today.TotalDays;
                    session.Clock.Restore(new GameDate(day + 1),11 * 60);
                    var invitation = session.PrepareRelationshipStoryInvitation(personId,false,render);
                    if (invitation.start < 0) throw new InvalidOperationException(invitation.text);
                    if (option == 0 && outcome == 0) Write("invitation",invitation.text);
                    string confirmation = session.AcceptRelationshipStoryInvitation(personId,invitation.start,false,render);
                    if (option == 0 && outcome == 0) Write("appointment",render(confirmation,null));
                    var activity = SessionField<List<CityActivity>>(session,"_cityActivities").First(a => a.Id == progress.AppointmentId);
                    // Seed both sides at the venue to reach the two dialogue paths without waiting through each itinerary.
                    activity.VenueId = session.CurrentPlace.Id;
                    activity.State = CityActivityPhase.Running;
                    activity.Participants[0].Phase = CityParticipantPhase.Participating;
                    if (option == 0 && outcome == 0) Write("outing",render(session.RelationshipStoryOutingDialogue(activity,personId),null));
                    if (outcome == 0) Write($"option-{option + 1}",render(session.RelationshipStoryOutingOptions(personId)[option],null));
                    string reply = session.ReplyInRelationshipOuting(activity,personId,option);
                    if (outcome == 0) Write($"reply-{option + 1}",render(reply,null));
                    activity.State = CityActivityPhase.Completed;
                    progress.OutingCompleted = true;
                    progress.OutingCompletedDay = day + 1;
                    session.Clock.Restore(new GameDate(day + 2),11 * 60);
                    if (outcome == 0) Write($"decision-{option + 1}",render(session.RelationshipStoryDecisionLine(personId),null));
                    Write($"outcome-{option + 1}-{outcome + 1}",render(session.ResolveRelationshipStory(personId,outcome == 1),null));
                    session.Clock.Restore(new GameDate(day + 3),11 * 60);
                    Write($"follow-up-{option + 1}-{outcome + 1}",render(session.CasualConversation(personId),null));
                }
                catch (Exception error)
                {
                    errors++;
                    Write("error",error.ToString());
                }
            }
        }
        return errors;
    }

    private static int CaptureDateChapters(CityLayout city, string output, Func<string, FormattableString, string> render)
    {
        const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        var commit = typeof(GameSession).GetMethod("CompletePartnerDate", hidden);
        int errors = 0;
        using var report = new StreamWriter(Path.Combine(output, "dates.tsv"));
        report.WriteLine("language\tchapter\tfield\tcopy");
        foreach (GameLanguage language in Enum.GetValues(typeof(GameLanguage)))
        foreach (var person in CityLifeCatalog.People.Where(p => GameSession.IsRomanceCandidate(p.Id)))
        {
            MenuLocalization.Current = language;
            for (int choice = 0; choice < 2; choice++)
            {
                int chapter = 0;
                void Write(string field, string copy) =>
                    report.WriteLine($"{language}\t{person.Id}/{chapter + 1}\t{field}\t{Escape(copy)}");
                try
                {
                    using var session = GameSession.CreateCityLifePreset(city, "events");
                    SessionField<DistrictProgress>(session, "_district").UnlockedTier = 3;
                    typeof(GameSession).GetProperty(nameof(GameSession.RomanceId)).SetValue(session, person.Id);
                    session.Flags.Add("relationship-cg:" + person.Id);
                    session.Flags.Add("personal-moment:" + person.Id + ":date:0");
                    var definition = CityLifeCatalog.Activities.First(a => GameSession.LikesPersonalActivity(person.Id, a.Id));
                    var state = session.CityPersonState(person.Id);
                    state.Route = null;
                    state.LocationPlaceId = definition.VenueId;
                    typeof(GameSession).GetProperty(nameof(GameSession.CurrentPlace)).SetValue(session, city.GetPlace(definition.VenueId));
                    var activities = SessionField<List<CityActivity>>(session, "_cityActivities");
                    for (; chapter < 2; chapter++)
                    {
                        var activity = new CityActivity
                        {
                            Id = "qa-date-" + chapter, DefinitionId = definition.Id, VenueId = definition.VenueId,
                            State = CityActivityPhase.Running, EntryPaid = true,
                            Participants = new[] { new CityActivityParticipant { PersonId = person.Id, Phase = CityParticipantPhase.Participating } }
                        };
                        activities.Add(activity);
                        var offered = session.PartnerDate(activity);
                        if (offered.Chapter != chapter || offered.Scene == null)
                            throw new InvalidOperationException("Date chapter not offered");
                        var reply = offered.Scene.Reply(choice);
                        if (choice == 0)
                        {
                            Write("title", render(offered.Scene.Title, null));
                            Write("opening", render(offered.Scene.Opening, null));
                            if (chapter == 0) Write("hold-hands", render(session.DateHandReply(person.Id), null));
                        }
                        if (!string.IsNullOrEmpty(offered.Recall)) Write($"previous-recall-{choice}", render(offered.Recall, null));
                        Write($"option-{choice}", render(reply.Label, null));
                        Write($"reply-{choice}", render(reply.Line, null));
                        if (!session.FinishPartnerDateScene(activity, person.Id, chapter, choice, offered.Recall))
                            throw new InvalidOperationException("Could not finish date chapter");
                        activity.State = CityActivityPhase.Completed;
                        activity.RewardApplied = true;
                        commit.Invoke(session, new object[] { activity });
                        var memory = session.PartnerDateMemories(person.Id).Single(m => m.Chapter == chapter);
                        Write($"follow-up-{choice}", render(memory.Scene.Reply(memory.Choice).Recall, null));
                        session.Clock.Restore(new GameDate(session.Clock.Today.TotalDays + 1), 600);
                    }
                }
                catch (Exception error)
                {
                    errors++;
                    Write("error", error.ToString());
                }
            }
        }
        return errors;
    }

    private static int CaptureConversations(CityLayout city, string output, Func<string, FormattableString, string> render)
    {
        int errors = 0;
        using var report = new StreamWriter(Path.Combine(output, "people.tsv"));
        report.WriteLine("language\tperson\tfield\tcopy");
        foreach (GameLanguage language in Enum.GetValues(typeof(GameLanguage)))
        {
            MenuLocalization.Current = language;
            using var session = GameSession.CreateCityLifePreset(city, "events");
            foreach (var person in CityLifeCatalog.People.Where(p => p.Id != CityLifeCatalog.InvitationTestPersonId))
            {
                var state = session.CityPersonState(person.Id);
                if (state == null) continue;
                state.Route = null;
                state.LocationPlaceId = session.CurrentPlace.Id;
                void Write(string field, string copy)
                {
                    if (!string.IsNullOrWhiteSpace(copy)) report.WriteLine($"{language}\t{person.Id}\t{field}\t{Escape(copy)}");
                }
                try
                {
                    Write("greeting", render(session.CasualConversation(person.Id, false, out _, render), null));
                    session.Meet(person.Id, 50);
                    foreach (string topic in new[] { "work", "interest", "life" })
                        Write(topic, render(session.CityTalk(person.Id, topic, render: render), null));
                    foreach (var link in session.PersonCircle(person.Id))
                        Write("acquaintance-" + link.PersonId, render(session.AskAboutPerson(person.Id, link.PersonId, render: render), null));
                }
                catch (Exception error)
                {
                    errors++;
                    Write("error", error.ToString());
                }
            }
        }
        return errors;
    }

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

    private static int CaptureUi(string output,Func<string, FormattableString, string> render)
    {
        string savedDirectory = SaveStore.DirectoryOverride;
        SaveStore.DirectoryOverride = Path.Combine(output, "scratch-saves");
        string screenshots = Environment.GetEnvironmentVariable("PCSHOP_QA_SCREENSHOTS") == "1"
            ? Path.Combine(output, "screenshots") : null;
        if (screenshots != null) Directory.CreateDirectory(screenshots);
        int errors = 0;
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var game = new GameObject("LocalizationAudit").AddComponent<GameController>();
            game.Bootstrap(false, 11);
            var start = typeof(GameController).GetMethod("StartSession", BindingFlags.Instance | BindingFlags.NonPublic);
            var ui = game.Ui;
            var refreshHud = ui.GetType().GetMethod("RefreshHudLanguage", BindingFlags.Instance | BindingFlags.NonPublic);
            var ledger = ui.GetType().GetMethod("OpenLedger", BindingFlags.Instance | BindingFlags.NonPublic);
            var enterpriseDesk = ui.GetType().GetMethod("OpenEnterpriseServiceCenter", BindingFlags.Instance | BindingFlags.NonPublic);
            var windows = ui.GetType().GetField("_windows", BindingFlags.Instance | BindingFlags.NonPublic);
            var rebuild = typeof(Window).GetMethod("ApplyPendingRebuild", BindingFlags.Instance | BindingFlags.NonPublic);
            var rebuildPending = typeof(Window).GetField("RebuildPending", BindingFlags.Instance | BindingFlags.NonPublic);
            using var report = new StreamWriter(Path.Combine(output, "ui.tsv"));
            report.WriteLine("language\tscreen\tobject\tcopy");
            using var fit = new StreamWriter(Path.Combine(output,"button-fit.tsv"));
            fit.WriteLine("language\tscreen\tobject\tavailableHeight\tpreferredHeight\tcopy");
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
                ("activity-chooser", () => ui.OpenCityActivityChooser("life_singer")),
                ("activity-invite", () => ui.OpenCityActivityOffer("dinner", "res_cook")),
                ("relations", ui.OpenRelationsPanel),
                ("backpack", ui.OpenBackpackPanel),
                ("market", ui.OpenCityRetailPanel),
                ("online", ui.OpenOnlinePanel),
                ("online-product-detail", () => Click(ui.OpenOnlinePanel, "InspectProduct_furn:aircon")),
                ("meal-delivery", () => Click(ui.OpenPhone, "PhoneApp_" + PhoneApps.FoodDelivery)),
                ("meal-delivery-auto", () => Click(() => Click(ui.OpenPhone, "PhoneApp_" + PhoneApps.FoodDelivery), "MealDeliveryAutoTab")),
                ("phone-loan-application", () => Click(ui.OpenPhone, "PhoneApp_" + PhoneApps.Loans)),
                ("phone-loan-verification", () => Click(() => Click(ui.OpenPhone, "PhoneApp_" + PhoneApps.Loans), "PhoneLoanApply")),
                ("phone-loan-records", () => Click(() => Click(ui.OpenPhone, "PhoneApp_" + PhoneApps.Loans), "PhoneLoanRecordsTab")),
                ("stock-exchange", () => Click(ui.OpenCityInvestments, "StockPage_Exchange")),
                ("stock-order-tools", () => Click(() => Click(ui.OpenCityInvestments, "StockPage_Exchange"), "StockDraftMore_city_chip")),
                ("stock-charts", () => Click(ui.OpenCityInvestments, "StockPage_Charts")),
                ("stock-news", () => Click(ui.OpenCityInvestments, "StockPage_News")),
                ("property", ui.OpenCityProperties),
                ("store-management", ui.OpenStoreManagement),
                ("staff-management", ui.OpenEmployeesPanel),
                ("procurement", () => ui.OpenCityProcurementFor(game.Session.MainShop)),
                ("supplier-agreements", ui.OpenProcurementAgreement),
                ("finance", ui.OpenCityFinanceOverview),
                ("store-tasks", ui.OpenShopEventTasks),
                ("community-life", () => ui.OpenLifeEventPanel(0)),
                ("phone-app-store", ui.OpenPhoneStore),
                ("phone-invitations", () => Click(ui.OpenPhone, "PhoneApp_settings")),
                ("pay-adjustment", () => Click(ui.OpenEmployeesPanel, "EmployeePay_", matchPrefix: true)),
                ("shift-adjustment", () => Click(ui.OpenEmployeesPanel, "EmployeeShift_", matchPrefix: true)),
                ("paid-leave", () => Click(ui.OpenEmployeesPanel, "EmployeeLeave_", matchPrefix: true)),
                ("procurement-budget", () => Click(ui.OpenStoreManagement, "ProcurementBudget")),
                ("property-details", () => Click(ui.OpenCityProperties, "AssetPropertyRow_", matchPrefix: true)),
                ("residential-properties", () => Click(ui.OpenCityProperties, "AssetPage_1")),
                ("racing-locked", ui.OpenRacingDestinations),
                ("garage-assets", () => Click(ui.OpenCityProperties, "AssetPage_2")),
                ("business-cash-flow", () => Click(ui.OpenCityFinanceOverview, "AssetStore_", matchPrefix: true)),
                ("company-management", () => Click(ui.OpenStoreManagement, "ManagementCompanies")),
                ("retail-counter", () => OpenShopTab(0)),
                ("retail-competition", () => ui.OpenShopCompetition(game.Session.MainShop.Place)),
                ("retail-stock", () => OpenShopTab(1)),
                ("retail-pricing", () => OpenShopTab(2)),
                ("retail-orders", () => OpenShopTab(3)),
                ("retail-renovation", () => OpenShopTab(4)),
                ("retail-staff", () => OpenShopTab(5)),
                ("store-buyers", () => ui.OpenShopBuyers(game.Session.MainShop)),
                ("store-buyer-history", () => Click(() => ui.OpenShopBuyers(game.Session.MainShop),"ShopBuyerHistory")),
                ("enterprise-orders", () => ui.DebugOpenBusiness(2)),
                ("ledger", () => ledger.Invoke(ui,null))
            };
            void OpenShopTab(int tab)
            {
                ui.OpenDock();
                ui.DebugSelectTab(tab);
            }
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
                var regular = GameSession.CreateCityLifePreset(game.City, "staff");
                regular.SetSmartphone(true);
                regular.Meet("life_singer", 80);
                regular.Meet("res_cook", 80);
                Load(regular);
                typeof(GameUi).GetMethod("RefreshHudLanguage", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(ui, null);
                ui.UpdateCityLifeHud(1);
                typeof(Prims).GetMethod("RefreshSignLanguage", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
                foreach (var sign in UnityEngine.Object.FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Where(label => label.transform.parent?.name == "Painted lettering" && !string.IsNullOrWhiteSpace(label.text)
                        && (label.gameObject.activeInHierarchy || !Hierarchy(label.transform).Contains("/QuarterlyExpoHall/")))
                    .GroupBy(label => label.text).Select(labels => labels.First()))
                    Write("world-signs", sign);
                foreach (var label in VisibleCopy()) Write("hud", label);
                foreach (var page in pages) Capture(page.name, page.show);
                var buildOpeningCaption = typeof(GameUi).GetMethod("BuildOpeningCaption", BindingFlags.Static | BindingFlags.NonPublic);
                var updateOpeningCaption = typeof(GameUi).GetMethod("UpdateOpeningCaption", BindingFlags.Static | BindingFlags.NonPublic);
                var openingCues = new[] { 4, 7, 15, 27 };
                for (int cue = 0; cue < openingCues.Length; cue++)
                {
                    double time = openingCues[cue];
                    Capture("opening-cg-caption-" + cue, () => ui.OpenWindow("OpeningCinematic", 0, 0, w =>
                    {
                        var caption = (Text)buildOpeningCaption.Invoke(null, new object[] { w.Content });
                        updateOpeningCaption.Invoke(null, new object[] { caption, time, true });
                        if (!caption.gameObject.activeInHierarchy || string.IsNullOrEmpty(caption.text))
                            throw new InvalidOperationException("Missing opening caption at " + time);
                    }, fullScreen: true, showTitleBar: false, scrollContent: false, animateOpen: false));
                }
                var openPartnerDate = typeof(GameUi).GetMethod("OpenPartnerDate", BindingFlags.Instance | BindingFlags.NonPublic);
                void ReplayXuDate(int chapter)
                {
                    const string person = "life_ming";
                    var scene = GameSession.PartnerDateChapterFor(person, chapter);
                    openPartnerDate.Invoke(ui, new object[] { null, person, chapter, scene, "", 0, null });
                }
                Capture("partner-date-radio", () => ReplayXuDate(0));
                Capture("partner-date-lamp", () => ReplayXuDate(1));
                var shelf = new PlacedFurniture { Id = FurnitureCatalog.Shelf, X = 2, Z = 4 };
                int shelfIndex = regular.MainShop.Layout.Count;
                regular.MainShop.Layout.Add(shelf);
                regular.MainShop.Layout.Add(new PlacedFurniture { Id = FurnitureCatalog.ShopDisplay, X = 4, Z = 4 });
                Capture("retail-shelf-empty", () => ui.OpenShelfWindow(shelfIndex));
                if (!regular.SetShelfKind(shelfIndex, "cpu")) throw new InvalidOperationException("Could not stock the QA shelf.");
                Capture("retail-shelf-parts", () => ui.OpenShelfWindow(shelfIndex));
                Capture("retail-display-pcs", ui.OpenDisplayWindow);
                var staff = regular.Employees.First(row => row.Shop == regular.MainShop);
                Capture("retail-employee-assignment", () => ui.OpenEmployeeWork(staff.Person.Id));
                if (!regular.ArrangeEmployeeWork(staff.Person.Id, regular.MainShop.Place.Id, EmployeeRole.Buyer))
                    throw new InvalidOperationException("Could not assign a buyer for the QA purchase list.");
                Capture("retail-employee-purchases", () => ui.OpenEmployeePurchase(staff.Person.Id));
                Capture("retail-employee-replenish", () => Click(() => ui.OpenEmployeePurchase(staff.Person.Id), "BuyerModeThreshold"));
                var dinner = GameSession.CreateCityLifePreset(game.City, "staff");
                SessionField<DistrictProgress>(dinner, "_district").UnlockedTier = 3;
                var dinnerDefinition = CityLifeCatalog.Activity("dinner");
                var dinnerVenue = dinner.City.GetPlace(dinnerDefinition.VenueId);
                dinner.Leave();
                dinner.Clock.AdvanceTo(11 * 60 + 30);
                var chef = dinner.CityPersonState("life_chef");
                chef.LocationPlaceId = dinnerVenue.Id;
                chef.WorkPlaceId = dinnerVenue.Id;
                chef.Task = CityPersonTask.Working;
                chef.Route = null;
                dinner.ArriveAtNode(dinnerVenue.NodeId);
                if (!dinner.Enter(dinnerVenue))
                    throw new InvalidOperationException("Could not enter the dinner conversation fixture: " + dinner.ClosedReason(dinnerVenue));
                const string dinnerGuest = "life_ming";
                var guest = dinner.CityPersonState(dinnerGuest);
                guest.LocationPlaceId = dinnerVenue.Id;
                guest.Route = null;
                var meal = new CityActivity
                {
                    Id = "qa-dinner-conversation", VenueId = dinnerVenue.Id, DefinitionId = dinnerDefinition.Id,
                    HostId = dinnerGuest, State = CityActivityPhase.Running,
                    Participants = new[] { new CityActivityParticipant { PersonId = dinnerGuest, Phase = CityParticipantPhase.Participating } }
                };
                SessionField<List<CityActivity>>(dinner, "_cityActivities").Add(meal);
                Load(dinner);
                var topic = ui.GetType().GetMethod("SelectCityActivityOption", BindingFlags.Instance | BindingFlags.NonPublic);
                void OpenDinnerConversation()
                {
                    meal.Choices = Array.Empty<string>();
                    int choice = Array.IndexOf(dinnerDefinition.Choices, "聊彼此的工作");
                    if (!(bool)topic.Invoke(ui, new object[] { meal, dinnerDefinition, choice, "继续活动", null, null }))
                        throw new InvalidOperationException("Could not choose the dinner conversation.");
                }
                Capture("activity-dinner-conversation", OpenDinnerConversation);
                Capture("activity-dinner-reply", () => Click(OpenDinnerConversation, "ActivityConversationReply"));

                var (tasting, tastingActivity) = OpenEventVenue("social_44", "res_cook");
                void OpenTasting() => ui.OpenCityVenue(tasting.CurrentPlace, tastingActivity.Id);
                tastingActivity.State = CityActivityPhase.Scheduled;
                tastingActivity.Participants[0].Phase = CityParticipantPhase.NotDeparted;
                var activityDetail = ui.GetType().GetMethod("OpenCityActivityDetail", BindingFlags.Instance | BindingFlags.NonPublic);
                Capture("activity-appointment-detail", () => activityDetail.Invoke(ui, new object[] { tastingActivity.Id }));
                Capture("activity-appointment-hud", () => ui.UpdateCityLifeHud(1));
                tastingActivity.State = CityActivityPhase.Running;
                tastingActivity.Participants[0].Phase = CityParticipantPhase.Participating;
                Capture("activity-chef-first-course", OpenTasting);
                for (int dish = 0; dish < GameSession.CookTastingDishes.Count; dish++)
                {
                    int index = dish;
                    Capture("activity-chef-choices-" + dish, () => Click(OpenTasting, "CookTastingTaste"));
                    Capture("activity-chef-response-" + dish, () =>
                        Click(OpenTasting, $"CookTastingReview_{index}_{index}"));
                    if (dish + 1 < GameSession.CookTastingDishes.Count)
                        Capture("activity-chef-next-course-" + dish, () => Click(OpenTasting, "ServeNextCookTastingDish"));
                }
                Capture("activity-chef-settlement", () =>
                {
                    Click(OpenTasting, "FinishCookTasting");
                    ui.OpenCityActivitySettlement(tastingActivity.Id);
                });

                var (bartender, mixingActivity) = OpenEventVenue("social_53", "resident_zengyu");
                var startOnsite = typeof(GameSession).GetMethod("StartOnsitePlay", BindingFlags.Instance | BindingFlags.NonPublic);
                startOnsite.Invoke(bartender, new object[] { mixingActivity });
                Capture("activity-mix-choices", ui.OpenOnsitePlay);
                Capture("activity-mix-reply", () => Click(ui.OpenOnsitePlay, "OnsiteMix_0"));
                for (int step = 0; step < 5; step++) bartender.Tick(.25);
                Capture("activity-mix-sip", () => Click(ui.OpenOnsitePlay, "OnsiteTasteMix"));
                for (int step = 0; step < 2; step++) bartender.Tick(.25);
                Capture("activity-mix-result", ui.OpenOnsitePlay);
                Capture("activity-mix-settlement", () =>
                {
                    if (!bartender.FinishManualCityActivity(mixingActivity.Id))
                        throw new InvalidOperationException("Could not finish the drink-mixing event.");
                    ui.OpenCityActivitySettlement(mixingActivity.Id);
                });

                var (buyer, quoteVisit) = OpenEventVenue("social_69", "li");
                typeof(GameSession).GetMethod("StartOutdoorBatch", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(buyer, new object[] { quoteVisit });
                void OpenQuoteVisit() => activityDetail.Invoke(ui, new object[] { quoteVisit.Id });
                Capture("activity-market-walking", OpenQuoteVisit);
                for (int step = 0; step < 60 && buyer.OutdoorActivityState(quoteVisit.Id)?.Pending != null; step++)
                    buyer.Tick(.25);
                Capture("activity-market-procurement", OpenQuoteVisit);

                (GameSession Session, CityActivity Activity) OpenEventVenue(string definitionId, string personId)
                {
                    var session = GameSession.CreateCityLifePreset(game.City, "assets");
                    SessionField<DistrictProgress>(session, "_district").UnlockedTier = 3;
                    var definition = CityLifeCatalog.Activity(definitionId);
                    var person = session.CityPersonState(personId);
                    var place = session.City.GetPlace(person.WorkPlaceId ?? definition.VenueId);
                    session.Leave();
                    int minute = definitionId == "social_53" ? 19 * 60 : 12 * 60;
                    session.Clock.Restore(session.Clock.Today, minute);
                    session.ArriveAtNode(place.NodeId);
                    typeof(GameSession).GetProperty("CurrentPlace").SetValue(session, place);
                    var activity = new CityActivity
                    {
                        Id = "qa-onsite-" + definitionId, DefinitionId = definitionId, VenueId = place.Id,
                        State = CityActivityPhase.Running, ScheduledStart = session.Clock.Now.TotalMinutes,
                        ActualStart = session.Clock.Now.TotalMinutes, Duration = definition.Minutes, HostId = personId,
                        Participants = new[] { new CityActivityParticipant { PersonId = personId, Phase = CityParticipantPhase.Participating } }
                    };
                    person.LocationPlaceId = place.Id;
                    person.ActivityId = activity.Id;
                    person.Task = CityPersonTask.Participating;
                    person.Route = null;
                    SessionField<List<CityActivity>>(session, "_cityActivities").Add(activity);
                    Load(session);
                    return (session, activity);
                }

                Load(regular);
                var lifeTasks = SessionField<List<LifeEventTask>>(regular, "_lifeTasks");
                lifeTasks.Add(new LifeEventTask { Id = "qa-life-call", Kind = "chat", Person = "life_ming", Remaining = 10 });
                lifeTasks.Add(new LifeEventTask { Id = "qa-life-walk", Kind = "dog-walk", Remaining = 10 });
                Capture("community-active-tasks", () => ui.OpenLifeEventPanel(0));
                lifeTasks.RemoveAll(task => task.Id.StartsWith("qa-life-", StringComparison.Ordinal));
                var shopTasks = SessionField<List<ShopEventTask>>(regular, "_shopEventTasks");
                shopTasks.Add(new ShopEventTask
                {
                    Id = "qa-store-audit", Kind = "audit", ShopId = regular.MainShop.Place.Id, Started = true,
                    Status = "正在进行", Remaining = 15, LastMinute = regular.Clock.Now.TotalMinutes,
                });
                Capture("store-open-event-tasks", ui.OpenShopEventTasks);
                shopTasks.RemoveAll(task => task.Id == "qa-store-audit");
                Capture("store-scratch-card", () =>
                {
                    if (!regular.BuyEventScratchTicket())
                        throw new InvalidOperationException("Could not buy a scratch card.");
                    ui.OpenEventScratch();
                });
                Capture("store-idle-sale", ui.OpenEventIdleSale);
                foreach (var definition in CityLifeCatalog.People.Where(p => p.Id != CityLifeCatalog.InvitationTestPersonId))
                {
                    string profileId = definition.Id;
                    var person = regular.CityPersonState(profileId);
                    if (person == null) continue;
                    person.KnownTopics = new[] { "work", "life", "interest", "trait:0" };
                    person.StoryChapter = definition.Stories?.Length ?? 0;
                    regular.Meet(profileId, 35);
                    Capture("person-profile-" + profileId, () => ui.OpenCityPersonProfile(profileId));
                }
                foreach (string storyId in new[] { "supply", "creator", "property", "romance" })
                {
                    string id = storyId;
                    var storyline = regular.CityStory(id);
                    int stages = id == "creator" ? 7 : id == "romance" ? 4 : 6;
                    for (int stage = 0; stage < stages; stage++)
                    {
                        storyline.Stage = stage;
                        Capture("city-story-" + id + "-" + stage, () => Click(ui.OpenCityStories, "CityStoryTab_" + id));
                    }
                    storyline.Stage = 0;
                }
                var district = SessionField<DistrictProgress>(game.Session,"_district");
                district.UnlockedTier = 3;
                Capture("venue-lake-park", () => ui.OpenCityVenue(regular.City.GetPlace(GameSession.CommunityParkId)));
                Capture("venue-garden-amusement", () => ui.OpenCityVenue(regular.City.GetPlace(CityLifeCatalog.GardenAmusementVenue)));
                Capture("venue-restaurant-service", () => ui.OpenCityVenue(regular.City.GetPlace("life_restaurant")));
                foreach (var node in DistrictNarrativeCatalog.Nodes)
                {
                    district.NodeId = node.Id;
                    district.Chapter = node.Module == "brand_exhibition" ? 2 : node.Module == "enterprise_tender" ? 3 : 1;
                    Capture("district-" + node.Id,ui.OpenDistrictStory);
                }

                var business = GameSession.CreateCityLifePreset(game.City, "brand_ready_two");
                if (!business.FoundBrand("computer", "Qingwan PC", "value"))
                    throw new InvalidOperationException("Could not open the company fixture: " + business.BrandFoundBlocker("computer"));
                Load(business);
                Capture("company-overview", () => Click(OpenCompany, "CompanyPage_0"));
                Capture("company-statistics", () => Click(OpenCompany, "CompanyPage_3"));
                Capture("company-departments", () => Click(OpenCompany, "CompanyPage_1"));
                Capture("company-staff", () => Click(OpenCompany, "CompanyPage_2"));
                Capture("brands-unlocked", () => Click(ui.OpenBrandBusiness, "BrandPage_0"));
                SessionField<DistrictProgress>(business,"_district").UnlockedTier = 3;
                business.Leave();
                business.ArriveAtNode(business.EnterpriseCenter.NodeId);
                if (!business.Enter(business.EnterpriseCenter))
                    throw new InvalidOperationException("Could not reach the business service center.");
                void OpenEnterpriseDesk() => enterpriseDesk.Invoke(ui,new object[]{game.Session.EnterpriseCenter});
                Capture("enterprise-registration", OpenEnterpriseDesk);
                Capture("enterprise-application", () => Click(OpenEnterpriseDesk,"EnterpriseIndustry_clothing"));
                var governance = ui.GetType().GetMethod("OpenCompanyGovernance", BindingFlags.Instance | BindingFlags.NonPublic);
                void OpenGovernance() => governance.Invoke(ui, new object[] { "city_chip", null });
                Capture("company-shareholders", () => Click(OpenGovernance, "GovernanceTab_0"));
                Capture("company-board", () => Click(OpenGovernance, "GovernanceTab_1"));
                Capture("company-control", () => Click(OpenGovernance, "GovernanceTab_2"));
                Capture("enterprise-listing", () => Click(OpenEnterpriseDesk,"EnterpriseListingTab"));
                Capture("brand-exhibitions", () => Click(ui.OpenBrandBusiness, "BrandPage_1"));
                Capture("brand-exhibition-booking", () => Click(() => Click(ui.OpenBrandBusiness, "BrandPage_1"), "BrandExpoBooking"));
                var expoState = SessionField<BrandBusinessState>(business, "_brands");
                var expoBrand = expoState.Brands.First();
                string exhibitId = "qa-localized-fair";
                string expoShopId = expoBrand.ShopIds.FirstOrDefault() ?? business.MainShop.Place.Id;
                string expoProduct = business.BrandProducts(expoShopId).First();
                var exhibit = new BrandExhibit
                {
                    Id = exhibitId, BrandId = expoBrand.Id, ShopId = expoShopId,
                    Day = business.NextBrandExpoDay, Finished = true, Format = 2,
                    Score = 200, RevenueCents = 200000, AttendanceDays = 4, StockReturned = true,
                    ResultRecorded = true, InfluenceBefore = 40, InfluenceAfter = 50, ReputationBefore = 60, ReputationAfter = 65,
                    Products = new[] { new ExpoProduct { ProductId = expoProduct, Reserved = 100, Sold = 10, UnitCents = 20000 } }
                };
                var earlierExhibits = expoState.Exhibits;
                var earlierOrders = expoState.Orders;
                expoState.Exhibits = earlierExhibits.Append(exhibit).ToArray();
                exhibit.Finished = false;
                exhibit.Booth = 1;
                exhibit.KolIds = new[] { "momo" };
                exhibit.KolDayQuotes = new long[] { 2500 };
                void OpenExpoPlanning() => Click(ui.OpenBrandBusiness, "BrandPage_1");
                Capture("brand-exhibition-preparation", OpenExpoPlanning);
                foreach (string page in new[] { "fees", "goods", "people", "poster" })
                    Capture("brand-exhibition-preparation-" + page, () => Click(OpenExpoPlanning, "ExpoDetails_" + page));
                exhibit.Finished = true;
                var expoSettlement = ui.GetType().GetMethod("OpenExpoSettlement", BindingFlags.Instance | BindingFlags.NonPublic);
                Capture("brand-exhibition-settlement", () => expoSettlement.Invoke(ui, new object[] { exhibitId }));
                var expoOrders = ui.GetType().GetMethod("OpenExpoOrders", BindingFlags.Instance | BindingFlags.NonPublic);
                Capture("brand-exhibition-no-purchase-orders", () => expoOrders.Invoke(ui, new object[] { exhibitId }));
                expoState.Orders = earlierOrders.Append(new BrandOrder { Id = exhibitId + ":lead", Source = "expo",
                    BrandId = expoBrand.Id, ShopId = expoShopId, ProductId = expoProduct, Count = 12, UnitCents = 20000,
                    Due = business.Clock.Today.TotalDays + 7 }).ToArray();
                Capture("brand-exhibition-purchase-orders", () => expoOrders.Invoke(ui, new object[] { exhibitId }));
                exhibit.Finished = false;
                exhibit.StockReturned = false;
                var expoVenue = business.City.GetPlace("life_expo");
                business.Leave();
                business.Clock.Restore(new GameDate(exhibit.Day), 9 * 60);
                business.ArriveAtNode(expoVenue.NodeId);
                if (!business.Enter(expoVenue)) throw new InvalidOperationException("Could not enter the active exhibition.");
                Capture("brand-exhibition-check-in", () => ui.OpenQuarterlyExpo(exhibitId));
                exhibit.Attending = true;
                Load(business);
                void OpenExpoFloor() => ui.OpenQuarterlyExpo(exhibitId);
                for (int round = 0; round < 24; round++)
                {
                    int step = round;
                    business.Clock.Restore(new GameDate(exhibit.Day + step / 6), 9 * 60 + step % 6 * 80);
                    exhibit.Decision = step;
                    Capture("brand-exhibition-floor-" + step, OpenExpoFloor);
                }
                foreach (var view in UnityEngine.Object.FindObjectsByType<QuarterlyExpoView>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                    view.Sync(business, 0, force: true);
                foreach (var sign in UnityEngine.Object.FindObjectsByType<Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                    .Where(label => label.transform.parent?.name == "Painted lettering" && !string.IsNullOrWhiteSpace(label.text)
                        && Hierarchy(label.transform).Contains("/QuarterlyExpoHall/")))
                    Write("brand-exhibition-floor-signs", sign);
                expoState.Exhibits = earlierExhibits;
                expoState.Orders = earlierOrders;
                Capture("brand-tenders", () => Click(ui.OpenBrandBusiness, "BrandPage_2"));
                var streaming = GameSession.CreateCityLifePreset(game.City, "kol_live");
                var streamingBrand = streaming.BrandBusiness.Brands.FirstOrDefault();
                if (streamingBrand != null) streaming.RenameBrand(streamingBrand.Id, "Morning Bay Tech");
                Load(streaming);
                void OpenAmbassadors() => Click(ui.OpenBrandBusiness, "BrandPage_3");
                Capture("brand-ambassadors", () => Click(OpenAmbassadors, "KolContracts"));
                Capture("brand-ambassador-market", () => Click(OpenAmbassadors, "KolMarketplace"));
                Capture("brand-livestream-reports", () => Click(OpenAmbassadors, "KolReports"));
                Load(GameSession.CreateCityLifePreset(game.City, "assets"));
                void OpenGarageAssets() => Click(ui.OpenCityProperties, "AssetPage_2");
                Capture("owned-garage-assets", OpenGarageAssets);
                Capture("garage-performance", () => Click(OpenGarageAssets, "MotorPerformanceToggle"));
                var home = GameSession.CreateCityLifePreset(game.City, "staff");
                home.Leave();
                home.ArriveAtNode(home.Home.NodeId);
                if (!home.Enter(home.Home)) throw new InvalidOperationException("Could not enter the fixture's home.");
                home.DebugSetHomeWorkbench(true);
                home.SetSmartphone(true);
                home.Identity.Name = "Xiaohe";
                home.GrantOutfit("winter_basic");
                if (!home.HomeHas(FurnitureRole.Fridge))
                    SessionField<List<PlacedFurniture>>(home, "_homeLayout").Add(new PlacedFurniture { Id = FurnitureCatalog.FridgeSmall, X = 2.5, Z = 4.5 });
                Load(home);
                var homeWindow = ui.GetType().GetMethod("OpenWorkbenchWindow", BindingFlags.Instance | BindingFlags.NonPublic);
                var workbenchTab = ui.GetType().GetField("_workbenchTab", BindingFlags.Instance | BindingFlags.NonPublic);
                void OpenWorkbench()
                {
                    workbenchTab.SetValue(ui, 0);
                    homeWindow.Invoke(ui, null);
                }
                Capture("weather-forecast", ui.OpenCityClimate);
                Capture("home-bedroom", ui.OpenBedWindow);
                Capture("home-kitchen", ui.OpenCookerWindow);
                Capture("home-storage", ui.OpenStorageWindow);
                home.HomeTemp.Food.AddIngredient("veg", 2);
                Capture("home-temporary-storage", ui.OpenStorageWindow);
                var neighboursHome = home.City.GetPlace("life_home_s_oldhomes");
                Capture("home-kickoff-residents", () => ui.OpenResidence(neighboursHome));
                Capture("home-fridge", ui.OpenFridgeWindow);
                Capture("home-fridge-rice", () => Click(ui.OpenFridgeWindow, "FoodStorageItem_rice"));
                Capture("home-wardrobe", ui.OpenWardrobeWindow);
                Capture("city-wardrobe", ui.OpenCityWardrobe);
                Capture("home-sleep-help", () => Click(ui.OpenBedWindow, "SleepGuideToggle"));
                Capture("personal-profile", () => Click(ui.OpenMyPanel, "MyTab_0"));
                Capture("personal-food", () => Click(ui.OpenMyPanel, "MyTab_1"));
                Capture("personal-residence", () => Click(ui.OpenMyPanel, "MyTab_2"));
                Capture("personal-lease", () => Click(() => Click(ui.OpenMyPanel, "MyTab_2"), "MyLeaseDetails"));
                Capture("personal-assets", () => Click(ui.OpenMyPanel, "MyTab_5"));
                Capture("workbench-today", () => Click(OpenWorkbench, "WorkbenchTab_0"));
                Capture("workbench-stores", () => Click(() => Click(OpenWorkbench, "WorkbenchTab_1"),"WorkbenchShop_all"));
                Capture("workbench-store-detail", () => Click(() => Click(OpenWorkbench, "WorkbenchTab_1"),
                    "WorkbenchShop_" + home.MainShop.Place.Id));
                Capture("workbench-investment", () => Click(OpenWorkbench, "WorkbenchTab_2"));
                Capture("workbench-finance", () => Click(OpenWorkbench, "WorkbenchTab_3"));
                Capture("workbench-contacts", () => Click(OpenWorkbench, "WorkbenchTab_4"));
                Capture("workbench-automation", () => Click(OpenWorkbench, "WorkbenchAutomation"));

                var bank = GameSession.CreateCityLifePreset(game.City, "staff");
                bank.Leave();
                bank.ArriveAtNode(bank.BankPlace.NodeId);
                if (!bank.Enter(bank.BankPlace)) throw new InvalidOperationException("Could not enter the bank.");
                Load(bank);
                var bankDesk = ui.GetType().GetMethod("OpenBank", BindingFlags.Instance | BindingFlags.NonPublic);
                object transfers = Enum.ToObject(bankDesk.GetParameters()[1].ParameterType, 0);
                void OpenBankDesk() => bankDesk.Invoke(ui, new[] { (object)bank.BankPlace, transfers });
                Capture("bank-transfers", OpenBankDesk);
                Capture("bank-borrow", () => Click(OpenBankDesk, "BankBorrowTab"));
                Capture("bank-loans", () => Click(OpenBankDesk, "BankLoansTab"));
                var application = bank.BeginLoanApplication(1000, 2, atBank: true);
                if (application == null) throw new InvalidOperationException("Could not start a bank loan.");
                while (application.NextGesture is LoanGesture gesture)
                    if (!bank.PerformLoanGesture(application, gesture)) throw new InvalidOperationException("Loan verification failed.");
                if (!bank.BorrowAppLoan(application)) throw new InvalidOperationException("Could not issue the bank loan.");
                Capture("bank-outstanding-loan", () => Click(OpenBankDesk, "BankLoansTab"));

                var realtor = GameSession.CreateCityLifePreset(game.City, "assets");
                var agent = realtor.AgencyFor(realtor.MainShop.Place);
                realtor.Leave();
                realtor.ArriveAtNode(agent.NodeId);
                if (!realtor.Enter(agent)) throw new InvalidOperationException("Could not enter the real estate agency.");
                Load(realtor);
                void OpenAgency() => ui.OnEnteredPlace(agent);
                Capture("agency-commercial", () => Click(OpenAgency, "AgencyCommercialTab"));
                Capture("agency-residential", () => Click(OpenAgency, "AgencyResidentialTab"));
                Capture("agency-owned-properties", () => Click(OpenAgency, "AgencyOwnedTab"));

                var managed = GameSession.CreateCityLifePreset(game.City, "assets");
                SessionField<DistrictProgress>(managed, "_district").UnlockedTier = 3;
                managed.PlayerShop.Reputation = Math.Max(40, managed.PlayerShop.Reputation);
                managed.Leave();
                var availablePremises = managed.City.Places.Where(p => GameSession.IsCommercialPremises(p)
                    && p.Business == RealEstate.VacantBusiness && !managed.IsMyShop(p)
                    && managed.PropertyAt(p.Id) == null && managed.DistrictAccessBlocker(p) == null).Take(2).ToArray();
                if (availablePremises.Length != 2) throw new InvalidOperationException("Could not locate two commercial fixtures.");
                ShopListing ListManagedPremises(Place property, ShopSize size)
                {
                    var listings = SessionField<List<ShopListing>>(managed, "_listings");
                    listings.RemoveAll(l => l.PlaceId == property.Id);
                    var listing = new ShopListing
                    {
                        PlaceId = property.Id, Size = size, Rent = Money.FromYuan(1000),
                        OpenDay = managed.Clock.Today.TotalDays, CloseDay = managed.Clock.Today.TotalDays + 5
                    };
                    listings.Insert(0, listing);
                    return listing;
                }
                var parkSite = ListManagedPremises(availablePremises[0], ShopSize.Large);
                var ventureSite = ListManagedPremises(availablePremises[1], ShopSize.Medium);
                void EnterManagementAgency(ShopListing listing)
                {
                    var agency = managed.AgencyFor(managed.ListingPlace(listing));
                    managed.Leave();
                    managed.ArriveAtNode(agency.NodeId);
                    if (!managed.Enter(agency)) throw new InvalidOperationException("Could not enter the management agency.");
                    Load(managed);
                }
                EnterManagementAgency(ventureSite);
                Capture("managed-expansion", () => ui.DebugOpenBusiness(3));
                Capture("managed-contract", () => Click(() => ui.DebugOpenBusiness(3), "VentureLease_" + ventureSite.PlaceId));
                if (!managed.OpenVenture(ventureSite.PlaceId, "branch"))
                    throw new InvalidOperationException("Could not sign the QA branch lease.");
                Capture("managed-revenue", () => ui.DebugOpenBusiness(3));
                EnterManagementAgency(parkSite);
                Capture("managed-park-purchase", () => Click(() => ui.DebugOpenBusiness(6), "ParkPurchase_" + parkSite.PlaceId));
                if (!managed.BuyPark(parkSite.PlaceId))
                    throw new InvalidOperationException("Could not purchase the QA park site.");
                Capture("managed-park-construction", () => ui.DebugOpenBusiness(6));
                typeof(GameSession).GetProperty(nameof(GameSession.ParkReadyDay)).SetValue(managed, managed.Clock.Today.TotalDays);
                Capture("managed-park-layout", () => ui.DebugOpenBusiness(6));

                var creatorAgency = GameSession.CreateCityLifePreset(game.City, "assets");
                SessionField<DistrictProgress>(creatorAgency, "_district").UnlockedTier = 3;
                var creatorDesk = creatorAgency.City.GetPlace(GameSession.CommunityMcnId);
                creatorAgency.Leave();
                creatorAgency.ArriveAtNode(creatorDesk.NodeId);
                if (!creatorAgency.Enter(creatorDesk)) throw new InvalidOperationException("Could not enter the creator agency.");
                Load(creatorAgency);
                Capture("creator-agency", ui.OpenCommunityMcn);
                Capture("creator-agency-introduction", () => Click(ui.OpenCommunityMcn, "McnIntroduce_", matchPrefix: true));
                Capture("creator-studio-setup", () => ui.DebugOpenBusiness(4));

                var resale = GameSession.CreateCityLifePreset(game.City, "staff");
                resale.MainShop.RetailKind = "secondhand";
                resale.MainShop.Sim.RetailKind = "secondhand";
                var stock = resale.SpecialBusiness(resale.MainShop.Place.Id).Used;
                stock.Add(new UsedItem { Id = 11, Product = 0, Asking = 120, Minimum = 90, ExpiresAt = resale.Clock.Now.TotalMinutes + 60 });
                stock.Add(new UsedItem { Id = 12, Product = 0, Owned = true, Cost = 110 });
                stock.Add(new UsedItem { Id = 13, Product = 0, Owned = true, Inspected = true, Condition = UsedCondition.Flawed, Cost = 120, Price = 150 });
                Load(resale);
                Capture("resale-counter", () => OpenShopTab(0));
                Capture("resale-desk-offer", () => Click(ui.OpenUsedDesk, "UsedDeskTab_0"));
                Capture("resale-desk-inspect", () => Click(ui.OpenUsedDesk, "UsedDeskTab_1"));
                Capture("resale-desk-list", () => Click(ui.OpenUsedDesk, "UsedDeskTab_2"));
                Capture("resale-repair", ui.OpenUsedRepairDesk);
                Capture("resale-price", () => OpenShopTab(2));

                Capture("resale-orders", () => OpenShopTab(3));

                var restaurant = GameSession.CreateCityLifePreset(game.City, "staff");
                typeof(GameSession).GetMethod("SetOpeningShopKind", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(restaurant, new object[] { "restaurant" });
                restaurant.MainShop.Layout.Add(new PlacedFurniture { Id = "restaurant_table", X = 1.4, Z = 3.5 });
                restaurant.MainShop.Layout.Add(new PlacedFurniture { Id = "restaurant_table", X = 3.2, Z = 4.8 });
                restaurant.MainShop.Layout.Add(new PlacedFurniture { Id = "restaurant_stove", X = 5.5, Z = 4.4 });
                restaurant.MainShop.Layout.Add(new PlacedFurniture { Id = FurnitureCatalog.FridgeSmall, X = 6.6, Z = 5.6 });
                var kitchen = restaurant.SpecialBusiness(restaurant.MainShop.Place.Id);
                long kitchenTime = restaurant.Clock.Now.TotalMinutes;
                kitchen.Orders.Add(new DiningOrder { Id = 21, Table = 0, Recipe = 0, Stage = DiningStage.Waiting, Price = 35 });
                kitchen.Orders.Add(new DiningOrder { Id = 22, Table = 1, Recipe = 1, Stage = DiningStage.Cooking,
                    ReadyAt = kitchenTime + 5, BurnAt = kitchenTime + 35, Price = 48 });
                kitchen.Orders.Add(new DiningOrder { Id = 23, Table = -1, Recipe = 2, Stage = DiningStage.Waiting,
                    FishId = "fish_carp", DueAt = kitchenTime + 1500, Price = 180 });
                Load(restaurant);
                Capture("restaurant-counter", () => OpenShopTab(0));
                Capture("restaurant-pricing", () => OpenShopTab(2));
                Capture("restaurant-orders", () => OpenShopTab(3));
                Capture("restaurant-help", () => ui.GetType().GetMethod("OpenRestaurantHelp",
                    BindingFlags.Instance | BindingFlags.NonPublic).Invoke(ui, null));

                var clothing = GameSession.CreateCityLifePreset(game.City, "clothing_summer");
                Load(clothing);
                Capture("clothing-season-counter", () => OpenShopTab(0));

                var racing = GameSession.CreateCityLifePreset(game.City, "racing");
                racing.SetIdentity(new PlayerIdentity { Name = "Xiaohe" });
                var track = racing.CurrentPlace;
                Load(racing);
                Capture("racing-destinations", ui.OpenRacingDestinations);
                var reception = ui.GetType().GetMethod("OpenRaceReception", BindingFlags.Instance | BindingFlags.NonPublic);
                void OpenRaceReception() => reception.Invoke(ui, new object[] { track });
                Capture("racing-registration", () => Click(OpenRaceReception,"RaceReceptionTab_Registration"));
                Capture("racing-practice", () => Click(OpenRaceReception,"RaceReceptionTab_Practice"));
                Capture("racing-driving-controls", () =>
                {
                    var vehicle = racing.Garage.First(car => car.GarageId == GameSession.StarterRaceGarageId);
                    if (!racing.StartRace(track.Id, vehicle.Id, practice: true))
                        throw new InvalidOperationException("Could not start practice: " + racing.RaceBlocker(track.Id, vehicle.Id, true));
                    racing.ActiveRace.Paused = true;
                    ui.BeginDrivingHud();
                });
                Capture("racing-practice-result", () =>
                {
                    racing.ActiveRace.Abandon();
                    ui.EndDrivingHud(racing.FinishRace());
                });

                var openLeague = ui.GetType().GetMethod("OpenLeague", BindingFlags.Instance | BindingFlags.NonPublic);
                void OpenRaceLeague() => openLeague.Invoke(ui, new object[] { LeagueSport.Racing, 0 });
                Capture("league-racing-overview", OpenRaceLeague);
                Capture("league-racing-schedule", () => Click(OpenRaceLeague, "LeagueTab_1"));
                Capture("league-racing-garage", () => Click(OpenRaceLeague, "LeagueTab_2"));
                Capture("league-racing-archive", () => Click(OpenRaceLeague, "LeagueTab_3"));
                Capture("league-racing-organise", () => ui.GetType().GetMethod("OrganizeClubRace",
                    BindingFlags.Instance | BindingFlags.NonPublic).Invoke(ui, null));
                void OpenFootballLeague() => openLeague.Invoke(ui, new object[] { LeagueSport.Football, 0 });
                Capture("league-football-overview", OpenFootballLeague);
                Capture("league-football-schedule", () => Click(OpenFootballLeague, "LeagueTab_1"));
                Capture("league-football-team", () => Click(OpenFootballLeague, "LeagueTab_2"));
                Capture("league-football-scorers", () => Click(OpenFootballLeague, "LeagueTab_4"));

                var job = GameSession.CreateCityLifePreset(game.City, "staff");
                job.Clock.AdvanceTo(12 * 60);
                var shopOfferingWork = job.City.Places.First(place => place.Business == "奶茶" && job.OffersPlayerWork(place));
                job.Leave();
                if (!job.BeginCityTravel(shopOfferingWork.Id))
                    throw new InvalidOperationException("Could not travel to the shop offering part-time work.");
                for (int frame = 0; frame < 20000 && job.Trip != null; frame++) job.Tick(.05);
                if (!job.AtPlayerWorkOffer(shopOfferingWork))
                    throw new InvalidOperationException("Could not reach the shop's contract signing spot.");
                Load(job);
                void OpenWork() => ui.OpenPlayerWork(shopOfferingWork);
                Capture("part-time-offer", OpenWork);
                Capture("part-time-attendance-rules", () => Click(OpenWork, "WorkAttendanceHelpButton"));
                Capture("part-time-signed-contract", () => Click(OpenWork, "ContractSign"));
                var updateWorkScreen = ui.GetType().GetMethod("UpdateWorkScreen", BindingFlags.Instance | BindingFlags.NonPublic);
                Capture("part-time-active-shift", () =>
                {
                    if (!job.HasWorkContract) throw new InvalidOperationException("Could not sign the part-time contract.");
                    job.Leave();
                    job.Clock.Restore(new GameDate(job.WorkContract.StartDay), job.WorkContract.ShiftStart + 10);
                    job.ArriveAtNode(shopOfferingWork.NodeId);
                    if (!job.Enter(shopOfferingWork)) throw new InvalidOperationException("Could not arrive for work.");
                    if (!job.IsWorking) job.StartPlayerWork();
                    if (!job.IsWorking) throw new InvalidOperationException("The shift did not start.");
                    updateWorkScreen.Invoke(ui, null);
                });
                Capture("part-time-shift-settlement", () =>
                {
                    job.AdvanceClock(job.WorkMinutesLeft);
                    updateWorkScreen.Invoke(ui, null);
                    OpenWork();
                });

                var venueOwner = GameSession.CreateCityLifePreset(game.City, "assets");
                SessionField<DistrictProgress>(venueOwner,"_district").UnlockedTier = 3;
                var transferOffice = venueOwner.City.GetPlace(GameSession.PachinkoTransferAgencyId);
                var pachinko = venueOwner.City.GetPlace(CityLifeCatalog.PachinkoVenue);
                venueOwner.Leave();
                venueOwner.ArriveAtNode(transferOffice.NodeId);
                if (!venueOwner.Enter(transferOffice) || !venueOwner.PurchasePachinko())
                    throw new InvalidOperationException("Could not transfer the pachinko venue: " + venueOwner.PachinkoPurchaseBlocker);
                venueOwner.Leave();
                venueOwner.ArriveAtNode(pachinko.NodeId);
                if (!venueOwner.Enter(pachinko)) throw new InvalidOperationException("Could not enter the owned venue.");
                Load(venueOwner);
                void OpenVenueManagement() => ui.OpenVenueManagement(pachinko);
                Capture("venue-management", OpenVenueManagement);
                Capture("venue-management-legacy-assets", () => Click(OpenVenueManagement, "VenueLegacyAssets"));
                Capture("venue-pachinko-exchange", () => ui.OpenPachinkoMachine(0));
                var playLeisure = ui.GetType().GetMethod("OpenLeisurePlay", BindingFlags.Instance | BindingFlags.NonPublic);
                Capture("venue-pachinko-game", () =>
                {
                    if (!venueOwner.BuyPachinkoBead(0) || !venueOwner.StartPachinkoMachine(0))
                        throw new InvalidOperationException("Could not buy a ball and start a pachinko machine.");
                    playLeisure.Invoke(ui, null);
                });
                foreach (var (placeId, serviceId, hour, captureName) in new[]
                {
                    (CityLifeCatalog.PokerVenue, "leisure_poker", 19, "poker"),
                    (CityLifeCatalog.BilliardsVenue, "leisure_billiards", 15, "pool"),
                    (CityLifeCatalog.ClawVenue, "leisure_claw", 15, "claw"),
                })
                {
                    var arcade = GameSession.CreateCityLifePreset(game.City, "assets");
                    SessionField<DistrictProgress>(arcade, "_district").UnlockedTier = 3;
                    var place = arcade.City.GetPlace(placeId);
                    arcade.Leave();
                    var clerk = arcade.CityPeople.First(person => person.WorkPlaceId == placeId);
                    arcade.Clock.Restore(arcade.Clock.Today, hour * 60);
                    clerk.LocationPlaceId = place.Id;
                    clerk.Task = CityPersonTask.Working;
                    clerk.Route = null;
                    clerk.ActivityId = clerk.VisitId = null;
                    arcade.ArriveAtNode(place.NodeId);
                    Load(arcade);
                    Capture("venue-" + captureName + "-reception", () =>
                    {
                        if (!arcade.Enter(place)) throw new InvalidOperationException("Could not enter " + placeId + ": " + arcade.ClosedReason(place));
                        ui.OpenCityVenue(place);
                    });
                    Capture("venue-" + captureName + "-game", () =>
                    {
                        if (!arcade.SelectVenueService(serviceId, 0, walkInCompanions: Array.Empty<string>())
                            || arcade.LiveLeisure == null)
                            throw new InvalidOperationException("Could not start " + serviceId);
                        playLeisure.Invoke(ui, null);
                    });
                }

                var finder = GameSession.CreateCityLifePreset(game.City, "assets");
                SessionField<DistrictProgress>(finder, "_district").UnlockedTier = 3;
                var fleaMarket = finder.City.GetPlace(GameSession.OldMarketVenueId);
                finder.Leave();
                finder.Clock.Restore(finder.Clock.Today, 15 * 60);
                finder.ArriveAtNode(fleaMarket.NodeId);
                Load(finder);
                Capture("venue-flea-market-counter", () =>
                {
                    var vendor = finder.CityPeople.First(person => person.WorkPlaceId == fleaMarket.Id);
                    vendor.LocationPlaceId = fleaMarket.Id;
                    vendor.Task = CityPersonTask.Working;
                    vendor.Route = null;
                    vendor.ActivityId = vendor.VisitId = null;
                    if (!finder.Enter(fleaMarket))
                        throw new InvalidOperationException("Could not enter the flea market: " + finder.ClosedReason(fleaMarket));
                    ui.OpenCityVenue(fleaMarket);
                });
                Capture("venue-flea-market-stalls", () => Click(() => ui.OpenCityVenue(fleaMarket), "BuyMarketHuntPass"));
                Capture("venue-flea-market-find", () =>
                {
                    if (!finder.BeginMarketHunt("radio")) throw new InvalidOperationException("Could not search the flea market.");
                    ui.OpenCityVenue(fleaMarket);
                });

                var fishing = GameSession.CreateCityLifePreset(game.City, "racing");
                fishing.Clock.AdvanceTo(14 * 60);
                var pond = fishing.City.GetPlace(GameSession.FishingVenueId);
                fishing.Leave();
                fishing.ArriveAtNode(pond.NodeId);
                if (!fishing.Enter(pond)) throw new InvalidOperationException("Could not enter the fishing pond.");
                fishing.Backpack.Food.AddIngredient("fish_carp", 1);
                Load(fishing);
                var fishingVenue = ui.GetType().GetMethod("OpenFishingVenue", BindingFlags.Instance | BindingFlags.NonPublic);
                void OpenPond() => fishingVenue.Invoke(ui, new object[] { pond, null });
                Capture("fishing-reception", OpenPond);
                Capture("fishing-buyback", () => Click(OpenPond, "FishingBuyback"));
                Capture("fishing-ready", () =>
                {
                    if (!fishing.SelectVenueService("fishing", 0, walkInCompanions: Array.Empty<string>()))
                        throw new InvalidOperationException("Could not start the fishing session.");
                    ui.OpenFishing();
                });
                Capture("fishing-bite", () =>
                {
                    if (!fishing.BeginFishingCast() || !fishing.ReleaseFishingCast())
                        throw new InvalidOperationException("Could not cast at the fishing pond.");
                    for (int second = 0; second < 12 && fishing.CurrentFishing.Phase != FishingPhase.Bite; second++)
                        fishing.AdvanceFishingInteraction(1, false);
                    if (fishing.CurrentFishing.Phase != FishingPhase.Bite) throw new InvalidOperationException("No fish took the bait.");
                    ui.OpenFishing();
                });
                Capture("fishing-reeling", () =>
                {
                    if (!fishing.HookFishingFish()) throw new InvalidOperationException("Could not hook a fish.");
                    ui.OpenFishing();
                });
                if (fishing.CurrentFishing?.Phase == FishingPhase.Fighting)
                    typeof(GameSession).GetMethod("LandFishingFish", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(fishing, null);
                Capture("fishing-catch", ui.OpenFishing);
                Capture("fishing-settlement", () =>
                {
                    if (!fishing.KeepCaughtFish()) throw new InvalidOperationException("Could not keep the catch.");
                    string activityId = fishing.RunningCityActivity.Id;
                    if (!fishing.CancelCityActivity(activityId, true))
                        throw new InvalidOperationException("Could not finish the fishing trip.");
                    ui.OpenCityActivitySettlement(activityId);
                });

                var patient = GameSession.CreateCityLifePreset(game.City, "racing");
                var hospital = patient.City.GetPlace("hospital_community");
                patient.Leave();
                patient.ArriveAtNode(hospital.NodeId);
                if (!patient.Enter(hospital)) throw new InvalidOperationException("Could not enter the hospital.");
                patient.Player.Health = 72;
                Load(patient);
                Capture("hospital-outpatient", () => ui.OnEnteredPlace(hospital));

                var community = GameSession.CreateCityLifePreset(game.City,"events");
                community.NoticeRenderer = render;
                community.EventRaised += _ => { };
                foreach (int slot in new[]{114,117,118,119,120,121,122,123,124})
                {
                    PrepareAdvancedEvent(community,slot);
                    if (!community.DebugRaiseNumberedEvent(slot) || !community.ResolveEvent(0,1,render))
                        throw new InvalidOperationException("Could not open community fixture event " + slot);
                }
                Load(community);
                for (int tab = 0; tab < 6; tab++)
                {
                    int selected = tab;
                    Capture("community-" + selected,() => ui.OpenLifeEventPanel(selected));
                }
                for (int tab = 0; tab < 4; tab++)
                {
                    int selected = tab;
                    Capture("neighborhood-" + selected,() => ui.OpenNeighborhoodPanel(selected));
                }
                report.Flush();

                void Capture(string name, Action show)
                {
                    try
                    {
                        ui.CloseAllWindows();
                        ui.CloseDock();
                        var before = new HashSet<Text>(VisibleCopy());
                        show();
                        Canvas.ForceUpdateCanvases();
                        var labels = VisibleCopy().Where(label => !before.Contains(label)).ToArray();
                        if (labels.Length == 0) report.WriteLine($"{language}\t{name}\tcoverage\tno-new-visible-text");
                        foreach (var label in labels)
                        {
                            Write(name, label);
                            if (label.GetComponentInParent<Button>() == null || label.resizeTextForBestFit) continue;
                            var rect = label.rectTransform.rect;
                            if (rect.height > 0 && rect.width >= 20 && label.preferredHeight > rect.height + 4)
                                fit.WriteLine($"{language}\t{name}\t{Escape(Hierarchy(label.transform))}\t{rect.height:F0}\t{label.preferredHeight:F0}\t{Escape(label.text)}");
                        }
                        if (name == "venue-claw-game")
                            foreach (var sign in UnityEngine.Object.FindObjectsByType<Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                                .Where(label => label.transform.parent?.name == "Painted lettering"
                                    && label.transform.parent.parent?.name == "IndependentClawCabinet"))
                                Write(name, sign);
                        if (screenshots != null && ScreenshotPages.Contains(name))
                            WriteScreenshot(game, Path.Combine(screenshots, $"{language}-{name}.png"));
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

    private static void WriteScreenshot(GameController game, string path)
    {
        const int width = 1280, height = 720;
        var camera = game.Cam;
        var canvases = game.Ui.Canvases.Where(canvas => canvas != null)
            .Select(canvas => (canvas, mode: canvas.renderMode, camera: canvas.worldCamera, distance: canvas.planeDistance)).ToArray();
        var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
        var previous = RenderTexture.active;
        var previousTarget = camera.targetTexture;
        var image = new Texture2D(width, height, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            foreach (var snapshot in canvases)
            {
                snapshot.canvas.renderMode = RenderMode.ScreenSpaceCamera;
                snapshot.canvas.worldCamera = camera;
                snapshot.canvas.planeDistance = 1;
            }
            Canvas.ForceUpdateCanvases();
            foreach (var fit in UnityEngine.Object.FindObjectsOfType<WindowFit>()) fit.Fit();
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = previousTarget;
            foreach (var snapshot in canvases)
            {
                snapshot.canvas.renderMode = snapshot.mode;
                snapshot.canvas.worldCamera = snapshot.camera;
                snapshot.canvas.planeDistance = snapshot.distance;
            }
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.DestroyImmediate(image);
        }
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
