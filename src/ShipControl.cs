using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace SpTrainer
{
    /// <summary>
    /// Ship control for USS Beast and the WW2 Destroyers.
    ///
    /// DestroyerScript.Update() rewrites velocity every frame as transform.forward * _topSpeed,
    /// so the only way to make a ship follow player input is to:
    ///  - rotate its RigidBody toward the requested heading (the game then drives it forward), and
    ///  - set the private _topSpeed field to the requested speed.
    /// USS Beast is a SinkableShipScript hull with a RigidBody, so the same treatment applies,
    /// with velocity written directly since no Update() overwrites it.
    /// </summary>
    internal static class ShipControl
    {
        private static readonly List<Component> Ships = new List<Component>();
        private static float _nextScan;
        private static float _nextLog;

        internal static int ShipCount { get { return Ships.Count; } }

        internal static void Scan()
        {
            if (Time.realtimeSinceStartup < _nextScan) return;
            _nextScan = Time.realtimeSinceStartup + 3f;
            Ships.Clear();
            foreach (string name in new[]
            {
                "Assets.Scripts.Levels.Enemies.DestroyerScript",
                "Assets.Scripts.Levels.SinkableShipScript"
            })
            {
                Type t = Patcher.FindType(name);
                if (t == null) continue;
                foreach (UnityEngine.Object o in UnityEngine.Object.FindObjectsOfType(t))
                {
                    var c = o as Component;
                    if (c != null && !Ships.Contains(c)) Ships.Add(c);
                }
            }
        }

        internal static string Describe()
        {
            Scan();
            int destroyers = 0, hulls = 0;
            foreach (Component s in Ships)
            {
                if (s == null) continue;
                if (s.GetType().Name == "DestroyerScript") destroyers++; else hulls++;
            }
            return "舰船 " + Ships.Count + "（驱逐舰 " + destroyers + " / 舰体 " + hulls + "）";
        }

        internal static float HeadingOf(Component ship)
        {
            Rigidbody rb = BodyOf(ship);
            if (rb == null) return 0f;
            Vector3 f = rb.transform.forward;
            float y = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            if (y < 0f) y += 360f;
            return y;
        }

        internal static float SpeedOf(Component ship)
        {
            if (ship.GetType().Name == "DestroyerScript") return GameRefs.GetFloat(ship, "_topSpeed", 0f);
            Rigidbody rb = BodyOf(ship);
            if (rb == null) return 0f;
            Vector3 v = rb.velocity;
            v.y = 0f;
            return v.magnitude;
        }

        private static Rigidbody BodyOf(Component ship)
        {
            try
            {
                object rb = GameRefs.GetMember(ship, "RigidBody");
                return rb as Rigidbody;
            }
            catch { return null; }
        }

        /// <summary>Turn every ship to the requested compass heading (0-359).</summary>
        internal static void SetHeading(float heading)
        {
            Scan();
            int ok = 0;
            foreach (Component ship in Ships)
            {
                if (ship == null) continue;
                Rigidbody rb = BodyOf(ship);
                if (rb == null) continue;
                try
                {
                    Vector3 dir = Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
                    rb.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
                    if (ship.GetType().Name != "DestroyerScript")
                    {
                        Vector3 v = rb.velocity;
                        float speed = new Vector3(v.x, 0f, v.z).magnitude;
                        rb.velocity = dir * speed;
                    }
                    ok++;
                }
                catch { }
            }
            MenuGui.ShowToast("ship heading " + heading.ToString("0") + " deg (" + ok + " ships)");
            Log.Write("ship heading " + heading + " applied to " + ok + " ships");
        }

        /// <summary>Set every ship's target speed (m/s for ships).</summary>
        internal static void SetSpeed(float knots)
        {
            Scan();
            float ms = Mathf.Max(0f, knots * 0.5144444f);
            int ok = 0;
            foreach (Component ship in Ships)
            {
                if (ship == null) continue;
                try
                {
                    if (ship.GetType().Name == "DestroyerScript")
                    {
                        FieldInfo f = ship.GetType().GetField("_topSpeed", BindingFlags.Instance | BindingFlags.NonPublic);
                        if (f != null) f.SetValue(ship, ms);
                    }
                    else
                    {
                        Rigidbody rb = BodyOf(ship);
                        if (rb != null)
                        {
                            Vector3 f = rb.transform.forward;
                            f.y = 0f;
                            rb.velocity = f.normalized * ms;
                        }
                    }
                    ok++;
                }
                catch { }
            }
            MenuGui.ShowToast("ship speed " + knots.ToString("0") + " kt (" + ok + " ships)");
            Log.Write("ship speed " + knots + " kt -> " + ok + " ships");
        }

        /// <summary>Freeze / resume ship motion.</summary>
        internal static void Stop()
        {
            Scan();
            foreach (Component ship in Ships)
            {
                if (ship == null) continue;
                try
                {
                    if (ship.GetType().Name == "DestroyerScript")
                    {
                        FieldInfo f = ship.GetType().GetField("_topSpeed", BindingFlags.Instance | BindingFlags.NonPublic);
                        if (f != null) f.SetValue(ship, 0f);
                    }
                    Rigidbody rb = BodyOf(ship);
                    if (rb != null) rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
                }
                catch { }
            }
            MenuGui.ShowToast("ships stopped");
        }

        /// <summary>
        /// Keyboard control with FIXED steps: W adds one step of speed, S subtracts one step.
        /// A/D nudge the heading by a fixed number of degrees per press. Nothing ramps while held.
        /// </summary>
        internal static void Tick()
        {
            if (!TrainerSettings.ControlShips) return;
            Scan();

            if (KeyTyping.Pressed(VK_W))  NudgeSpeed(+TrainerSettings.ShipStepKnots);
            if (KeyTyping.Pressed(VK_S))  NudgeSpeed(-TrainerSettings.ShipStepKnots);
            if (KeyTyping.Pressed(VK_A))  NudgeHeading(-TrainerSettings.ShipStepDegrees);
            if (KeyTyping.Pressed(VK_D))  NudgeHeading(+TrainerSettings.ShipStepDegrees);

            if (Time.realtimeSinceStartup - _nextLog > 15f)
            {
                _nextLog = Time.realtimeSinceStartup;
                Log.Write("ships=" + Ships.Count + " speed=" + TrainerSettings.ShipSpeedKnots.ToString("0") +
                          " heading=" + TrainerSettings.ShipHeading.ToString("0"));
            }
        }

        private static void NudgeSpeed(float delta)
        {
            TrainerSettings.ShipSpeedKnots = Mathf.Max(0f, TrainerSettings.ShipSpeedKnots + delta);
            SetSpeed(TrainerSettings.ShipSpeedKnots);
            MenuGui.ShowToast("ship speed " + TrainerSettings.ShipSpeedKnots.ToString("0") + " kt");
        }

        private static void NudgeHeading(float delta)
        {
            TrainerSettings.ShipHeading = Mathf.Repeat(TrainerSettings.ShipHeading + delta, 360f);
            SetHeading(TrainerSettings.ShipHeading);
            MenuGui.ShowToast("ship heading " + TrainerSettings.ShipHeading.ToString("0") + " deg");
        }

        private const int VK_W = 0x57;
        private const int VK_S = 0x53;
        private const int VK_A = 0x41;
        private const int VK_D = 0x44;
    }
}
