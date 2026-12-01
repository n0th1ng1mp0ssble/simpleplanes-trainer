using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UObject = UnityEngine.Object;

namespace SpTrainer
{
    /// <summary>Shared lookups and unit conversions used by the feature classes.</summary>
    internal static class FeatureHelpers
    {
        internal static float MetersToKnots(float mps) { return mps / 0.5144444f; }
        internal static float KnotsToMps(float knots) { return knots * 0.5144444f; }
        internal static float FeetToMeters(float feet) { return feet * 0.3048f; }
        internal static float MetersToFeet(float meters) { return meters / 0.3048f; }

        internal static Component PlayerComponent
        {
            get { return GameRefs.PlayerAircraft as Component; }
        }

        internal static bool IsPlayer(object aircraftScript)
        {
            object player = GameRefs.PlayerAircraft;
            return player != null && ReferenceEquals(player, aircraftScript);
        }

        internal static List<Component> AllAircraftScripts()
        {
            var found = new List<Component>();
            try
            {
                Type t = Lazy.T("Assets.Scripts.Parts.AircraftScript");
                if (t == null) return found;
                foreach (UObject o in UObject.FindObjectsOfType(t))
                {
                    var c = o as Component;
                    if (c != null) found.Add(c);
                }
            }
            catch { }
            return found;
        }

        internal static bool IsAiControlled(Component aircraft)
        {
            if (aircraft == null) return false;
            try
            {
                foreach (MonoBehaviour mb in aircraft.GetComponents<MonoBehaviour>())
                {
                    if (mb != null && mb.GetType().Name == "AiControlledAircraftScript") return true;
                }
            }
            catch { }
            return false;
        }
    }


    /// <summary>燃油 0 消耗: refill the player's fuel tanks.</summary>
    internal static class FuelFeature
    {
        private static int _frame;

        internal static void Tick()
        {
            if (!TrainerSettings.NoFuelUse) return;
            if (Time.frameCount - _frame < 6) return;
            _frame = Time.frameCount;
            try
            {
                Type tankType = Lazy.T("Assets.Scripts.Parts.Modifiers.FuelTankScript");
                if (tankType == null) return;
                foreach (UObject o in UObject.FindObjectsOfType(tankType))
                {
                    var c = o as Component;
                    if (c == null) continue;
                    object part = GameRefs.GetMember(c, "PartScript");
                    object owner = part == null ? null : GameRefs.GetMember(part, "Aircraft");
                    if (!FeatureHelpers.IsPlayer(owner)) continue;
                    object tank = GameRefs.GetMember(c, "FuelTank");
                    if (tank == null) continue;
                    float capacity = GameRefs.GetFloat(tank, "Capacity", 0f);
                    float fuel = GameRefs.GetFloat(tank, "Fuel", 0f);
                    if (capacity > 0f && fuel < capacity) GameRefs.SetMember(tank, "Fuel", capacity);
                }
            }
            catch (Exception ex) { Log.Write("fuel: " + ex.Message); }
        }
    }

    /// <summary>修复机身：交给无敌模块统一处理（把部件血量拉满并接回结构）。</summary>
    internal static class RepairFeature
    {
        internal static void Tick() { }

        internal static void RepairPlayer(bool verbose) { InvincibleFeature.RepairNow(); }
    }

    /// <summary>导弹无需锁定时间: lock timers are zeroed and the target stays locked.</summary>
    internal static class InstantLockFeature
    {
        private static int _frame;

        internal static void Tick()
        {
            if (!TrainerSettings.InstantMissileLock) return;
            if (Time.frameCount - _frame < 3) return;
            _frame = Time.frameCount;
            try
            {
                Component player = FeatureHelpers.PlayerComponent;
                if (player == null) return;
                object targeting = GameRefs.GetMember(player, "TargetingSystem");
                if (targeting == null) return;
                var e = GameRefs.GetMember(targeting, "WeaponSystems") as IEnumerable;
                if (e != null)
                {
                    foreach (object sys in e)
                    {
                        if (sys == null) continue;
                        if (sys.GetType().Name.IndexOf("Missile", StringComparison.Ordinal) < 0) continue;
                        GameRefs.SetMember(sys, "LockTime", 0f);
                        FieldInfo f = sys.GetType().GetField("_timeUntilCanLock", BindingFlags.Instance | BindingFlags.NonPublic);
                        if (f != null) f.SetValue(sys, 0f);
                    }
                }
                object target = GameRefs.GetMember(targeting, "CurrentTarget");
                if (target != null)
                {
                    GameRefs.SetMember(target, "LockTime", 0f);
                    GameRefs.SetMember(target, "IsLocked", true);
                }
            }
            catch { }
        }
    }

    /// <summary>修改武器伤害与爆炸范围.</summary>
    internal static class BulletsDamageFeature
    {
        private static int _frame;
        private static readonly Dictionary<string, float> Baseline = new Dictionary<string, float>();

