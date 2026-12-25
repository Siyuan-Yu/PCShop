namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        // Only the outdoor activities use the walking scene. Keep the same five original
        // memory indices and the four later chapters when loading existing friendships.
        private static string SpecialtyVenue(ParkPlay play) => play switch
        {
            ParkPlay.Lamp or ParkPlay.Map or ParkPlay.Windows or ParkPlay.Rubbing or
            ParkPlay.Windup or ParkPlay.Button or ParkPlay.Lens or ParkPlay.Wheel => "oldmarket_visit",
            ParkPlay.Breath or ParkPlay.Fader or ParkPlay.Tuner or ParkPlay.Drums or
            ParkPlay.Echo or ParkPlay.Choir => "ktv",
            ParkPlay.Pairs or ParkPlay.Colours or ParkPlay.Lunch => "dinner",
            ParkPlay.Keeper or ParkPlay.PassBoard => CityLifeCatalog.FootballPenaltyId,
            ParkPlay.Float => "fishing",
            ParkPlay.Putt => "golf_pass_2h",
            _ => "hike"
        };

        private static TablePlan SpecialMeal(ParkPlay play, string topic, bool encore)
        {
            return play switch
            {
                ParkPlay.Lunch => new TablePlan(TablePlay.PassDish, encore ? 2 : 0, 0,
                    encore ? "先装豆腐，再把饭给我。" : "帮忙分餐吧，米饭先过来。", "一份饭一份菜，大家都能吃上热的。", topic, OutingRule.LunchBox),
                ParkPlay.Colours => new TablePlan(TablePlay.Snapshot, encore ? 0 : 1, 0,
                    encore ? "先拍棕色的肉饭，再找金色的豆腐。" : "先拍主菜上的绿色，再找金黄的豆腐。", "这两张颜色分得清，宝宝能认出来。", topic, OutingRule.FoodColours),
                _ => new TablePlan(TablePlay.Snapshot, encore ? 1 : 2, 0,
                    "按图卡的顺序拍，试试爷爷那套题。", "这下小朋友也能照着点菜了。", topic, OutingRule.FoodCards)
            };
        }

        private static string OutingServiceId(string game) => game == "football" ? CityLifeCatalog.FootballPenaltyId
            : game == "golf" ? "golf_pass_2h" : game;

        private static bool SameActivity(string game, string expected) => OutingServiceId(game) == expected;

        private LifeChange PersonalStop(string id, string game)
        {
            if (string.IsNullOrEmpty(id) || !MonthlyLife.TryGetValue(id, out var habits)
                || habits[5].Game != game || ChapterRoute(id) != null || PlannedScene(id) != null) return null;
            var plan = NewPlan(id);
            if (plan?.Game == game)
                return plan.Specialty.Play != ParkPlay.None ? plan : null;
            var f = FriendOf(id);
            if (f?.Game == game && f.LastSpecialty && game != "ktv") return null;
            return habits[LifePhase(id) >= 25 ? 7 : 5];
        }

        public WalkMoment VenueSpecialty(string id, string game) => PersonalStop(id,game)?.Specialty ?? default;

        // A single workbench is shared with cleaning. Never award a repair for a visit alone.
        public WalkMoment StallItem(CityActivity a)
        {
            if (!IsOldMarketVisit(a) || a.Participants.Length != 1 || IsCommunityMarketOuting(a)
                || a.CleanedVents != 0 || a.Participants[0].Phase != CityParticipantPhase.Participating) return default;
            var id = a.Participants[0].PersonId;
            if (a.StallPlay != ParkPlay.None && MonthlyLife.TryGetValue(id, out var list))
                return list[a.StallEncore ? 7 : 5].Specialty;
            if (RunningCityActivity != a || MarketStoryCompanion(a) != null) return default;
            return VenueSpecialty(id,"oldmarket_visit");
        }

        public bool FinishStallItem(CityActivity a, string partner, WalkMoment shown)
        {
            var item = StallItem(a);
            if (item.Play == ParkPlay.None || shown.Play != item.Play || shown.Encore != item.Encore
                || a.StallPlay != ParkPlay.None || a != RunningCityActivity || IsGameOver
                || CurrentPlace?.Id != a.VenueId || a.Participants[0].PersonId != partner || !CitySamePlace(partner)) return false;
            a.StallPlay = item.Play;
            a.StallEncore = item.Encore;
            if (CanBringTools(partner)) PlanFriendVisit(Friend(partner), false, sourceActivityId: a.Id, repair: true);
            return true;
        }

        private bool PerformedSpecialty(CityActivity a, LifeChange change)
        {
            switch (change.Game)
            {
                case "oldmarket_visit": return a.StallPlay == change.Specialty.Play && a.StallEncore == change.Specialty.Encore;
                case "ktv": return a.KaraokeSang && a.KaraokeAccuracy > 0 && a.ServiceChoice == 0;
                case CityLifeCatalog.FootballPenaltyId: return a.DuelFinished;
                case "fishing": case "golf_pass_2h": return UsedManualAttempts(a) > 0;
                case "dinner": return a.TablePlayed;
                default: return a.WalkHits > 0;
            }
        }
    }
}
