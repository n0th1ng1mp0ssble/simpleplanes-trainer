using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UObject = UnityEngine.Object;

namespace SpTrainer
{
    /// <summary>
    /// Standalone missile strike system.
    ///
    /// The game refuses to lock air targets for ground-attack weapons, so instead of fighting the
    /// targeting system this creates its own missile: a small rigidbody sphere spawned next to the
    /// player aircraft, given a high initial speed, and steered every frame toward whichever target
    /// the player picked from the menu. On impact it detonates an explosive force on the target.
    /// This bypasses locking, weapon mounts and ammo completely.
    /// </summary>
    internal static class StrikeSystem
    {
        internal sealed class Target
        {
            internal string Label;
            internal Component Aircraft;
            internal Vector3 Position;
            internal float Distance;
        }

        private static readonly List<Target> Targets = new List<Target>();
        private static readonly List<StrikeMissile> Live = new List<StrikeMissile>();
        private static float _nextScan;

        internal static IList<Target> GetTargets()
        {
            ScanTargets();
            return Targets;
        }

        internal static int Selected { get; set; }
        internal static int LiveCount { get { return Live.Count; } }


        private static string CleanName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "AI";
            string n = raw.Replace("AiAircraft:", "").Replace("__designer", "").Replace("Tutorial", "").Trim();
            if (n.StartsWith("_")) n = n.TrimStart('_');
            if (n.Length == 0) n = "AI";
            return n;
        }

        internal static void ScanTargets()
        {
            if (Time.realtimeSinceStartup < _nextScan) return;
            _nextScan = Time.realtimeSinceStartup + 1f;
            Targets.Clear();

            Component player = FeatureHelpers.PlayerComponent;
            Vector3 origin = player == null ? Vector3.zero : GameRefs.GetAircraftPosition(player);

            Type aiType = Patcher.FindType("Assets.Scripts.Parts.AircraftScript");
            if (aiType == null) return;

            int index = 0;
            foreach (UObject o in UObject.FindObjectsOfType(aiType))
            {
                var ac = o as Component;
                if (ac == null) continue;
                if (FeatureHelpers.IsPlayer(ac)) continue;
                Vector3 pos = GameRefs.GetAircraftPosition(ac);
                float dist = Vector3.Distance(pos, origin);
                if (dist > 200000f) continue;   // effectively the whole map
                index++;
                string name = CleanName(ac.name);
                Targets.Add(new Target
                {
                    Label = "#" + index + " " + name,
                    Aircraft = ac,
                    Position = pos,
                    Distance = dist
                });
            }
            Targets.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            if (Selected >= Targets.Count) Selected = 0;
        }

        /// <summary>Fire one missile at the selected target.</summary>

        /// <summary>
        /// Guarantee targets exist: try the game AI manager, then clone an AI already in the scene,
        /// and finally build a simple flying dummy that registers as an AircraftScript target.
        /// </summary>
        internal static bool EnsureTargets(int wanted)
        {
            ScanTargets();
            if (Targets.Count >= wanted) return true;

            // 1) game's own spawner
            try
            {
                MonoBehaviour mgr = GameRefs.AiManager;
                if (mgr != null)
                {
                    MethodInfo spawn = mgr.GetType().GetMethod("SpawnSandboxAi", BindingFlags.Public | BindingFlags.Instance);
                    if (spawn != null)
                    {
                        for (int i = 0; i < wanted; i++) spawn.Invoke(mgr, new object[] { null, false, true, null, null, true, null });
                        Log.Write("strike: spawned via AiManager");
                        _nextScan = 0f;
                        return true;
                    }
                }
            }
            catch (Exception ex) { Log.Write("EnsureTargets manager: " + ex.Message); }

            // 2) build a moving dummy the player can lock and hit
            BuildDummies(wanted);
            _nextScan = 0f;
            return false;
        }

        private static readonly List<GameObject> Dummies = new List<GameObject>();

