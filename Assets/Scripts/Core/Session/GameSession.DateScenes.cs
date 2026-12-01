using System;
using System.Collections.Generic;
using System.Linq;

namespace PCShopSell.Core.Session
{
    public enum DateScene { Dinner, Cinema, Dock, Walk, Duet, Confession, Rabbit, Melody }

    public sealed partial class GameSession
    {
        // The first performance preserves its details. Film screenings can be collected by theatre and genre.
        private static string ScenePrefix(DateScene scene, string person) => $"date-cg:{scene}:{person}:";
        public IEnumerable<string> DateMemories(DateScene scene, string person)
        {
            string prefix = ScenePrefix(scene, person);
            bool found = false;
            foreach (string flag in Flags.Where(f => f.StartsWith(prefix, StringComparison.Ordinal)).OrderBy(f => f, StringComparer.Ordinal))
            {
                found = true;
                yield return flag.Substring(prefix.Length);
            }

            // Older saves can replay a documented confirmation without playing it again on load or reconciliation.
            if (!found && scene == DateScene.Confession && IsRomanceCandidate(person)
                && _socialMemories.Any(m => m.PersonId == person && m.Text == "你们确认了恋爱关系。"))
                yield return RelationshipStoryCatalog.For(person)?.PartnerReply ?? AcceptedConfessionLine(person);
        }

        public bool HasDateMemory(DateScene scene, string person, string detail) =>
            scene == DateScene.Cinema ? Flags.Contains(ScenePrefix(scene, person) + detail) : DateMemories(scene, person).Any();

        public void RememberDateScene(DateScene scene, string person, string detail, bool responded = false)
        {
            if (person == null || detail == null || HasDateMemory(scene, person, detail)) return;
            Flags.Add(ScenePrefix(scene, person) + detail);
            if (responded) Flags.Add($"date-response:{scene}:{person}:{detail}");
        }

        public bool RespondedInScene(DateScene scene, string person, string detail) =>
            Flags.Contains($"date-response:{scene}:{person}:{detail}");

        public string DateHandReply(string person) => PartnerMomentReply(person, true) ?? "好。就这样牵一会儿吧。";

        public (DateScene Scene, string Person, string Detail)? PendingDateScene { get; private set; }
        public void DismissPendingDateScene() => PendingDateScene = null;

        private void QueueDateScene(DateScene scene, string person, string detail)
        {
            if (HasDateMemory(scene, person, detail)) return;
            RememberDateScene(scene, person, detail);
            PendingDateScene = (scene, person, detail);
        }

        private void RememberMarketReturn(CityActivity activity)
        {
            const string person = "keeper_phone";
            if (!IsOldMarketVisit(activity) || activity.VenueId != OldMarketVenueId || !CanTalkToActivityPartner(activity)
                || ActivityPartnerId(activity) != person || activity.Choices.Contains(PersonalMomentChoice)) return;
            int cloth = ReadMomentChoice(person, false);
            int stitching = ReadMomentChoice(person, true);
            if (cloth < 0 && stitching < 0) return;
            QueueDateScene(DateScene.Rabbit, person, cloth + "/" + stitching);
        }
    }
}
