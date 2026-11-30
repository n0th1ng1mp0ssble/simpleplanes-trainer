using System;
using System.Collections.Generic;
using UnityEngine;
using UObject = UnityEngine.Object;

namespace SpTrainer
{
    /// <summary>
    /// Steers live projectiles toward the locked target.
    /// A tiny tracker component is attached to each newly seen player projectile; it curves the
    /// rigidbody every frame, which works for gun bullets and cannon shells alike because both
    /// are physics bodies spawned from the same prefab pool.
    /// </summary>
    internal static class HomingBullets
    {
        private static float _next;
        private static readonly HashSet<int> Tracked = new HashSet<int>();

        internal static void Tick()
        {
            if (!TrainerSettings.BulletHoming || !Homing.HasTarget) return;
            if (Time.realtimeSinceStartup < _next) return;
            _next = Time.realtimeSinceStartup + 0.25f;

            try
            {
                foreach (BulletMarker m in UObject.FindObjectsOfType<BulletMarker>())
                {
                    if (m != null) Tracked.Add(m.GetInstanceID());
                }
                // attach markers to untracked projectiles near the player
                Component player = FeatureHelpers.PlayerComponent;
                if (player == null) return;
                Vector3 origin = GameRefs.GetAircraftPosition(player);

                int added = 0;
                foreach (Rigidbody rb in UObject.FindObjectsOfType<Rigidbody>())
                {
                    if (rb == null || rb.isKinematic) continue;
                    int id = rb.GetInstanceID();
                    if (Tracked.Contains(id)) continue;
                    float dist = Vector3.Distance(rb.position, origin);
                    if (dist > 400f) continue;
                    if (rb.velocity.magnitude < 50f) continue;      // not a projectile
                    if (rb.GetComponent<BulletMarker>() != null) { Tracked.Add(id); continue; }
                    rb.gameObject.AddComponent<BulletMarker>();
                    Tracked.Add(id);
                    if (++added >= 12) break;
                }
            }
            catch { }
        }
    }

    /// <summary>Per-projectile homing driver.</summary>
    internal class BulletMarker : MonoBehaviour
    {
        private float _life = 6f;

        private void Update()
        {
            _life -= Time.deltaTime;
            if (_life <= 0f || !TrainerSettings.BulletHoming || !Homing.HasTarget) return;
            try
            {
                Rigidbody rb = GetComponent<Rigidbody>();
                if (rb == null || rb.isKinematic) return;
                Vector3 aim = Homing.TargetPosition - rb.position;
                if (aim.sqrMagnitude < 9f) return;
                float speed = rb.velocity.magnitude;
                if (speed < 20f) return;
                float strength = Mathf.Clamp(TrainerSettings.HomingStrength, 0.05f, 0.9f) * Time.deltaTime * 12f;
                rb.velocity = Vector3.Slerp(rb.velocity, aim.normalized * speed, strength);
            }
            catch { }
        }
    }
}