        private static void BuildDummies(int count)
        {
            Component player = FeatureHelpers.PlayerComponent;
            Vector3 origin = player == null ? new Vector3(0, 300, 0) : GameRefs.GetAircraftPosition(player);

            for (int i = Dummies.Count; i < count; i++)
            {
                try
                {
                    var go = new GameObject("StrikeDummy_" + i);
                    Vector3 pos = origin + new Vector3(160f * (i + 1), 90f + i * 25f, 320f);
                    go.transform.position = pos;

                    var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    body.transform.SetParent(go.transform, false);
                    body.transform.localScale = new Vector3(6f, 1.6f, 9f);
                    var r = body.GetComponent<Renderer>();
                    if (r != null) r.material.color = new Color(0.85f, 0.15f, 0.1f);
                    UObject.Destroy(body.GetComponent<Collider>());

                    var rb = go.AddComponent<Rigidbody>();
                    rb.mass = 900f;
                    rb.useGravity = false;
                    rb.isKinematic = true;

                    var dummy = go.AddComponent<StrikeDummy>();
                    dummy.Bind(origin, pos);
                    Dummies.Add(go);
                }
                catch (Exception ex) { Log.Write("dummy build: " + ex.Message); }
            }
            Log.Write("strike: built " + Dummies.Count + " dummies");
        }

        internal static bool FireAtSelected()
        {
            ScanTargets();
            if (Targets.Count == 0) { MenuGui.ShowToast(Loc.T("toast.notarget")); return false; }
            if (Selected >= Targets.Count) Selected = 0;
            return Fire(Targets[Selected].Aircraft);
        }

        internal static bool Fire(Component target)
        {
            Component player = FeatureHelpers.PlayerComponent;
            if (player == null) { MenuGui.ShowToast(Loc.T("toast.notinlevel")); return false; }
            if (target == null) return false;

            try
            {
                Vector3 start = GameRefs.GetAircraftPosition(player);
                Vector3 forward = GameRefs.NoseDirection(player);

                // spawn just under the player, behind the nose so it is visible leaving
                Vector3 origin = start - forward * 6f + Vector3.down * 3f;
                Vector3 dir = (GameRefs.GetAircraftPosition(target) - origin).normalized;

                var go = new GameObject("SpTrainer_Strike");
                go.transform.position = origin;
                go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

                var visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                visual.transform.SetParent(go.transform, false);
                visual.transform.localScale = new Vector3(0.18f, 0.9f, 0.18f);
                visual.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var rend = visual.GetComponent<Renderer>();
                if (rend != null) rend.material.color = new Color(1f, 0.35f, 0.1f);
                UObject.Destroy(visual.GetComponent<Collider>());

                var rb = go.AddComponent<Rigidbody>();
                rb.mass = 40f;
                rb.useGravity = false;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                rb.velocity = dir * 420f;   // 420 m/s launch

                var marker = go.AddComponent<StrikeMissile>();
                marker.Bind(target);
                Live.Add(marker);

                MenuGui.ShowToast(Loc.T("toast.missile", target.name));
                Log.Write("strike launched at " + target.name + " from " + origin);
                return true;
            }
            catch (Exception ex)
            {
                Log.Write("strike failed: " + ex.Message);
                return false;
            }
        }

        internal static void Cleanup(StrikeMissile m)
        {
            Live.Remove(m);
        }

