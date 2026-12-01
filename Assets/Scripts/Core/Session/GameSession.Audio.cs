using System;

namespace PCShopSell.Core.Session
{
    public enum SessionAudioCue
    {
        DaySettle, CashRegister, OrderPlaced, OrderDone, OrderExpired, Hire, Doorbell, ParcelDrop, Heart, StockRally, StockDrop
    }

    public sealed partial class GameSession
    {
        public event Action<SessionAudioCue> AudioCue;
    }
}
