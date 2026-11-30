using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UObject = UnityEngine.Object;

namespace SpTrainer
{
    /// <summary>
    /// Infinite ammo for every weapon class plus infinite flares/chaff.
    ///
    /// Verified per class:
    ///  - GunScript     : int backing field &lt;CurrentAmmo&gt;, TotalAmmo is int.MaxValue.
    ///  - CannonScript  : private int _currentAmmo.
    ///  - RocketPod     : IList _rockets (each element is a rocket prop).
    ///  - RocketWeapon  : int CurrentAmmo, part detaches on fire.
    ///  - Missile/Bomb  : one round per mounted part; the part is detached by DetacherScript.
    ///  - CounterMeasure: CounterMeasureDispenser.Ammo int; Update() gates on Ammo > 0.
    /// Detached ordnance is cloned back onto its original mount, with per-type caps.
    /// </summary>
    internal static class WeaponAmmo
    {
        internal static readonly List<Component> Scan = new List<Component>();
        private static float _nextScan;
        private static int _count = -1;
        private static float _nextRespawn;
        private static int _respawned;

        private static readonly HashSet<int> OurClones = new HashSet<int>();
        private static readonly Dictionary<string, int> Respawns = new Dictionary<string, int>();
        private const int MaxRespawnPerType = 24;

        private static readonly string[] Types =
        {
            "Assets.Scripts.Parts.Modifiers.Weapons.GunScript",
            "Assets.Scripts.Parts.Modifiers.Weapons.CannonScript",
            "Assets.Scripts.Parts.Modifiers.Weapons.RocketPodScript",
            "Assets.Scripts.Parts.Modifiers.Weapons.RocketWeaponScript",
            "Assets.Scripts.Parts.Modifiers.Weapons.MissileScript",
            "Assets.Scripts.Parts.Modifiers.Weapons.BombScript",
            "Assets.Scripts.Parts.Modifiers.Weapons.CounterMeasureDispenserScript"
        };

        internal static void Service()
        {
            ScanAll();
            if (TrainerSettings.InfiniteAmmo) RefillAll();
            if (TrainerSettings.InfiniteFlares) RefillFlares();
            if (Time.realtimeSinceStartup >= _nextRespawn)
            {
                _nextRespawn = Time.realtimeSinceStartup + 0.5f;
                RespawnDetached();
            }
        }

        private static void ScanAll()
        {
            if (_count > 0 && Time.realtimeSinceStartup < _nextScan) return;
            _nextScan = Time.realtimeSinceStartup + 1.5f;
            Scan.Clear();
            foreach (string name in Types)
            {
                Type t = Patcher.FindType(name);
                if (t == null) continue;
                foreach (UObject o in UObject.FindObjectsOfType(t))
                {
                    var c = o as Component;
                    if (c == null || OurClones.Contains(c.GetInstanceID())) continue;
                    if (!Scan.Contains(c)) Scan.Add(c);
                }
            }
            if (Scan.Count != _count)
            {
                _count = Scan.Count;
                if (_count > 80) Log.Write("WARN weapons=" + _count);
            }
        }

        private static Component PartOf(Component w)
        {
            if (w == null) return null;
            try
            {
                object p = GameRefs.GetMember(w, "PartScript");
                if (p == null) p = GameRefs.GetMember(w, "_part");
                return p as Component;
            }
            catch { return null; }
        }

        private static bool IsPlayer(Component w)
        {
            Component part = PartOf(w);
            if (part == null) return false;
            object owner = null;
            try { owner = GameRefs.GetMember(part, "Aircraft"); } catch { }
            return FeatureHelpers.IsPlayer(owner);
        }

        // ---------------------------------------------------------------- ammo
        private static void RefillAll()
        {
            for (int i = 0; i < Scan.Count; i++)
            {
                Component w = Scan[i];
                if (w == null || !IsPlayer(w)) continue;
                string type = w.GetType().Name;
                if (type == "CounterMeasureDispenserScript") continue;   // handled by flares toggle
                Refill(w);
            }
        }

        internal static void Refill(Component w)
        {
            if (w == null) return;
            string type = w.GetType().Name;
            switch (type)
            {
                case "GunScript":
                    SetField(w, "<CurrentAmmo>k__BackingField", 3000);
                    SetField(w, "IsDamaged", false);
                    SetField(w, "_fireTimer", 0f);
                    break;
                case "CannonScript":
                    SetField(w, "_currentAmmo", 500);
                    SetField(w, "_fuseOverride", null);
                    break;
                case "RocketPodScript":
                case "RocketWeaponScript":
                case "MissileScript":
                case "BombScript":
                default:
                    Set(w, "CurrentAmmo", Math.Max(1, GameRefs.GetInt(w, "TotalAmmo", 1)));
                    break;
            }
            FillRockets(w);
        }

