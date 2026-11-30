using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SpTrainer
{
    /// <summary>Declarative hook description: one entry per patched game member.</summary>
    internal sealed class HookSpec
    {
        internal string Label;
        internal string TypeName;
        internal string Member;
        internal string Kind = "call";      // get | set | call
        internal object[] Args;
        internal string Prefix;
        internal string Postfix;

        internal void Apply(Harmony harmony, Assembly game)
        {
            Type type = game.GetType(TypeName, false);
            if (type == null) type = FindByShortName(game, TypeName);
            if (type == null) throw new MissingMemberException(TypeName);

            BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            MethodInfo target;
            if (Kind == "get" || Kind == "set")
            {
                PropertyInfo pi = type.GetProperty(Member, flags);
                if (pi == null) throw new MissingMemberException(type.Name + "." + Member);
                target = Kind == "get" ? pi.GetGetMethod(true) : pi.GetSetMethod(true);
                if (target == null) throw new MissingMethodException(type.Name + "." + Member + " accessor");
            }
            else if (Kind == "baseCall")
            {
                // patch the generic base implementation, closed over the concrete weapon types
                Type baseType = type.BaseType;
                if (baseType == null || !baseType.IsGenericType) throw new MissingMemberException("base of " + type.Name);
                target = baseType.GetMethod(Member, flags);
            }
            else if (Args == null)
            {
                target = type.GetMethod(Member, flags);
            }
            else
            {
                Type[] resolved = ResolveArgs(game);
                target = type.GetMethod(Member, flags, null, resolved, null);
            }
            if (target == null) throw new MissingMethodException(type.Name + "." + Member);

            MethodInfo prefix = Prefix == null ? null : typeof(Patches).GetMethod(Prefix, BindingFlags.Public | BindingFlags.Static);
            MethodInfo postfix = Postfix == null ? null : typeof(Patches).GetMethod(Postfix, BindingFlags.Public | BindingFlags.Static);
            if (prefix == null && postfix == null) throw new MissingMethodException("patcher " + (Prefix ?? Postfix));

            harmony.Patch(target,
                prefix == null ? null : new HarmonyMethod(prefix),
                postfix == null ? null : new HarmonyMethod(postfix));
            Patcher.Applied.Add(Label);
            Log.Write("PATCH OK " + Label);
        }

        internal Type[] ResolveArgs(Assembly game)
        {
            if (Args == null || Args.Length == 0) return null;
            Type[] resolved = new Type[Args.Length];
            for (int i = 0; i < Args.Length; i++)
            {
                object arg = Args[i];
                string argName = arg as string;
                Type argType = arg as Type;
                if (argType == null && argName != null)
                {
                    argType = game.GetType(argName, false);
                    if (argType == null) argType = FindByShortName(game, argName);
                    if (argType == null)
                    {
                        switch (argName)
                        {
                            case "System.Single": case "float": argType = typeof(float); break;
                            case "System.Int32": case "int": argType = typeof(int); break;
                            case "System.Boolean": case "bool": argType = typeof(bool); break;
                        }
                    }
                    if (argType == null && argName.IndexOf('.') > 0)
                    {
                        // nested game type written in reflection form (Outer+Inner)
                        Type outer = game.GetType(argName.Substring(0, argName.LastIndexOf('.')), false);
                        if (outer != null) argType = outer.GetNestedType(argName.Substring(argName.LastIndexOf('.') + 1));
                    }
                }
                if (argType == null) throw new MissingMemberException("argument " + arg);
                resolved[i] = argType;
            }
            return resolved;
        }

        private static Type FindByShortName(Assembly game, string fullName)
        {
            string shortName = fullName.Substring(fullName.LastIndexOf('.') + 1);
            Type[] types;
            try { types = game.GetTypes(); }
            catch (ReflectionTypeLoadException ex) { types = ex.Types; }
            foreach (Type t in types)
            {
                if (t != null && t.Name == shortName) return t;
            }
            return null;
        }
    }

    internal static class HookCatalog
    {
        internal static readonly List<HookSpec> All = new List<HookSpec>
        {
                        new HookSpec { Label = "GunScript.FireGun", TypeName = "Assets.Scripts.Parts.Modifiers.Weapons.GunScript", Member = "FireGun", Kind = "call", Args = null, Prefix = "AmmoBeforeFire" },
            new HookSpec { Label = "CannonScript.Fire", TypeName = "Assets.Scripts.Parts.Modifiers.Weapons.CannonScript", Member = "Fire", Kind = "call", Args = null, Prefix = "AmmoBeforeFire" },
            new HookSpec { Label = "RocketPodScript.Fire", TypeName = "Assets.Scripts.Parts.Modifiers.Weapons.RocketPodScript", Member = "Fire", Kind = "call", Args = null, Prefix = "AmmoBeforeFire" },
            new HookSpec { Label = "RocketWeaponScript.Fire", TypeName = "Assets.Scripts.Parts.Modifiers.Weapons.RocketWeaponScript", Member = "Fire", Kind = "call", Args = null, Prefix = "AmmoBeforeFire" },
            new HookSpec { Label = "ExplosiveWeapon.Fire", TypeName = "Assets.Scripts.Parts.Modifiers.Weapons.MissileScript", Member = "Fire", Kind = "baseCall", Args = null, Prefix = "AmmoBeforeExplosiveFire" },
            new HookSpec { Label = "BombWeapon.Fire", TypeName = "Assets.Scripts.Parts.Modifiers.Weapons.BombScript", Member = "Fire", Kind = "baseCall", Args = null, Prefix = "AmmoBeforeExplosiveFire" },
            new HookSpec { Label = "Damage.OnDamageReceived", TypeName = "Assets.Scripts.Levels.Damage.DamageableObject", Member = "OnDamageReceived", Kind = "callArg", Args = new[] { "Assets.Scripts.Levels.Damage.DamageType", "System.Single" }, Prefix = "InvinciblePrefix" },
            new HookSpec { Label = "Body.DisconnectParts", TypeName = "Assets.Scripts.Parts.BodyScript", Member = "DisconnectParts", Kind = "call", Args = null, Prefix = "DisconnectPartsPrefix" },
            new HookSpec { Label = "Aircraft.PartHasBeenDisconnected", TypeName = "Assets.Scripts.Parts.AircraftScript", Member = "PartHasBeenDisconnected", Kind = "call", Args = null, Prefix = "PartDisconnectedPrefix" },
            new HookSpec { Label = "PartScript.OnDamaged", TypeName = "Assets.Scripts.Parts.PartScript", Member = "OnDamaged", Kind = "call", Args = null, Prefix = "PartDamagedPrefix" },
                        new HookSpec { Label = "Carrier.DamageReceived", TypeName = "Assets.Scripts.Levels.AircraftCarrierScript", Member = "DamageReceived", Kind = "call", Args = null, Prefix = "CarrierDamagePrefix" },
            new HookSpec { Label = "Destroyer.DamageReceived", TypeName = "Assets.Scripts.Levels.Enemies.DestroyerScript", Member = "DamageReceived", Kind = "call", Args = null, Prefix = "CarrierDamagePrefix" },
            new HookSpec { Label = "Aircraft.UseFuel", TypeName = "Assets.Scripts.Parts.AircraftScript", Member = "UseFuel", Kind = "call", Args = new[] { typeof(float) }, Prefix = "NoFuelPrefix" },
            new HookSpec { Label = "DamageHandler.GetFinalDamage", TypeName = "Assets.Scripts.Levels.Damage.DamageHandler", Member = "GetFinalDamage", Kind = "call", Args = new[] { typeof(float) }, Prefix = "DamagePrefix" },
            new HookSpec { Label = "ExplosiveForce.Detonate", TypeName = "Assets.Scripts.Explosions.ExplosiveForceScript", Member = "Detonate", Kind = "callArg", Args = new[] { "Assets.Scripts.Parts.AircraftScript" }, Prefix = "ExplosionPrefix" },
            new HookSpec { Label = "MissileWeaponSystem.LockTime", TypeName = "Assets.Scripts.Parts.Targeting.MissileWeaponSystem", Member = "LockTime", Kind = "set", Prefix = "LockTimePrefix" },
            new HookSpec { Label = "TargetingSystem.Update", TypeName = "Assets.Scripts.Parts.Targeting.TargetingSystem", Member = "Update", Kind = "call", Args = new[] { typeof(float) }, Postfix = "TargetingPostfix" },
            new HookSpec { Label = "BulletPool.Create", TypeName = "Assets.Scripts.Levels.Bullets.BulletPool", Member = "Create", Kind = "call", Args = new[] { typeof(Vector3), typeof(Vector3), typeof(Vector3) }, Postfix = "BulletCreatePostfix" }
        };
    }
}
