using System;
using System.IO;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;

namespace PCShopSell.Game
{
    public sealed partial class GameController
    {
        internal string[] WorkshopPacksForNewGame { get; set; } = Array.Empty<string>();

        internal string ApplyWorkshop(string[] selected)
        {
            if (Session == null || Session.IsCityLifeTest || !Session.CanSave || Session.Trip != null)
                return "请结束旅行或当前活动后再更改存档的工坊作品。";
            try
            {
                var snapshot = Session.CreateSave();
                snapshot.savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
                snapshot.saveCampaignId = _saveCampaignId;
                SaveStore.BackupBeforeWorkshopChange(snapshot, ActiveSaveSlot);
                snapshot.workshopSelected = selected;
                var next = GameSession.Load(City, snapshot, WorkshopLibrary.Installed(selected));
                var previous = WorkshopContent.Active;
                WorkshopContent.Activate(next.Workshop);
                try
                {
                    if (!SaveStore.TrySave(next, ActiveSaveSlot, automatic: ActiveSaveSlot == 0, campaignId: _saveCampaignId))
                    {
                        next.Dispose();
                        return SaveStore.LastSaveMessage;
                    }
                }
                finally { WorkshopContent.Activate(previous); }
                StartSession(next, ActiveSaveSlot, _saveCampaignId);
                Ui.Toast(next.Workshop.AllAvailable ? "工坊设置已应用，已保留修改前的存档。" : "工坊设置已应用，缺失内容已保留记录。");
                return null;
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
            { return "无法应用工坊设置：" + error.Message; }
        }
    }
}
