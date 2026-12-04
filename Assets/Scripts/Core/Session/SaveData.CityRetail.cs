using System;

namespace PCShopSell.Core.Session
{
    [Serializable]
    public sealed class CityCompetition
    {
        public string Id, Kind, ShopId, SupplierId, ProductId, Response;
        public string RetailKind, RivalName, RivalPlaceId;
        public double RetainedDemand;
        public int StartDay, EndDay;
        public bool Announced, Ended;
        public string ObjectId, EmployeeId, EmployeeName;
        public int LeaseSignedDay;
        public bool Scheduled, PopupShown, PopupDue, Cancelled, StartApplied, FriendlyMitigation;
        public int RentPayments;
        public CompetitionPreparation[] Preparations = Array.Empty<CompetitionPreparation>();
        public void Record(CompetitionPreparation preparation)
        {
            int index = Preparations.Length;
            Array.Resize(ref Preparations, index + 1);
            Preparations[index] = preparation;
        }
        public CityCompetition Copy()
        {
            var copy = (CityCompetition)MemberwiseClone();
            copy.Preparations = Array.ConvertAll(Preparations ?? Array.Empty<CompetitionPreparation>(), item => item.Copy());
            return copy;
        }
    }
    [Serializable]
    public sealed class CompetitionPreparation
    {
        public string Id, Name, Target;
        public int Grade, Investment, Day;
        public long PaidCents;
        public CompetitionPreparation Copy() => (CompetitionPreparation)MemberwiseClone();
    }

    [Serializable]
    public sealed class CityRetailCounter { public string key; public int count; }
    public sealed partial class SaveData
    {
        public int cityRetailVersion, cityCompetitionSlot, cityCompetitionPlanningMonth;
        public CityCompetition[] cityCompetitions;
        public CityRetailCounter[] citySupplierPurchases, cityExpoModelPurchases;
    }
}
