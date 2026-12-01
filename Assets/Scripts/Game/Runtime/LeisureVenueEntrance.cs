using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    internal static class LeisureVenueEntrance
    {
        private const string CabinetPrefix = "PachinkoCabinet_";
        internal const string Reception = "LeisureReception";
        internal const string Counter = "ServiceCounter";
        internal const int PachinkoCabinetCount = 3;

        internal static string CabinetName(int machine) => CabinetPrefix + machine;
        internal static Transform PachinkoCabinet(Transform interior, int machine) => interior.Find(CabinetName(machine));
    }
}
