using System;
using System.Collections.Generic;

namespace PCShopSell.Core.Session
{
    [Serializable] public sealed class StockQuote
    {
        public long Minute, PriceCents;
        public StockQuote Copy() => (StockQuote)MemberwiseClone();
    }
    public enum ListedOutletNewsKind { None, WeeklyReport, PaymentWarning, PaymentRecovered, Delisted, Reopened, Listed }
    [Serializable] public sealed class StockNews
    {
        public string StockId, Headline, Detail;
        public long Minute;
        public int ForecastDirection;
        public ListedOutletNewsKind OutletKind;
        public long OutletValueCents;
        public ListedOutletTradingDay OutletReport;
        public StockNews Copy()
        {
            var copy = (StockNews)MemberwiseClone();
            copy.OutletReport = OutletReport?.Copy();
            return copy;
        }
    }

    [Serializable] public sealed class StockMarketCycle
    {
        public int ForecastDay, ForecastDirection, MarketDirection;
        public int TradingDays, RemainingDays;
        public double ReferencePrice;
        public bool ForecastAnnounced;
        public StockMarketCycle Copy() => (StockMarketCycle)MemberwiseClone();
    }
    public enum StockExecutionKind { Buy, Sell, Short, Cover, ForcedCover }

    [Serializable] public struct StockExecution
    {
        public string StockId;
        public StockExecutionKind Kind;
        public long Minute, PriceCents, Units;
    }

    [Serializable] public sealed class StockMarketState
    {
        public const int ExecutionHistoryVersion = 2;
        public int Version = ExecutionHistoryVersion;
        public int CompanyEventSeed;
        public long OpeningReportAt;
        public long OpeningReportBeforeCents, OpeningReportAfterCents;
        public long LastMinute=-1, IndexPriceCents=10000, IndexPreviousCloseCents=10000, IndexAvailableUnits=40000;
        public bool IndexWatched;
        public StockQuote[] IndexQuotes=Array.Empty<StockQuote>();
        public StockNews[] News=Array.Empty<StockNews>();
        public StockMarketCycle Cycle;
        public List<StockExecution> Executions = new List<StockExecution>();
        public StockMarketState Copy() => new StockMarketState {Version=Version,LastMinute=LastMinute,IndexPriceCents=IndexPriceCents,
            IndexPreviousCloseCents=IndexPreviousCloseCents,IndexAvailableUnits=IndexAvailableUnits,IndexWatched=IndexWatched,CompanyEventSeed=CompanyEventSeed,
            IndexQuotes=Array.ConvertAll(IndexQuotes??Array.Empty<StockQuote>(),q=>q.Copy()),News=Array.ConvertAll(News??Array.Empty<StockNews>(),n=>n.Copy()),
            OpeningReportAt = OpeningReportAt, OpeningReportBeforeCents = OpeningReportBeforeCents, OpeningReportAfterCents = OpeningReportAfterCents,
            Cycle=Cycle?.Copy(), Executions = Executions == null ? new List<StockExecution>() : new List<StockExecution>(Executions) };
    }
}
