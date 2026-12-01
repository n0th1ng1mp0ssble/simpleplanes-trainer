using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace SpTrainer
{
    /// <summary>
    /// True invincibility + full repair.
    ///
    /// Verified damage paths:
    ///  - PartScript.OnDamaged          -> particle damage numbers
    ///  - DamageableObject.OnDamageReceived (collision / explosion / bullets)
    ///  - BodyScript.HandleExplosiveBlast -> DisconnectParts (explosions rip parts off directly,
    ///    completely bypassing the health system - this is why infinite health alone failed)
    ///  - BodyScript.ExplodePart / AircraftScript.PartHasBeenDisconnected
    /// So invincibility must also block part disconnection, and repair must rebuild the craft.
    /// </summary>
    internal static class InvincibleFeature
    {
        private const float InfiniteHealth = 1e9f;

        private static readonly Dictionary<string, float> OriginalMaxHealth = new Dictionary<string, float>();
        private static int _frame;
        private static int _lastLog;
        private static int _diag;

        internal static void Tick()
        {
            if (!TrainerSettings.Invincible && !TrainerSettings.FixAircraft) return;
            if (Time.frameCount - _frame < 2) return;
            _frame = Time.frameCount;

            Component player = FeatureHelpers.PlayerComponent;
            if (player == null) return;

            try
            {
                List<Component> scripts = PlayerPartScripts(player);
                for (int i = 0; i < scripts.Count; i++)
                {
                    Component part = scripts[i];
                    if (part == null) continue;
                    if (TrainerSettings.Invincible) SetHealthInfinite(part, i);
                    PinDamage(part);
                }

                GameRefs.SetMember(player, "Damage", 0f);
                GameRefs.SetMember(player, "CriticallyDamaged", false);
                GameRefs.SetMember(player, "CriticallyDamagedMessageShown", false);
                foreach (object body in GameRefs.GetItems(player, "Bodies"))
                {
                    GameRefs.SetMember(body, "TotalDamage", 0f);
                    GameRefs.SetMember(body, "InitialDamage", 0f);
                    GameRefs.SetMember(body, "CurrentDamageThresholdLevel", 0);
                }

                if (Time.frameCount - _lastLog > 900)
                {
                    _lastLog = Time.frameCount;
                    Log.Write("invincible: parts=" + scripts.Count + " invincible=" + TrainerSettings.Invincible +
                              " repair=" + TrainerSettings.FixAircraft);
                }
            }
            catch (Exception ex) { Log.Write("invincible: " + ex.Message); }
        }

        internal static List<Component> PlayerPartScripts(Component player)
        {
            var result = new List<Component>();
            if (player == null) return result;
            foreach (object o in GameRefs.GetItems(player, "Parts"))
            {
                if (o == null) continue;
                var direct = o as Component;
                if (direct != null) { result.Add(direct); continue; }
                var script = GameRefs.GetMember(o, "PartScript") as Component;
                if (script != null) result.Add(script);
            }
            return result;
        }

        internal static bool SetHealthInfinite(Component part, int index)
        {
            try
            {
                FieldInfo f = part.GetType().GetField("<MaxHealth>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
                if (f == null || f.FieldType != typeof(float)) return false;
                float current = (float)f.GetValue(part);
                if (current >= InfiniteHealth) return false;
                string key = part.name + "#" + index;
                if (!OriginalMaxHealth.ContainsKey(key)) OriginalMaxHealth[key] = current;
                f.SetValue(part, InfiniteHealth);
                return true;
            }
            catch { return false; }
        }

        internal static void PinDamage(Component part)
        {
            try
            {
                Type t = part.GetType();
                FieldInfo d = t.GetField("<PartDamage>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
                if (d != null && d.FieldType == typeof(float) && (float)d.GetValue(part) > 0.0001f) d.SetValue(part, 0f);
                FieldInfo lvl = t.GetField("<PartDamageLevel>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
                if (lvl != null && lvl.FieldType.IsEnum)
                {
                    object zero = Enum.ToObject(lvl.FieldType, 0);
                    if (!Equals(lvl.GetValue(part), zero)) lvl.SetValue(part, zero);
                }
            }
            catch { }
        }

        /// <summary>
        /// Repair by rebuilding the whole aircraft from its design (the game's own path), which
        /// restores every part to the state it had when the level started.
        /// </summary>
        internal static void RepairNow()
        {
            Component player = FeatureHelpers.PlayerComponent;
            if (player == null) { MenuGui.ShowToast(Loc.T("toast.notinlevel")); return; }

            int healed = 0;
            foreach (Component part in PlayerPartScripts(player))
            {
                if (part == null) continue;
                if (GameRefs.GetFloat(part, "PartDamage", 0f) > 0.0001f) healed++;
                PinDamage(part);
                SetHealthInfinite(part, 0);
            }
            GameRefs.SetMember(player, "Damage", 0f);
            GameRefs.SetMember(player, "CriticallyDamaged", false);
            foreach (object body in GameRefs.GetItems(player, "Bodies"))
            {
                GameRefs.SetMember(body, "TotalDamage", 0f);
                GameRefs.SetMember(body, "InitialDamage", 0f);
            }

            bool rebuilt = false;
            try
            {
                MethodInfo rebuild = player.GetType().GetMethod("RebuildAircraftStructure",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);
                if (rebuild != null) { rebuild.Invoke(player, null); rebuilt = true; }
            }
            catch (Exception ex) { Log.Write("rebuild: " + (ex.InnerException ?? ex).Message); }

            MenuGui.ShowToast(rebuilt ? Loc.T("toast.rebuilt") : Loc.T("toast.repaired", healed));
            Log.Write("repair now: healed=" + healed + " rebuilt=" + rebuilt);
        }

        internal static void RestoreHealth() { }
    }

    /// <summary>Hook bodies that block damage and part disconnection on the player aircraft.</summary>
    internal static class InvinciblePatches
    {
        /// <summary>BodyScript.DisconnectParts: drop every request that targets the player.</summary>
        public static bool DisconnectPartsPrefix(object __instance)
        {
            if (!TrainerSettings.Invincible) return true;
            try
            {
                object owner = GameRefs.GetMember(__instance, "Aircraft");
                if (owner == null) return true;
                if (FeatureHelpers.IsPlayer(owner)) return false;   // never detach player parts
            }
            catch { }
            return true;
        }

        /// <summary>AircraftScript.PartHasBeenDisconnected: ignore reporting for the player.</summary>
        public static bool PartDisconnectedPrefix(object __instance)
        {
            if (!TrainerSettings.Invincible) return true;
            try { return !FeatureHelpers.IsPlayer(__instance); }
            catch { return true; }
        }

        /// <summary>DamageableObject.OnDamageReceived: zero out incoming damage on the player.</summary>
        public static bool DamageablePrefix(object __instance)
        {
            if (!TrainerSettings.Invincible) return true;
            try
            {
                if (!GameRefs.BelongsToPlayer(__instance)) return true;
                GameRefs.SetMember(__instance, "TotalDamage", 0f);
                return false;
            }
            catch { return true; }
        }
    }
}
