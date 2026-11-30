using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace SpTrainer
{
    /// <summary>
    /// Damage and explosion scaling.
    ///
    /// Explosion damage on aircraft never goes through GetFinalDamage: BodyScript.HandleExplosiveBlast
    /// calls PartScript.OnDamaged directly, so that is the hook we scale. The blast force/radius
    /// of an ExplosiveForceScript are scaled right before each Detonate().
    /// </summary>
    internal static class DamageScaling
    {
        /// <summary>PartScript.OnDamaged(damage, position, direction) - scale damage taken.</summary>
        public static void PartDamagedPrefix(object __instance, object[] __args)
        {
            try
            {
                if (!TrainerSettings.DamageOverride) return;
                if (__args == null || __args.Length == 0) return;
                float dmg = Convert.ToSingle(__args[0]);
                object owner = GameRefs.GetMember(__instance, "Aircraft");
                if (FeatureHelpers.IsPlayer(owner))
                {
                    __args[0] = 0f;
                    return;
                }
                __args[0] = dmg * TrainerSettings.DamageMultiplier;
            }
            catch { }
        }

        /// <summary>ExplosiveForceScript.Detonate: enlarge blast force and radius.</summary>
        public static void ExplosionPrefix(object __instance)
        {
            try
            {
                if (!TrainerSettings.DamageOverride) return;
                float mul = TrainerSettings.ExplosionMultiplier;
                ScaleField(__instance, "BlastForce", mul);
                float radius = 1f + (mul - 1f) * 0.5f;
                ScaleField(__instance, "BlastRadius", radius);
                ScaleField(__instance, "CriticalBlastRadius", radius);
            }
            catch { }
        }


        private static readonly Dictionary<int, float> SeenForce = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> SeenRadius = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> SeenCritical = new Dictionary<int, float>();
        private static float _nextBlast;

        /// <summary>Scale every live explosion in the scene (runs before Detonate fires).</summary>
        internal static void ScaleLiveBlasts()
        {
            if (!TrainerSettings.DamageOverride) return;
            if (Time.realtimeSinceStartup < _nextBlast) return;
            _nextBlast = Time.realtimeSinceStartup + 0.05f;
            try
            {
                Type t = Patcher.FindType("Assets.Scripts.Explosions.ExplosiveForceScript");
                if (t == null) return;
                float mul = TrainerSettings.ExplosionMultiplier;
                float radius = 1f + (mul - 1f) * 0.5f;

                foreach (UnityEngine.Object o in UnityEngine.Object.FindObjectsOfType(t))
                {
                    var c = o as Component;
                    if (c == null) continue;
                    int id = c.GetInstanceID();
                    ScaleOnce(c, id, "BlastForce", mul, SeenForce);
                    ScaleOnce(c, id, "BlastRadius", radius, SeenRadius);
                    ScaleOnce(c, id, "CriticalBlastRadius", radius, SeenCritical);
                    if (SeenForce.Count > 400) { SeenForce.Clear(); SeenRadius.Clear(); SeenCritical.Clear(); }
                }
            }
            catch { }
        }

        private static void ScaleOnce(Component target, int id, string field, float factor, Dictionary<int, float> seen)
        {
            if (seen.ContainsKey(id)) return;
            FieldInfo f = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (f == null || f.FieldType != typeof(float)) { seen[id] = 0f; return; }
            float v = (float)f.GetValue(target);
            if (v <= 0f) { seen[id] = 0f; return; }
            f.SetValue(target, v * factor);
            seen[id] = v;
        }

        private static void ScaleField(object target, string name, float factor)
        {
            if (target == null) return;
            FieldInfo f = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (f == null || f.FieldType != typeof(float)) return;
            f.SetValue(target, (float)f.GetValue(target) * factor);
        }

        /// <summary>AirTarget: air targets can report a lock/time signature; keep them lockable.</summary>
        public static void AirTargetPostfix(object __instance)
        {
            try
            {
                if (!TrainerSettings.BulletHoming) return;
                // remember the selected air target for bullet homing
                Homing.Remember(__instance);
            }
            catch { }
        }
    }

    /// <summary>Homing for bullets and cannon shells toward the locked AI aircraft.</summary>
    internal static class Homing
    {
        private static object _target;
        private static float _stamp;

        internal static void Remember(object target)
        {
            _target = target;
            _stamp = Time.realtimeSinceStartup;
        }

        internal static bool HasTarget
        {
            get { return _target != null && Time.realtimeSinceStartup - _stamp < 6f; }
        }

        internal static Vector3 TargetPosition
        {
            get
            {
                try
                {
                    object p = GameRefs.GetMember(_target, "Position");
                    if (p is Vector3) return (Vector3)p;
                }
                catch { }
                return Vector3.zero;
            }
        }
    }
}
