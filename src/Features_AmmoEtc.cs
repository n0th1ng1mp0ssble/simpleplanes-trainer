using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpTrainer
{
    /// <summary>Feature switchboard, driven from TrainerBehaviour.Update.</summary>
    internal static class TrainerFeatures
    {
        internal static void Toggle(ref bool setting, string label)
        {
            setting = !setting;
            MenuGui.ShowToast(label + (setting ? "  ON" : "  OFF"));
            TrainerSettings.Save();
        }

        internal static void Tick()
        {
            MenuGui.Tick();
            InfiniteAmmoFeature.Tick();
            FuelFeature.Tick();
            RepairFeature.Tick();
            InstantLockFeature.Tick();
            BulletsDamageFeature.Tick();
            InvincibleFeature.Tick();
            FreeFlightFeature.Tick();
            FreeCameraFeature.Tick();
            XrayAIFeature.Tick();
            PlayerAiFeature.Apply();
        }

        /// <summary>Change the aircraft's airspeed magnitude (knots), keeping its flight path.</summary>
        internal static void SpeedBoost(float knots)
        {
            Component player = FeatureHelpers.PlayerComponent;
            if (player == null) { MenuGui.ShowToast(Loc.T("toast.notinlevel")); return; }
            try
            {
                List<Rigidbody> bodies = GameRefs.AllBodies(player);
                if (bodies.Count == 0) return;

                float delta = knots * 0.5144444f;
                float current = GameRefs.GetAircraftVelocity(player).magnitude;
                float target = Mathf.Max(0f, current + delta);

                // scale the existing velocity vectors so the flight path is preserved exactly
                foreach (Rigidbody body in bodies)
                {
                    if (body == null) continue;
                    Vector3 v = body.velocity;
                    float speed = v.magnitude;
                    if (speed > 0.01f)
                    {
                        body.velocity = v * (target / speed);
                    }
                    else
                    {
                        // stationary: push along the nose so the aircraft starts moving forward
                        body.velocity = GameRefs.NoseDirection(player) * target;
                    }
                }

                MenuGui.ShowToast(Loc.T("toast.speed_boost", knots.ToString("0"),
                                        (target / 0.5144444f).ToString("0")));
                Log.Write("airspeed " + current.ToString("0.0") + " -> " + target.ToString("0.0") +
                          " m/s (delta " + knots.ToString("0") + " kt), bodies=" + bodies.Count);
            }
            catch (Exception ex) { Log.Write("SpeedBoost: " + ex.Message); }
        }


        /// <summary>Set the aircraft to an exact airspeed in knots, keeping the current heading.</summary>
        internal static void SetAirSpeed(float knots)
        {
            Component player = FeatureHelpers.PlayerComponent;
            if (player == null) { MenuGui.ShowToast(Loc.T("toast.notinlevel")); return; }
            try
            {
                float target = Mathf.Max(0f, knots * 0.5144444f);
                System.Collections.Generic.List<Rigidbody> bodies = GameRefs.AllBodies(player);
                Vector3 dir = GameRefs.NoseDirection(player);
                foreach (Rigidbody body in bodies)
                {
                    if (body == null) continue;
                    Vector3 v = body.velocity;
                    body.velocity = v.sqrMagnitude > 0.01f ? v.normalized * target : dir * target;
                }
                Log.Write("set airspeed " + knots + " kt (" + target.ToString("0.0") + " m/s) bodies=" + bodies.Count);
            }
            catch (Exception ex) { Log.Write("SetAirSpeed: " + ex.Message); }
        }

        /// <summary>Set the aircraft to an exact altitude in feet.</summary>
        internal static void SetAltitude(float feet)
        {
            Component player = FeatureHelpers.PlayerComponent;
            if (player == null) { MenuGui.ShowToast(Loc.T("toast.notinlevel")); return; }
            try
            {
                float targetY = feet * 0.3048f;
                Vector3 origin = GameRefs.GetAircraftPosition(player);
                float delta = targetY - origin.y;
                foreach (Rigidbody body in GameRefs.AllBodies(player))
                {
                    if (body == null) continue;
                    body.position = body.position + new Vector3(0f, delta, 0f);
                }
                Log.Write("set altitude " + feet + " ft (delta " + delta.ToString("0.0") + " m)");
            }
            catch (Exception ex) { Log.Write("SetAltitude: " + ex.Message); }
        }

        internal static void AltitudeBoost(float feet)
        {
            Component player = FeatureHelpers.PlayerComponent;
            if (player == null) { MenuGui.ShowToast("\u5f53\u524d\u4e0d\u5728\u98de\u884c\u5173\u5361"); return; }
            try
            {
                Vector3 offset = Vector3.up * (feet * 0.3048f);
                foreach (Rigidbody body in GameRefs.AllBodies(player)) body.position = body.position + offset;
                MenuGui.ShowToast("Altitude " + (feet > 0 ? "+" : "") + feet.ToString("0") + " ft");
            }
            catch (Exception ex) { Log.Write("AltitudeBoost: " + ex.Message); }
        }
    }
}
