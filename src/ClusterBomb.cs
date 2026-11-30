using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UObject = UnityEngine.Object;

namespace SpTrainer
{
    /// <summary>
    /// Tracking cluster bomb.
    ///
    /// Drops 50 genuine Boom-50 blasts onto a target (AI aircraft, carrier or ship). The bombs are
    /// physical bodies that FLY TOWARD the target (homing), so they actually reach moving ships and
    /// aircraft instead of exploding where they spawned. Detonation uses the game's own
    /// BombExplosionScript.CreateExplosion, so force, radius, debris and burn marks are authentic.
    /// </summary>
    internal static class ClusterBomb
    {
        internal const int BombCount = 50;

        private static object _explosion;
        private static float _nextExplosionScan;

        internal enum Kind { Aircraft, Ship, Carrier }

        internal sealed class ClusterTarget
        {
            internal string Label;
            internal Kind Kind;
            internal Component Component;
            internal Vector3 Position;
            internal float Distance;
        }

        private static readonly List<ClusterTarget> Targets = new List<ClusterTarget>();
        private static float _nextScan;
        internal static int Selected;

        internal static int Page;
        internal const int PageSize = 8;

        internal static IList<ClusterTarget> GetTargets()
        {
            if (Time.realtimeSinceStartup >= _nextScan) ScanTargets();
            return Targets;
        }

        internal static int PageCount
        {
            get { int n = (Targets.Count + PageSize - 1) / PageSize; return n < 1 ? 1 : n; }
        }

        internal static void NextPage()
        {
            GetTargets();
            Page = (Page + 1) % PageCount;
        }

        internal static void ScanTargets()
        {
            _nextScan = Time.realtimeSinceStartup + 1f;
            Targets.Clear();

            Component player = FeatureHelpers.PlayerComponent;
            Vector3 origin = player == null ? Vector3.zero : GameRefs.GetAircraftPosition(player);

            Type acType = Patcher.FindType("Assets.Scripts.Parts.AircraftScript");
            if (acType != null)
            {
                foreach (UObject o in UObject.FindObjectsOfType(acType))
                {
                    var ac = o as Component;
                    if (ac == null || FeatureHelpers.IsPlayer(ac)) continue;
                    Vector3 p = GameRefs.GetAircraftPosition(ac);
                    Targets.Add(new ClusterTarget
                    {
                        Label = "[AIR] " + Clean(ac.name),
                        Kind = Kind.Aircraft,
                        Component = ac,
                        Position = p,
                        Distance = Vector3.Distance(p, origin)
                    });
                }
            }

            foreach (string tn in new[]
            {
                "Assets.Scripts.Levels.AircraftCarrierScript",
                "Assets.Scripts.Levels.Enemies.DestroyerScript",
                "Assets.Scripts.Levels.SinkableShipScript"
            })
            {
                Type t = Patcher.FindType(tn);
                if (t == null) continue;
                bool carrier = tn.Contains("Carrier");
                foreach (UObject o in UObject.FindObjectsOfType(t))
                {
                    var ship = o as Component;
                    if (ship == null) continue;
                    Targets.Add(new ClusterTarget
                    {
                        Label = (carrier ? "[CV] " : "[SHIP] ") + Clean(ship.name),
                        Kind = carrier ? Kind.Carrier : Kind.Ship,
                        Component = ship,
                        Position = ship.transform.position,
                        Distance = Vector3.Distance(ship.transform.position, origin)
                    });
                }
            }

            Targets.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            if (Selected >= Targets.Count) Selected = 0;
            int pc = PageCount;
            if (Page >= pc) Page = pc - 1;
        }

        private static string Clean(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "target";
            string n = raw.Replace("AiAircraft:", "").Replace("__designer", "").Trim();
            return n.Length > 20 ? n.Substring(0, 20) : n;
        }

        // ---------------------------------------------------------------- explosion
        private static object FindExplosion()
        {
            if (_explosion != null) return _explosion;
            if (Time.realtimeSinceStartup < _nextExplosionScan) return null;
            _nextExplosionScan = Time.realtimeSinceStartup + 2f;

            Type bombType = Patcher.FindType("Assets.Scripts.Parts.Modifiers.Weapons.BombScript");
            if (bombType != null)
            {
                UObject[] bombs = UObject.FindObjectsOfType(bombType);
                if (bombs.Length > 0)
                {
                    var bomb = bombs[0] as Component;
                    object ex = GetMemberSafe(bomb, "ExplosionScript") ?? GetMemberSafe(bomb, "_explosionScript");
                    if (ex != null) { _explosion = ex; Log.Write("cluster: boom50 explosion acquired"); return _explosion; }
                }
            }
            foreach (string tn in new[]
            {
                "Assets.Scripts.Explosions.BombExplosionScript",
                "Assets.Scripts.Explosions.GeneralExplosionScript"
            })
            {
                Type t = Patcher.FindType(tn);
                if (t == null) continue;
                UObject[] found = UObject.FindObjectsOfType(t);
                if (found.Length > 0) { _explosion = found[0]; return _explosion; }
            }
            return null;
        }

        private static object GetMemberSafe(object o, string name)
        {
            try { return GameRefs.GetMember(o, name); } catch { return null; }
        }

