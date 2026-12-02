using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using PCShopSell.Core.Session;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    internal sealed class SteamAchievementSync
    {
#if UNITY_STANDALONE_WIN
        private const int UserStatsStoredCallback = 1102, ResultOk = 1;
        private const double RetrySeconds = 15;
        private readonly HashSet<string> _queued = new(StringComparer.Ordinal);
        private readonly HashSet<string> _confirmed = new(StringComparer.Ordinal);
        private readonly HashSet<string> _staged = new(StringComparer.Ordinal);
        private uint _appId;
        private int _pipe;
        private IntPtr _stats;
        private bool _checkedConfiguration, _initialized, _awaitingStore;
        private double _nextAttempt, _storeDeadline;

        internal bool Connected => _stats != IntPtr.Zero;

        internal void Queue(string id)
        {
            if (!_confirmed.Contains(id)) _queued.Add(id);
        }

        internal void Update(GameSession session, double now)
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer || GameSession.FirstChapterTrial) return;
            if (!_checkedConfiguration)
            {
                _checkedConfiguration = true;
                var config = Resources.Load<TextAsset>("SteamAchievementsAppId");
                if (!uint.TryParse(config?.text.Trim(), out _appId) || _appId == 480) _appId = 0;
            }
            if (_appId == 0) return;

            if (!Connected && now >= _nextAttempt)
            {
                _nextAttempt = now + RetrySeconds;
                Connect();
            }
            if (!Connected) return;

            PumpCallbacks(now);
            if (_awaitingStore && now < _storeDeadline) return;
            if (now < _nextAttempt) return;
            _nextAttempt = now + RetrySeconds;

            if (session?.AchievementsEnabled == true)
                foreach (string id in session.EarnedAchievements) Queue(id);
            Submit(now);
        }

        private void Connect()
        {
            try
            {
                if (Native.InitFlat(IntPtr.Zero) != 0) return;
                _initialized = true;
                var utils = Native.Utils();
                if (utils == IntPtr.Zero || Native.AppId(utils) != _appId)
                {
                    Shutdown();
                    _appId = 0;
                    return;
                }

                var stats = Native.UserStats();
                _pipe = Native.GetPipe();
                if (stats == IntPtr.Zero || _pipe == 0)
                {
                    Shutdown();
                    return;
                }
                Native.InitDispatch();
                SteamWorkshop.Attach(_appId);
                _stats = stats;
                _nextAttempt = 0;
            }
            catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
            {
                Shutdown();
                _appId = 0;
                Debug.LogWarning("Steam 成就连接不可用：" + error.Message);
            }
        }

        private void Submit(double now)
        {
            // A staged achievement may already read as unlocked in Steam's memory.
            // Keep it queued until the store callback confirms it.
            if (_staged.Count == 0)
            {
                foreach (string id in _queued)
                {
                    if (!Native.GetAchievement(_stats, id, out bool earned)) continue;
                    if (earned) _confirmed.Add(id);
                    else if (Native.SetAchievement(_stats, id)) _staged.Add(id);
                }
                _queued.ExceptWith(_confirmed);
            }
            if (_staged.Count == 0) return;
            _awaitingStore = Native.StoreStats(_stats);
            _storeDeadline = now + 45;
        }

        private void PumpCallbacks(double now)
        {
            Native.RunFrame(_pipe);
            while (Native.GetCallback(_pipe, out var callback))
            {
                try
                {
                    if (callback.Id == 703) SteamWorkshop.HandleCall(_pipe, callback.Data, callback.Size);
                    if (callback.Id != UserStatsStoredCallback || callback.Size < 12 || callback.Data == IntPtr.Zero) continue;
                    var result = Marshal.PtrToStructure<StatsStored>(callback.Data);
                    if ((result.GameId & 0xffffffUL) != _appId || _staged.Count == 0) continue;
                    _awaitingStore = false;
                    if (result.Result == ResultOk)
                    {
                        _confirmed.UnionWith(_staged);
                        _queued.ExceptWith(_staged);
                        _staged.Clear();
                        _nextAttempt = now;
                    }
                    else
                    {
                        // Steam may revert local achievement values after a rejected store.
                        foreach (string id in _staged) Native.SetAchievement(_stats, id);
                        _nextAttempt = now + RetrySeconds;
                    }
                }
                finally { Native.FreeCallback(_pipe); }
            }
        }

        internal void Shutdown()
        {
            SteamWorkshop.Detach();
            if (_initialized) Native.Shutdown();
            _initialized = false;
            _stats = IntPtr.Zero;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 8)]
        private struct Callback
        {
            public int User, Id;
            public IntPtr Data;
            public int Size;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 8)]
        private struct StatsStored
        {
            public ulong GameId;
            public int Result;
        }

        private static class Native
        {
            private const string Dll = "steam_api64";

            [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "SteamAPI_InitFlat")]
            internal static extern int InitFlat(IntPtr message);
            [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "SteamAPI_Shutdown")]
            internal static extern void Shutdown();
            [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "SteamAPI_GetHSteamPipe")]
            internal static extern int GetPipe();
            [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "SteamAPI_SteamUtils_v011")]
            internal static extern IntPtr Utils();
            [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "SteamAPI_ISteamUtils_GetAppID")]
            internal static extern uint AppId(IntPtr utils);
            [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "SteamAPI_SteamUserStats_v013")]
            internal static extern IntPtr UserStats();
            [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "SteamAPI_ISteamUserStats_GetAchievement")]
            [return: MarshalAs(UnmanagedType.I1)]
            internal static extern bool GetAchievement(IntPtr stats, string id, [MarshalAs(UnmanagedType.I1)] out bool earned);
            [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "SteamAPI_ISteamUserStats_SetAchievement")]
            [return: MarshalAs(UnmanagedType.I1)]
            internal static extern bool SetAchievement(IntPtr stats, string id);
            [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "SteamAPI_ISteamUserStats_StoreStats")]
            [return: MarshalAs(UnmanagedType.I1)]
            internal static extern bool StoreStats(IntPtr stats);
            [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "SteamAPI_ManualDispatch_Init")]
            internal static extern void InitDispatch();
            [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "SteamAPI_ManualDispatch_RunFrame")]
            internal static extern void RunFrame(int pipe);
            [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "SteamAPI_ManualDispatch_GetNextCallback")]
            [return: MarshalAs(UnmanagedType.I1)]
            internal static extern bool GetCallback(int pipe, out Callback callback);
            [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "SteamAPI_ManualDispatch_FreeLastCallback")]
            internal static extern void FreeCallback(int pipe);
        }
#else
        internal bool Connected => false;
        internal void Queue(string id) { }
        internal void Update(GameSession session, double now) { }
        internal void Shutdown() { }
#endif
    }
}
