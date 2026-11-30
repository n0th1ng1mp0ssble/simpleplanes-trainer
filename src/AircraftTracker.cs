using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;
using UObject = UnityEngine.Object;

namespace SpTrainer
{
    /// <summary>Tracks every aircraft that becomes active so per-aircraft tweaks can be applied.</summary>
    internal sealed class AircraftTracker : MonoBehaviour
    {
        internal static AircraftTracker Instance;

        private readonly List<Component> _known = new List<Component>();
        private float _next;

        private void Awake()
        {
            Instance = this;
        }

        private void Update()
        {
            try { Scan(); }
            catch (Exception ex) { Log.Write("AircraftTracker: " + ex.Message); }
        }

        private void Scan()
        {
            if (Time.realtimeSinceStartup < _next) return;
            _next = Time.realtimeSinceStartup + 0.5f;
            foreach (Component aircraft in FeatureHelpers.AllAircraftScripts())
            {
                if (aircraft == null || _known.Contains(aircraft)) continue;
                _known.Add(aircraft);
                bool isPlayer = FeatureHelpers.IsPlayer(aircraft);
                Log.Write("aircraft active: " + aircraft.name + (isPlayer ? " (player)" : FeatureHelpers.IsAiControlled(aircraft) ? " (ai)" : ""));
                if (isPlayer) OnPlayerAircraftReady(aircraft);
            }
            _known.RemoveAll(a => a == null);
        }

        private static void OnPlayerAircraftReady(Component aircraft)
        {
            try
            {
                TrainerSettings.Save();
                Log.Write("player aircraft ready: parts=" + GameRefs.GetItems(aircraft, "Parts").Count);
            }
            catch { }
        }
    }
}
