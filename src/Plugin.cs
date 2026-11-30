using System;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using UnityEngine;

namespace SpTrainer
{
    /// <summary>BepInEx 5 plugin entry point for the SimplePlanes trainer.</summary>
    [BepInPlugin("com.sptrainer.simpleplanes", "SimplePlanes Trainer", "1.0.0")]
    public sealed class TrainerPlugin : BaseUnityPlugin
    {
        internal static TrainerPlugin Instance;
        internal static ManualLogSource Source;
        private GameObject _host;

        private void Awake()
        {
            Instance = this;
            Source = Logger;
            Log.Write("plugin Awake called");
            try
            {
                Log.Write("harmony version " + typeof(HarmonyLib.Harmony).Assembly.GetName().Version);
                Log.Write("game assemblies: " + CountGameAssemblies());
                GameRefs.Init();
                TrainerSettings.Load();
                _host = new GameObject("SimplePlanesTrainer");
                DontDestroyOnLoad(_host);
                _host.hideFlags = HideFlags.HideAndDontSave;
                Log.Write("host created");
                _host.AddComponent<HookInstaller>();
                Log.Write("HookInstaller added");
                _host.AddComponent<AircraftTracker>();
                Log.Write("AircraftTracker added");
                _host.AddComponent<Updater>();
                Log.Write("Updater added");
                _host.AddComponent<SelfTest>();
                Log.Write("SelfTest added");
                Log.Write("plugin Awake complete");
            }
            catch (Exception ex)
            {
                Log.Write("plugin Awake failed: " + ex);
            }
        }

        private static int CountGameAssemblies()
        {
            int count = 0;
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (a.GetName().Name == "Assembly-CSharp") count++;
            }
            return count;
        }
    }

    /// <summary>Component that installs the Harmony hooks on its first update.</summary>
    internal sealed class HookInstaller : MonoBehaviour
    {
        private bool _installed;

        private void Start()
        {
            Log.Write("HookInstaller.Start");
            try
            {
                _installed = HarmonyLoader.TryInstall();
                Log.Write("HookInstaller done=" + _installed);
            }
            catch (Exception ex)
            {
                Log.Write("HookInstaller failed: " + ex);
                _installed = true;
            }
        }

        private void Update()
        {
            if (_installed) return;
            try { _installed = HarmonyLoader.TryInstall(); }
            catch (Exception ex) { Log.Write("HookInstaller retry failed: " + ex); _installed = true; }
        }
    }
}