        internal static void Tick()
        {
            if (!TrainerSettings.DamageOverride) return;
            if (Time.frameCount - _frame < 60) return;
            _frame = Time.frameCount;
            try
            {
                Type gunType = Lazy.T("Assets.Game.AircraftIo.Parts.Modifiers.Weapons.Gun");
                if (gunType == null) return;
                float multiplier = TrainerSettings.DamageMultiplier;
                foreach (Component aircraft in FeatureHelpers.AllAircraftScripts())
                {
                    if (!FeatureHelpers.IsPlayer(aircraft)) continue;
                    foreach (object partObj in GameRefs.GetItems(aircraft, "Parts"))
                    {
                        var part = partObj as Component;
                        if (part == null) continue;
                        var gun = part.GetComponent(gunType);
                        if (gun == null) continue;
                        GameRefs.SetMember(gun, "Damage", GetBaseline(gun, "Damage") * multiplier);
                    }
                }
            }
            catch (Exception ex) { Log.Write("damage: " + ex.Message); }
        }

        private static float GetBaseline(object target, string member)
        {
            string key = target.GetHashCode().ToString() + "|" + member;
            float value;
            if (!Baseline.TryGetValue(key, out value))
            {
                value = GameRefs.GetFloat(target, member, 0f);
                Baseline[key] = value;
            }
            return value;
        }
    }

    /// <summary>自由视角: rotated orbit camera applied after the game camera update.</summary>
    internal static class FreeCameraFeature
    {
        private static Vector3 _pivot;
        private static float _yaw = 0f;
        private static float _pitch = 18f;
        private static float _distance = 60f;
        private static bool _needsPivot = true;
        private static float _nextPivot;

        internal static void Tick()
        {
            if (!TrainerSettings.FreeCamera) return;
            Component player = FeatureHelpers.PlayerComponent;
            if (player == null) return;
            if (_needsPivot || Time.realtimeSinceStartup > _nextPivot)
            {
                _pivot = GameRefs.GetAircraftPosition(player);
                _needsPivot = false;
                _nextPivot = Time.realtimeSinceStartup + 0.25f;
            }
            float dt = Time.unscaledDeltaTime;
            float speed = Mathf.Max(10f, _distance * 0.6f) * dt;
            Quaternion yawOnly = Quaternion.Euler(0f, _yaw, 0f);
            if (Input.GetKey(KeyCode.W)) _pivot += yawOnly * Vector3.forward * speed;
            if (Input.GetKey(KeyCode.S)) _pivot -= yawOnly * Vector3.forward * speed;
            if (Input.GetKey(KeyCode.D)) _pivot += yawOnly * Vector3.right * speed;
            if (Input.GetKey(KeyCode.A)) _pivot -= yawOnly * Vector3.right * speed;
            if (Input.GetKey(KeyCode.E)) _pivot += Vector3.up * speed;
            if (Input.GetKey(KeyCode.Q)) _pivot -= Vector3.up * speed;
            if (Input.GetMouseButton(2))
            {
                _yaw += Input.GetAxisRaw("Mouse X") * 3f;
                _pitch = Mathf.Clamp(_pitch - Input.GetAxisRaw("Mouse Y") * 3f, -85f, 85f);
            }
            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f) _distance = Mathf.Clamp(_distance * (1f - scroll * 0.12f), 1.5f, 8000f);
        }

        internal static void LateTick()
        {
            if (!TrainerSettings.FreeCamera) return;
            Component player = FeatureHelpers.PlayerComponent;
            if (player == null) return;
            try
            {
                Camera cam = GameRefs.MainCamera;
                if (cam == null) return;
                Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
                cam.transform.position = _pivot - rot * Vector3.forward * _distance;
                cam.transform.rotation = rot;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = Mathf.Max(4000f, cam.farClipPlane);
            }
            catch (Exception ex) { Log.Write("free camera: " + ex.Message); }
        }

