using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace SpTrainer
{
    /// <summary>
    /// 关卡就绪检测 + 补丁重装。
    /// 关键问题：Harmony 在补丁方法上打的是“已编译一次”的存根，关卡切换后 Unity 可能重建
    /// 了部分实例，因此每次进入关卡都要重新确认补丁状态并重打一次。
    /// </summary>
    internal static class LevelWatcher
    {
        private static object _lastLevel;
        private static float _next;
        private static int _levelCount;

        internal static void Tick()
        {
            if (Time.realtimeSinceStartup < _next) return;
            _next = Time.realtimeSinceStartup + 1f;

            object level = GameRefs.Level;
            if (level == null) return;
            if (ReferenceEquals(level, _lastLevel)) return;

            _lastLevel = level;
            _levelCount++;
            Log.Write("=== level loaded #" + _levelCount + ": " + level.GetType().Name + " ===");
            HarmonyLoader.ForceReinstall();
        }
    }

    /// <summary>Harmony 补丁的安装/重装/卸载，带完整日志。</summary>
    internal static class HarmonyLoader
    {
        private static Harmony _harmony;
        private static int _installs;

        internal static int Installs { get { return _installs; } }

        internal static void Verify()
        {
            try
            {
                Assembly game = null;
                foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (a.GetName().Name == "Assembly-CSharp") { game = a; break; }
                }
                int types = 0;
                try { types = game == null ? 0 : game.GetTypes().Length; } catch { types = -1; }
                Log.Write("verify: game=" + (game == null ? "MISSING" : "ok") + " types=" + types +
                          " harmony=" + typeof(Harmony).Assembly.GetName().Version);
            }
            catch (Exception ex) { Log.Write("verify failed: " + ex.Message); }
        }

        /// <summary>首次安装（插件 Awake 后调用一次）。</summary>
        internal static bool TryInstall()
        {
            if (_harmony != null) return true;
            return Install("first");
        }

        /// <summary>进关卡后无条件重装一次，确保新生成的实例也走补丁。</summary>
        internal static void ForceReinstall()
        {
            Install("level");
        }

        private static bool Install(string reason)
        {
            Assembly game = null;
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (a.GetName().Name == "Assembly-CSharp") { game = a; break; }
            }
            if (game == null)
            {
                Log.Write("install skipped: no game assembly yet");
                return false;
            }
            if (_harmony != null)
            {
                try { _harmony.UnpatchSelf(); } catch { }
            }
            _harmony = new Harmony("com.sptrainer.simpleplanes");
            _installs++;
            Patcher.Applied.Clear();
            Patcher.Failed.Clear();

            Log.Write("--- patch install #" + _installs + " (" + reason + "): " + HookCatalog.All.Count + " hooks ---");
            foreach (HookSpec spec in HookCatalog.All)
            {
                try
                {
                    spec.Apply(_harmony, game);
                }
                catch (Exception ex)
                {
                    string message = spec.Label + " :: " + ex.GetType().Name + " " + ex.Message;
                    if (!Patcher.Failed.Contains(message)) Patcher.Failed.Add(message);
                    Log.Write("PATCH FAIL " + message);
                }
            }
            Log.Write("--- patch summary: applied=" + Patcher.Applied.Count + " failed=" + Patcher.Failed.Count + " ---");
            return true;
        }

        internal static void Unpatch()
        {
            if (_harmony == null) return;
            try { _harmony.UnpatchSelf(); } catch { }
            _harmony = null;
        }
    }

    internal static class Patcher
    {
        internal static readonly List<string> Applied = new List<string>();
        internal static readonly List<string> Failed = new List<string>();

        internal static Type FindType(string fullName)
        {
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (a.GetName().Name != "Assembly-CSharp") continue;
                try
                {
                    Type t = a.GetType(fullName, false);
                    if (t != null) return t;
                }
                catch { }
                try
                {
                    string shortName = fullName.Substring(fullName.LastIndexOf('.') + 1);
                    foreach (Type t in a.GetTypes())
                    {
                        if (t.Name == shortName) return t;
                    }
                }
                catch (ReflectionTypeLoadException ex)
                {
                    foreach (Type t in ex.Types)
                    {
                        if (t != null && t.Name == fullName.Substring(fullName.LastIndexOf('.') + 1)) return t;
                    }
                }
                catch { }
            }
            return null;
        }
    }
}
