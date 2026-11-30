using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Events;
using UObject = UnityEngine.Object;

namespace SpTrainer
{
    internal static class Bootstrap
    {
        internal const string Version = "1.0.0";
    }

    internal static class Log
    {
        private static readonly object Gate = new object();
        private static string _path;
        private static BepInEx.Logging.ManualLogSource _source;

        internal static void Write(string message)
        {
            try
            {
                lock (Gate)
                {
                    if (_path == null) _path = Path.Combine(Application.persistentDataPath, "Trainer.log");
                    File.AppendAllText(_path, DateTime.Now.ToString("HH:mm:ss.fff") + "  " + message + Environment.NewLine);
                }
            }
            catch { }
            try
            {
                if (_source == null) _source = BepInEx.Logging.Logger.CreateLogSource("SpTrainer");
                _source.LogInfo(message);
            }
            catch { }
        }
    }



    internal sealed class TrainerBehaviour : MonoBehaviour
    {
        internal static TrainerBehaviour Instance;

        private void Awake()
        {
            Instance = this;
            HarmonyLoader.TryInstall();
        }

        private void Start()
        {
            HarmonyLoader.TryInstall();
        }
    }

    internal static class TrainerKeys
    {
        private static bool ModifierHeld
        {
            get { return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl); }
        }

        internal static void Poll()
        {
            if (Input.GetKeyDown(TrainerSettings.MenuKey)) MenuGui.Toggle();
            if (!ModifierHeld) return;

            if (Input.GetKeyDown(KeyCode.F1)) TrainerFeatures.Toggle(ref TrainerSettings.InfiniteAmmo, "Infinite ammo");
            if (Input.GetKeyDown(KeyCode.F2)) TrainerFeatures.Toggle(ref TrainerSettings.Invincible, "Invincible");
            if (Input.GetKeyDown(KeyCode.F3)) TrainerFeatures.Toggle(ref TrainerSettings.NoFuelUse, "Zero fuel use");
            if (Input.GetKeyDown(KeyCode.F4)) TrainerFeatures.Toggle(ref TrainerSettings.FixAircraft, "Auto repair");
            if (Input.GetKeyDown(KeyCode.F5)) TrainerFeatures.Toggle(ref TrainerSettings.FreeFlight, "Free flight");
            if (Input.GetKeyDown(KeyCode.F6)) TrainerFeatures.Toggle(ref TrainerSettings.FreeCamera, "Free camera");
            if (Input.GetKeyDown(KeyCode.F7)) TrainerFeatures.Toggle(ref TrainerSettings.XrayAI, "X-ray AI");
            if (Input.GetKeyDown(KeyCode.F8)) TrainerFeatures.Toggle(ref TrainerSettings.InstantMissileLock, "Instant lock");
            if (Input.GetKeyDown(KeyCode.F9)) TrainerFeatures.Toggle(ref TrainerSettings.BulletHoming, "Bullet homing");
            if (Input.GetKeyDown(KeyCode.F10)) TrainerFeatures.Toggle(ref TrainerSettings.DamageOverride, "Damage override");
            if (Input.GetKeyDown(KeyCode.F11)) PlayerAiFeature.SetEnabled(!TrainerSettings.PlayerAi, true);
            if (Input.GetKeyDown(KeyCode.F12)) TrainerFeatures.Toggle(ref TrainerSettings.RapidFire, "Rapid fire");

            if (Input.GetKeyDown(KeyCode.KeypadPlus) || Input.GetKeyDown(KeyCode.Equals))
                TrainerFeatures.SpeedBoost(TrainerSettings.SpeedBoostKnots);
            if (Input.GetKeyDown(KeyCode.KeypadMinus) || Input.GetKeyDown(KeyCode.Minus))
                TrainerFeatures.SpeedBoost(-TrainerSettings.SpeedBoostKnots);
            if (Input.GetKeyDown(KeyCode.PageUp))
                TrainerFeatures.AltitudeBoost(TrainerSettings.AltitudeBoostFeet);
            if (Input.GetKeyDown(KeyCode.PageDown))
                TrainerFeatures.AltitudeBoost(-TrainerSettings.AltitudeBoostFeet);
        }
    }
}
