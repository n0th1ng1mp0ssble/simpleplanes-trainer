using System;
using UnityEngine;

namespace SpTrainer
{
    /// <summary>Per-frame driver for the trainer logic and the IMGUI overlay.</summary>
    internal sealed class Updater : MonoBehaviour
    {
        internal static int UpdateTickCount;

        private void Update()
        {
            UpdateTickCount++;
            try
            {
                InputWatch.Tick();
                LevelWatcher.Tick();
                TrainerSettings.FlushIfDue();
                TrainerFeatures.Tick();
                Invisibility.Tick();
                Mass.Tick();
                FireRate.Tick();
                HomingBullets.Tick();
                ShipControl.Tick();
                Chaos.Tick();
                CarrierControl.Tick();
                DamageScaling.ScaleLiveBlasts();
            }
            catch (Exception ex) { Log.Write("Update: " + ex); }
        }

        private void LateUpdate()
        {
            try
            {
                FreeFlightFeature.LateTick();
                FreeCameraFeature.LateTick();
            }
            catch (Exception ex) { Log.Write("LateUpdate: " + ex); }
        }

        private void OnGUI()
        {
            MenuGui.OnGUI();
        }
    }
}
