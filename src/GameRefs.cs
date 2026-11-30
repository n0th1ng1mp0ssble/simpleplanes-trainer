using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UObject = UnityEngine.Object;

namespace SpTrainer
{
    /// <summary>Reflection access to live game objects, with the aircraft transform/rigidbody handled explicitly.</summary>
    internal static class GameRefs
    {
        private static Type _levelBaseType;
        private static Type _aiManagerType;
        private static Type _cameraManagerType;
        private static Type _aircraftType;
        private static bool _init;

        internal static void Init()
        {
            if (_init) return;
            _init = true;
            _levelBaseType = Patcher.FindType("Assets.Scripts.Levels.LevelBase");
            _aiManagerType = Patcher.FindType("Assets.Scripts.Parts.Modifiers.AircraftAi.AiManagerScript");
            _cameraManagerType = Patcher.FindType("Assets.Scripts.Levels.Camera.CameraManagerScript");
            _aircraftType = Patcher.FindType("Assets.Scripts.Parts.AircraftScript");
            Log.Write("GameRefs: level=" + (_levelBaseType != null) + " ai=" + (_aiManagerType != null) +
                      " camera=" + (_cameraManagerType != null) + " aircraft=" + (_aircraftType != null));
        }

        internal static Type AircraftType { get { Init(); return _aircraftType; } }

        /// <summary>True when the object (part, body, damage handler) belongs to the player aircraft.</summary>
        internal static bool BelongsToPlayer(object target)
        {
            if (target == null) return false;
            try
            {
                var component = target as Component;
                if (component == null) return false;
                object aircraft = GetMember(component, "Aircraft");
                if (aircraft != null && IsPlayerAircraft(aircraft)) return true;
                object part = GetMember(component, "PartScript");
                if (part != null && IsPlayerAircraft(GetMember(part, "Aircraft"))) return true;
                Transform parent = component.transform;
                Component player = FeatureHelpers.PlayerComponent;
                if (player == null) return false;
                Transform playerRoot = AircraftTransform(player);
                if (playerRoot == null) return false;
                return parent == playerRoot || parent.IsChildOf(playerRoot) || playerRoot.IsChildOf(parent);
            }
            catch { return false; }
        }

        private static bool IsPlayerAircraft(object aircraft)
        {
            object player = PlayerAircraft;
            return player != null && ReferenceEquals(player, aircraft);
        }

        internal static object Level
        {
            get
            {
                Init();
                if (_levelBaseType == null) return null;
                try { return _levelBaseType.GetProperty("CurrentLevel", BindingFlags.Public | BindingFlags.Static).GetValue(null, null); }
                catch { return null; }
            }
        }

        internal static object PlayerAircraft
        {
            get
            {
                object level = Level;
                if (level == null) return null;
                try
                {
                    object raw = _levelBaseType.GetProperty("PlayerControlledAircraft", BindingFlags.Public | BindingFlags.Instance).GetValue(level, null);
                    if (raw == null) return null;
                    if ((raw as UObject) == null) return null;
                    return raw;
                }
                catch { return null; }
            }
        }

