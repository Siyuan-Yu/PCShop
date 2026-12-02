using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace PCShopSell.Game.Runtime
{
    internal static class SteamWorkshop
    {
#if UNITY_STANDALONE_WIN
        private static IntPtr _ugc;
        private static uint _app;
        private static ulong _call;
        private static bool _creating;
        private static WorkshopLibrary.Item _item;
        private static string _staging;
        private static ulong _publishedId;
        internal static bool Ready => _ugc != IntPtr.Zero;
        internal static bool Busy => _call != 0;
        internal static string HubUrl => Ready ? $"https://steamcommunity.com/app/{_app}/workshop/" : null;
        internal static string Notice { get; private set; }

        internal static void Attach(uint app)
        {
            try { _ugc = Native.Ugc(); _app = app; }
            catch (EntryPointNotFoundException) { _ugc = IntPtr.Zero; }
        }

        internal static void Detach()
        {
            if (Busy) Notice = "Steam 连接已关闭。";
            _ugc = IntPtr.Zero; _call = 0; _item = null;
        }

        internal static IEnumerable<(ulong, string)> Installed()
        {
            if (!Ready) yield break;
            uint count = Math.Min(Native.Count(_ugc, false), 256u);
            if (count == 0) yield break;
            var ids = new ulong[(int)count];
            uint received = Native.List(_ugc, ids, count, false);
            for (int i = 0; i < Math.Min(count, received); i++)
            {
                var path = new byte[4096];
                if (!Native.InstallInfo(_ugc, ids[i], out _, path, (uint)path.Length, out _)) continue;
                int end = Array.IndexOf(path, (byte)0);
                if (end > 0) yield return (ids[i], Encoding.UTF8.GetString(path, 0, end));
            }
        }

        internal static string Publish(WorkshopLibrary.Item item)
        {
            if (!Ready || Busy || item.SteamId != 0) return "请使用 Steam 启动并等待当前上传完成。";
            if (string.IsNullOrEmpty(item.Pack.preview)) return "上传前请为作品指定一张预览图。";
            if (WorkshopLibrary.ValidateModels(item) is string invalid) return invalid;
            string localId = Path.Combine(item.Folder, "steam-published-id.txt");
            try
            {
                if (new FileInfo(Path.Combine(item.Folder, item.Pack.preview)).Length >= 1024 * 1024)
                    return "Steam 工坊预览图须小于 1 MB。";
                _staging = Path.Combine(WorkshopLibrary.LocalFolder, "..", "WorkshopUpload", Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(_staging);
                foreach (var file in System.Linq.Enumerable.Append(WorkshopLibrary.Files(item.Pack), "manifest.json"))
                    File.Copy(Path.Combine(item.Folder, file), Path.Combine(_staging, file));
                _item = item;
                _publishedId = File.Exists(localId) && new FileInfo(localId).Length <= 64
                    && ulong.TryParse(File.ReadAllText(localId), out var id) ? id : 0;
                if (_publishedId != 0) Submit();
                else
                {
                    _creating = true;
                    _call = Native.Create(_ugc, _app, 0);
                    if (_call == 0) Finish("Steam 未接受创建作品请求。");
                }
                return Busy ? "已提交 Steam，上传完成后可到工坊页面查看。" : Notice;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or EntryPointNotFoundException)
            { Finish("无法提交工坊作品：" + error.Message); return Notice; }
        }

        private static void Submit()
        {
            _creating = false;
            var handle = Native.Start(_ugc, _app, _publishedId);
            if (handle == ulong.MaxValue || !Native.SetTitle(_ugc, handle, _item.Pack.name)
                || !Native.SetDescription(_ugc, handle, string.IsNullOrWhiteSpace(_item.Pack.description) ? _item.Pack.name : _item.Pack.description)
                || !Native.SetContent(_ugc, handle, Path.GetFullPath(_staging))
                || !Native.SetPreview(_ugc, handle, Path.GetFullPath(Path.Combine(_staging, _item.Pack.preview)))
                || !Native.SetVisibility(_ugc, handle, 2)) { Finish("Steam 未接受作品内容。"); return; }
            _call = Native.Submit(_ugc, handle, "更新青湾作品");
            if (_call == 0) Finish("Steam 未接受上传请求。");
        }

        internal static void HandleCall(int pipe, IntPtr data, int size)
        {
            if (!Busy || size < 16 || data == IntPtr.Zero || (ulong)Marshal.ReadInt64(data) != _call) return;
            int callback = Marshal.ReadInt32(data, 8);
            int bytes = Marshal.ReadInt32(data, 12);
            if (callback != (_creating ? 3403 : 3404) || bytes < (_creating ? 17 : 5) || bytes > 128) return;
            IntPtr buffer = Marshal.AllocHGlobal(bytes);
            try
            {
                if (!Native.CallResult(pipe, _call, buffer, bytes, callback, out bool failed) || failed || Marshal.ReadInt32(buffer) != 1)
                { Finish("Steam 返回上传失败，请检查应用工坊设置和登录状态。"); return; }
                if (_creating)
                {
                    _publishedId = (ulong)Marshal.ReadInt64(buffer, 8);
                    File.WriteAllText(Path.Combine(_item.Folder, "steam-published-id.txt"), _publishedId.ToString());
                    if (Marshal.ReadByte(buffer, 16) != 0) { Finish("请先在 Steam 工坊接受用户协议，再上传此作品。"); return; }
                    Submit();
                }
                else Finish(Marshal.ReadByte(buffer, 4) != 0 ? "请在 Steam 工坊接受用户协议。" : "私密作品已上传，可在 Steam 工坊编辑可见性。");
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or EntryPointNotFoundException)
            { Finish("无法完成上传：" + error.Message); }
            finally { Marshal.FreeHGlobal(buffer); }
        }

        private static void Finish(string message)
        {
            Notice = message; _call = 0; _item = null;
            if (_staging != null && Directory.Exists(_staging))
            {
                try
                {
                    foreach (string path in Directory.EnumerateFiles(_staging)) File.Delete(path);
                    Directory.Delete(_staging);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            _staging = null;
        }

        private static class Native
        {
            private const string Dll = "steam_api64";
            [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "SteamAPI_SteamUGC_v021")] internal static extern IntPtr Ugc();
            [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "SteamAPI_ISteamUGC_GetNumSubscribedItems")] internal static extern uint Count(IntPtr ugc, [MarshalAs(UnmanagedType.I1)] bool disabled);
            [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "SteamAPI_ISteamUGC_GetSubscribedItems")] internal static extern uint List(IntPtr ugc, [Out] ulong[] ids, uint count, [MarshalAs(UnmanagedType.I1)] bool disabled);
            [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "SteamAPI_ISteamUGC_GetItemInstallInfo")]
            [return: MarshalAs(UnmanagedType.I1)] internal static extern bool InstallInfo(IntPtr ugc, ulong id, out ulong bytes, [Out] byte[] folder, uint size, out uint stamp);
            [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "SteamAPI_ISteamUGC_CreateItem")] internal static extern ulong Create(IntPtr ugc, uint app, int type);
            [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "SteamAPI_ISteamUGC_StartItemUpdate")] internal static extern ulong Start(IntPtr ugc, uint app, ulong id);
            [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "SteamAPI_ISteamUGC_SetItemTitle")]
            [return: MarshalAs(UnmanagedType.I1)] internal static extern bool SetTitle(IntPtr ugc, ulong update, [MarshalAs(UnmanagedType.LPUTF8Str)] string text);
            [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "SteamAPI_ISteamUGC_SetItemDescription")]
            [return: MarshalAs(UnmanagedType.I1)] internal static extern bool SetDescription(IntPtr ugc, ulong update, [MarshalAs(UnmanagedType.LPUTF8Str)] string text);
            [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "SteamAPI_ISteamUGC_SetItemContent")]
            [return: MarshalAs(UnmanagedType.I1)] internal static extern bool SetContent(IntPtr ugc, ulong update, [MarshalAs(UnmanagedType.LPUTF8Str)] string path);
            [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "SteamAPI_ISteamUGC_SetItemPreview")]
            [return: MarshalAs(UnmanagedType.I1)] internal static extern bool SetPreview(IntPtr ugc, ulong update, [MarshalAs(UnmanagedType.LPUTF8Str)] string path);
            [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "SteamAPI_ISteamUGC_SetItemVisibility")]
            [return: MarshalAs(UnmanagedType.I1)] internal static extern bool SetVisibility(IntPtr ugc, ulong update, int value);
            [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "SteamAPI_ISteamUGC_SubmitItemUpdate")] internal static extern ulong Submit(IntPtr ugc, ulong update, [MarshalAs(UnmanagedType.LPUTF8Str)] string text);
            [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "SteamAPI_ManualDispatch_GetAPICallResult")]
            [return: MarshalAs(UnmanagedType.I1)] internal static extern bool CallResult(int pipe, ulong call, IntPtr buffer, int bytes, int callback, [MarshalAs(UnmanagedType.I1)] out bool failed);
        }
#else
        internal static bool Ready => false;
        internal static bool Busy => false;
        internal static string HubUrl => null;
        internal static string Notice => null;
        internal static IEnumerable<(ulong, string)> Installed() => Array.Empty<(ulong, string)>();
        internal static string Publish(WorkshopLibrary.Item item) => "请使用 Windows Steam 版发布。";
#endif
    }
}
