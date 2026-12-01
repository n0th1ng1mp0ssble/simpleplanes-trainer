using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UObject = UnityEngine.Object;

namespace SpTrainer
{
    /// <summary>
    /// Fun features: slow motion, fireworks, teleport, barrage, gravity tricks, particle shows,
    /// and a few physics toys. Every entry works without any AI target present.
    /// </summary>
    internal static class FunFeatures
    {
        // ---------------------------------------------------------------- slow motion
        internal static void SetTimeScale(float scale)
        {
            Time.timeScale = Mathf.Clamp(scale, 0.05f, 3f);
            Time.fixedDeltaTime = 0.02f * Time.timeScale;
            MenuGui.ShowToast(Loc.T("toast.time", scale.ToString("0.00")));
        }

        // ---------------------------------------------------------------- fireworks
        /// <summary>Fireworks wherever the player is (works with or without AI targets).</summary>
        internal static void Fireworks(bool atTarget)
        {
            try
            {
                Component player = FeatureHelpers.PlayerComponent;
                if (player == null) { MenuGui.ShowToast(Loc.T("toast.notinlevel")); return; }

                Vector3 center = GameRefs.GetAircraftPosition(player) + GameRefs.NoseDirection(player) * 60f;
                var targets = StrikeSystem.GetTargets();
                if (atTarget && targets.Count > 0)
                {
                    int idx = Mathf.Clamp(StrikeSystem.Selected, 0, targets.Count - 1);
                    center = GameRefs.GetAircraftPosition(targets[idx].Aircraft);
                }

                Color[] palette =
                {
                    new Color(1f, 0.3f, 0.25f), new Color(0.35f, 1f, 0.45f),
                    new Color(0.3f, 0.6f, 1f), new Color(1f, 0.9f, 0.25f),
                    new Color(1f, 0.35f, 1f), new Color(0.35f, 1f, 1f),
                    new Color(1f, 0.6f, 0.15f)
                };

                // 3 concentric bursts so it reads as a firework, not a blob
                for (int burst = 0; burst < 3; burst++)
                {
                    Vector3 origin = center + new Vector3(
                        UnityEngine.Random.Range(-25f, 25f),
                        UnityEngine.Random.Range(-10f, 30f),
                        UnityEngine.Random.Range(-25f, 25f));

                    for (int i = 0; i < 26; i++)
                    {
                        Vector3 dir = UnityEngine.Random.onUnitSphere;
                        var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        ball.transform.position = origin + dir * 0.6f;
                        ball.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.9f, 2.2f);
                        var r = ball.GetComponent<Renderer>();
                        if (r != null) r.material.color = palette[(burst * 26 + i) % palette.Length];
                        UObject.Destroy(ball.GetComponent<Collider>());

                        var rb = ball.AddComponent<Rigidbody>();
                        rb.mass = 0.5f;
                        rb.useGravity = false;
                        rb.velocity = dir * UnityEngine.Random.Range(26f, 62f);
                        UObject.Destroy(ball, 4.5f);
                    }
                }
                MenuGui.ShowToast(Loc.T("toast.fireworks"));
                Log.Write("fireworks at " + center);
            }
            catch (Exception ex) { Log.Write("fireworks: " + ex.Message); }
        }

        // ---------------------------------------------------------------- teleport
        internal static void TeleportToTarget(int index)
        {
            try
            {
                var targets = StrikeSystem.GetTargets();
                if (targets.Count == 0) { MenuGui.ShowToast(Loc.T("toast.notarget")); return; }
                if (index >= targets.Count) index = 0;
                Component player = FeatureHelpers.PlayerComponent;
                if (player == null) { MenuGui.ShowToast(Loc.T("toast.notinlevel")); return; }

                Vector3 targetPos = GameRefs.GetAircraftPosition(targets[index].Aircraft);
                Vector3 playerPos = GameRefs.GetAircraftPosition(player);
                Vector3 offset = targetPos - playerPos + new Vector3(0f, 30f, -120f);

                foreach (Rigidbody rb in GameRefs.AllBodies(player))
                    if (rb != null) rb.position = rb.position + offset;

                MenuGui.ShowToast(Loc.T("toast.teleport"));
                Log.Write("teleport to target " + index);
            }
            catch (Exception ex) { Log.Write("teleport: " + ex.Message); }
        }

