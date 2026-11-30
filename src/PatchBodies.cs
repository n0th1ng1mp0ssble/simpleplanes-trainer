using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace SpTrainer
{
    /// <summary>
    /// Harmony patch bodies. Public static so HookCatalog can bind them by name.
    /// Every body is defensive: a bad game state must never break the original call.
    /// </summary>
    internal static class Patches
    {
        public static bool CarrierDamagePrefix(object __instance)
        {
            return CarrierControl.DamageReceivedPrefix(__instance);
        }


        public static void PartDamagedPrefix(object __instance, object[] __args)
        {
            DamageScaling.PartDamagedPrefix(__instance, __args);
        }

        public static void ExplosionScalePrefix(object __instance)
        {
            DamageScaling.ExplosionPrefix(__instance);
        }

        public static bool DisconnectPartsPrefix(object __instance)
        {
            return InvinciblePatches.DisconnectPartsPrefix(__instance);
        }

        public static bool PartDisconnectedPrefix(object __instance)
        {
            return InvinciblePatches.PartDisconnectedPrefix(__instance);
        }

        // ---------------------------------------------------------------- infinite ammo
        /// <summary>GunScript.FireGun: refill before each round is produced.</summary>
        public static void AmmoBeforeFire(object __instance)
        {
            if (!TrainerSettings.InfiniteAmmo) return;
            try { WeaponAmmo.Refill(__instance as Component); } catch { }
        }

        /// <summary>ExplosiveWeaponScriptBase.Fire (missiles/bombs) takes ammo from the part stack.</summary>
        public static void AmmoBeforeExplosiveFire(object __instance)
        {
            if (!TrainerSettings.InfiniteAmmo) return;
            try { WeaponAmmo.Refill(__instance as Component); } catch { }
        }

        // ---------------------------------------------------------------- fuel
        public static bool NoFuelPrefix()
        {
            return !TrainerSettings.NoFuelUse;
        }

        // ---------------------------------------------------------------- damage (all types)
        /// <summary>
        /// DamageableObject.OnDamageReceived(DamageType, Single) is the single funnel used by
        /// collisions, explosions and bullets. Intercepting it makes the player aircraft immune
        /// and also swells damage dealt to everything else.
        /// </summary>
        public static bool InvinciblePrefix(object __instance)
        {
            try
            {
                if (!TrainerSettings.Invincible) return true;
                if (!GameRefs.BelongsToPlayer(__instance)) return true;
                GameRefs.SetMember(__instance, "TotalDamage", 0f);
                return false;
            }
            catch { return true; }
        }

        public static void DamagePrefix(ref float __0, object __instance)
        {
            try
            {
                if (!TrainerSettings.DamageOverride) return;
                if (GameRefs.BelongsToPlayer(__instance)) return;
                if (TrainerSettings.DamageMultiplier != 1f) __0 *= TrainerSettings.DamageMultiplier;
            }
            catch { }
        }

        // ---------------------------------------------------------------- explosions
        public static void ExplosionPrefix(object __instance)
        {
            try
            {
                if (!TrainerSettings.DamageOverride) return;
                ScaleField(__instance, "BlastForce", TrainerSettings.ExplosionMultiplier);
                float radiusScale = 1f + (TrainerSettings.ExplosionMultiplier - 1f) * 0.5f;
                ScaleField(__instance, "BlastRadius", radiusScale);
                ScaleField(__instance, "CriticalBlastRadius", radiusScale);
            }
            catch { }
        }

        private static void ScaleField(object target, string name, float factor)
        {
            if (target == null) return;
            FieldInfo f = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (f == null || f.FieldType != typeof(float)) return;
            f.SetValue(target, (float)f.GetValue(target) * factor);
        }

        // ---------------------------------------------------------------- missile lock
        public static void LockTimePrefix(ref float __0)
        {
            if (TrainerSettings.InstantMissileLock) __0 = 0f;
        }

        public static void TargetingPostfix(object __instance)
        {
            try
            {
                if (!TrainerSettings.InstantMissileLock && !TrainerSettings.BulletHoming) return;
                object target = GameRefs.GetMember(__instance, "CurrentTarget");
                if (target == null) return;
                if (TrainerSettings.BulletHoming) Homing.Remember(target);
                if (TrainerSettings.InstantMissileLock)
                {
                    GameRefs.SetMember(target, "LockTime", 0f);
                    GameRefs.SetMember(target, "IsLocked", true);
                    GameRefs.SetMember(target, "IsAcquiring", false);
                }
                if (TrainerSettings.BulletHoming)
                {
                    object position = GameRefs.GetMember(target, "Position");
                    object velocity = GameRefs.GetMember(target, "Velocity");
                    if (position is Vector3 && velocity is Vector3)
                        HomingTicker.Set((Vector3)position, (Vector3)velocity);
                }
            }
            catch { }
        }

        // ---------------------------------------------------------------- homing bullets
        public static void BulletCreatePostfix(Vector3 __0, ref Vector3 __1)
        {
            try
            {
                if (!TrainerSettings.BulletHoming) return;
                Vector3 steered;
                if (HomingTicker.TrySteer(__0, __1, out steered)) { __1 = steered; return; }
                if (Homing.HasTarget)
                {
                    Vector3 aim = Homing.TargetPosition - __0;
                    if (aim.sqrMagnitude > 4f)
                    {
                        float speed = __1.magnitude;
                        __1 = Vector3.Slerp(__1, aim.normalized * speed, TrainerSettings.HomingStrength);
                    }
                }
            }
            catch { }
        }

        /// <summary>Cannon shell spawn: same steering as bullets.</summary>
        public static void CannonProjectilePostfix(object __instance)
        {
            try
            {
                if (!TrainerSettings.BulletHoming || !Homing.HasTarget) return;
                Component comp = __instance as Component;
                if (comp == null) return;
                Rigidbody rb = comp.GetComponent<Rigidbody>();
                if (rb == null) return;
                Vector3 aim = Homing.TargetPosition - comp.transform.position;
                if (aim.sqrMagnitude < 9f) return;
                rb.velocity = Vector3.Slerp(rb.velocity, aim.normalized * rb.velocity.magnitude, TrainerSettings.HomingStrength);
            }
            catch { }
        }

        // ---------------------------------------------------------------- damage / repair
        public static bool PartDamagePrefix(object __instance)
        {
            try
            {
                if (!TrainerSettings.Invincible && !TrainerSettings.FixAircraft) return true;
                object owner = GameRefs.GetMember(__instance, "Aircraft");
                if (!FeatureHelpers.IsPlayer(owner)) return true;
                if (TrainerSettings.Invincible) return false;
                if (TrainerSettings.FixAircraft) GameRefs.SetMember(__instance, "PartDamage", 0f);
            }
            catch { }
            return true;
        }
    }

    /// <summary>Remembers the locked AI aircraft and steers freshly fired bullets at it.</summary>
    internal static class HomingTicker
    {
        private static bool _has;
        private static Vector3 _position;
        private static Vector3 _velocity;
        private static float _stamp;

        internal static void Set(Vector3 position, Vector3 velocity)
        {
            _position = position;
            _velocity = velocity;
            _stamp = Time.realtimeSinceStartup;
            _has = true;
        }

        internal static void Clear()
        {
            _has = false;
        }

        private static bool Valid
        {
            get { return _has && Time.realtimeSinceStartup - _stamp < 5f; }
        }

        internal static bool TrySteer(Vector3 muzzle, Vector3 velocity, out Vector3 steered)
        {
            steered = velocity;
            if (!Valid) return false;
            if (velocity.sqrMagnitude < 1f) return false;
            Vector3 toTarget = _position - muzzle;
            float distance = toTarget.magnitude;
            if (distance < 3f) return false;
            float speed = velocity.magnitude;
            Vector3 lead = toTarget + _velocity * (distance / Mathf.Max(50f, speed));
            float cosine = Vector3.Dot(velocity.normalized, lead.normalized);
            if (cosine < Mathf.Cos(TrainerSettings.HomingConeDegrees * Mathf.Deg2Rad)) return false;
            steered = Vector3.Slerp(velocity, lead.normalized * speed, TrainerSettings.HomingStrength);
            return true;
        }



    }
}
