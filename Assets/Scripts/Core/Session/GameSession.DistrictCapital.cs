using System;
using System.Linq;
using PCShopSell.Core.Common;

namespace PCShopSell.Core.Session
{
    public readonly struct CapitalStake
    {
        public readonly CityEquityDefinition Company;
        public readonly double Ratio;
        public readonly long MissingShares;
        public readonly Money Estimate;
        public bool Reached => MissingShares == 0;

        public CapitalStake(CityEquityDefinition company, double ratio, long missingShares, Money estimate)
        {
            Company = company;
            Ratio = ratio;
            MissingShares = missingShares;
            Estimate = estimate;
        }
    }

    public sealed partial class GameSession
    {
        private const string FourCapitalStakesAchievement = "ACH_FOUR_STAKES";
        public bool DistrictCapitalActive => _district.Chapter == 3 && DistrictAccessTier < 3
            && CurrentDistrictNode != null;
        public bool IsCapitalStakeCompany(string ticker) => CityInvestments.Get(ticker) != null
            && ListedCompanyOf(ticker) == null
            && StockState(ticker) is { Delisted: false, PendingListing: false };

        private long CapitalSharesMissing(CompanyGovernance company)
        {
            long needed = (long)Math.Ceiling(company.TotalShares * (decimal)DistrictNarrativeCatalog.CapitalStakeThreshold);
            return Math.Max(0, needed - ShareholderShares(company, PlayerShareholderId));
        }

        public int CapitalStakeCount => GovernanceCompanies.Count(company =>
            IsCapitalStakeCompany(company.Ticker) && CapitalSharesMissing(company) == 0);

        public CapitalStake[] CapitalStakeProgress() => GovernanceCompanies
            .Where(company => IsCapitalStakeCompany(company.Ticker)).Select(company =>
            {
                long missing = CapitalSharesMissing(company);
                return new CapitalStake(CityInvestments.Get(company.Ticker), ShareholderRatio(company, PlayerShareholderId),
                    missing, CityInvestmentPrice(company.Ticker) * missing);
            }).OrderByDescending(stake => stake.Reached).ThenByDescending(stake => stake.Ratio).ToArray();

        public string GetCapitalStakeBlocker(Func<string, object[], string> format = null)
        {
            int held = CapitalStakeCount, target = DistrictNarrativeCatalog.CapitalCompanyCount;
            return held >= target ? null : DistrictCopy(format, "现有 {0}/{1} 家，还差 {2} 家", held, target, target - held);
        }

        private void RecordCapitalStakeChange(CompanyGovernance company)
        {
            if (!IsCapitalStakeCompany(company.Ticker) || CapitalSharesMissing(company) != 0) return;
            if (HasAchievement(FourCapitalStakesAchievement) && _district.NodeId != "capital.holdings") return;
            if (CapitalStakeCount < DistrictNarrativeCatalog.CapitalCompanyCount) return;
            RecordAchievement(FourCapitalStakesAchievement);
            if (_district.NodeId == "capital.holdings") CompleteDistrictNode();
        }

        public bool ReleaseCapitalReviewAppointment()
        {
            if (_district.NodeId != "capital.review" || _district.MeetingNodeId != _district.NodeId) return false;
            ClearDistrictMeeting();
            return true;
        }
    }
}