        // ---------------------------------------------------------------- barrage
        internal static void Barrage(int perTarget)
        {
            try
            {
                var targets = StrikeSystem.GetTargets();
                if (targets.Count == 0) { MenuGui.ShowToast(Loc.T("toast.notarget")); return; }
                int fired = 0;
                foreach (var t in targets)
                    for (int i = 0; i < perTarget; i++)
                        if (StrikeSystem.Fire(t.Aircraft)) fired++;
                MenuGui.ShowToast(Loc.T("toast.barrage", fired));
            }
            catch (Exception ex) { Log.Write("barrage: " + ex.Message); }
        }

        // ---------------------------------------------------------------- gravity
        private static int _gravityMode;   // 0 normal, 1 flipped, 2 zero
        internal static void CycleGravity()
        {
            _gravityMode = (_gravityMode + 1) % 3;
            switch (_gravityMode)
            {
                case 1:
                    Physics.gravity = new Vector3(0f, 9.81f, 0f);
                    MenuGui.ShowToast(Loc.T("toast.grav_flip"));
                    break;
                case 2:
                    Physics.gravity = Vector3.zero;
                    MenuGui.ShowToast(Loc.T("toast.grav_zero"));
                    break;
                default:
                    Physics.gravity = new Vector3(0f, -9.81f, 0f);
                    MenuGui.ShowToast(Loc.T("toast.grav_normal"));
                    break;
            }
        }

