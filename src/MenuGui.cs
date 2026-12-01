using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace SpTrainer
{
    /// <summary>
    /// In-game trainer menu (IMGUI rendering, self-owned hit testing).
    /// Every interactive element registers a hotspot in the exact coordinate space of
    /// Input.mousePosition (origin bottom-left converted once), so clicks and drawing always agree.
    /// </summary>
    internal static class MenuGui
    {
        private static bool _open;
        private static Rect _window = new Rect(20f, 30f, 640f, 900f);
        private static int _tab;
        private static string[] Tabs
        {
            get { return new[] { Loc.T("tab.common"), Loc.T("tab.weapons"), Loc.T("tab.vision"),
                                  Loc.T("tab.numbers"), Loc.T("tab.fun"), Loc.T("tab.chaos"), Loc.T("tab.settings") }; }
        }

        private static string _toast = "";
        private static float _toastUntil;
        private static GUIStyle _label;
        private static GUIStyle _heading;
        private static GUIStyle _box;
        private static Font _font;
        private static bool _fontApplied;

        private struct Hotspot
        {
            internal Rect Rect;
            internal string Id;
        }

        private static readonly List<Hotspot> Hotspots = new List<Hotspot>();
        private static float _y;
        private const float RowHeight = 28f;
        private const float Pad = 10f;
        private static bool _wasDown;
        private static Vector2? _dragOffset;
        private static string _activeSlider;
        private static string _focusInput;

        internal static Font Font { get { return _font; } }
        internal static bool IsOpen { get { return _open; } }
        internal static bool MenuKeyLatched;

        internal static void Toggle()
        {
            _open = !_open;
            if (_open) _window = new Rect(20f, 30f, 640f, 900f);
        }

        internal static void ShowToast(string message)
        {
            _toast = message;
            _toastUntil = Time.realtimeSinceStartup + 3f;
        }


        private static float _lastWheel;

        /// <summary>Mouse wheel over the panel cycles tabs (number keys belong to the game).</summary>


        private static void ChaosHotkeys()
        {
            bool ctrl = RawKeys.Control;
            bool alt = RawKeys.Alt;
            if (!ctrl || !alt) return;
            if (KeyTyping.Pressed(0x43)) Builder.BuildCity();
            else if (KeyTyping.Pressed(0x50)) Builder.BuildPyramid();
            else if (KeyTyping.Pressed(0x57)) Builder.BuildWall();
            else if (KeyTyping.Pressed(0x42)) Builder.BuildBouncer();
            else if (KeyTyping.Pressed(0x52)) Builder.BlockRain();
            else if (KeyTyping.Pressed(0x58)) Builder.ClearAll();
            else if (KeyTyping.Pressed(0x4C)) Chaos.Launch(80f);
            else if (KeyTyping.Pressed(0x46)) FunFeatures.Fireworks(false);
            else if (KeyTyping.Pressed(0x4B)) ClusterBomb.DropOn(ClusterBomb.Selected);
        }

        internal static void Tick()
        {
            if (_toast.Length > 0 && Time.realtimeSinceStartup > _toastUntil) _toast = "";

            float mx = Input.mousePosition.x;
            float my = Screen.height - Input.mousePosition.y;
            Vector2 point = new Vector2(mx, my);

            // single reliable source: Win32 async key state (Unity's legacy input can miss frames)
            bool held = RawKeys.LeftMouseHeld();
            bool pressed = held && !_wasDown;

            if (pressed)
            {
                if (!_open)
                {
                    if (MenuButton.Hit(point)) { Toggle(); _wasDown = true; return; }
                }
                else if (_window.Contains(point) && point.y < _window.y + 24f)
                {
                    _dragOffset = new Vector2(point.x - _window.x, point.y - _window.y);
                }
                else
                {
                    HandleClick(point);
                }
            }

            if (_open && _dragOffset.HasValue)
            {
                if (held)
                {
                    _window = new Rect(
                        Mathf.Clamp(mx - _dragOffset.Value.x, 0f, Mathf.Max(0f, Screen.width - 200f)),
                        Mathf.Clamp(my - _dragOffset.Value.y, 0f, Mathf.Max(0f, Screen.height - 120f)),
                        _window.width, _window.height);
                }
                else
                {
                    _dragOffset = null;
                }
            }

            ChaosHotkeys();
            CaptureTyping();
            if (held && _activeSlider != null) ApplySliderValue(_activeSlider, mx);
            if (!held) _activeSlider = null;

            if (!TrainerSettings.Invisible) Invisibility.Restore();
            _wasDown = held;
        }


        /// <summary>Feed typed digits into the focused input row (F1 menu only).</summary>
        private static void CaptureTyping()
        {
            if (!_open || _focusInput == null) { KeyTyping.PollIdle(); return; }
            char c = KeyTyping.ReadChar();
            if (c == '\0') return;
            if (c == '\n') { CommitInput(_focusInput); _focusInput = null; return; }
            HandleText(_focusInput, c);
        }

        private static void HandleClick(Vector2 point)
        {
            if (!_window.Contains(point)) return;

            // dragging from the title strip
            if (point.y < _window.y + 24f)
            {
                _dragOffset = new Vector2(point.x - _window.x, point.y - _window.y);
                return;
            }

            // 1) text fields and sliders win over everything else
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = Hotspots.Count - 1; i >= 0; i--)
                {
                    Hotspot h = Hotspots[i];
                    if (!h.Rect.Contains(point)) continue;
                    bool isField = h.Id.EndsWith("Text") || h.Id.StartsWith("slider:");
                    if (pass == 0 && !isField) continue;
                    if (pass == 1 && isField) continue;

                    if (h.Id.EndsWith("Text"))
                    {
                        _focusInput = h.Id;
                        ClearBuffer(h.Id);
                        KeyTyping.Flush();
                        ShowToast(Loc.T("toast.typehint"));
                        return;
                    }
                    if (h.Id.StartsWith("slider:")) { _activeSlider = h.Id; ApplySliderValue(h.Id, point.x); return; }

                    _focusInput = null;
                    Click(h.Id);
                    return;
                }
            }
        }

        private static void Click(string id)
        {
            try
            {
                switch (id)
                {
                    case "tab0": _tab = 0; return;
                    case "tab1": _tab = 1; return;
                    case "tab2": _tab = 2; return;
                    case "tab3": _tab = 3; return;
                    case "tab4": _tab = 4; return;
                    case "tab5": _tab = 5; return;
                    case "tab6": _tab = 6; return;
                    case "allOn": AllOn(true); return;
                    case "allOff": AllOn(false); return;
                    case "save": TrainerSettings.WriteNow(); ShowToast(Loc.T("toast.saved")); return;
                    case "langtoggle": Loc.Toggle(); return;
                    case "spawnAi": FreeFlightSpawner.SpawnAi(3); return;
                    case "speedUp": TrainerFeatures.SpeedBoost(TrainerSettings.SpeedBoostKnots); return;
                    case "speedDown": TrainerFeatures.SpeedBoost(-TrainerSettings.SpeedBoostKnots); return;
                    case "altUp": TrainerFeatures.AltitudeBoost(TrainerSettings.AltitudeBoostFeet); return;
                    case "altDown": TrainerFeatures.AltitudeBoost(-TrainerSettings.AltitudeBoostFeet); return;
                    case "recenter": FreeCameraFeature.Recenter(); return;
                    case "step10": TrainerSettings.SpeedBoostKnots = 10f; TrainerSettings.AltitudeBoostFeet = 100f; return;
                    case "step50": TrainerSettings.SpeedBoostKnots = 50f; TrainerSettings.AltitudeBoostFeet = 500f; return;
                    case "step100": TrainerSettings.SpeedBoostKnots = 100f; TrainerSettings.AltitudeBoostFeet = 1000f; return;
                    case "step200": TrainerSettings.SpeedBoostKnots = 200f; TrainerSettings.AltitudeBoostFeet = 2000f; return;
                    case "grav0": TrainerSettings.GravityScale = 0f; SetGravity(0f); return;
                    case "grav05": TrainerSettings.GravityScale = 0.5f; SetGravity(0.5f); return;
                    case "grav1": TrainerSettings.GravityScale = 1f; SetGravity(1f); return;
                    case "grav2": TrainerSettings.GravityScale = 2f; SetGravity(2f); return;
                    case "mass05": Mass.SetMassScale(0.5f); return;
                    case "mass1": Mass.SetMassScale(1f); return;
                    case "mass2": Mass.SetMassScale(2f); return;
                    case "mass5": Mass.SetMassScale(5f); return;
                    case "rate1": TrainerSettings.FireRateMultiplier = 1f; return;
                    case "rate2": TrainerSettings.FireRateMultiplier = 2f; return;
                    case "rate5": TrainerSettings.FireRateMultiplier = 5f; return;
                    case "rate10": TrainerSettings.FireRateMultiplier = 10f; return;
                }
                if (id == "bldcity") { Builder.BuildCity(); return; }
                if (id == "bldpyramid") { Builder.BuildPyramid(); return; }
                if (id == "bldwall") { Builder.BuildWall(); return; }
                if (id == "bldbouncer") { Builder.BuildBouncer(); return; }
                if (id == "bldrain") { Builder.BlockRain(); return; }
                if (id == "bldclear") { Builder.ClearAll(); return; }
                if (id == "pscale03") { Chaos.SetPlaneScale(0.3f); return; }
                if (id == "pscale1") { Chaos.SetPlaneScale(1f); return; }
                if (id == "pscale2") { Chaos.SetPlaneScale(2f); return; }
                if (id == "pscale4") { Chaos.SetPlaneScale(4f); return; }
                if (id == "launch") { Chaos.Launch(80f); return; }
                if (id == "spin") { Chaos.ToggleSpin(); return; }
                if (id == "freeze") { Chaos.ToggleFreeze(); return; }
                if (id == "upside") { Chaos.UpsideDown(); return; }
                if (id == "time025") { FunFeatures.SetTimeScale(0.25f); return; }
                if (id == "time05") { FunFeatures.SetTimeScale(0.5f); return; }
                if (id == "time1") { FunFeatures.SetTimeScale(1f); return; }
                if (id == "time2") { FunFeatures.SetTimeScale(2f); return; }
                if (id == "funbarrage") { FunFeatures.Barrage(5); return; }
                if (id == "funteleport") { FunFeatures.TeleportToTarget(StrikeSystem.Selected); return; }
                if (id == "funfireworks") { FunFeatures.Fireworks(false); return; }
                if (id == "funfireworksat") { FunFeatures.Fireworks(true); return; }
                if (id == "funshow") { FunFeatures.FireworksShow(); return; }
                if (id == "funrainbow") { FunFeatures.RainbowTrail(); return; }
                if (id == "funballoons") { FunFeatures.Balloons(); return; }
                if (id == "funscatter") { FunFeatures.Scatter(); return; }
                if (id == "funconfetti") { FunFeatures.Confetti(); return; }
                if (id == "fungravity") { FunFeatures.CycleGravity(); return; }
                if (id == "clusterpage") { ClusterBomb.NextPage(); return; }
                if (id == "clusterdrop") { ClusterBomb.DropOn(ClusterBomb.Selected); return; }
                if (id == "clusterrefresh") { ClusterBomb.ScanTargets(); ShowToast(Loc.T("toast.refreshed")); return; }
                if (id == "strikefire") { StrikeSystem.FireAtSelected(); return; }
                if (id == "strikespawnai") { StrikeSystem.EnsureTargets(3); ShowToast(Loc.T("toast.spawned")); return; }
                if (id == "strikerefresh") { StrikeSystem.ScanTargets(); MenuGui.ShowToast(Loc.T("toast.refreshed")); return; }
                if (id.StartsWith("cluster:")) { ClusterBomb.Selected = int.Parse(id.Substring(8)); return; }
                if (id.StartsWith("strike:")) { StrikeSystem.Selected = int.Parse(id.Substring(7)); return; }
                if (id.StartsWith("toggle:")) { ToggleByName(id.Substring(7)); return; }
                if (id.StartsWith("key:"))
                {
                    KeyCode key;
                    if (Enum.TryParse(id.Substring(4), out key)) { TrainerSettings.MenuKey = key; TrainerSettings.WriteNow(); ShowToast(Loc.T("set.keynow", key)); }
                    return;
                }
                if (id == "shiptoggle") { TrainerSettings.ControlShips = !TrainerSettings.ControlShips; ShowToast(Loc.T(TrainerSettings.ControlShips ? "toast.ammo_on" : "toast.ammo_off")); return; }
                if (id == "shipstep1") { TrainerSettings.ShipStepKnots = 1f; TrainerSettings.ShipStepDegrees = 5f; ShowToast("ship step 1kt / 5deg"); return; }
                if (id == "shipstep5") { TrainerSettings.ShipStepKnots = 5f; TrainerSettings.ShipStepDegrees = 15f; ShowToast("ship step 5kt / 15deg"); return; }
                if (id == "shipstep20") { TrainerSettings.ShipStepKnots = 20f; TrainerSettings.ShipStepDegrees = 45f; ShowToast("ship step 20kt / 45deg"); return; }
                if (id == "carriertoggle") { TrainerSettings.CarrierInvincible = !TrainerSettings.CarrierInvincible; ShowToast(Loc.T(TrainerSettings.CarrierInvincible ? "toast.inv_on" : "toast.inv_off")); return; }
                if (id == "carrierscale05") { CarrierControl.ApplyScale(0.5f); return; }
                if (id == "carrierscale1") { CarrierControl.ApplyScale(1f); return; }
                if (id == "carrierscale2") { CarrierControl.ApplyScale(2f); return; }
                if (id == "carrierscale5") { CarrierControl.ApplyScale(5f); return; }
                if (id == "carrierup") { CarrierControl.NudgeHeight(+2f); return; }
                if (id == "carrierdown") { CarrierControl.NudgeHeight(-2f); return; }
                if (id == "carrierup10") { CarrierControl.NudgeHeight(+10f); return; }
                if (id == "carrierdown10") { CarrierControl.NudgeHeight(-10f); return; }
                if (id == "carrierreset") { CarrierControl.ResetTransform(); return; }
                if (id == "shipStop") { ShipControl.Stop(); return; }
                if (id == "shipNorth") { ShipControl.SetHeading(0f); return; }
                if (id == "speedApply") { CommitInput("speedText"); return; }
                if (id == "altApply") { CommitInput("altText"); return; }
                if (id == "headingApply") { CommitInput("headingText"); return; }
                if (id == "shipSpeedApply") { CommitInput("shipSpeedText"); return; }
                if (id.StartsWith("slider:"))
                {
                    _activeSlider = id;
                    ApplySliderValue(id, Input.mousePosition.x);
                }
            }
            catch (Exception ex) { Log.Write("menu click " + id + ": " + ex.Message); }
        }

        private static void SetGravity(float scale)
        {
            Physics.gravity = new Vector3(0f, -9.81f * scale, 0f);
            ShowToast(Loc.T("toast.gravity", scale.ToString("0.0")));
        }

        private static void ToggleByName(string name)
        {
            switch (name)
            {
                case "ammo": TrainerSettings.InfiniteAmmo = !TrainerSettings.InfiniteAmmo; ShowToast(Loc.T(TrainerSettings.InfiniteAmmo ? "toast.flares_on" : "toast.flares_off")); break;
                case "invincible": TrainerSettings.Invincible = !TrainerSettings.Invincible; ShowToast(Loc.T(TrainerSettings.Invincible ? "toast.fuel_on" : "toast.fuel_off")); break;
                case "flares": TrainerSettings.InfiniteFlares = !TrainerSettings.InfiniteFlares; ShowToast(Loc.T(TrainerSettings.InfiniteFlares ? "toast.freeflight_on" : "toast.freeflight_off")); break;
                case "fuel": TrainerSettings.NoFuelUse = !TrainerSettings.NoFuelUse; ShowToast(Loc.T(TrainerSettings.NoFuelUse ? "toast.cam_on" : "toast.cam_off")); break;
                case "freeflight": TrainerSettings.FreeFlight = !TrainerSettings.FreeFlight; ShowToast(Loc.T(TrainerSettings.FreeFlight ? "toast.xray_on" : "toast.xray_off")); break;
                case "freecam": TrainerSettings.FreeCamera = !TrainerSettings.FreeCamera; ShowToast(Loc.T(TrainerSettings.FreeCamera ? "toast.invis_on" : "toast.invis_off")); break;
                case "xray": TrainerSettings.XrayAI = !TrainerSettings.XrayAI; ShowToast(Loc.T(TrainerSettings.XrayAI ? "toast.dmg_on" : "toast.dmg_off")); break;
                case "invisible": TrainerSettings.Invisible = !TrainerSettings.Invisible; ShowToast(Loc.T(TrainerSettings.Invisible ? "toast.lock_on" : "toast.lock_off")); break;
                case "damage": TrainerSettings.DamageOverride = !TrainerSettings.DamageOverride; ShowToast(Loc.T(TrainerSettings.DamageOverride ? "toast.homing_on" : "toast.homing_off")); break;
                case "lock": TrainerSettings.InstantMissileLock = !TrainerSettings.InstantMissileLock; ShowToast(Loc.T(TrainerSettings.InstantMissileLock ? "toast.rapid_on" : "toast.rapid_off")); break;
                case "homing": TrainerSettings.BulletHoming = !TrainerSettings.BulletHoming; ShowToast(Loc.T(TrainerSettings.BulletHoming ? "toast.homing_on" : "toast.homing_off")); break;
                case "rapid": TrainerSettings.RapidFire = !TrainerSettings.RapidFire; ShowToast(Loc.T(TrainerSettings.RapidFire ? "toast.rapid_on" : "toast.rapid_off")); break;
                case "playerai": TrainerSettings.PlayerAi = !TrainerSettings.PlayerAi; PlayerAiFeature.SetEnabled(TrainerSettings.PlayerAi, false); ShowToast(Loc.T(TrainerSettings.PlayerAi ? "toast.ai_on" : "toast.ai_off")); break;
                default: return;
            }
        }

        private static void AllOn(bool value)
        {
            TrainerSettings.InfiniteAmmo = value;
            TrainerSettings.Invincible = value;
            TrainerSettings.NoFuelUse = value;
            TrainerSettings.InstantMissileLock = value;
            TrainerSettings.BulletHoming = value;
            TrainerSettings.DamageOverride = value;
            TrainerSettings.XrayAI = value;
            if (!value) { TrainerSettings.Invisible = false; Invisibility.Restore(); }
            ShowToast(Loc.T(value ? "toast.allon" : "toast.alloff"));
        }

        private static void ApplySliderValue(string id, float mouseX)
        {
            Hotspot spot = Hotspots.Find(h => h.Id == id);
            if (spot.Rect.width <= 0f) return;
            float ratio = Mathf.Clamp01((mouseX - spot.Rect.x) / spot.Rect.width);
            switch (id)
            {
                case "slider:damage": TrainerSettings.DamageMultiplier = Mathf.Lerp(0.5f, 100f, ratio); break;
                case "slider:boom": TrainerSettings.ExplosionMultiplier = Mathf.Lerp(0.5f, 20f, ratio); break;
                case "slider:rate": TrainerSettings.FireRateMultiplier = Mathf.Lerp(1f, 20f, ratio); break;
                case "slider:mass": TrainerSettings.MassScale = Mathf.Lerp(0.1f, 10f, ratio); Mass.SetMassScale(TrainerSettings.MassScale); break;
            }
        }

        // ------------------------------------------------------------------ drawing
        private static void EnsureFont()
        {
            if (_fontApplied || Event.current == null) return;
            _fontApplied = true;
            try
            {
                _font = Font.CreateDynamicFontFromOSFont(
                    Loc.Current == Loc.Lang.EN
                        ? new[] { "Segoe UI", "Tahoma", "Microsoft YaHei", "Arial" }
                        : new[] { "Microsoft YaHei", "Microsoft YaHei UI", "SimHei", "SimSun", "Segoe UI" }, 15);
                if (_font == null) return;
                _font.hideFlags = HideFlags.HideAndDontSave;
                GUI.skin.font = _font;
            }
            catch { }
        }

        private static GUIStyle LabelStyle
        {
            get
            {
                if (_label == null)
                {
                    _label = new GUIStyle(GUI.skin.label) { fontSize = 14 };
                    _label.padding = new RectOffset(2, 2, 2, 2);
                    _heading = new GUIStyle(_label) { fontStyle = FontStyle.Bold, fontSize = 15 };
                    _box = new GUIStyle(GUI.skin.box) { fontSize = 15, alignment = TextAnchor.MiddleCenter };
                }
                return _label;
            }
        }

        private static GUIStyle HeadingStyle { get { LabelStyle.GetHashCode(); return _heading; } }
        private static GUIStyle BoxStyle { get { LabelStyle.GetHashCode(); return _box; } }

        internal static void OnGUI()
        {
            if (Event.current == null) return;
            EnsureFont();
            MenuButton.OnGUI();
            if (TrainerSettings.XrayAI) DrawXrayMarkers();
            if (_toast.Length > 0) GUI.Box(new Rect(Screen.width / 2f - 220f, 30f, 440f, 34f), _toast, BoxStyle);
            if (!_open) return;
            DrawPanel();
        }

        private static void DrawXrayMarkers()
        {
            Camera cam = GameRefs.MainCamera;
            if (cam == null) return;
            for (int i = 0; i < XrayAIFeature.Aircraft.Count; i++)
            {
                Component aircraft = XrayAIFeature.Aircraft[i];
                if (aircraft == null) continue;
                Vector3 world = GameRefs.GetAircraftPosition(aircraft);
                Vector3 sp = cam.WorldToScreenPoint(world);
                if (sp.z <= 0f) continue;
                float x = sp.x, y = Screen.height - sp.y;
                if (x < -300f || x > Screen.width + 300f || y < -300f || y > Screen.height + 300f) continue;
                float dist = Vector3.Distance(cam.transform.position, world);
                float size = Mathf.Clamp(1500f / Mathf.Max(12f, dist), 14f, 70f);
                DrawFrame(new Rect(x - size, y - size, size * 2f, size * 2f), new Color(1f, 0.2f, 0.15f, 0.95f), 2f);
                GUI.Label(new Rect(x - 100f, y + size + 2f, 200f, 22f), XrayAIFeature.Labels[i] + "  " + dist.ToString("0") + " m", LabelStyle);
            }
        }

        private static void DrawFrame(Rect r, Color c, float t)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, t), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(r.x, r.yMax - t, r.width, t), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(r.x, r.y, t, r.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(r.xMax - t, r.y, t, r.height), Texture2D.whiteTexture);
            GUI.color = old;
        }





        private static void DrawPanel()
        {
            GUI.Box(_window, "");
            Hotspots.Clear();
            float x = _window.x + Pad;
            float width = _window.width - Pad * 2f;
            _y = _window.y + 6f;

            GUI.Label(new Rect(x, _y, width - 150f, 22f), Loc.T("title") + "  v" + Bootstrap.Version, HeadingStyle);
            GUI.Label(new Rect(x + width - 250f, _y, 250f, 22f), Loc.T("title.drag"), LabelStyle);
            _y += 26f;

            float tabWidth = width / Tabs.Length;
            for (int i = 0; i < Tabs.Length; i++)
            {
                var rect = new Rect(x + i * tabWidth, _y, tabWidth - 3f, 26f);
                GUI.Box(rect, (i == _tab ? "> " : "  ") + Tabs[i]);
                // taller hotspot so tabs are easy to click
                Hotspots.Add(new Hotspot { Rect = new Rect(rect.x, rect.y - 4f, rect.width, rect.height + 10f), Id = "tab" + i });
            }
            _y += 32f;

            // language switch is always available, whatever tab is open
            var langRow = new Rect(x, _y, 168f, 24f);
            GUI.Box(langRow, Loc.T("set.lang") + ": " + Loc.LanguageName);
            Hotspots.Add(new Hotspot { Rect = langRow, Id = "langtoggle" });
            _y += 30f;

            switch (_tab)
            {
                case 0: DrawCommon(x, width); break;
                case 1: DrawWeapons(x, width); break;
                case 2: DrawVision(x, width); break;
                case 3: DrawNumbers(x, width); break;
                case 4: DrawFun(x, width); break;
                case 5: DrawChaos(x, width); break;
                default: DrawSettings(x, width); break;
            }

            _y = Mathf.Max(_y + 8f, _window.yMax - 62f);
            float third = (width - 8f) / 3f;
            Button(new Rect(x, _y, third, 30f), Loc.T("foot.allon"), "allOn");
            Button(new Rect(x + third + 4f, _y, third, 30f), Loc.T("foot.alloff"), "allOff");
            Button(new Rect(x + (third + 4f) * 2f, _y, third, 30f), Loc.T("foot.save"), "save");
            _y += 34f;
            GUI.Label(new Rect(x, _y, width, 20f), TrainerDiagnostics.Summary(), LabelStyle);
        }

        private static void DrawCommon(float x, float width)
        {
            Heading(x, Loc.T("tab.common"));
            Switch(x, width, Loc.T("common.ammo"), "Ctrl+F1", TrainerSettings.InfiniteAmmo, "toggle:ammo");
            Switch(x, width, Loc.T("common.invincible"), "Ctrl+F2", TrainerSettings.Invincible, "toggle:invincible");
            Switch(x, width, Loc.T("common.flares"), "Ctrl+F14", TrainerSettings.InfiniteFlares, "toggle:flares");
            Switch(x, width, Loc.T("common.fuel"), "Ctrl+F3", TrainerSettings.NoFuelUse, "toggle:fuel");

            Heading(x, Loc.T("common.flight"));
            Switch(x, width, Loc.T("common.freeflight"), "Ctrl+F5", TrainerSettings.FreeFlight, "toggle:freeflight");
            Switch(x, width, Loc.T("common.playerai"), "Ctrl+F11", TrainerSettings.PlayerAi, "toggle:playerai");
            Button(new Rect(x, _y, width, 28f), Loc.T("common.spawnai"), "spawnAi");
            _y += 34f;

            Heading(x, Loc.T("common.seths"));
            float half = (width - 6f) / 2f;
            InputRow(x, width, Loc.T("common.speed"), Loc.T("common.knots"), TrainerSettings.InputSpeed, "speedText", "speedApply");
            InputRow(x, width, Loc.T("common.altitude"), "ft", TrainerSettings.InputAltitude, "altText", "altApply");
            Button(new Rect(x, _y, half, 30f), Loc.T("common.speedup", TrainerSettings.SpeedBoostKnots.ToString("0")), "speedUp");
            Button(new Rect(x + half + 6f, _y, half, 30f), Loc.T("common.speeddown", TrainerSettings.SpeedBoostKnots.ToString("0")), "speedDown");
            _y += 34f;
            Button(new Rect(x, _y, half, 30f), Loc.T("common.altup", TrainerSettings.AltitudeBoostFeet.ToString("0")), "altUp");
            Button(new Rect(x + half + 6f, _y, half, 30f), Loc.T("common.altdown", TrainerSettings.AltitudeBoostFeet.ToString("0")), "altDown");
            _y += 34f;

            Heading(x, Loc.T("common.ships"));
            SwitchRow(x, width, Loc.T("common.takeships"), "", "shiptoggle", TrainerSettings.ControlShips);
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), ShipControl.Describe(), LabelStyle);
            _y += 22f;
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), Loc.T("common.shiphint"), LabelStyle);
            _y += 24f;
            InputRow(x, width, Loc.T("common.heading"), Loc.T("common.deg"), TrainerSettings.InputHeading, "headingText", "headingApply");
            InputRow(x, width, Loc.T("common.shipspeed"), Loc.T("common.knots"), TrainerSettings.InputShipSpeed, "shipSpeedText", "shipSpeedApply");
            Button(new Rect(x, _y, half, 30f), "ship stop", "shipStop");
            Button(new Rect(x + half + 6f, _y, half, 30f), "heading 000", "shipNorth");
            _y += 34f;
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f),
                "W/S: " + TrainerSettings.ShipStepKnots.ToString("0") + " kt    A/D: " +
                TrainerSettings.ShipStepDegrees.ToString("0") + " deg", LabelStyle);
            _y += 22f;
            float q3 = (width - 12f) / 3f;
            Button(new Rect(x, _y, q3, 26f), "step 1kt/5deg", "shipstep1");
            Button(new Rect(x + q3 + 6f, _y, q3, 26f), "step 5kt/15deg", "shipstep5");
            Button(new Rect(x + (q3 + 6f) * 2f, _y, q3, 26f), "step 20kt/45deg", "shipstep20");
            _y += 32f;

            Heading(x, Loc.T("common.carrier"));
            SwitchRow(x, width, Loc.T("common.carrierinv"), "", "carriertoggle", TrainerSettings.CarrierInvincible);
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), CarrierControl.Describe(), LabelStyle);
            _y += 24f;
            float q4 = (width - 18f) / 4f;
            Button(new Rect(x, _y, q4, 26f), "0.5x", "carrierscale05");
            Button(new Rect(x + q4 + 6f, _y, q4, 26f), "1x", "carrierscale1");
            Button(new Rect(x + (q4 + 6f) * 2f, _y, q4, 26f), "2x", "carrierscale2");
            Button(new Rect(x + (q4 + 6f) * 3f, _y, q4, 26f), "5x", "carrierscale5");
            _y += 32f;
            Button(new Rect(x, _y, q4, 26f), "up +2m", "carrierup");
            Button(new Rect(x + q4 + 6f, _y, q4, 26f), "down -2m", "carrierdown");
            Button(new Rect(x + (q4 + 6f) * 2f, _y, q4, 26f), "up +10m", "carrierup10");
            Button(new Rect(x + (q4 + 6f) * 3f, _y, q4, 26f), "down -10m", "carrierdown10");
            _y += 32f;
            Button(new Rect(x, _y, width, 28f), Loc.T("common.carrierreset"), "carrierreset");
            _y += 34f;
        }

        private static void DrawWeapons(float x, float width)
        {
            float half = (width - 6f) / 2f;
            Heading(x, Loc.T("tab.weapons"));
            Switch(x, width, Loc.T("wpn.damage"), "Ctrl+F10", TrainerSettings.DamageOverride, "toggle:damage");
            ValueBar(x, width, Loc.T("wpn.gundamage"), TrainerSettings.DamageMultiplier, 0.5f, 100f, "slider:damage");
            ValueBar(x, width, Loc.T("wpn.boom"), TrainerSettings.ExplosionMultiplier, 0.5f, 20f, "slider:boom");
            _y += 6f;

            Heading(x, Loc.T("wpn.rate"));
            Switch(x, width, Loc.T("wpn.ratemaster"), "Ctrl+F12", TrainerSettings.RapidFire, "toggle:rapid");
            GUI.Label(new Rect(x + 30f, _y, 200f, 22f), "x" + TrainerSettings.FireRateMultiplier.ToString("0.0"), LabelStyle);
            _y += 24f;
            float q = (width - 18f) / 4f;
            Button(new Rect(x, _y, q, 28f), "1x", "rate1");
            Button(new Rect(x + (q + 6f), _y, q, 28f), "2x", "rate2");
            Button(new Rect(x + (q + 6f) * 2f, _y, q, 28f), "5x", "rate5");
            Button(new Rect(x + (q + 6f) * 3f, _y, q, 28f), "10x", "rate10");
            _y += 34f;
            ValueBar(x, width, Loc.T("wpn.rateslider"), TrainerSettings.FireRateMultiplier, 1f, 20f, "slider:rate");
            _y += 6f;

            Heading(x, Loc.T("wpn.guide"));
            Switch(x, width, Loc.T("wpn.lock"), "Ctrl+F8", TrainerSettings.InstantMissileLock, "toggle:lock");
            Switch(x, width, Loc.T("wpn.homing"), "Ctrl+F9", TrainerSettings.BulletHoming, "toggle:homing");
            _y += 6f;

            Heading(x, Loc.T("wpn.cluster"));
            var ct = ClusterBomb.GetTargets();
            if (ct.Count == 0)
            {
                GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), "no targets (AI / carrier / ship)", LabelStyle);
                _y += 24f;
            }
            else
            {
                GUI.Label(new Rect(x + 30f, _y, width - 190f, 20f),
                    ct.Count + " targets   page " + (ClusterBomb.Page + 1) + "/" + ClusterBomb.PageCount, LabelStyle);
                var pg = new Rect(x + width - 120f, _y - 3f, 120f, 24f);
                GUI.Box(pg, "next page >>");
                Hotspots.Add(new Hotspot { Rect = pg, Id = "clusterpage" });
                _y += 26f;

                int first = ClusterBomb.Page * ClusterBomb.PageSize;
                int last = Mathf.Min(first + ClusterBomb.PageSize, ct.Count);
                for (int i = first; i < last; i++)
                {
                    var c0 = ct[i];
                    var row = new Rect(x, _y, width, 24f);
                    bool sel = ClusterBomb.Selected == i;
                    if (sel) GUI.Box(row, "");
                    DrawCheckbox(new Rect(x + 8f, _y + 3f, 16f, 16f), sel, row.Contains(Event.current.mousePosition));
                    GUI.Label(new Rect(x + 32f, _y + 1f, width - 170f, 22f),
                        c0.Label + "  " + c0.Distance.ToString("0") + " m", LabelStyle);
                    Hotspots.Add(new Hotspot { Rect = row, Id = "cluster:" + i });
                    _y += 24f;
                }
            }
            Button(new Rect(x, _y, half, 30f), Loc.T("wpn.drop"), "clusterdrop");
            Button(new Rect(x + half + 6f, _y, half, 30f), Loc.T("wpn.refresh"), "clusterrefresh");
            _y += 38f;

            Heading(x, Loc.T("wpn.missile"));
            var targets = StrikeSystem.GetTargets();
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), "targets: " + targets.Count, LabelStyle);
            _y += 22f;
            Button(new Rect(x, _y, half, 28f), Loc.T("wpn.firemissile"), "strikefire");
            Button(new Rect(x + half + 6f, _y, half, 28f), Loc.T("wpn.spawnai"), "strikespawnai");
            _y += 34f;
        }

        private static void DrawVision(float x, float width)
        {
            Heading(x, Loc.T("vis.title"));
            Switch(x, width, Loc.T("vis.freecam"), "Ctrl+F6", TrainerSettings.FreeCamera, "toggle:freecam");
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), Loc.T("vis.freecamhint"), LabelStyle);
            _y += 24f;
            Button(new Rect(x, _y, width, 28f), Loc.T("vis.recenter"), "recenter");
            _y += 34f;
            Switch(x, width, Loc.T("vis.xray"), "Ctrl+F7", TrainerSettings.XrayAI, "toggle:xray");
            Switch(x, width, Loc.T("vis.invisible"), "Ctrl+F13", TrainerSettings.Invisible, "toggle:invisible");
            if (XrayAIFeature.Labels.Count == 0) GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), Loc.T("vis.noai"), LabelStyle);
            _y += 22f;
            for (int i = 0; i < XrayAIFeature.Labels.Count && i < 6; i++)
            {
                GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), "· " + XrayAIFeature.Labels[i], LabelStyle);
                _y += 20f;
            }
        }

        private static void DrawNumbers(float x, float width)
        {
            Heading(x, Loc.T("num.step"));
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f),
                Loc.T("num.stepnow", TrainerSettings.SpeedBoostKnots.ToString("0"), TrainerSettings.AltitudeBoostFeet.ToString("0")), LabelStyle);
            _y += 24f;
            float q = (width - 18f) / 4f;
            Button(new Rect(x, _y, q, 28f), Loc.T("num.step1"), "step10");
            Button(new Rect(x + (q + 6f), _y, q, 28f), Loc.T("num.step2"), "step50");
            Button(new Rect(x + (q + 6f) * 2f, _y, q, 28f), Loc.T("num.step3"), "step100");
            Button(new Rect(x + (q + 6f) * 3f, _y, q, 28f), Loc.T("num.step4"), "step200");
            _y += 38f;

            Heading(x, Loc.T("num.gravity"));
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), Loc.T("num.gravitynow", TrainerSettings.GravityScale.ToString("0.0")), LabelStyle);
            _y += 24f;
            Button(new Rect(x, _y, q, 28f), Loc.T("num.g0"), "grav0");
            Button(new Rect(x + (q + 6f), _y, q, 28f), "0.5g", "grav05");
            Button(new Rect(x + (q + 6f) * 2f, _y, q, 28f), Loc.T("num.g1"), "grav1");
            Button(new Rect(x + (q + 6f) * 3f, _y, q, 28f), "2g", "grav2");
            _y += 38f;

            Heading(x, Loc.T("num.mass"));
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), Loc.T("num.massnow", TrainerSettings.MassScale.ToString("0.00")), LabelStyle);
            _y += 24f;
            Button(new Rect(x, _y, q, 28f), Loc.T("num.masslight"), "mass05");
            Button(new Rect(x + (q + 6f), _y, q, 28f), Loc.T("num.massorig"), "mass1");
            Button(new Rect(x + (q + 6f) * 2f, _y, q, 28f), "2x", "mass2");
            Button(new Rect(x + (q + 6f) * 3f, _y, q, 28f), Loc.T("num.massheavy"), "mass5");
            _y += 34f;
            ValueBar(x, width, Loc.T("num.massslider"), TrainerSettings.MassScale, 0.1f, 10f, "slider:mass");
        }


        private static void DrawFun(float x, float width)
        {
            Heading(x, Loc.T("fun.time"));
            float q = (width - 18f) / 4f;
            Button(new Rect(x, _y, q, 28f), Loc.T("fun.slow025"), "time025");
            Button(new Rect(x + q + 6f, _y, q, 28f), "0.5x", "time05");
            Button(new Rect(x + (q + 6f) * 2f, _y, q, 28f), Loc.T("fun.normal"), "time1");
            Button(new Rect(x + (q + 6f) * 3f, _y, q, 28f), Loc.T("fun.fast"), "time2");
            _y += 36f;

            Heading(x, Loc.T("fun.effects"));
            float half = (width - 6f) / 2f;
            Button(new Rect(x, _y, half, 30f), Loc.T("fun.fireworks"), "funfireworks");
            Button(new Rect(x + half + 6f, _y, half, 30f), Loc.T("fun.show"), "funshow");
            _y += 36f;
            Button(new Rect(x, _y, half, 30f), Loc.T("fun.confetti"), "funconfetti");
            Button(new Rect(x + half + 6f, _y, half, 30f), Loc.T("fun.rainbow"), "funrainbow");
            _y += 36f;
            Button(new Rect(x, _y, width, 30f), Loc.T("fun.balloons"), "funballoons");
            _y += 38f;

            Heading(x, Loc.T("fun.toys"));
            Button(new Rect(x, _y, half, 30f), Loc.T("fun.gravity"), "fungravity");
            Button(new Rect(x + half + 6f, _y, half, 30f), Loc.T("fun.scatter"), "funscatter");
            _y += 38f;

            Heading(x, Loc.T("fun.targets"));
            var targets = StrikeSystem.GetTargets();
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), Loc.T("fun.targetcount", targets.Count), LabelStyle);
            _y += 22f;
            Button(new Rect(x, _y, half, 30f), Loc.T("fun.barrage"), "funbarrage");
            Button(new Rect(x + half + 6f, _y, half, 30f), Loc.T("fun.teleport"), "funteleport");
            _y += 36f;
            Button(new Rect(x, _y, width, 28f), Loc.T("fun.fireworksat"), "funfireworksat");
            _y += 38f;

            Heading(x, Loc.T("fun.note0"));
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), Loc.T("fun.note1"), LabelStyle);
            _y += 20f;
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), Loc.T("fun.note2"), LabelStyle);
            _y += 20f;
        }


        private static void DrawChaos(float x, float width)
        {
            float half = (width - 6f) / 2f;
            float q = (width - 18f) / 4f;

            Heading(x, Loc.T("chaos.build"));
            Button(new Rect(x, _y, half, 30f), Loc.T("chaos.city"), "bldcity");
            Button(new Rect(x + half + 6f, _y, half, 30f), Loc.T("chaos.pyramid"), "bldpyramid");
            _y += 36f;
            Button(new Rect(x, _y, half, 30f), Loc.T("chaos.wall"), "bldwall");
            Button(new Rect(x + half + 6f, _y, half, 30f), Loc.T("chaos.bouncer"), "bldbouncer");
            _y += 36f;
            Button(new Rect(x, _y, half, 30f), Loc.T("chaos.rain"), "bldrain");
            Button(new Rect(x + half + 6f, _y, half, 30f), Loc.T("chaos.clear"), "bldclear");
            _y += 40f;

            Heading(x, Loc.T("chaos.plane"));
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f),
                Loc.T("chaos.size", TrainerSettings.PlaneScale.ToString("0.00")), LabelStyle);
            _y += 22f;
            Button(new Rect(x, _y, q, 26f), Loc.T("chaos.tiny"), "pscale03");
            Button(new Rect(x + q + 6f, _y, q, 26f), "1x", "pscale1");
            Button(new Rect(x + (q + 6f) * 2f, _y, q, 26f), "2x", "pscale2");
            Button(new Rect(x + (q + 6f) * 3f, _y, q, 26f), Loc.T("chaos.giant"), "pscale4");
            _y += 34f;
            Button(new Rect(x, _y, half, 30f), Loc.T("chaos.launch"), "launch");
            Button(new Rect(x + half + 6f, _y, half, 30f), Loc.T("chaos.spin"), "spin");
            _y += 36f;
            Button(new Rect(x, _y, half, 30f), Loc.T("chaos.freeze"), "freeze");
            Button(new Rect(x + half + 6f, _y, half, 30f), Loc.T("chaos.flip"), "upside");
            _y += 40f;

            Heading(x, Loc.T("chaos.note0"));
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), Loc.T("chaos.note1"), LabelStyle);
            _y += 20f;
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), Loc.T("chaos.note2"), LabelStyle);
            _y += 20f;
        }

        private static void DrawSettings(float x, float width)
        {
            Heading(x, Loc.T("set.key"));
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), Loc.T("set.keynow", TrainerSettings.MenuKey), LabelStyle);
            _y += 24f;
            string[] keys = { "F1", "F2", "F3", "F4", "F5", "Insert", "Delete", "Home" };
            float kw = (width - 28f) / 4f;
            for (int i = 0; i < keys.Length; i++)
                Button(new Rect(x + (i % 4) * (kw + 6f), _y + (i / 4) * 32f, kw, 28f), keys[i], "key:" + keys[i]);
            _y += 32f * 2 + 6f;

            Heading(x, Loc.T("set.status"));
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), Loc.T("set.patches", Patcher.Applied.Count, Patcher.Failed.Count), LabelStyle);
            _y += 22f;
            for (int i = 0; i < Patcher.Failed.Count && i < 5; i++)
            {
                GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), "× " + Patcher.Failed[i], LabelStyle);
                _y += 20f;
            }
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), Loc.T("set.log"), LabelStyle);
            _y += 22f;
        }


        private static void InputRow(float x, float w, string label, string unit, string value, string textId, string applyId)
        {
            bool focused = _focusInput == textId;
            GUI.Label(new Rect(x, _y + 2f, 50f, 22f), label, LabelStyle);
            var field = new Rect(x + 54f, _y - 2f, 170f, 28f);
            Color old = GUI.color;
            if (focused) GUI.color = new Color(0.4f, 0.85f, 1f, 1f);
            GUI.Box(field, (string.IsNullOrEmpty(value) ? "0" : value) + (focused && (int)(Time.realtimeSinceStartup * 2f) % 2 == 0 ? "|" : ""));
            GUI.color = old;
            Hotspots.Add(new Hotspot { Rect = new Rect(field.x - 4f, field.y - 4f, field.width + 8f, field.height + 8f), Id = textId });
            GUI.Label(new Rect(x + 210f, _y + 2f, 34f, 22f), unit, LabelStyle);
            var go = new Rect(x + 250f, _y, 64f, 24f);
            GUI.Box(go, "set");
            Hotspots.Add(new Hotspot { Rect = go, Id = applyId });
            _y += 30f;
        }

        internal static void HandleText(string id, char c)
        {
            string cur;
            if (id == "speedText") cur = TrainerSettings.InputSpeed;
            else if (id == "altText") cur = TrainerSettings.InputAltitude;
            else if (id == "headingText") cur = TrainerSettings.InputHeading;
            else cur = TrainerSettings.InputShipSpeed;
            if (cur == null) cur = "";
            if (c == '\b')
            {
                if (cur.Length > 0) cur = cur.Substring(0, cur.Length - 1);
            }
            else if (char.IsDigit(c) || c == '.' || (c == '-' && cur.Length == 0))
            {
                if (cur.Length < 8) cur += c;
            }
            if (id == "speedText") TrainerSettings.InputSpeed = cur;
            else if (id == "altText") TrainerSettings.InputAltitude = cur;
            else if (id == "headingText") TrainerSettings.InputHeading = cur;
            else TrainerSettings.InputShipSpeed = cur;
        }


        private static void ClearBuffer(string id)
        {
            if (id == "speedText") TrainerSettings.InputSpeed = "";
            else if (id == "altText") TrainerSettings.InputAltitude = "";
            else if (id == "headingText") TrainerSettings.InputHeading = "";
            else TrainerSettings.InputShipSpeed = "";
        }

        internal static void CommitInput(string id)
        {
            float v;
            if (id == "speedText")
            {
                if (float.TryParse(TrainerSettings.InputSpeed, out v))
                {
                    TrainerFeatures.SetAirSpeed(v);
                    ShowToast(Loc.T("toast.aircraft_speed", v.ToString("0")));
                }
            }
            else if (id == "altText")
            {
                if (float.TryParse(TrainerSettings.InputAltitude, out v))
                {
                    TrainerFeatures.SetAltitude(v);
                    ShowToast(Loc.T("toast.altitude", v.ToString("0")));
                }
            }
            else if (id == "headingText")
            {
                if (float.TryParse(TrainerSettings.InputHeading, out v))
                {
                    TrainerSettings.ShipHeading = Mathf.Repeat(v, 360f);
                    ShipControl.SetHeading(TrainerSettings.ShipHeading);
                }
            }
            else if (id == "shipSpeedText")
            {
                if (float.TryParse(TrainerSettings.InputShipSpeed, out v))
                {
                    TrainerSettings.ShipSpeedKnots = Mathf.Max(0f, v);
                    ShipControl.SetSpeed(TrainerSettings.ShipSpeedKnots);
                }
            }
            ClearBuffer(id);
        }


        private static bool SwitchRow(float x, float width, string label, string hotkey, string id, bool value)
        {
            var rect = new Rect(x, _y, width, RowHeight);
            bool hover = rect.Contains(Event.current.mousePosition);
            if (hover) GUI.Box(rect, "");
            DrawCheckbox(new Rect(x + 8f, _y + 5f, 18f, 18f), value, hover);
            GUI.Label(new Rect(x + 34f, _y + 3f, width - 60f, 22f), label, LabelStyle);
            Hotspots.Add(new Hotspot { Rect = rect, Id = id });
            _y += RowHeight;
            return false;
        }

        private static void Heading(float x, string text)
        {
            GUI.Label(new Rect(x, _y, 500f, 22f), text, HeadingStyle);
            _y += 24f;
        }

        private static void Switch(float x, float width, string label, string hotkey, bool value, string id)
        {
            var rect = new Rect(x, _y, width, RowHeight);
            bool hover = rect.Contains(Event.current.mousePosition);
            if (hover) GUI.Box(rect, "");
            DrawCheckbox(new Rect(x + 8f, _y + 5f, 18f, 18f), value, hover);
            GUI.Label(new Rect(x + 34f, _y + 3f, width - 170f, 22f), label, LabelStyle);
            GUI.Label(new Rect(x + width - 132f, _y + 3f, 130f, 22f), hotkey, LabelStyle);
            // whole row is clickable
            Hotspots.Add(new Hotspot { Rect = rect, Id = id });
            _y += RowHeight;
        }

        private static void DrawCheckbox(Rect box, bool filled, bool hover)
        {
            Color old = GUI.color;
            GUI.color = new Color(0.88f, 0.9f, 0.94f, 1f);
            GUI.DrawTexture(new Rect(box.x, box.y, box.width, 1.5f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(box.x, box.yMax - 1.5f, box.width, 1.5f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(box.x, box.y, 1.5f, box.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(box.xMax - 1.5f, box.y, 1.5f, box.height), Texture2D.whiteTexture);
            if (filled)
            {
                GUI.color = hover ? new Color(0.6f, 0.9f, 1f, 1f) : new Color(0.35f, 0.78f, 1f, 1f);
                GUI.DrawTexture(new Rect(box.x + 3f, box.y + 3f, box.width - 6f, box.height - 6f), Texture2D.whiteTexture);
                GUI.color = new Color(0.05f, 0.08f, 0.12f, 1f);
                for (int i = 0; i < 5; i++) GUI.DrawTexture(new Rect(box.x + 5f + i, box.y + 10f - i * 0.8f, 2f, 2f), Texture2D.whiteTexture);
                for (int i = 0; i < 6; i++) GUI.DrawTexture(new Rect(box.x + 9f + i, box.y + 7f + i * 0.7f, 2f, 2f), Texture2D.whiteTexture);
            }
            GUI.color = old;
        }

        private static void Button(Rect rect, string label, string id)
        {
            GUI.Box(rect, label);
            Hotspots.Add(new Hotspot { Rect = rect, Id = id });
        }

        private static void ValueBar(float x, float width, string label, float value, float min, float max, string id)
        {
            GUI.Label(new Rect(x + 30f, _y, 190f, 22f), label, LabelStyle);
            var track = new Rect(x + 230f, _y + 8f, width - 300f, 8f);
            GUI.Box(track, "");
            float ratio = Mathf.InverseLerp(min, max, value);
            GUI.DrawTexture(new Rect(track.x, track.y, track.width * ratio, track.height), Texture2D.whiteTexture);
            GUI.Label(new Rect(x + width - 66f, _y, 66f, 22f), value.ToString("0.00", CultureInfo.InvariantCulture), LabelStyle);
            Hotspots.Add(new Hotspot { Rect = new Rect(track.x - 10f, _y - 6f, track.width + 20f, 26f), Id = id });
            _y += 26f;
        }
    }
}