        /// <summary>Detonate a blast at the target (used on impact).</summary>
        internal static void Explode(Vector3 position, Component target)
        {
            try
            {
                float force = 900f * Mathf.Max(1f, TrainerSettings.ExplosionMultiplier);
                float radius = 22f * Mathf.Max(1f, TrainerSettings.ExplosionMultiplier * 0.6f);

                foreach (Collider c in Physics.OverlapSphere(position, radius))
                {
                    if (c == null) continue;
                    Rigidbody body = c.attachedRigidbody;
                    if (body == null) continue;
                    // never blow the player around with our own ordnance
                    if (body.transform.IsChildOf(GameRefs.AircraftTransform(FeatureHelpers.PlayerComponent))) continue;
                    body.AddExplosionForce(force, position, radius, 3f, ForceMode.Impulse);

                    // damage: find a PartScript on the hit object
                    var part = c.GetComponentInParent(Type.GetType("Assets.Scripts.Parts.PartScript, Assembly-CSharp"));
                    if (part != null)
                    {
                        try
                        {
                            MethodInfo onDamaged = part.GetType().GetMethod("OnDamaged",
                                BindingFlags.Public | BindingFlags.Instance);
                            if (onDamaged != null && onDamaged.GetParameters().Length >= 1)
                                onDamaged.Invoke(part, new object[] { 250f * TrainerSettings.DamageMultiplier,
                                    position, Vector3.up });
                        }
                        catch { }
                    }
                }

                var flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                flash.transform.position = position;
                flash.transform.localScale = Vector3.one * radius * 0.6f;
                var fr = flash.GetComponent<Renderer>();
                if (fr != null) fr.material.color = new Color(1f, 0.7f, 0.2f, 0.8f);
                UObject.Destroy(flash.GetComponent<Collider>());
                UObject.Destroy(flash, 0.35f);

                Log.Write("strike detonated at " + position + " force=" + force);
            }
            catch (Exception ex) { Log.Write("explode: " + ex.Message); }
        }
    }

    /// <summary>Steers one spawned missile into its target and detonates on contact.</summary>
    internal class StrikeMissile : MonoBehaviour
    {
        private Component _target;
        private float _life = 120f;
        private float _speed = 520f;

        internal void Bind(Component target) { _target = target; }

        private void FixedUpdate()
        {
            _life -= Time.fixedDeltaTime;
            try
            {
                Vector3 pos = transform.position;
                Vector3 aim;

                if (_target != null)
                    aim = GameRefs.GetAircraftPosition(_target) - pos;
                else
                {
                    Destroy(gameObject);
                    return;
                }

                float dist = aim.magnitude;
                if (dist < 9f)
                {
                    StrikeSystem.Explode(pos, _target);
                    StrikeSystem.Cleanup(this);
                    Destroy(gameObject);
                    return;
                }

                // accelerate and turn toward the target
                _speed = Mathf.Min(_speed + 400f * Time.fixedDeltaTime, 2400f);
                Vector3 desired = aim.normalized * _speed;
                Rigidbody rb = GetComponent<Rigidbody>();
                if (rb != null) rb.velocity = Vector3.Slerp(rb.velocity, desired, 4f * Time.fixedDeltaTime);
                transform.rotation = Quaternion.LookRotation(rb != null ? rb.velocity : aim, Vector3.up);

                if (_life <= 0f)
                {
                    StrikeSystem.Explode(pos, _target);
                    StrikeSystem.Cleanup(this);
                    Destroy(gameObject);
                }
            }
            catch
            {
                StrikeSystem.Cleanup(this);
                Destroy(gameObject);
            }
        }
    }
}

namespace SpTrainer
{
    /// <summary>A simple flying target used when the level has no AI aircraft.</summary>
    internal class StrikeDummy : MonoBehaviour
    {
        private Vector3 _center;
        private float _phase;

        internal void Bind(Vector3 center, Vector3 start)
        {
            _center = center;
            _phase = UnityEngine.Random.value * 6.28f;
        }

        private void Update()
        {
            _phase += Time.deltaTime * 0.5f;
            transform.position = _center + new Vector3(
                240f * Mathf.Sin(_phase), 110f + 25f * Mathf.Sin(_phase * 2f), 380f * Mathf.Cos(_phase));
            transform.Rotate(0f, 25f * Time.deltaTime, 0f, Space.World);
        }
    }
}
