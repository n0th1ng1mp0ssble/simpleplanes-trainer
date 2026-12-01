using System;
using System.Collections.Generic;
using UnityEngine;
using UObject = UnityEngine.Object;

namespace SpTrainer
{
    /// <summary>
    /// Building tools: drop physics-aware structures into the world in front of the aircraft.
    /// Everything is made of primitives, so it works in any level without prefabs.
    /// </summary>
    internal static class Builder
    {
        private static readonly List<GameObject> Built = new List<GameObject>();

        private static Vector3 SpawnPoint(float ahead, float up)
        {
            Component player = FeatureHelpers.PlayerComponent;
            if (player == null) return Vector3.zero;
            Vector3 pos = GameRefs.GetAircraftPosition(player);
            Vector3 fwd = GameRefs.NoseDirection(player);
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();
            return pos + fwd * ahead + Vector3.up * up;
        }

        private static GameObject Cube(Vector3 pos, Vector3 scale, Color color, bool physics = true, float mass = 0f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.position = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            if (r != null) r.material.color = color;
            if (physics)
            {
                var rb = go.AddComponent<Rigidbody>();
                rb.mass = mass > 0f ? mass : Mathf.Max(10f, scale.x * scale.y * scale.z * 40f);
            }
            Built.Add(go);
            return go;
        }

        /// <summary>A stack of colourful towers, like a tiny city.</summary>
        internal static void BuildCity()
        {
            try
            {
                Vector3 origin = SpawnPoint(320f, 40f);
                Color[] palette =
                {
                    new Color(0.75f, 0.78f, 0.82f), new Color(0.85f, 0.72f, 0.55f),
                    new Color(0.6f, 0.72f, 0.85f), new Color(0.8f, 0.6f, 0.62f),
                    new Color(0.7f, 0.8f, 0.7f)
                };
                int count = 0;
                for (int gx = -3; gx <= 3; gx++)
                {
                    for (int gz = -3; gz <= 3; gz++)
                    {
                        if (UnityEngine.Random.value < 0.35f) continue;
                        float h = UnityEngine.Random.Range(40f, 190f);
                        float w = UnityEngine.Random.Range(18f, 34f);
                        Vector3 p = origin + new Vector3(gx * 46f, h * 0.5f, gz * 46f);
                        Cube(p, new Vector3(w, h, w), palette[count % palette.Length]);
                        count++;
                    }
                }
                MenuGui.ShowToast(Loc.T("toast.city", count));
                Log.Write("built city with " + count);
            }
            catch (Exception ex) { Log.Write("build city: " + ex.Message); }
        }

        /// <summary>A pyramid of blocks that collapses under its own weight.</summary>
        internal static void BuildPyramid()
        {
            try
            {
                Vector3 origin = SpawnPoint(300f, 10f);
                int levels = 9;
                int count = 0;
                for (int lv = 0; lv < levels; lv++)
                {
                    int span = levels - lv;
                    for (int ix = 0; ix < span; ix++)
                    {
                        for (int iz = 0; iz < span; iz++)
                        {
                            Vector3 p = origin + new Vector3(
                                (ix - span * 0.5f + 0.5f) * 9f, lv * 9f + 5f,
                                (iz - span * 0.5f + 0.5f) * 9f);
                            Color c = Color.HSVToRGB(Mathf.Repeat(lv * 0.1f, 1f), 0.55f, 0.95f);
                            Cube(p, Vector3.one * 8.6f, c, true, 60f);
                            count++;
                        }
                    }
                }
                MenuGui.ShowToast(Loc.T("toast.pyramid", count));
            }
            catch (Exception ex) { Log.Write("pyramid: " + ex.Message); }
        }

        /// <summary>A wall of blocks the aircraft can smash through.</summary>
        internal static void BuildWall()
        {
            try
            {
                Vector3 origin = SpawnPoint(280f, 30f);
                int count = 0;
                for (int x = -8; x <= 8; x++)
                {
                    for (int y = 0; y < 6; y++)
                    {
                        Vector3 p = origin + new Vector3(x * 11f, y * 11f, 0f);
                        Cube(p, new Vector3(10f, 10f, 10f), new Color(0.85f, 0.35f, 0.25f), true, 40f);
                        count++;
                    }
                }
                MenuGui.ShowToast(Loc.T("toast.wall", count));
            }
            catch (Exception ex) { Log.Write("wall: " + ex.Message); }
        }

        /// <summary>A trampoline-like pad: anything touching it gets launched upward.</summary>
        internal static void BuildBouncer()
        {
            try
            {
                Vector3 at = SpawnPoint(140f, -20f);
                var pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pad.transform.position = at;
                pad.transform.localScale = new Vector3(60f, 1.5f, 60f);
                pad.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
                var r = pad.GetComponent<Renderer>();
                if (r != null) r.material.color = new Color(0.2f, 1f, 0.4f);
                pad.AddComponent<BouncerPad>();
                Built.Add(pad);
                MenuGui.ShowToast(Loc.T("toast.bouncer"));
            }
            catch (Exception ex) { Log.Write("bouncer: " + ex.Message); }
        }