        internal static void Recenter()
        {
            _needsPivot = true;
            _distance = 60f;
            _yaw = 0f;
            _pitch = 18f;
        }
    }

    /// <summary>透视所有 AI 机: moves AI renderers to the overlay layer and draws markers.</summary>
    internal static class XrayAIFeature
    {
        private const int OverlayLayer = 9;
        private static int _frame;
        internal static readonly List<Component> Aircraft = new List<Component>();
        internal static readonly List<string> Labels = new List<string>();
        private static readonly Dictionary<int, int> OriginalLayers = new Dictionary<int, int>();

        internal static void Tick()
        {
            if (Time.frameCount - _frame < 15) return;
            _frame = Time.frameCount;

            if (!TrainerSettings.XrayAI)
            {
                RestoreLayers();
                Aircraft.Clear();
                Labels.Clear();
                return;
            }

            Aircraft.Clear();
            Labels.Clear();
            foreach (Component aircraft in FeatureHelpers.AllAircraftScripts())
            {
                if (aircraft == null) continue;
                if (!FeatureHelpers.IsAiControlled(aircraft)) continue;
                Aircraft.Add(aircraft);
                Labels.Add(Label(aircraft));
                ApplyOverlayLayer(aircraft);
            }
        }

        private static void ApplyOverlayLayer(Component aircraft)
        {
            Transform root = GameRefs.AircraftTransform(aircraft);
            if (root == null) return;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null) continue;
                int id = renderer.gameObject.GetInstanceID();
                if (!OriginalLayers.ContainsKey(id)) OriginalLayers[id] = renderer.gameObject.layer;
                if (renderer.gameObject.layer != OverlayLayer) renderer.gameObject.layer = OverlayLayer;
            }
        }

        private static void RestoreLayers()
        {
            if (OriginalLayers.Count == 0) return;
            foreach (Component aircraft in FeatureHelpers.AllAircraftScripts())
            {
                if (aircraft == null) continue;
                Transform root = GameRefs.AircraftTransform(aircraft);
                if (root == null) continue;
                foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer == null) continue;
                    int id = renderer.gameObject.GetInstanceID();
                    int layer;
                    if (!OriginalLayers.TryGetValue(id, out layer)) continue;
                    if (renderer.gameObject.layer == OverlayLayer) renderer.gameObject.layer = layer;
                }
            }
            OriginalLayers.Clear();
        }

        private static string Label(Component aircraft)
        {
            try
            {
                object info = GameRefs.GetMember(aircraft, "AiAircraftInfo");
                string id = info == null ? null : GameRefs.GetMember(info, "AircraftId") as string;
                return string.IsNullOrEmpty(id) ? "AI" : id;
            }
            catch { return "AI"; }
        }
    }


    /// <summary>自由飞行中的沙盒 AI 对手生成器.</summary>
    internal static class FreeFlightSpawner
    {
        internal static void SpawnAi(int count)
        {
            try
            {
                MonoBehaviour mgr = GameRefs.AiManager;
                if (mgr == null) { MenuGui.ShowToast(Loc.T("toast.no_ai_manager")); return; }
                MethodInfo spawn = mgr.GetType().GetMethod("SpawnSandboxAi", BindingFlags.Public | BindingFlags.Instance);
                if (spawn == null) { MenuGui.ShowToast(Loc.T("toast.no_spawn_api")); return; }
                for (int i = 0; i < count; i++) spawn.Invoke(mgr, new object[] { null, false, true, null, null, true, null });
                MenuGui.ShowToast(Loc.T("toast.spawn_ai", count));
            }
            catch (Exception ex)
            {
                Log.Write("spawn ai: " + ex);
                MenuGui.ShowToast(Loc.T("toast.spawn_ai_fail"));
            }
        }
    }

    /// <summary>玩家 AI 自动驾驶.</summary>
    internal static class PlayerAiFeature
    {
        internal static bool Enabled { get { return TrainerSettings.PlayerAi; } }

        internal static void SetEnabled(bool value, bool announce)
        {
            TrainerSettings.PlayerAi = value;
            TrainerSettings.Save();
            if (announce) MenuGui.ShowToast(Loc.T(value ? "toast.ai_on" : "toast.ai_off"));
            if (!value) Release();
        }

        internal static void Apply()
        {
            if (!TrainerSettings.PlayerAi || Time.frameCount % 10 != 0) return;
            try
            {
                MonoBehaviour mgr = GameRefs.AiManager;
                if (mgr == null) return;
                var ai = GameRefs.GetMember(mgr, "PlayerAiScript") as Component;
                if (ai != null && !ai.gameObject.activeSelf) ai.gameObject.SetActive(true);
            }
            catch { }
        }

        internal static void Release()
        {
            try
            {
                MonoBehaviour mgr = GameRefs.AiManager;
                if (mgr == null) return;
                var ai = GameRefs.GetMember(mgr, "PlayerAiScript") as Component;
                if (ai != null) ai.gameObject.SetActive(false);
                GameRefs.SetMember(mgr, "PlayerAiScript", null);
            }
            catch { }
        }
    }

    /// <summary>Status readout for the menu.</summary>
    internal static class TrainerDiagnostics
    {
        internal static string Summary()
        {
            Component player = FeatureHelpers.PlayerComponent;
            int ai = 0;
            foreach (Component c in FeatureHelpers.AllAircraftScripts()) if (FeatureHelpers.IsAiControlled(c)) ai++;
            if (player == null) return Loc.T("diag.nolevel", ai);
            float altitude = GameRefs.AltitudeFeet(player);
            float speed = FeatureHelpers.MetersToKnots(GameRefs.HorizontalSpeedMs(player));
            return Loc.T("diag.status", altitude.ToString("0"), speed.ToString("0"), ai);
        }
    }
}
