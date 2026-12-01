using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UObject = UnityEngine.Object;

namespace SpTrainer
{
    /// <summary>Invisibility: AI cannot see or lock the player. Hides the aircraft and drops its signatures.</summary>
    internal static class Invisibility
    {
        private static readonly List<Renderer> Hidden = new List<Renderer>();
        private static int _frame;

        internal static void Tick()
        {
            if (!TrainerSettings.Invisible) { Restore(); return; }
            if (Time.frameCount - _frame < 15) return;
            _frame = Time.frameCount;

            Component player = FeatureHelpers.PlayerComponent;
            if (player == null) return;
            try
            {
                // signature based lock: make the aircraft invisible to radar / IR
                GameRefs.SetMember(player, "RadarSignature", 0f);
                GameRefs.SetMember(player, "IRSignature", 0f);
                GameRefs.SetMember(player, "TotalSignature", 0f);
                GameRefs.SetMember(player, "TotalSignatureNormalized", 0f);
                GameRefs.SetMember(player, "OverrideSignatureNormalized", 0f);
                GameRefs.SetMember(player, "EvadeLockProbability", 1f);
                GameRefs.SetMember(player, "BreakLockProbability", 1f);

                Transform root = GameRefs.AircraftTransform(player);
                if (root == null) return;
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null || !r.enabled) continue;
                    r.enabled = false;
                    if (!Hidden.Contains(r)) Hidden.Add(r);
                }
            }
            catch (Exception ex) { Log.Write("invisibility: " + ex.Message); }
        }

        internal static void Restore()
        {
            if (Hidden.Count == 0) return;
            foreach (Renderer r in Hidden)
            {
                if (r != null) r.enabled = true;
            }
            Hidden.Clear();
        }
    }

    /// <summary>Player aircraft mass scaling.</summary>
    internal static class Mass
    {
        private static readonly Dictionary<int, float> Original = new Dictionary<int, float>();
        private static float _frame;

        internal static void Tick()
        {
            if (Time.frameCount - _frame < 20) return;
            _frame = Time.frameCount;
            Component player = FeatureHelpers.PlayerComponent;
            if (player == null) return;
            foreach (Rigidbody rb in GameRefs.AllBodies(player))
            {
                if (rb == null) continue;
                int id = rb.GetInstanceID();
                float original;
                if (!Original.TryGetValue(id, out original)) { original = rb.mass; Original[id] = original; }
                float target = Mathf.Max(0.01f, original * TrainerSettings.MassScale);
                if (Mathf.Abs(rb.mass - target) > 0.01f) rb.mass = target;
            }
        }

        internal static void SetMassScale(float scale)
        {
            TrainerSettings.MassScale = scale;
            _frame = 0;
            MenuGui.ShowToast(Loc.T("toast.mass", scale.ToString("0.00")));
        }

        internal static void Restore()
        {
            Component player = FeatureHelpers.PlayerComponent;
            if (player == null) { Original.Clear(); return; }
            foreach (Rigidbody rb in GameRefs.AllBodies(player))
            {
                if (rb == null) continue;
                float original;
                if (Original.TryGetValue(rb.GetInstanceID(), out original)) rb.mass = original;
            }
            Original.Clear();
        }
    }

    /// <summary>Weapon fire-rate multiplier: scales the per-round delay on every player weapon.</summary>
    internal static class FireRate
    {
        private static readonly Dictionary<int, float> OriginalDelay = new Dictionary<int, float>();
        private static float _frame;

        internal static void Tick()
        {
            if (Time.frameCount - _frame < 20) return;
            _frame = Time.frameCount;
            Component player = FeatureHelpers.PlayerComponent;
            if (player == null) return;
            float mul = TrainerSettings.RapidFire ? Mathf.Max(1f, TrainerSettings.FireRateMultiplier) : 1f;

            Type gunType = Patcher.FindType("Assets.Scripts.Parts.Modifiers.Weapons.GunScript");
            Type cannonType = Patcher.FindType("Assets.Scripts.Parts.Modifiers.Weapons.CannonScript");
            foreach (Type t in new[] { gunType, cannonType })
            {
                if (t == null) continue;
                foreach (UObject o in UObject.FindObjectsOfType(t))
                {
                    var w = o as Component;
                    if (w == null) continue;
                    object part = GameRefs.GetMember(w, "PartScript");
                    object owner = part == null ? null : GameRefs.GetMember(part, "Aircraft");
                    if (!FeatureHelpers.IsPlayer(owner)) continue;

                    // gun: rounds-per-second scalar + FireDelay property
                    ScaleProperty(w, "FireDelay", 1f / mul, mul);
                    ScaleProperty(w, "RoundsPerSecond", mul, mul);
                    ScaleProperty(w, "MinTimeBetweenRounds", 1f / mul, mul);
                    // cannon: firing delay lives on the Cannon part definition
                    object cannon = GameRefs.GetMember(w, "_cannon");
                    if (cannon != null) ScaleProperty(cannon, "FiringDelay", 1f / mul, mul);
                }
            }
        }

        private static void ScaleProperty(object target, string name, float factor, float mul)
        {
            try
            {
                Type t = target.GetType();
                PropertyInfo p = t.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (p == null || p.PropertyType != typeof(float) || !p.CanRead || !p.CanWrite) return;
                int id = ((UnityEngine.Object)target).GetInstanceID() * 31 + name.GetHashCode();
                float original;
                if (!OriginalDelay.TryGetValue(id, out original))
                {
                    original = (float)p.GetValue(target, null);
                    if (original <= 0f) return;
                    OriginalDelay[id] = original;
                }
                float targetValue = mul <= 1f ? original : original * factor;
                if (Mathf.Abs((float)p.GetValue(target, null) - targetValue) > 1e-6f)
                    p.SetValue(target, targetValue, null);
            }
            catch { }
        }
    }
}
