using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace SpTrainer
{
    /// <summary>
    /// Functional self-test (activated by the __selftest__ marker). It exercises the trainer hooks
    /// on the live player aircraft and writes Trainer.selftest.log with pass/fail results.
    /// </summary>
    internal sealed class SelfTest : MonoBehaviour
    {
        private static bool _started;
        private float _next;
        private int _frameCounter;
        private readonly List<string> _report = new List<string>();
        private readonly List<object> _weapons = new List<object>();
        private Component _player;
        private float _ammoBefore = -1f;
        private float _fuelBefore = -1f;

        private static string MarkerPath { get { return System.IO.Path.Combine(Application.persistentDataPath, "__selftest__"); } }
        private static string ReportPath { get { return System.IO.Path.Combine(Application.persistentDataPath, "Trainer.selftest.log"); } }

        private void Update()
        {
            try { Tick(); }
            catch (Exception ex) { Note("selftest exception: " + ex); }
        }

        private void Tick()
        {
            _frameCounter++;
            if (!_started)
            {
                if (!System.IO.File.Exists(MarkerPath)) return;
                _started = true;
                TrainerSettings.InfiniteAmmo = true;
                TrainerSettings.NoFuelUse = true;
                TrainerSettings.Invincible = true;
                TrainerSettings.FixAircraft = true;
                TrainerSettings.InstantMissileLock = true;
                TrainerSettings.DamageOverride = false;
                TrainerSettings.XrayAI = true;
                Note("hooks applied=" + Patcher.Applied.Count + " failed=" + Patcher.Failed.Count);
                foreach (string f in Patcher.Failed) Note("  FAIL " + f);
                return;
            }

            Component player = FeatureHelpers.PlayerComponent;
            if (player == null) return;
            if (_player == null)
            {
                _player = player;
                Note("player aircraft: " + player.name + " parts=" + GameRefs.GetItems(player, "Parts").Count);
                CollectWeapons();
                Note("weapon instances: " + _weapons.Count);
                _ammoBefore = AmmoSum();
                _fuelBefore = FuelSum();
                Note("ammo before fire: " + _ammoBefore + "   fuel: " + _fuelBefore);
                return;
            }

            if (_frameCounter % 60 == 0 && _weapons.Count > 0)
            {
                FireAllWeapons();
            }

            if (_frameCounter == 240 || _frameCounter == 480)
            {
                float ammoAfter = AmmoSum();
                Note("tick " + _frameCounter + ": ammo=" + ammoAfter + " fuel=" + FuelSum() +
                     " playerDamage=" + GameRefs.GetFloat(_player, "Damage", -1f));
                if (_frameCounter == 480)
                {
                    Note("VERDICT infinite ammo: " + (ammoAfter >= _ammoBefore - 1f ? "PASS" : "FAIL") +
                         " (before " + _ammoBefore + ", after " + ammoAfter + ")");
                    RunInvulnerabilityProbe();
                    WriteReport();
                }
            }
        }

        private void CollectWeapons()
        {
            _weapons.Clear();
            foreach (string name in new[] {
                "Assets.Scripts.Parts.Modifiers.Weapons.GunScript",
                "Assets.Scripts.Parts.Modifiers.Weapons.CannonScript",
                "Assets.Scripts.Parts.Modifiers.Weapons.MissileScript",
                "Assets.Scripts.Parts.Modifiers.Weapons.BombScript" })
            {
                Type t = Patcher.FindType(name);
                if (t == null) { Note("  missing type " + name); continue; }
                foreach (UnityEngine.Object o in UnityEngine.Object.FindObjectsOfType(t))
                {
                    if (o != null) _weapons.Add(o);
                }
            }
        }

        private float AmmoSum()
        {
            float sum = 0f;
            foreach (object w in _weapons)
            {
                if (w == null) continue;
                sum += GameRefs.GetInt(w, "CurrentAmmo", GameRefs.GetInt(w, "TotalAmmo", 0));
            }
            return sum;
        }

        private float FuelSum()
        {
            float sum = 0f;
            Type tankType = Patcher.FindType("Assets.Scripts.Parts.Modifiers.FuelTankScript");
            if (tankType == null) return -1f;
            int count = 0;
            foreach (UnityEngine.Object o in UnityEngine.Object.FindObjectsOfType(tankType))
            {
                object part = GameRefs.GetMember(o, "PartScript");
                object owner = part == null ? null : GameRefs.GetMember(part, "Aircraft");
                if (!FeatureHelpers.IsPlayer(owner)) continue;
                object tank = GameRefs.GetMember(o, "FuelTank");
                if (tank == null) continue;
                sum += GameRefs.GetFloat(tank, "Fuel", 0f);
                count++;
            }
            return count == 0 ? -1f : sum;
        }

        private void FireAllWeapons()
        {
            foreach (object weapon in _weapons)
            {
                var w = weapon as MonoBehaviour;
                if (w == null) continue;
                try
                {
                    MethodInfo fire = w.GetType().GetMethod("Fire", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (fire == null) continue;
                    object[] args = new object[fire.GetParameters().Length];
                    fire.Invoke(w, args);
                }
                catch (Exception ex) { Note("fire " + w.GetType().Name + " -> " + (ex.InnerException ?? ex).Message); }
            }
        }

        private void RunInvulnerabilityProbe()
        {
            try
            {
                object part = GameRefs.GetItems(_player, "Parts")[0];
                float before = GameRefs.GetFloat(part, "PartDamage", 0f);
                MethodInfo onDamaged = part.GetType().GetMethod("OnDamaged", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                    null, new[] { typeof(float), typeof(Vector3), typeof(Vector3) }, null);
                if (onDamaged != null)
                {
                    onDamaged.Invoke(part, new object[] { 50f, Vector3.zero, Vector3.forward });
                }
                float after = GameRefs.GetFloat(part, "PartDamage", 0f);
                Note("invulnerability probe: PartDamage " + before + " -> " + after + " => " + (after <= before ? "PASS" : "FAIL"));
            }
            catch (Exception ex) { Note("invulnerability probe error: " + (ex.InnerException ?? ex).Message); }

            try
            {
                Type handlerType = Patcher.FindType("Assets.Scripts.Levels.Damage.DamageHandler");
                object handler = handlerType == null ? null : Activator.CreateInstance(handlerType, true);
                if (handler != null)
                {
                    MethodInfo final = handlerType.GetMethod("GetFinalDamage", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                        null, new[] { typeof(float) }, null);
                    object result = final.Invoke(handler, new object[] { 10f });
                    Note("damage handler multiplier (override off): 10 -> " + result);
                }
            }
            catch (Exception ex) { Note("damage handler probe error: " + (ex.InnerException ?? ex).Message); }
        }

        private void WriteReport()
        {
            try { System.IO.File.WriteAllLines(ReportPath, _report.ToArray()); } catch { }
            foreach (string line in _report) Log.Write("SELFTEST " + line);
        }

        private void Note(string text)
        {
            _report.Add(text);
            Log.Write("SELFTEST " + text);
        }
    }
}
