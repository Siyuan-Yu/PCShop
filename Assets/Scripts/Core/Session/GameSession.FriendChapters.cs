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
            return f?.Outings > 0 || Relation(id) >= 30 && (Flags.Contains("friends:handover") || QuestCompleted("hire")) ? chapter : null;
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

        public string FriendOutingPreference(string id) => SocialDestination(id) ?? PreferredOuting(id) ?? NextPastime(id);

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
            if (f is { ChapterLaterDay: > 0, ChapterRead: false })
                return Clock.Today.TotalDays >= f.ChapterLaterDay ? $"还记得「{chapter.Title}」吗？有下文了。" : ChosenRoute(f)?.Scene;
            if (f is { ProjectReplyDay: > 0 } && Clock.Today.TotalDays >= f.ProjectReplyDay)
                return $"「{Projects[id].Title}」有新消息了。";
            if (LifeHint(id) is string latest) return latest;
            if (ChapterWitness(id) is TownFriend witness)
                return CityPerson(witness.Person)?.Name + "跟我说了你们那天的事。";
            return NextProject(id)?.Ask ?? ChapterToDiscuss(id)?.Opener ?? PersonalInvitation(id);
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
                f.ProjectAskedDay = Clock.Today.TotalDays + 1;
                line = route.Later;
            }
            else if (LifeChat(id) is string latest) line = latest;
            else if (ProjectChat(f) is string projectLine) line = projectLine;
            else if (ChapterRoute(id) is { } pending && (!_cityTopicDay.TryGetValue(id + ":plan", out int reminded)
                     || reminded != Clock.Today.TotalDays))
            {
                _cityTopicDay[id + ":plan"] = Clock.Today.TotalDays;
                return pending.Plan;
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
                if (f.InvitationGame == "chapter") PassOnFriendInvitation(id);
                f.ChapterDeferredDay = Clock.Today.TotalDays + 1;
                return "好，哪天有空再聊。";
            }
            SelectFriendRoute(f, choice);
            return ChosenRoute(f).Plan;
        }

        // 赴约本身仍能增进交情。专属话题要真的聊过，才会解开故事和后续引荐。
        // 钓鱼、台球等靠实际游玩完成的路线仍按小游戏结算，不强加一次谈话。
        private bool LeftStoryForLater(TownFriend f, CityActivity a)
        {
            if (a == null || a.Id == f.ChapterStartedDuring || f.HeardSceneAt == a.Id ||
                ChapterRoute(f.Person) is not { } route) return false;
            var service = CityActivityService(a);
            if (service == null || !(route.Game == service.Id || route.Game == service.LogicalId
                || service.Id.StartsWith(route.Game + "_tier", StringComparison.Ordinal))) return false;
            if (route.Game == "oldmarket_visit") return true;
            if (route.Game is "dinner" or "ktv" or "park_walk" or "hike")
                return service.Choices.Length > service.ServiceCount;
            return false;
        }

        public FriendChapter.Route OutingStory(CityActivity activity, string id)
        {
            if (activity == null || string.IsNullOrEmpty(id) || activity.Participants.Length != 1
                || activity.Participants[0].PersonId != id || activity.Id == FriendOf(id)?.ChapterStartedDuring
                || ChapterRoute(id) is not FriendChapter.Route route) return null;
            var def = CityActivityService(activity);
            return def != null && (route.Game == def.Id || route.Game == def.LogicalId
                || def.Id.StartsWith(route.Game + "_tier", StringComparison.Ordinal)) ? route : null;
        }

        public string HearOutingStory(CityActivity activity, string id)
        {
            if (activity != RunningCityActivity || !CitySamePlace(id) || OutingStory(activity, id) is not { } story
                || FriendOf(id)?.HeardSceneAt == activity.Id) return null;
            Friend(id).HeardSceneAt = activity.Id;
            return story.Scene;
        }

        private bool FinishFriendChapter(TownFriend f, CityActivity a)
        {
            if (a == null || LeftStoryForLater(f, a) || a.Id == f.ChapterStartedDuring || a.HasPartialSettlement && a.PartialSettlementProgress < 1
                || ChapterRoute(f.Person) is not FriendChapter.Route route) return false;
            var service = CityActivityService(a);
            if (route.Game != service.Id && route.Game != (service.LogicalId ?? service.Id)
                && !service.Id.StartsWith(route.Game + "_tier", StringComparison.Ordinal)) return false;
            var chapter = FriendChapter.For(f.Person);
            f.ChapterLaterDay = Clock.Today.TotalDays + 1;
            f.ChapterStartedDuring = null;
            f.ChapterReferralDue = f.ChapterChoice == 2;
            string name = CityPerson(f.Person).Name;
            string scene = f.HeardSceneAt == a.Id && route.Game != "oldmarket_visit" ? $"和{name} · {chapter.Title}" : $"{name}：“{route.Scene}”";
            f.HeardSceneAt = null;
            // 保留人物关系，只有玩家在散步时明确提出的介绍才安排下次见面。
            string guest = !string.IsNullOrEmpty(f.ProposedGuest) && f.ProposedUntil >= Clock.Today.TotalDays
                && !IsMet(f.ProposedGuest) && Workshop.Usable(f.ProposedGuest) ? f.ProposedGuest : ChapterNeighbor(f.Person);
            if (f.ChapterChoice == 1 && guest is string other && CityPerson(other) != null && Workshop.Usable(other))
            {
                var person = CityPersonState(f.Person);
                person.KnownRelations = person.KnownRelations.Union(new[] { other }).ToArray();
                if (other == f.ProposedGuest && !IsMet(other))
                    scene += $"  {name}会帮你约{CityPerson(other).Name}。";
            }
            f.Memory = chapter.Title + " · " + f.Memory;
            RememberSocial(f.Person, chapter.Title + " · " + route.Scene);
            a.EventSettlementNote = string.IsNullOrEmpty(a.EventSettlementNote) ? scene : a.EventSettlementNote + "\n" + scene;
            return true;
        }
    }
}
