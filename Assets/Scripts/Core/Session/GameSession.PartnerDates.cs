using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        private const string PartnerDatePrefix = "partner-date-v1:";
        private const string PartnerDateActivityChoice = "partner-date-choice:";

        public static PartnerDateChapter PartnerDateChapterFor(string person, int chapter) => PartnerDateCatalog.Chapter(person, chapter);

        public string PartnerDateVisualVariant(string person) => person == "keeper_phone"
            ? ReadMomentChoice(person, false) switch { 0 => "sun", 1 => "stars", _ => null } : null;

        public string PartnerDateReplayVariant(string person, int chapter)
        {
            string prefix = "partner-date-visual:" + person + ":" + chapter + ":";
            string saved = Flags.FirstOrDefault(f => f.StartsWith(prefix, StringComparison.Ordinal));
            if (saved == null) return PartnerDateVisualVariant(person);
            string variant = saved.Substring(prefix.Length);
            return variant is "sun" or "stars" ? variant : null;
        }

        public string NextPartnerDateHint(string person, Func<string, string, string> format = null)
        {
            if (!IsPlayerPartner(person) || RelationshipIllustrationTitle(person) == null) return null;
            var memories = PartnerDateMemories(person).ToArray();
            int chapter = memories.Any(m => m.Chapter == 0) ? 1 : 0;
            if (memories.Any(m => m.Chapter == chapter)) return null;
            var scene = PartnerDateCatalog.Chapter(person, chapter);
            var moment = RelationshipMoments.For(person);
            if (scene == null || moment == null) return null;
            var activity = CityLifeCatalog.Activity(RelationshipStoryCatalog.For(person)?.ActivityId ?? moment?.Activity);
            if (activity == null) return null;
            return format == null ? scene.Title + " · " + activity.Name : format(scene.Title, activity.Name);
        }

        public sealed class PartnerDateMemory
        {
            public readonly string PersonId, OpeningRecall;
            public readonly int Chapter, Choice, Day;
            public PartnerDateChapter Scene => PartnerDateCatalog.Chapter(PersonId, Chapter);

            internal PartnerDateMemory(string person, int chapter, int choice, int day, string recall)
            {
                PersonId = person;
                Chapter = chapter;
                Choice = choice;
                Day = day;
                OpeningRecall = recall;
            }
        }

        public IEnumerable<PartnerDateMemory> PartnerDateMemories(string person)
        {
            if (person == null) yield break;
            string prefix = PartnerDatePrefix + person + ":";
            // These flags are included in existing saves; opening recall is a snapshot, not a later relationship state.
            foreach (string flag in Flags.Where(f => f.StartsWith(prefix, StringComparison.Ordinal)).OrderBy(f => f, StringComparer.Ordinal))
            {
                var parts = flag.Substring(prefix.Length).Split(':');
                if (parts.Length != 4 || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int chapter)
                    || !int.TryParse(parts[1], out int choice) || choice is < 0 or > 1
                    || !int.TryParse(parts[2], out int day) || day < 0 || PartnerDateCatalog.Chapter(person, chapter) == null) continue;
                string recall;
                try { recall = Encoding.UTF8.GetString(Convert.FromBase64String(parts[3])); }
                catch (FormatException) { continue; }
                yield return new PartnerDateMemory(person, chapter, choice, day, recall);
            }
        }

        private string FirstPartnerDateRecall(string person)
        {
            if (_relationshipStories.TryGetValue(person, out var story) && story.OutingAnswer > 0)
            {
                var responses = RelationshipStoryCatalog.ResponsesFor(person);
                if (story.OutingAnswer <= responses.Length) return responses[story.OutingAnswer - 1].Recall;
            }
            var moment = RelationshipMoments.For(person);
            int choice = ReadMomentChoice(person, true);
            if (moment != null && choice >= 0)
            {
                string dateRecall = moment.Response(true, choice).Recall;
                int friendChoice = ReadMomentChoice(person, false);
                string friendRecall = friendChoice >= 0 ? moment.Response(false, friendChoice).Recall : null;
                if (!string.IsNullOrEmpty(dateRecall))
                    return !string.IsNullOrEmpty(friendRecall) ? friendRecall + "\n" + dateRecall : dateRecall;
            }
            choice = ReadMomentChoice(person, false);
            if (moment != null && choice >= 0 && !string.IsNullOrEmpty(moment.Response(false, choice).Recall))
                return moment.Response(false, choice).Recall;
            return "";
        }

        public (string PersonId, int Chapter, PartnerDateChapter Scene, string Recall) PartnerDate(CityActivity activity)
        {
            string person = MomentPerson(activity);
            if (person == null || !IsPlayerPartner(person) || !IsRomanceCandidate(person)
                || activity.Choices.Contains(PersonalMomentChoice)
                || activity.Choices.Any(c => c.StartsWith(PartnerDateActivityChoice, StringComparison.Ordinal))) return default;
            var moment = RelationshipMoments.For(person);
            if (moment == null || !MatchesPersonalActivity(moment, activity.DefinitionId)
                || RelationshipIllustrationTitle(person) == null) return default;
            if (Flags.Contains("personal-moment-date-day:" + person + ":" + Clock.Today.TotalDays)) return default;
            // Finish the existing first personal moment / story before offering its continuation.
            if (PersonalMoment(activity).PersonId != null || RelationshipStoryOutingDialogue(activity, person) != null) return default;
            var memories = PartnerDateMemories(person).ToArray();
            int chapter = memories.Any(m => m.Chapter == 0) ? 1 : 0;
            if (memories.Any(m => m.Chapter == chapter || m.Day >= Clock.Today.TotalDays)) return default;
            // Do not consume the first and next chapter on the day the original story finishes.
            if (_relationshipStories.TryGetValue(person, out var story) && story.OutingCompleted
                && story.OutingCompletedDay >= Clock.Today.TotalDays) return default;
            var scene = PartnerDateCatalog.Chapter(person, chapter);
            if (scene == null) return default;
            if (chapter == 0) return (person, chapter, scene, FirstPartnerDateRecall(person));

            var previous = memories.First(m => m.Chapter == 0);
            string recall = HasHeardPartnerDateFollowUp(previous) ? "" : previous.Scene.Reply(previous.Choice).Recall;
            return (person, chapter, scene, recall);
        }

        public bool FinishPartnerDateScene(CityActivity activity, string person, int chapter, int choice, string recall)
        {
            var available = PartnerDate(activity);
            if (recall == null || choice is < 0 or > 1 || available.PersonId != person || available.Scene == null
                || available.Chapter != chapter || available.Recall != recall) return false;
            string encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(recall));
            activity.Choices = activity.Choices.Append(PartnerDateActivityChoice + person + ":" + chapter + ":" + choice + ":" + encoded).ToArray();
            return true;
        }

        private void CompletePartnerDate(CityActivity activity)
        {
            if (IsGameOver || !activity.EntryPaid || !activity.RewardApplied || activity.State != CityActivityPhase.Completed
                || CurrentPlace?.Id != activity.VenueId || activity.Participants.Length != 1) return;
            var participant = activity.Participants[0];
            string person = participant.PersonId;
            if (participant.Phase != CityParticipantPhase.Participating || !CitySamePlace(person) || !IsPlayerPartner(person)) return;
            string prefix = PartnerDateActivityChoice + person + ":";
            string pending = activity.Choices.FirstOrDefault(c => c.StartsWith(prefix, StringComparison.Ordinal));
            if (pending == null) return;
            var parts = pending.Substring(prefix.Length).Split(':');
            if (parts.Length != 3 || !int.TryParse(parts[0], out int chapter) || !int.TryParse(parts[1], out int choice)
                || choice is < 0 or > 1 || PartnerDateCatalog.Chapter(person, chapter) is not PartnerDateChapter scene) return;
            var memories = PartnerDateMemories(person).ToArray();
            if (memories.Any(m => m.Chapter == chapter || m.Day >= Clock.Today.TotalDays)
                || chapter == 1 && !memories.Any(m => m.Chapter == 0)) return;
            try { Convert.FromBase64String(parts[2]); }
            catch (FormatException) { return; }
            Flags.Add(PartnerDatePrefix + person + ":" + chapter + ":" + choice + ":" + Clock.Today.TotalDays + ":" + parts[2]);
            Flags.Add("partner-date-visual:" + person + ":" + chapter + ":" + (PartnerDateVisualVariant(person) ?? "original"));
            if (chapter == 1 && parts[2].Length > 0) Flags.Add(PartnerDateFollowUpKey(person, 0));
            RememberSocial(person, $"「{scene.Title}」 · {scene.Reply(choice).Label}");
        }

        private static string PartnerDateFollowUpKey(string person, int chapter) =>
            $"partner-date-follow-up:{person}:{chapter}";

        private bool HasHeardPartnerDateFollowUp(PartnerDateMemory memory) =>
            Flags.Contains(PartnerDateFollowUpKey(memory.PersonId, memory.Chapter))
            || Flags.Contains($"partner-date-recalled:{memory.PersonId}:{memory.Chapter + 1}");

        private string TryPartnerDateFollowUp(string person)
        {
            if (!IsPlayerPartner(person)) return null;
            var memory = PartnerDateMemories(person).OrderByDescending(m => m.Chapter).FirstOrDefault();
            if (memory == null || memory.Day >= Clock.Today.TotalDays || HasHeardPartnerDateFollowUp(memory)) return null;
            Flags.Add(PartnerDateFollowUpKey(person, memory.Chapter));
            return memory.Scene.Reply(memory.Choice).Recall;
        }
    }
}
