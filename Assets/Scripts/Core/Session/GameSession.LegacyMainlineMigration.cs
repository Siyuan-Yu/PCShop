using System;
using System.Linq;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        private static string CurrentMainlineId(string id) => id switch
        {
            "tender.invitation" => "capital.invitation",
            "tender.prepare" or "tender.trial" or "tender.decision" or "tender.fulfilment" => "capital.holdings",
            "tender.review" => "capital.review",
            _ => id
        };

        private static string CurrentAchievementId(string id) => id == "ACH_SUPPLY_TENDER" ? FourCapitalStakesAchievement : id;

        private void MigrateLegacyCapitalMainline()
        {
            // Pending, unshipped trial/contract orders have no remaining obligation. The normal delivery
            // flow settles shipments already dispatched, and completed history stays in the ledger.
            _brands.Orders = _brands.Orders.Where(order => order.Source is not ("trial" or "contract")
                || order.Shipped || order.Done).ToArray();

            string previousNode = _district.NodeId;
            bool legacyNode = previousNode?.StartsWith("tender.", StringComparison.Ordinal) == true;
            bool legacyCompletion = _district.Completed.Any(id => id?.StartsWith("tender.", StringComparison.Ordinal) == true);
            if (!legacyNode && !legacyCompletion) return;

            _district.NodeId = CurrentMainlineId(previousNode);
            _district.MeetingNodeId = CurrentMainlineId(_district.MeetingNodeId);
            if (_district.NodeId == "capital.holdings" && _district.MeetingNodeId == "capital.holdings") ClearDistrictMeeting();
            bool capitalHeld = _district.UnlockedTier >= 3 || CapitalStakeCount >= DistrictNarrativeCatalog.CapitalCompanyCount;
            _district.Completed = _district.Completed.Select(CurrentMainlineId).Distinct().Where(id =>
                (_district.UnlockedTier >= 3 || id != _district.NodeId) && (id != "capital.holdings" || capitalHeld)).ToArray();
            _district.Choices = _district.Choices.Select(choice =>
            {
                int separator = choice?.IndexOf(':') ?? -1;
                return separator < 0 ? choice : CurrentMainlineId(choice.Substring(0, separator)) + choice.Substring(separator);
            }).Distinct().ToArray();
        }
    }
}