        // ---------------------------------------------------------------- confetti
        internal static void Confetti()
        {
            Component player = FeatureHelpers.PlayerComponent;
            Vector3 center = player == null ? Vector3.zero : GameRefs.GetAircraftPosition(player);
            for (int i = 0; i < 60; i++)
            {
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.transform.position = center + new Vector3(
                    UnityEngine.Random.Range(-50f, 50f), UnityEngine.Random.Range(20f, 90f),
                    UnityEngine.Random.Range(-50f, 50f));
                cube.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.4f, 1.4f);
                cube.transform.rotation = UnityEngine.Random.rotation;
                var r = cube.GetComponent<Renderer>();
                if (r != null) r.material.color = UnityEngine.Random.ColorHSV(0f, 1f, 0.8f, 1f, 0.9f, 1f);
                UObject.Destroy(cube.GetComponent<Collider>());
                UObject.Destroy(cube, 9f);
            }
            MenuGui.ShowToast(Loc.T("toast.confetti"));
        }

        // ---------------------------------------------------------------- rainbow trail
        /// <summary>Emit a spiral of glowing balls behind the aircraft for a few seconds.</summary>
        internal static void RainbowTrail()
        {
            Component player = FeatureHelpers.PlayerComponent;
            if (player == null) { MenuGui.ShowToast(Loc.T("toast.notinlevel")); return; }
            Vector3 origin = GameRefs.GetAircraftPosition(player);
            var go = new GameObject("SpTrainer_Rainbow");
            go.transform.position = origin;
            go.AddComponent<RainbowTrail>();
            UObject.Destroy(go, 12f);
            MenuGui.ShowToast(Loc.T("toast.rainbow"));
        }

        // ---------------------------------------------------------------- fireworks volley
        /// <summary>Drop a line of fireworks ahead of the aircraft — a proper show.</summary>
        internal static void FireworksShow()
        {
            Component player = FeatureHelpers.PlayerComponent;
            if (player == null) { MenuGui.ShowToast(Loc.T("toast.notinlevel")); return; }
            Vector3 start = GameRefs.GetAircraftPosition(player);
            Vector3 fwd = GameRefs.NoseDirection(player);

            var go = new GameObject("SpTrainer_Show");
            go.transform.position = start;
            var show = go.AddComponent<FireworksShow>();
            show.Bind(start, fwd);
            UObject.Destroy(go, 25f);
            MenuGui.ShowToast(Loc.T("toast.show"));
        }

        // ---------------------------------------------------------------- plane scatter
        /// <summary>Blow the aircraft apart (harmless fun — invincibility keeps parts intact).</summary>
        internal static void Scatter()
        {
            Component player = FeatureHelpers.PlayerComponent;
            if (player == null) { MenuGui.ShowToast(Loc.T("toast.notinlevel")); return; }
            int n = 0;
            foreach (Rigidbody rb in GameRefs.AllBodies(player))
            {
                if (rb == null) continue;
                rb.AddForce(UnityEngine.Random.onUnitSphere * 900f, ForceMode.VelocityChange);
                rb.AddTorque(UnityEngine.Random.onUnitSphere * 600f, ForceMode.VelocityChange);
                n++;
            }
            MenuGui.ShowToast(Loc.T("toast.scatter", n));
        }

        // ---------------------------------------------------------------- balloon
        /// <summary>Attach a bunch of colourful balloons that lift the aircraft.</summary>
        internal static void Balloons()
        {
            Component player = FeatureHelpers.PlayerComponent;
            if (player == null) { MenuGui.ShowToast(Loc.T("toast.notinlevel")); return; }
            Vector3 center = GameRefs.GetAircraftPosition(player);
            var palette = new[] { Color.red, Color.green, Color.blue, Color.yellow, Color.cyan, Color.magenta };
            for (int i = 0; i < 18; i++)
            {
                var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                ball.transform.position = center + new Vector3(
                    UnityEngine.Random.Range(-8f, 8f), UnityEngine.Random.Range(6f, 20f),
                    UnityEngine.Random.Range(-8f, 8f));
                ball.transform.localScale = Vector3.one * UnityEngine.Random.Range(2f, 4f);
                var r = ball.GetComponent<Renderer>();
                if (r != null) r.material.color = palette[i % palette.Length];
                UObject.Destroy(ball.GetComponent<Collider>());
                var rb = ball.AddComponent<Rigidbody>();
                rb.mass = 0.5f;
                rb.useGravity = false;
                rb.velocity = new Vector3(0f, 40f, 0f);   // balloons rise
                UObject.Destroy(ball, 15f);
            }
            MenuGui.ShowToast(Loc.T("toast.balloons"));
        }
    }

    /// <summary>Spiralling rainbow emitter attached to a spawned helper object.</summary>
    internal class RainbowTrail : MonoBehaviour
    {
        private float _t;

        private void Update()
        {
            _t += Time.deltaTime;
            if (_t > 8f) { Destroy(gameObject); return; }
            if (Time.frameCount % 2 != 0) return;

            float hue = Mathf.Repeat(_t * 0.4f, 1f);
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            float phase = _t * 8f;
            ball.transform.position = transform.position + new Vector3(
                Mathf.Cos(phase) * 6f, Mathf.Sin(phase * 1.5f) * 4f, Mathf.Sin(phase) * 6f);
            ball.transform.localScale = Vector3.one * 1.2f;
            var r = ball.GetComponent<Renderer>();
            if (r != null) r.material.color = Color.HSVToRGB(hue, 1f, 1f);
            Destroy(ball.GetComponent<Collider>());
            Destroy(ball, 3f);

            // keep the emitter with the player
            Component player = FeatureHelpers.PlayerComponent;
            if (player != null) transform.position = GameRefs.GetAircraftPosition(player);
        }
    }

    /// <summary>Sequence of firework bursts laid out in front of the aircraft.</summary>
    internal class FireworksShow : MonoBehaviour
    {
        private Vector3 _origin;
        private Vector3 _forward;
        private float _t;
        private int _bursts;

        internal void Bind(Vector3 origin, Vector3 forward)
        {
            _origin = origin;
            _forward = forward;
        }

        private void Update()
        {
            _t += Time.deltaTime;
            if (_bursts >= 8) { Destroy(gameObject, 2f); return; }
            if (_t < 0.7f) return;
            _t = 0f;
            _bursts++;

            Vector3 at = _origin + _forward * (120f + _bursts * 70f) +
                         new Vector3(UnityEngine.Random.Range(-40f, 40f), UnityEngine.Random.Range(20f, 60f), 0f);

            Color c = Color.HSVToRGB(Mathf.Repeat(_bursts * 0.13f, 1f), 1f, 1f);
            for (int i = 0; i < 24; i++)
            {
                Vector3 dir = UnityEngine.Random.onUnitSphere;
                var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                ball.transform.position = at;
                ball.transform.localScale = Vector3.one * UnityEngine.Random.Range(1f, 2.5f);
                var r = ball.GetComponent<Renderer>();
                if (r != null) r.material.color = c;
                Destroy(ball.GetComponent<Collider>());
                var rb = ball.AddComponent<Rigidbody>();
                rb.mass = 0.4f;
                rb.useGravity = false;
                rb.velocity = dir * UnityEngine.Random.Range(28f, 65f);
                Destroy(ball, 4f);
            }
        }
    }
}
