using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private static bool CanShowWorkshopMenu =>
            !GameSession.FirstChapterTrial && Application.platform != RuntimePlatform.WebGLPlayer;

        private void OpenWorkshopManager()
        {
            bool current = _ctrl.Session != null && (!MainMenuOpen || _canResumeMainMenu);
            var selected = new HashSet<string>(current ? S.Workshop.Selected : _ctrl.WorkshopPacksForNewGame, StringComparer.Ordinal);
            var saved = current ? S.Workshop.Packs : Array.Empty<WorkshopPack>();
            List<WorkshopLibrary.Item> items = Scan();
            string notice = null;
            OpenWindow("创意工坊", 1000, 730, window =>
            {
                MenuTitle(window, "workshop");
                var actions = Ui.Row(window.Content, 44, 8);
                Ui.Size(Ui.Button(actions, GameText.Translate("打开本地作品目录"), () =>
                {
                    try { Directory.CreateDirectory(WorkshopLibrary.LocalFolder); Application.OpenURL(new Uri(WorkshopLibrary.LocalFolder).AbsoluteUri); }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { notice = e.Message; window.Rebuild(); }
                }), 0, 42, 1);
                Ui.Size(Ui.Button(actions, GameText.Translate("安装样板"), () =>
                {
                    try { notice = WorkshopLibrary.InstallExample() ? "样板已加入本地作品。" : "样板已安装。"; items = Scan(); }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { notice = e.Message; }
                    window.Rebuild();
                }), 0, 42, 1);
                Ui.Size(Ui.Button(actions, GameText.Translate("从样板新建草稿"), () =>
                {
                    try
                    {
                        var folder = WorkshopLibrary.CreateDraft();
                        items = Scan();
                        notice = "已创建草稿，可编辑其中的 manifest.json 和模型。";
                        Application.OpenURL(new Uri(folder).AbsoluteUri);
                    }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { notice = e.Message; }
                    window.Rebuild();
                }), 0, 42, 1);
                Ui.Size(Ui.Button(actions, GameText.Translate("刷新作品"), () => { items = Scan(); notice = SteamWorkshop.Notice; window.Rebuild(); }), 0, 42, 1);
                if (SteamWorkshop.HubUrl is string workshopUrl)
                    Ui.Size(Ui.Button(actions, GameText.Translate("打开 Steam 工坊"), () => Application.OpenURL(workshopUrl)), 0, 42, 1);
                if (!string.IsNullOrWhiteSpace(notice)) Line(window.Content, GameText.Dialogue(notice), 16, Ui.Accent);
                Line(window.Content, GameText.Translate(current ? "为当前存档启用作品" : "为下一次新游戏启用作品"), 19);

                foreach (var item in items)
                {
                    var pane = Ui.FlatPanel(window.Content, "WorkshopItem", Ui.FlatWell).rectTransform;
                    Ui.VList(pane, 5, 10);
                    var row = Ui.Row(pane, 62, 12);
                    var preview = WorkshopLibrary.Preview(item);
                    if (preview != null)
                    {
                        var view = Ui.Size(Ui.Rect(row, "作品预览"), 92, 58);
                        view.gameObject.AddComponent<RawImage>().texture = preview;
                    }
                    var details = Ui.Size(Ui.Rect(row, "作品信息"), 0, 58, 1);
                    Ui.VList(details, 3, 0);
                    Line(details, item.Name, 20);
                    Line(details, item.Error != null ? GameText.Translate(item.Error)
                        : GameText.Format("{0} · 第 {1} 版", GameText.Translate(item.SteamId == 0 ? "本地作品" : "Steam 订阅"), item.Pack.revision), 16, Ui.Dim);
                    if (item.Error != null) continue;
                    string id = item.Pack.id;
                    Ui.Size(Ui.Button(row, GameText.Translate(selected.Contains(id) ? "已选 · 取消" : "启用"), () =>
                    {
                        if (!selected.Remove(id))
                        {
                            if (selected.Count >= WorkshopContent.MaxPacks) notice = "这个存档的作品数量已达上限。";
                            else if (WorkshopLibrary.ValidateModels(item) is string invalid) notice = invalid;
                            else selected.Add(id);
                        }
                        window.Rebuild();
                    }, 17, Ui.SelectedButton(selected.Contains(id))), 120, 42);

                    if (!string.IsNullOrEmpty(item.Pack.description)) Para(pane, item.Pack.description, 17);
                    string contents = string.Join(GameText.Translate("、"), (item.Pack.shops ?? Array.Empty<WorkshopShop>()).Select(x => x.name)
                        .Concat((item.Pack.people ?? Array.Empty<WorkshopPerson>()).Select(x => x.name))
                        .Concat((item.Pack.cars ?? Array.Empty<WorkshopCar>()).Select(x => x.name)));
                    if (contents.Length > 0) Para(pane, contents, 16, Ui.Dim);
                    var modelFiles = WorkshopLibrary.Files(item.Pack).Where(f => f.EndsWith(".glb", StringComparison.Ordinal)).ToArray();
                    if (modelFiles.Length != 0)
                        Ui.Size(Ui.Button(pane, GameText.Translate("检查并预览模型"), () => OpenWorkshopModelPreview(item, modelFiles)), -1, 36);
                    if (item.SteamId == 0 && SteamWorkshop.Ready)
                        Ui.Size(Ui.Button(pane, GameText.Translate("上传为 Steam 私密作品"), () =>
                        {
                            notice = SteamWorkshop.Publish(item);
                            window.Rebuild();
                        }, interactable: !SteamWorkshop.Busy), -1, 36);
                }

                foreach (string id in selected)
                {
                    var pack = saved.FirstOrDefault(p => p.id == id);
                    if (items.Any(i => i.Error == null && i.Pack.id == id && (pack == null || WorkshopContent.Compatible(pack, i.Pack)))) continue;
                    var missing = Ui.Row(window.Content, 42, 8);
                    Ui.Size(Line(missing, GameText.Format("{0} · 缺少兼容版本", pack?.name ?? id), 17, Ui.Warn), 0, 42, 1);
                    Ui.Size(Ui.Button(missing, GameText.Translate("停用"), () => { selected.Remove(id); window.Rebuild(); }), 100, 40);
                }
                if (items.Count == 0) Line(window.Content, GameText.Translate("暂无作品。可安装样板。"), 17, Ui.Dim);
                Ui.Size(Ui.Button(window.Content, GameText.Translate(current ? "应用到当前存档" : "用于下一次新游戏"), () =>
                {
                    if (current)
                    {
                        notice = _ctrl.ApplyWorkshop(selected.ToArray());
                        if (notice != null) window.Rebuild();
                    }
                    else { _ctrl.WorkshopPacksForNewGame = selected.ToArray(); window.Close(); }
                }, 19, Ui.ButtonHot), -1, 48);
            }, holds: current);

            List<WorkshopLibrary.Item> Scan()
            {
                try
                {
                    var list = WorkshopLibrary.Scan();
                    foreach (var item in list.Where(item => item.Error == null && selected.Contains(item.Pack.id)))
                        item.Error = WorkshopLibrary.ValidateModels(item);
                    return list;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                { return new List<WorkshopLibrary.Item> { new WorkshopLibrary.Item { Folder = WorkshopLibrary.LocalFolder, Error = e.Message } }; }
            }
        }

        private void OpenWorkshopModelPreview(WorkshopLibrary.Item item, string[] models)
        {
            int index = 0;
            float angle = 20;
            WorkshopModelPreview current = null;
            OpenWindow("预览模型", 790, 640, window =>
            {
                current?.Dispose();
                current = null;
                Ui.Size(Ui.Choice(window.Content, models, index, value => { index = value; window.Rebuild(); }), -1, 42);
                try { current = new WorkshopModelPreview(Path.Combine(item.Folder, models[index])); }
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
                { Para(window.Content, GameText.Translate(error.Message), 19, Ui.Warn); return; }
                var image = Ui.Size(Ui.Rect(window.Content, "WorkshopModel"), -1, 420).gameObject.AddComponent<RawImage>();
                image.texture = current.Image;
                image.raycastTarget = false;
                current.Draw(angle);
                var buttons = Ui.Row(window.Content, 42, 8);
                Ui.Size(Ui.Button(buttons, GameText.Translate("左转"), () => current.Draw(angle -= 30)), 0, 40, 1);
                Ui.Size(Ui.Button(buttons, GameText.Translate("右转"), () => current.Draw(angle += 30)), 0, 40, 1);
            }, onClosed: () => current?.Dispose());
        }
    }
}