        /// <summary>Rain a few hundred blocks from the sky.</summary>
        internal static void BlockRain()
        {
            try
            {
                Vector3 center = SpawnPoint(120f, 260f);
                for (int i = 0; i < 220; i++)
                {
                    Vector3 p = center + new Vector3(
                        UnityEngine.Random.Range(-160f, 160f), UnityEngine.Random.Range(0f, 220f),
                        UnityEngine.Random.Range(-160f, 160f));
                    Color c = UnityEngine.Random.ColorHSV(0f, 1f, 0.7f, 1f, 0.9f, 1f);
                    Cube(p, Vector3.one * UnityEngine.Random.Range(2.5f, 7f), c, true, 25f);
                }
                MenuGui.ShowToast(Loc.T("toast.rain"));
            }
            catch (Exception ex) { Log.Write("block rain: " + ex.Message); }
        }

        /// <summary>Clear everything this trainer spawned.</summary>
        internal static void ClearAll()
        {
            int n = 0;
            foreach (var go in Built)
            {
                if (go != null) { UObject.Destroy(go); n++; }
            }
            Built.Clear();
            MenuGui.ShowToast(Loc.T("toast.cleared", n));
        }
    }

    /// <summary>Propels anything that touches it straight up.</summary>
    internal class BouncerPad : MonoBehaviour
    {
        private float _next;

        private void OnCollisionEnter(Collision c)
        {
            if (Time.realtimeSinceStartup < _next) return;
            _next = Time.realtimeSinceStartup + 0.25f;
            if (c.rigidbody == null) return;
            c.rigidbody.velocity = new Vector3(c.rigidbody.velocity.x, 55f, c.rigidbody.velocity.z);
        }
    }

    /// <summary>World and aircraft chaos toys.</summary>
    internal static class Chaos
    {
        // ---------------------------------------------------------------- plane shrink/grow
        /// <summary>Scale the whole aircraft model (keeps physics mass proportional).</summary>
        internal static void SetPlaneScale(float scale)
        {
            Component player = FeatureHelpers.PlayerComponent;
            if (player == null) { MenuGui.ShowToast(Loc.T("toast.notinlevel")); return; }
            scale = Mathf.Clamp(scale, 0.15f, 6f);

            try
            {
                // scale every rigidbody root independently so colliders match the visual model
                List<Rigidbody> bodies = GameRefs.AllBodies(player);
                float baseMass = 0f;
                foreach (Rigidbody rb in bodies)
                    if (rb != null && baseMass <= 0f) baseMass = rb.mass;
                if (baseMass <= 0f) baseMass = 1000f;

                int n = 0;
                foreach (Rigidbody rb in bodies)
                {
                    if (rb == null) continue;
                    // uniform scale keeps joints and colliders consistent
                    rb.transform.localScale = Vector3.one * scale;
                    rb.mass = Mathf.Max(1f, baseMass * scale * scale * scale);
                    n++;
                }

                // lift slightly so a shrunken/grown craft does not intersect the deck
                float lift = Mathf.Max(0f, 3.5f * scale);
                foreach (Rigidbody rb in bodies)
                    if (rb != null) rb.position = rb.position + Vector3.up * lift;

                MenuGui.ShowToast(Loc.T("toast.plane_size", scale.ToString("0.00"), n));
                Log.Write("plane scale " + scale + " bodies=" + n);
            }
            catch (Exception ex) { Log.Write("plane scale: " + ex.Message); }
        }

        // ---------------------------------------------------------------- launch
        /// <summary>Katapult the aircraft straight up at high speed.</summary>
        internal static void Launch(float speed)
        {
            Component player = FeatureHelpers.PlayerComponent;
            if (player == null) { MenuGui.ShowToast(Loc.T("toast.notinlevel")); return; }
            foreach (Rigidbody rb in GameRefs.AllBodies(player))
            {
                if (rb == null) continue;
                rb.velocity = new Vector3(rb.velocity.x, speed, rb.velocity.z);
            }
            MenuGui.ShowToast(Loc.T("toast.launch", speed.ToString("0")));
        }

        // ---------------------------------------------------------------- spin
        private static bool _spinning;
        internal static void ToggleSpin()
        {
            _spinning = !_spinning;
            MenuGui.ShowToast(Loc.T(_spinning ? "toast.spin_on" : "toast.spin_off"));
        }

        internal static void Tick()
        {
            if (!_spinning) return;
            Component player = FeatureHelpers.PlayerComponent;
            if (player == null) return;
            Transform root = GameRefs.AircraftTransform(player);
            if (root == null) return;
            root.Rotate(0f, 0f, 360f * Time.deltaTime, Space.Self);
        }

        // ---------------------------------------------------------------- world gravity flip
        /// <summary>Flip the world so terrain appears above; purely visual fun with the camera.</summary>
        internal static void UpsideDown()
        {
            Camera cam = GameRefs.MainCamera;
            if (cam == null) { MenuGui.ShowToast(Loc.T("toast.nocamera")); return; }
            cam.transform.Rotate(0f, 0f, 180f, Space.Self);
            MenuGui.ShowToast(Loc.T("toast.world_flip"));
        }

        // ---------------------------------------------------------------- freeze
        private static bool _frozen;
        internal static void ToggleFreeze()
        {
            _frozen = !_frozen;
            Component player = FeatureHelpers.PlayerComponent;
            if (player != null)
            {
                foreach (Rigidbody rb in GameRefs.AllBodies(player))
                {
                    if (rb == null) continue;
                    if (_frozen)
                    {
                        rb.isKinematic = true;
                        rb.velocity = Vector3.zero;
                    }
                    else rb.isKinematic = false;
                }
            }
            MenuGui.ShowToast(Loc.T(_frozen ? "toast.hover_on" : "toast.hover_off"));
        }
    }
}