        private static void FillRockets(Component w)
        {
            try
            {
                FieldInfo f = w.GetType().GetField("_rockets", BindingFlags.Instance | BindingFlags.NonPublic);
                if (f == null) return;
                var list = f.GetValue(w) as IList;
                if (list == null || list.Count == 0 || list.Count >= 8) return;
                object tpl = list[0];
                for (int i = list.Count; i < 8; i++) list.Add(tpl);
            }
            catch { }
        }

        // ---------------------------------------------------------------- flares
        private static readonly Dictionary<int, int> FlareAmmo = new Dictionary<int, int>();
        private static float _nextFlareCheck;

        private static void RefillFlares()
        {
            if (Time.realtimeSinceStartup < _nextFlareCheck) return;
            _nextFlareCheck = Time.realtimeSinceStartup + 0.2f;
            Type t = Patcher.FindType("Assets.Scripts.Parts.Modifiers.Weapons.CounterMeasureDispenserScript");
            if (t == null) return;
            foreach (UObject o in UObject.FindObjectsOfType(t))
            {
                var script = o as Component;
                if (script == null || !IsPlayer(script)) continue;
                try
                {
                    object dispenser = GameRefs.GetMember(script, "_modifier");
                    if (dispenser == null) continue;
                    int ammo = GameRefs.GetInt(dispenser, "Ammo", 0);
                    int max;
                    if (!FlareAmmo.TryGetValue(script.GetInstanceID(), out max) || ammo > max) max = Math.Max(ammo, 60);
                    FlareAmmo[script.GetInstanceID()] = max;
                    if (ammo < max) Set(dispenser, "Ammo", max);
                    SetField(script, "_timeSinceLastDispension", 999f);
                    SetField(script, "_launchInputLastFrame", true);   // allow re-trigger
                }
                catch { }
            }
        }

        // ---------------------------------------------------------------- respawn
        private static void RespawnDetached()
        {
            if (!TrainerSettings.InfiniteAmmo) return;
            for (int i = 0; i < Scan.Count; i++)
            {
                Component w = Scan[i];
                if (w == null || !IsPlayer(w)) continue;
                string type = w.GetType().Name;
                if (type == "RocketWeaponScript") { RespawnRocketWeapon(w); continue; }
                if (type != "MissileScript" && type != "BombScript") continue;

                Component part = PartOf(w);
                if (part == null) continue;
                if (StillAttached(part)) continue;

                int used;
                Respawns.TryGetValue(type, out used);
                if (used >= MaxRespawnPerType) continue;
                if (Clone(part))
                {
                    Respawns[type] = used + 1;
                    return;
                }
            }
        }

        private static void RespawnRocketWeapon(Component w)
        {
            Component part = PartOf(w);
            if (part == null) return;
            if (StillAttached(part)) return;
            int used;
            Respawns.TryGetValue("RocketWeaponScript", out used);
            if (used >= MaxRespawnPerType) return;
            if (Clone(part)) Respawns["RocketWeaponScript"] = used + 1;
        }

        private static bool StillAttached(Component part)
        {
            try
            {
                object c = GameRefs.GetMember(part, "ConnectedToMainCockpit");
                if (c is bool) return (bool)c;
            }
            catch { }
            return true;
        }

        private static bool Clone(Component part)
        {
            try
            {
                Transform parent = part.transform.parent;
                if (parent == null) return false;
                GameObject go = UObject.Instantiate(part.gameObject, parent) as GameObject;
                if (go == null) return false;
                go.SetActive(true);
                foreach (MonoBehaviour mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb == null) continue;
                    OurClones.Add(mb.GetInstanceID());
                    string n = mb.GetType().Name;
                    if (n == "MissileScript" || n == "BombScript" || n == "RocketScript" || n == "RocketWeaponScript")
                    {
                        Set(mb, "Launched", false);
                        Set(mb, "Fired", false);
                        Set(mb, "Detonated", false);
                        Set(mb, "IsLaunched", false);
                        Set(mb, "CurrentAmmo", 1);
                    }
                }
                _respawned++;
                if (_respawned <= 4 || _respawned % 20 == 0) Log.Write("ammo respawn #" + _respawned + " " + part.name);
                return true;
            }
            catch (Exception ex)
            {
                Log.Write("respawn failed: " + ex.Message);
                return false;
            }
        }

        // ---------------------------------------------------------------- helpers
        private static void Set(object target, string prop, object value)
        {
            try { GameRefs.SetMember(target, prop, value); } catch { }
        }

        private static void SetField(object target, string field, object value)
        {
            if (target == null) return;
            try
            {
                FieldInfo f = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (f == null) return;
                if (value == null) { f.SetValue(target, null); return; }
                if (f.FieldType == typeof(int)) f.SetValue(target, Convert.ToInt32(value));
                else if (f.FieldType == typeof(float)) f.SetValue(target, Convert.ToSingle(value));
                else if (f.FieldType == typeof(bool)) f.SetValue(target, Convert.ToBoolean(value));
                else f.SetValue(target, value);
            }
            catch { }
        }
    }

    internal static class InfiniteAmmoFeature
    {
        internal static void Tick() { WeaponAmmo.Service(); }
    }
}
