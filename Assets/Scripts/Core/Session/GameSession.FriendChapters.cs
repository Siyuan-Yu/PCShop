using System;
using System.Linq;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        // No appointment or fee until the player actually chooses an outing. Old saves
        // with shared memories qualify, as do established friends after a shop handover.
        private FriendChapter ChapterToDiscuss(string id)
        {
            var chapter = FriendChapter.For(id);
            var f = FriendOf(id);
            if (chapter == null || IsGameOver || !IsMet(id) || !Workshop.Usable(id)
                || f?.ChapterChoice > 0 || f?.ChapterDeferredDay == Clock.Today.TotalDays + 1) return null;
            return f?.Outings > 0 || Relation(id) >= 30 && Flags.Contains("friends:handover") ? chapter : null;
        }

        public FriendChapter.Route FriendRouteOption(string id, int choice)
        {
            var chapter = FriendChapter.For(id);
            var route = choice switch { 1 => chapter?.Personal, 2 => chapter?.Work, _ => null };
            if (route == null) return null;
            var f = FriendOf(id);
            if (f?.ChapterChoice == choice)
                return f.ChapterNearby ? chapter.Nearby(id, route) ?? route : route;
            if (route.Game is not ("park_walk" or "leisure_billiards")) return route;
            var venue = CityLifeCatalog.Activity(route.Game).VenueId;
            return City.HasPlace(venue) && DistrictAccessBlocker(City.GetPlace(venue)) == null
                ? route : chapter.Nearby(id, route) ?? route;
        }

        private FriendChapter.Route ChosenRoute(TownFriend f) =>
            f?.ChapterChoice > 0 ? FriendRouteOption(f.Person, f.ChapterChoice) : null;

        public FriendChapter.Route ChapterRoute(string id) =>
            FriendOf(id) is { ChapterLaterDay: 0 } f ? ChosenRoute(f) : null;

        public string FriendOutingPreference(string id) => ChapterRoute(id)?.Game ?? PreferredOuting(id);

        public string MarketStoryCompanion(CityActivity outing)
        {
            if (outing == null || !IsOldMarketVisit(outing) || IsCommunityMarketOuting(outing)
                || MomentPerson(outing) is not string id || ChapterRoute(id)?.Game != "oldmarket_visit"
                || FriendOf(id)?.ChapterStartedDuring == outing.Id) return null;
            return id;
        }

        public FriendChapter.Route FriendPlanAt(string id, string game)
        {
            var route = ChapterRoute(id);
            if (route == null || route.Game == game) return route;
            var other = FriendRouteOption(id, 3 - FriendOf(id).ChapterChoice);
            return other?.Game == game ? other : null;
        }

        private void SelectFriendRoute(TownFriend f, int choice)
        {
            var route = FriendRouteOption(f.Person, choice);
            var chapter = FriendChapter.For(f.Person);
            f.ChapterNearby = route != chapter.Personal && route != chapter.Work;
            f.ChapterChoice = choice;
            f.ChapterStartedDuring = RunningCityActivity?.Id;
            PassOnFriendInvitation(f.Person);
            RememberSocial(f.Person, chapter.Title + " · " + route.Answer);
        }

        // Only an explicit, successfully booked outing can revise the plan.
        private void ConfirmFriendPlan(string id, string game)
        {
            if (ChapterRoute(id) is { } current && current.Game != game && FriendPlanAt(id, game) != null)
            {
                SelectFriendRoute(Friend(id), 3 - FriendOf(id).ChapterChoice);
                Friend(id).ChapterStartedDuring = null;
            }
            if (InvitedGame(id) == game) PassOnFriendInvitation(id);
        }

        private string ChapterNeighbor(string id) => FriendOf(id) is { ChapterChoice: 1, ChapterLaterDay: > 0 }
            ? FriendChapter.For(id)?.Neighbor : null;

        private TownFriend ChapterWitness(string id)
        {
            if (FriendChapter.For(id) == null) return null;
            return _friends.Values.FirstOrDefault(f => !f.ChapterEchoRead && f.ChapterLaterDay > 0
                && ChapterNeighbor(f.Person) == id && Workshop.Usable(f.Person));
        }

        public string FriendChapterHint(string id)
        {
            if (!IsMet(id) || FriendChapter.For(id) is not FriendChapter chapter) return null;
            var f = FriendOf(id);
            if (ChapterRoute(id) is { } route) return route.Plan;
            if (f is { ChapterLaterDay: > 0, ChapterRead: false }) return ChosenRoute(f)?.Scene;
            if (ChapterWitness(id) is TownFriend witness)
                return CityPerson(witness.Person)?.Name + "跟我说了你们那天的事。";
            return ChapterToDiscuss(id)?.Opener;
        }

        public string FriendChapterMemory(string id)
        {
            var f = FriendOf(id);
            if (f?.ChapterLaterDay > 0 && ChosenRoute(f) is { } route)
                return FriendChapter.For(id).Title + " · " + (f.ChapterRead ? route.Later : route.Scene);
            return null;
        }

        // A witness remembers the incident even if the two residents already knew
        // each other or the player met the witness before this story began.
        private string FriendChapterChat(string id, out FriendChapter question)
        {
            question = null;
            var f = FriendOf(id);
            string line;
            if (f is { ChapterLaterDay: > 0, ChapterRead: false } && Clock.Today.TotalDays >= f.ChapterLaterDay
                && ChosenRoute(f) is { } route)
            {
                f.ChapterRead = true;
                line = route.Later;
            }
            else if (ChapterWitness(id) is TownFriend witness)
            {
                witness.ChapterEchoRead = true;
                line = FriendChapter.For(witness.Person).Echo;
            }
            else
            {
                question = ChapterToDiscuss(id);
                return question?.Question;
            }
            RememberSocial(id, line);
            return line;
        }

        public string AnswerFriendChapter(string id, FriendChapter chapter, int choice, bool remote)
        {
            if (chapter == null || choice is < 0 or > 2 || IsGameOver || !Workshop.Usable(id)
                || ChapterToDiscuss(id) != chapter
                || (remote ? RemoteConversationBlocker(id) != null : !CitySamePlace(id))) return null;
            var f = Friend(id);
            if (choice == 0)
            {
                f.ChapterDeferredDay = Clock.Today.TotalDays + 1;
                return "好，哪天有空再聊。";
            }
            SelectFriendRoute(f, choice);
            return ChosenRoute(f).Plan;
        }

        private bool FinishFriendChapter(TownFriend f, CityActivity a)
        {
            if (a == null || a.Id == f.ChapterStartedDuring || a.HasPartialSettlement && a.PartialSettlementProgress < 1
                || ChapterRoute(f.Person) is not FriendChapter.Route route) return false;
            var service = CityActivityService(a);
            if (route.Game != service.Id && route.Game != (service.LogicalId ?? service.Id)
                && !service.Id.StartsWith(route.Game + "_tier", StringComparison.Ordinal)) return false;
            var chapter = FriendChapter.For(f.Person);
            f.ChapterLaterDay = Clock.Today.TotalDays + 1;
            f.ChapterStartedDuring = null;
            f.ChapterReferralDue = f.ChapterChoice == 2;
            string name = CityPerson(f.Person).Name;
            string scene = $"{name}：“{route.Scene}”";
            if (ChapterNeighbor(f.Person) is string other && CityPerson(other) != null && Workshop.Usable(other))
            {
                var person = CityPersonState(f.Person);
                person.KnownRelations = person.KnownRelations.Union(new[] { other }).ToArray();
                scene += IsMet(other) ? $"  {CityPerson(other).Name}也听说了。" : $"  {name}想介绍你认识{CityPerson(other).Name}。";
            }
            f.Memory = chapter.Title + " · " + f.Memory;
            RememberSocial(f.Person, chapter.Title + " · " + route.Scene);
            a.EventSettlementNote = string.IsNullOrEmpty(a.EventSettlementNote) ? scene : a.EventSettlementNote + "\n" + scene;
            return true;
        }
    }
}
