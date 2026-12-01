using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace SpTrainer
{
    /// <summary>
    /// Carrier (USS Beast) control: scale, raise/lower, invincibility.
    ///
    /// The carrier is an AircraftCarrierScript with a RigidBody and a SinkableShipScript.
    ///  - scale: transform.localScale on the root, plus matching mass scaling so physics stay sane;
    ///  - raise/lower: world-space Y offset applied to the rigidbody position (hold-based so the
    ///    ship can be brought down for landing and lifted again);
    ///  - invincible: pin SinkableShipScript damage fields, disable sinking, and block the
    ///    damage handler that starts the sinking sequence.
    /// </summary>
    internal static class CarrierControl
    {
        private static readonly List<Component> Carriers = new List<Component>();
        private static float _nextScan;
        private static readonly Dictionary<int, Vector3> BaseScale = new Dictionary<int, Vector3>();
        private static readonly Dictionary<int, float> BaseMass = new Dictionary<int, float>();
        private static float _offsetY;

        internal static int Count { get { return Carriers.Count; } }
        internal static float OffsetY { get { return _offsetY; } }

        internal static void Scan()
        {
            if (Time.realtimeSinceStartup < _nextScan) return;
            _nextScan = Time.realtimeSinceStartup + 2f;
            Carriers.Clear();
            Type t = Patcher.FindType("Assets.Scripts.Levels.AircraftCarrierScript");
            if (t != null)
            {
                foreach (UnityEngine.Object o in UnityEngine.Object.FindObjectsOfType(t))
                {
                    var c = o as Component;
                    if (c != null) Carriers.Add(c);
                }
            }
        }

        internal static string Describe()
        {
            Scan();
            float scale = TrainerSettings.CarrierScale;
            float height = TrainerSettings.CarrierHeight;
            return Loc.T("carrier.status", Carriers.Count, scale.ToString("0.00"), height.ToString("0"),
                         TrainerSettings.CarrierInvincible ? Loc.T("carrier.status.inv") : "");
        }

        private static Rigidbody BodyOf(Component carrier)
        {
            try { return GameRefs.GetMember(carrier, "RigidBody") as Rigidbody; } catch { return null; }
        }

        /// <summary>Apply the configured scale to every carrier.</summary>
        internal static void ApplyScale(float scale)
        {
            Scan();
            scale = Mathf.Clamp(scale, 0.1f, 5f);
            TrainerSettings.CarrierScale = scale;
            int ok = 0;
            foreach (Component c in Carriers)
            {
                if (c == null) continue;
                try
                {
                    Transform root = c.transform;
                    int id = c.GetInstanceID();
                    Vector3 baseScale;
                    if (!BaseScale.TryGetValue(id, out baseScale) || baseScale == Vector3.zero)
                    {
                        baseScale = root.localScale;
                        BaseScale[id] = baseScale;
                    }
                    root.localScale = baseScale * scale;

                    Rigidbody rb = BodyOf(c);
                    if (rb != null)
                    {
                        float baseMass;
                        if (!BaseMass.TryGetValue(id, out baseMass) || baseMass <= 0f)
                        {
                            baseMass = rb.mass;
                            BaseMass[id] = baseMass;
                        }
                        // mass scales with volume so the ship floats and turns believably
                        rb.mass = baseMass * scale * scale * scale;
                    }
                    ok++;
                }
                catch { }
            }
            MenuGui.ShowToast(Loc.T("toast.carrierscale", scale.ToString("0.00"), ok));
            Log.Write("carrier scale " + scale + " -> " + ok);
        }

        /// <summary>Nudge the carrier up or down (meters).</summary>
        internal static void NudgeHeight(float meters)
        {
            Scan();
            TrainerSettings.CarrierHeight = Mathf.Clamp(TrainerSettings.CarrierHeight + meters, -50f, 300f);
            ApplyHeight();
            MenuGui.ShowToast(Loc.T("toast.carrierheight", TrainerSettings.CarrierHeight.ToString("0")));
        }

        internal static void ApplyHeight()
        {
            Scan();
            float target = TrainerSettings.CarrierHeight;
            float delta = target - _offsetY;
            if (Mathf.Abs(delta) < 0.001f && Carriers.Count == 0) return;
            foreach (Component c in Carriers)
            {
                if (c == null) continue;
                try
                {
                    Rigidbody rb = BodyOf(c);
                    if (rb == null) continue;
                    rb.position = rb.position + new Vector3(0f, delta, 0f);
                    rb.velocity = new Vector3(rb.velocity.x, 0f, rb.velocity.z);
                }
                catch { }
            }
            _offsetY = target;
        }

        internal static void ResetTransform()
        {
            Scan();
            _offsetY = 0f;
            TrainerSettings.CarrierHeight = 0f;
            foreach (Component c in Carriers)
            {
                if (c == null) continue;
                try
                {
                    Rigidbody rb = BodyOf(c);
                    if (rb != null) rb.position = rb.position + new Vector3(0f, -_offsetY, 0f);
                }
                catch { }
            }
            ApplyScale(1f);
            MenuGui.ShowToast(Loc.T("toast.carrierreset"));
        }

        /// <summary>Keep the carrier afloat and undamaged while invincibility is on.</summary>
        internal static void Tick()
        {
            if (!TrainerSettings.CarrierInvincible) return;
            Scan();
            foreach (Component c in Carriers)
            {
                if (c == null) continue;
                try
                {
                    // mark the carrier invulnerable at the source so collisions cannot damage it
                    GameRefs.SetMember(c, "_isSinking", false);
                    object ship = GameRefs.GetMember(c, "SinkableShip");
                    if (ship != null)
                    {
                        GameRefs.SetMember(ship, "Sinking", false);
                        GameRefs.SetMember(ship, "IsCriticallyDamaged", false);
                        GameRefs.SetMember(ship, "EngineDisabled", false);
                        GameRefs.SetMember(ship, "TotalDistanceSunk", 0f);
                        GameRefs.SetMember(ship, "_currentSinkSpeed", 0f);
                        GameRefs.SetMember(ship, "_currentPitchSpeed", 0f);
                        GameRefs.SetMember(ship, "_currentListSpeed", 0f);
                        GameRefs.SetMember(ship, "_bulletDamageRemainingUntilExplosion", 9999f);

                        object body = GameRefs.GetMember(ship, "DamageableBody");
                        if (body != null)
                        {
                            GameRefs.SetMember(body, "TotalDamage", 0f);
                            GameRefs.SetMember(body, "InitialDamage", 0f);
                        }
                    }
                    GameRefs.SetMember(c, "_isSinking", false);
                    StopCarrierDamage(c);
                    Rigidbody rb = BodyOf(c);
                    if (rb != null)
                    {
                        // hold the requested height and keep the ship upright and afloat
                        Vector3 p = rb.position;
                        p.y = Mathf.Max(p.y, 0f);
                        rb.position = p;
                    }
                }
                catch { }
            }
        }


        private static void StopCarrierDamage(Component carrier)
        {
            try
            {
                foreach (MonoBehaviour mb in carrier.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb == null) continue;
                    string n = mb.GetType().Name;
                    if (n == "DamageableBody" || n == "DamageableObject")
                    {
                        GameRefs.SetMember(mb, "TotalDamage", 0f);
                        GameRefs.SetMember(mb, "InitialDamage", 0f);
                        GameRefs.SetMember(mb, "CurrentDamageThresholdLevel", 0);
                    }
                }
            }
            catch { }
        }

        /// <summary>Block the carrier's own damage handler from starting the sinking sequence.</summary>
        public static bool DamageReceivedPrefix(object __instance)
        {
            if (!TrainerSettings.CarrierInvincible) return true;
            try
            {
                Type t = __instance.GetType();
                if (t.Name == "AircraftCarrierScript" || t.Name == "DestroyerScript")
                {
                    GameRefs.SetMember(__instance, "_isSinking", false);
                    return false;
                }
            }
            catch { }
            return true;
        }
    }
}
