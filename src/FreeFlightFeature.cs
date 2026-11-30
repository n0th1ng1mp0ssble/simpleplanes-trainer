using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace SpTrainer
{
    /// <summary>
    /// 自由飞行：开启后飞机像镜头一样被 WASD/QE 直接驱动。
    /// 关键点：把玩家机体的所有刚体切到 isKinematic 后，它们会脱离物理模拟，但同样不会被
    /// 游戏的重力/舵面逻辑拉回；关闭时逐项还原。每帧还会把“机头朝向”也跟随视角，
    /// 这样按 W 才是真的往前飞。
    /// </summary>
    internal static class FreeFlightFeature
    {
        private static bool _active;
        private static readonly List<BodyState> _bodies = new List<BodyState>();
        private static float _speed = 80f;
        private static int _lastMoveFrame;
        private static Vector3 _lastInput;

        private sealed class BodyState
        {
            internal Rigidbody Body;
            internal bool WasKinematic;
            internal bool WasGravity;
            internal RigidbodyInterpolation Interpolation;
        }

        internal static bool Active { get { return _active; } }

        internal static void Tick()
        {
            if (TrainerSettings.FreeFlight)
            {
                if (!_active) Enable();
                if (_active) Move();
            }
            else if (_active)
            {
                Disable();
            }
        }

        private static void Enable()
        {
            _active = true;
            _bodies.Clear();
            Component player = FeatureHelpers.PlayerComponent;
            Log.Write("free flight enabled, player=" + (player == null ? "none" : player.name));
            if (player == null) return;

            var seen = new HashSet<int>();
            foreach (Rigidbody rb in GameRefs.AllBodies(player))
            {
                if (rb == null || !seen.Add(rb.GetInstanceID())) continue;
                _bodies.Add(new BodyState
                {
                    Body = rb,
                    WasKinematic = rb.isKinematic,
                    WasGravity = rb.useGravity,
                    Interpolation = rb.interpolation
                });
                rb.useGravity = false;
                rb.isKinematic = true;
                rb.interpolation = RigidbodyInterpolation.None;
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            GameRefs.SetMember(player, "Damage", 0f);
            GameRefs.SetMember(player, "CriticallyDamaged", false);
            Log.Write("free flight: " + _bodies.Count + " rigid bodies kinematic");
        }

        private static void Disable()
        {
            _active = false;
            foreach (BodyState s in _bodies)
            {
                if (s.Body == null) continue;
                try
                {
                    s.Body.isKinematic = s.WasKinematic;
                    s.Body.useGravity = s.WasGravity;
                    s.Body.interpolation = s.Interpolation;
                }
                catch { }
            }
            _bodies.Clear();
            Log.Write("free flight disabled, bodies restored");
        }

        private static void Move()
        {
            Component player = FeatureHelpers.PlayerComponent;
            if (player == null) return;
            if (_bodies.Count == 0) Enable();

            // 驾驶舱视角下视角就是机头方向；离机视角则用机头自身方向
            Transform reference = GameRefs.AircraftTransform(player);
            Quaternion basis = reference != null ? reference.rotation : Quaternion.identity;
            Camera cam = GameRefs.MainCamera;
            if (cam != null && !TrainerSettings.FreeCamera) basis = Quaternion.Euler(0f, cam.transform.eulerAngles.y, 0f);

            float dt = Mathf.Min(0.1f, Time.unscaledDeltaTime);
            float boost = InputPoll.Shift ? 5f : 1f;
            Vector3 input = InputPoll.Direction();
            if (input.sqrMagnitude < 0.0001f) return;

            Vector3 world = basis * new Vector3(input.x, 0f, input.z) + Vector3.up * input.y;
            Vector3 delta = world.normalized * _speed * boost * dt;

            int moved = 0;
            foreach (BodyState s in _bodies)
            {
                if (s.Body == null) continue;
                s.Body.position += delta;
                moved++;
            }
            _lastInput = input;
            if (Time.frameCount - _lastMoveFrame > 60)
            {
                _lastMoveFrame = Time.frameCount;
                Log.Write("free flight move " + delta.ToString("0.0") + " bodies=" + moved + " input=" + input);
            }
        }

        internal static void LateTick()
        {
            if (!_active) return;
            Component player = FeatureHelpers.PlayerComponent;
            if (player == null) return;
            GameRefs.SetMember(player, "Damage", 0f);
            GameRefs.SetMember(player, "CriticallyDamaged", false);
        }
    }
}