        internal static MonoBehaviour AiManager
        {
            get
            {
                Init();
                if (_aiManagerType == null) return null;
                object inst = GetStatic(_aiManagerType, "Instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                var mb = inst as MonoBehaviour;
                if (mb != null) return mb;
                return UObject.FindObjectOfType(_aiManagerType) as MonoBehaviour;
            }
        }

        internal static object GetStatic(Type type, string name, BindingFlags flags)
        {
            if (type == null) return null;
            PropertyInfo p = type.GetProperty(name, flags);
            if (p != null && p.CanRead) { try { return p.GetValue(null, null); } catch { } }
            FieldInfo f = type.GetField(name, flags);
            if (f != null) { try { return f.GetValue(null); } catch { } }
            return null;
        }

        internal static object GetMember(object target, string name)
        {
            if (target == null) return null;
            try
            {
                Type t = target.GetType();
                BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
                PropertyInfo p = t.GetProperty(name, flags);
                if (p != null && p.CanRead) return p.GetValue(target, null);
                FieldInfo f = t.GetField(name, flags);
                if (f != null) return f.GetValue(target);
            }
            catch { }
            return null;
        }

        internal static void SetMember(object target, string name, object value)
        {
            if (target == null) return;
            try
            {
                Type t = target.GetType();
                BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
                PropertyInfo p = t.GetProperty(name, flags);
                if (p != null)
                {
                    MethodInfo setter = p.GetSetMethod(true);
                    if (setter != null) { setter.Invoke(target, new[] { value }); return; }
                }
                FieldInfo f = t.GetField(name, flags);
                if (f != null) f.SetValue(target, value);
            }
            catch { }
        }

        internal static float GetFloat(object target, string name, float fallback)
        {
            try
            {
                object v = GetMember(target, name);
                return v == null ? fallback : Convert.ToSingle(v, System.Globalization.CultureInfo.InvariantCulture);
            }
            catch { return fallback; }
        }

        internal static int GetInt(object target, string name, int fallback)
        {
            try
            {
                object v = GetMember(target, name);
                return v == null ? fallback : Convert.ToInt32(v, System.Globalization.CultureInfo.InvariantCulture);
            }
            catch { return fallback; }
        }

        internal static List<object> GetItems(object target, string name)
        {
            var result = new List<object>();
            try
            {
                var e = GetMember(target, name) as System.Collections.IEnumerable;
                if (e == null) return result;
                foreach (object o in e) if (o != null) result.Add(o);
            }
            catch { }
            return result;
        }

        /// <summary>The transform the aircraft physics runs on.</summary>
        internal static Transform AircraftTransform(Component aircraftScript)
        {
            if (aircraftScript == null) return null;
            try
            {
                var oriented = GetMember(aircraftScript, "OrientedCenterOfMassRigidBodies") as Transform;
                if (oriented != null) return oriented;
            }
            catch { }
            return aircraftScript.transform;
        }

        internal static Rigidbody AircraftRigidbody(Component aircraftScript)
        {
            if (aircraftScript == null) return null;
            try
            {
                var oriented = GetMember(aircraftScript, "OrientedCenterOfMassRigidBodies") as Transform;
                if (oriented != null)
                {
                    Rigidbody rb = oriented.GetComponent<Rigidbody>();
                    if (rb == null) rb = oriented.GetComponentInParent<Rigidbody>();
                    if (rb == null) rb = oriented.GetComponentInChildren<Rigidbody>();
                    if (rb != null) return rb;
                }
            }
            catch { }
            foreach (object body in GetItems(aircraftScript, "WorldRigidBodies"))
            {
                var rb = body as Rigidbody;
                if (rb != null && !rb.isKinematic) return rb;
            }
            var all = AllBodies(aircraftScript);
            return all.Count > 0 ? all[0] : null;
        }

        internal static List<Rigidbody> AllBodies(Component aircraftScript)
        {
            var list = new List<Rigidbody>();
            if (aircraftScript == null) return list;
            try
            {
                foreach (object o in GetItems(aircraftScript, "WorldRigidBodies"))
                {
                    var rb = o as Rigidbody;
                    if (rb != null && !list.Contains(rb)) list.Add(rb);
                }
                foreach (object o in GetItems(aircraftScript, "Bodies"))
                {
                    var rb = GetMember(o, "RigidBody") as Rigidbody;
                    if (rb != null && !list.Contains(rb)) list.Add(rb);
                }
                if (list.Count == 0)
                {
                    Transform t = aircraftScript.transform;
                    list.AddRange(t.GetComponentsInChildren<Rigidbody>(true));
                }
            }
            catch (Exception ex) { Log.Write("AllBodies: " + ex.Message); }
            return list;
        }

        internal static Vector3 GetAircraftPosition(Component aircraftScript)
        {
            if (aircraftScript == null) return Vector3.zero;
            object p = GetMember(aircraftScript, "Position");
            if (p is Vector3 && ((Vector3)p).sqrMagnitude > 0.001f) return (Vector3)p;
            Rigidbody rb = AircraftRigidbody(aircraftScript);
            if (rb != null) return rb.position;
            Transform t = aircraftScript.transform;
            return t != null ? t.position : Vector3.zero;
        }

        internal static Vector3 GetAircraftVelocity(Component aircraftScript)
        {
            if (aircraftScript == null) return Vector3.zero;
            Rigidbody rb = AircraftRigidbody(aircraftScript);
            if (rb != null) return rb.velocity;
            object v = GetMember(aircraftScript, "Velocity");
            return v is Vector3 ? (Vector3)v : Vector3.zero;
        }

        /// <summary>
        /// Aircraft nose direction in world space. The container transform's forward is NOT the
        /// heading, so use the oriented centre-of-mass body's forward (or velocity as a fallback).
        /// </summary>
        internal static Vector3 NoseDirection(Component aircraftScript)
        {
            try
            {
                object oriented = GetMember(aircraftScript, "OrientedCenterOfMassRigidBodies");
                var t = oriented as Transform;
                if (t != null)
                {
                    Vector3 f = t.forward;
                    if (f.sqrMagnitude > 0.01f) return f.normalized;
                }
            }
            catch { }
            try
            {
                Rigidbody rb = AircraftRigidbody(aircraftScript);
                if (rb != null && rb.velocity.sqrMagnitude > 4f) return rb.velocity.normalized;
                if (rb != null) return rb.transform.forward;
            }
            catch { }
            return Vector3.forward;
        }

        internal static float HorizontalSpeedMs(Component aircraftScript)
        {
            Vector3 v = GetAircraftVelocity(aircraftScript);
            return new Vector2(v.x, v.z).magnitude;
        }

        internal static float AltitudeFeet(Component aircraftScript)
        {
            return GetAircraftPosition(aircraftScript).y / 0.3048f;
        }

        internal static Camera MainCamera
        {
            get
            {
                Init();
                object inst = GetStatic(_cameraManagerType, "Instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (inst != null)
                {
                    object cam = GetMember(inst, "MainCamera");
                    if (cam is Camera) return (Camera)cam;
                }
                return Camera.main;
            }
        }
    }

    internal static class WorkaroundUnityProperties
    {
        internal static bool HasHideFlags = true;

        internal static void GenerateStore()
        {
            try { HasHideFlags = typeof(UObject).GetProperty("hideFlags", BindingFlags.Public | BindingFlags.Instance) != null; }
            catch { HasHideFlags = false; }
        }
    }
}