        internal static bool RealBlast(Vector3 position, float scale)
        {
            object ex = FindExplosion();
            if (ex == null) return false;

            try
            {
                var comp = ex as Component;
                if (comp == null) return false;

                // the explosion happens at the component's own transform, so move it there first
                comp.transform.position = position;

                MethodInfo m = null;
                for (Type ty = ex.GetType(); ty != null && m == null; ty = ty.BaseType)
                {
                    foreach (MethodInfo mi in ty.GetMethods(BindingFlags.Public | BindingFlags.NonPublic |
                                                            BindingFlags.Instance | BindingFlags.DeclaredOnly))
                    {
                        if (mi.Name == "Explode") { m = mi; break; }
                    }
                }
                if (m == null) { Log.Write("cluster: Explode missing"); return false; }

                ParameterInfo[] ps = m.GetParameters();
                object[] args = new object[ps.Length];
                for (int i = 0; i < ps.Length; i++)
                {
                    Type pt = ps[i].ParameterType;
                    if (pt == typeof(float)) args[i] = scale;
                    else if (pt == typeof(Vector3?)) args[i] = (Vector3?)Vector3.up;
                    else if (pt.IsEnum)
                    {
                        string[] names = Enum.GetNames(pt);
                        string pick = Array.Find(names, s => s.IndexOf("Ground", StringComparison.OrdinalIgnoreCase) >= 0);
                        args[i] = Enum.Parse(pt, pick ?? names[0]);
                    }
                    else args[i] = null;
                }

                m.Invoke(ex, args);
                _blasts++;
                if (_blasts <= 3 || _blasts % 25 == 0)
                    Log.Write("cluster blast #" + _blasts + " at " + position);
                return true;
            }
            catch (Exception err)
            {
                Exception inner = err.InnerException ?? err;
                Log.Write("cluster blast: " + inner.GetType().Name + " " + inner.Message);
                return false;
            }
        }

        private static int _blasts;

        // ---------------------------------------------------------------- drop
        internal static bool DropOn(int index)
        {
            if (Time.realtimeSinceStartup >= _nextScan) ScanTargets();
            if (Targets.Count == 0) { MenuGui.ShowToast("no targets nearby"); return false; }
            if (index < 0 || index >= Targets.Count) index = 0;
            return DropOn(Targets[index]);
        }

        internal static bool DropOn(ClusterTarget target)
        {
            if (target == null) return false;
            try
            {
                Component player = FeatureHelpers.PlayerComponent;
                Vector3 from = player != null
                    ? GameRefs.GetAircraftPosition(player)
                    : target.Position + Vector3.up * 120f;

                for (int i = 0; i < BombCount; i++)
                {
                    // spawn in a ring around the player (or above the target if no player)
                    float ring = 8f + (i % 5) * 6f;
                    float ang = (i * 137.5f) * Mathf.Deg2Rad;
                    Vector3 at = from + new Vector3(Mathf.Cos(ang) * ring, 12f + (i % 4) * 6f, Mathf.Sin(ang) * ring);

                    var go = new GameObject("SpTrainer_Boom50_" + i);
                    go.transform.position = at;

                    var rb = go.AddComponent<Rigidbody>();
                    rb.mass = 250f;
                    rb.useGravity = false;
                    rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                    Vector3 dir = (target.Position - at).normalized;
                    rb.velocity = dir * 180f;

                    var homing = go.AddComponent<ClusterBombHoming>();
                    homing.Bind(target.Component, target.Position, 1f + (i % 3) * 0.2f);
                }

                MenuGui.ShowToast("cluster: " + BombCount + " Boom 50 -> " + target.Label);
                Log.Write("cluster drop " + BombCount + " -> " + target.Label);
                return true;
            }
            catch (Exception ex)
            {
                Log.Write("cluster drop: " + ex.Message);
                return false;
            }
        }
    }

    /// <summary>Flies a bomb into its target, then fires the game's Boom 50 explosion.</summary>
    internal class ClusterBombHoming : MonoBehaviour
    {
        private Component _target;
        private Vector3 _lastPos;
        private float _scale = 1f;
        private float _life = 7f;
        private float _speed = 180f;
        private int _ticks;

        internal void Bind(Component target, Vector3 pos, float scale)
        {
            _target = target;
            _lastPos = pos;
            _scale = scale;
        }

        private void FixedUpdate()
        {
            _life -= Time.fixedDeltaTime;
            Rigidbody rb = GetComponent<Rigidbody>();
            if (rb == null) return;

            Vector3 aim;
            if (_target != null)
            {
                try
                {
                    Type t = _target.GetType();
                    if (t.Name == "AircraftCarrierScript" || t.Name == "DestroyerScript" || t.Name == "SinkableShipScript")
                        aim = _target.transform.position;
                    else
                        aim = GameRefs.GetAircraftPosition(_target);
                    _lastPos = aim;
                }
                catch { aim = _lastPos; }
            }
            else aim = _lastPos;

            Vector3 to = aim - rb.position;
            float dist = to.magnitude;

            if (dist < 12f || _life <= 0f)
            {
                ClusterBomb.RealBlast(rb.position, _scale);
                Destroy(gameObject);
                return;
            }

            _speed = Mathf.Min(_speed + 220f * Time.fixedDeltaTime, 700f);
            Vector3 desired = to.normalized * _speed;
            rb.velocity = Vector3.Slerp(rb.velocity, desired, 6f * Time.fixedDeltaTime);
            transform.rotation = Quaternion.LookRotation(rb.velocity.sqrMagnitude > 1f ? rb.velocity : to, Vector3.up);
        }
    }
}
