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
        private static readonly string[] Tabs = { "\u5e38\u7528", "\u6b66\u5668", "\u89c6\u91ce", "\u6570\u503c", "\u8da3\u5473", "\u6574\u6d3b", "\u8bbe\u7f6e" };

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
                        ShowToast("输入数字后按回车");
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
                    case "save": TrainerSettings.WriteNow(); ShowToast("设置已保存"); return;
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
                if (id == "clusterrefresh") { ClusterBomb.ScanTargets(); ShowToast("目标已刷新"); return; }
                if (id == "strikefire") { StrikeSystem.FireAtSelected(); return; }
                if (id == "strikespawnai") { StrikeSystem.EnsureTargets(3); ShowToast("已生成目标"); return; }
                if (id == "strikerefresh") { StrikeSystem.ScanTargets(); MenuGui.ShowToast("目标已刷新"); return; }
                if (id.StartsWith("cluster:")) { ClusterBomb.Selected = int.Parse(id.Substring(8)); return; }
                if (id.StartsWith("strike:")) { StrikeSystem.Selected = int.Parse(id.Substring(7)); return; }
                if (id.StartsWith("toggle:")) { ToggleByName(id.Substring(7)); return; }
                if (id.StartsWith("key:"))
                {
                    KeyCode key;
                    if (Enum.TryParse(id.Substring(4), out key)) { TrainerSettings.MenuKey = key; TrainerSettings.WriteNow(); ShowToast("菜单键 " + key); }
                    return;
                }
                if (id == "shiptoggle") { TrainerSettings.ControlShips = !TrainerSettings.ControlShips; ShowToast(TrainerSettings.ControlShips ? "已接管舰船" : "取消接管舰船"); return; }
                if (id == "shipstep1") { TrainerSettings.ShipStepKnots = 1f; TrainerSettings.ShipStepDegrees = 5f; ShowToast("ship step 1kt / 5deg"); return; }
                if (id == "shipstep5") { TrainerSettings.ShipStepKnots = 5f; TrainerSettings.ShipStepDegrees = 15f; ShowToast("ship step 5kt / 15deg"); return; }
                if (id == "shipstep20") { TrainerSettings.ShipStepKnots = 20f; TrainerSettings.ShipStepDegrees = 45f; ShowToast("ship step 20kt / 45deg"); return; }
                if (id == "carriertoggle") { TrainerSettings.CarrierInvincible = !TrainerSettings.CarrierInvincible; ShowToast(TrainerSettings.CarrierInvincible ? "航母无敌 ON" : "航母无敌 OFF"); return; }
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
            ShowToast("重力 " + scale.ToString("0.0") + "g");
        }

        private static void ToggleByName(string name)
        {
            switch (name)
            {
                case "ammo": TrainerSettings.InfiniteAmmo = !TrainerSettings.InfiniteAmmo; ShowToast(TrainerSettings.InfiniteAmmo ? "无限弹药 开" : "无限弹药 关"); break;
                case "invincible": TrainerSettings.Invincible = !TrainerSettings.Invincible; ShowToast(TrainerSettings.Invincible ? "飞机无敌 开" : "飞机无敌 关"); break;
                case "flares": TrainerSettings.InfiniteFlares = !TrainerSettings.InfiniteFlares; ShowToast(TrainerSettings.InfiniteFlares ? "无限热诱弹 开" : "无限热诱弹 关"); break;
                case "fuel": TrainerSettings.NoFuelUse = !TrainerSettings.NoFuelUse; ShowToast(TrainerSettings.NoFuelUse ? "燃油0消耗 开" : "燃油0消耗 关"); break;
                case "freeflight": TrainerSettings.FreeFlight = !TrainerSettings.FreeFlight; ShowToast(TrainerSettings.FreeFlight ? "自由飞行 开" : "自由飞行 关"); break;
                case "freecam": TrainerSettings.FreeCamera = !TrainerSettings.FreeCamera; ShowToast(TrainerSettings.FreeCamera ? "自由视角 开" : "自由视角 关"); break;
                case "xray": TrainerSettings.XrayAI = !TrainerSettings.XrayAI; ShowToast(TrainerSettings.XrayAI ? "透视AI 开" : "透视AI 关"); break;
                case "invisible": TrainerSettings.Invisible = !TrainerSettings.Invisible; if (!TrainerSettings.Invisible) Invisibility.Restore(); ShowToast(TrainerSettings.Invisible ? "隐身 开" : "隐身 关"); break;
                case "damage": TrainerSettings.DamageOverride = !TrainerSettings.DamageOverride; ShowToast(TrainerSettings.DamageOverride ? "伤害倍率 开" : "伤害倍率 关"); break;
                case "lock": TrainerSettings.InstantMissileLock = !TrainerSettings.InstantMissileLock; ShowToast(TrainerSettings.InstantMissileLock ? "瞬间锁定 开" : "瞬间锁定 关"); break;
                case "homing": TrainerSettings.BulletHoming = !TrainerSettings.BulletHoming; ShowToast(TrainerSettings.BulletHoming ? "子弹追踪 开" : "子弹追踪 关"); break;
                case "rapid": TrainerSettings.RapidFire = !TrainerSettings.RapidFire; ShowToast(TrainerSettings.RapidFire ? "极速射速 开" : "极速射速 关"); break;
                case "playerai": TrainerSettings.PlayerAi = !TrainerSettings.PlayerAi; PlayerAiFeature.SetEnabled(TrainerSettings.PlayerAi, false); ShowToast(TrainerSettings.PlayerAi ? "AI 代飞 开" : "AI 代飞 关"); break;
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
            ShowToast(value ? "全部开启" : "全部关闭");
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
                _font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Microsoft YaHei UI", "SimHei", "SimSun", "Segoe UI" }, 15);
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
                GUI.Label(new Rect(x - 100f, y + size + 2f, 200f, 22f), XrayAIFeature.Labels[i] + "  " + dist.ToString("0") + " 米", LabelStyle);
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

            GUI.Label(new Rect(x, _y, width - 150f, 22f), "SimplePlanes 修改器  v" + Bootstrap.Version, HeadingStyle);
            GUI.Label(new Rect(x + width - 250f, _y, 250f, 22f), "拖动标题栏移动面板", LabelStyle);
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
            Button(new Rect(x, _y, third, 30f), "全部开启", "allOn");
            Button(new Rect(x + third + 4f, _y, third, 30f), "全部关闭", "allOff");
            Button(new Rect(x + (third + 4f) * 2f, _y, third, 30f), "保存设置", "save");
            _y += 34f;
            GUI.Label(new Rect(x, _y, width, 20f), TrainerDiagnostics.Summary(), LabelStyle);
        }

        private static void DrawCommon(float x, float width)
        {
            Heading(x, "\u5e38\u7528");
            Switch(x, width, "\u65e0\u9650\u5f39\u836f", "Ctrl+F1", TrainerSettings.InfiniteAmmo, "toggle:ammo");
            Switch(x, width, "\u98de\u673a\u65e0\u654c\uff08\u542b\u7206\u70b8\uff09", "Ctrl+F2", TrainerSettings.Invincible, "toggle:invincible");
            Switch(x, width, "\u65e0\u9650\u70ed\u8bf1\u5f39", "Ctrl+F14", TrainerSettings.InfiniteFlares, "toggle:flares");
            Switch(x, width, "\u71c3\u6cb9 0 \u6d88\u8017", "Ctrl+F3", TrainerSettings.NoFuelUse, "toggle:fuel");

            Heading(x, "\u98de\u884c");
            Switch(x, width, "\u81ea\u7531\u98de\u884c\uff08WASD/QE\uff09", "Ctrl+F5", TrainerSettings.FreeFlight, "toggle:freeflight");
            Switch(x, width, "\u73a9\u5bb6 AI \u81ea\u52a8\u9a7e\u9a76", "Ctrl+F11", TrainerSettings.PlayerAi, "toggle:playerai");
            Button(new Rect(x, _y, width, 28f), "\u751f\u6210 3 \u67b6 AI \u5bf9\u624b", "spawnAi");
            _y += 34f;

            Heading(x, "\u8bbe\u5b9a\u901f\u5ea6 / \u9ad8\u5ea6");
            float half = (width - 6f) / 2f;
            InputRow(x, width, "\u901f\u5ea6", "\u8282", TrainerSettings.InputSpeed, "speedText", "speedApply");
            InputRow(x, width, "\u9ad8\u5ea6", "ft", TrainerSettings.InputAltitude, "altText", "altApply");
            Button(new Rect(x, _y, half, 30f), "\u901f\u5ea6 +" + TrainerSettings.SpeedBoostKnots.ToString("0") + " \u8282", "speedUp");
            Button(new Rect(x + half + 6f, _y, half, 30f), "\u901f\u5ea6 -" + TrainerSettings.SpeedBoostKnots.ToString("0") + " \u8282", "speedDown");
            _y += 34f;
            Button(new Rect(x, _y, half, 30f), "\u9ad8\u5ea6 +" + TrainerSettings.AltitudeBoostFeet.ToString("0") + " ft", "altUp");
            Button(new Rect(x + half + 6f, _y, half, 30f), "\u9ad8\u5ea6 -" + TrainerSettings.AltitudeBoostFeet.ToString("0") + " ft", "altDown");
            _y += 34f;

            Heading(x, "\u8230\u8239\uff08USS Beast / \u9a71\u9010\u8230\uff09");
            SwitchRow(x, width, "\u63a5\u7ba1\u8230\u8239\u64cd\u63a7", "", "shiptoggle", TrainerSettings.ControlShips);
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), ShipControl.Describe(), LabelStyle);
            _y += 22f;
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), "W/S \u6539\u901f  A/D \u8f6c\u5411  \u4e5f\u53ef\u7528\u4e0b\u65b9\u8f93\u5165\u6846", LabelStyle);
            _y += 24f;
            InputRow(x, width, "\u822a\u5411", "\u5ea6", TrainerSettings.InputHeading, "headingText", "headingApply");
            InputRow(x, width, "\u8230\u901f", "\u8282", TrainerSettings.InputShipSpeed, "shipSpeedText", "shipSpeedApply");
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

            Heading(x, "\u822a\u6bcd\uff08USS Beast\uff09");
            SwitchRow(x, width, "\u822a\u6bcd\u65e0\u654c\uff08\u9632\u6c89\u6ca1\uff09", "", "carriertoggle", TrainerSettings.CarrierInvincible);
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
            Button(new Rect(x, _y, width, 28f), "\u822a\u6bcd\u590d\u4f4d", "carrierreset");
            _y += 34f;
        }

        private static void DrawWeapons(float x, float width)
        {
            float half = (width - 6f) / 2f;
            Heading(x, "\u6b66\u5668");
            Switch(x, width, "\u4f24\u5bb3 / \u7206\u70b8\u8303\u56f4\u500d\u7387", "Ctrl+F10", TrainerSettings.DamageOverride, "toggle:damage");
            ValueBar(x, width, "\u673a\u67aa\u673a\u70ae\u4f24\u5bb3", TrainerSettings.DamageMultiplier, 0.5f, 100f, "slider:damage");
            ValueBar(x, width, "\u70b8\u5f39\u5bfc\u5f39\u5a01\u529b", TrainerSettings.ExplosionMultiplier, 0.5f, 20f, "slider:boom");
            _y += 6f;

            Heading(x, "\u5c04\u901f");
            Switch(x, width, "\u6781\u901f\u5c04\u901f\u603b\u5f00\u5173", "Ctrl+F12", TrainerSettings.RapidFire, "toggle:rapid");
            GUI.Label(new Rect(x + 30f, _y, 200f, 22f), "x" + TrainerSettings.FireRateMultiplier.ToString("0.0"), LabelStyle);
            _y += 24f;
            float q = (width - 18f) / 4f;
            Button(new Rect(x, _y, q, 28f), "1x", "rate1");
            Button(new Rect(x + (q + 6f), _y, q, 28f), "2x", "rate2");
            Button(new Rect(x + (q + 6f) * 2f, _y, q, 28f), "5x", "rate5");
            Button(new Rect(x + (q + 6f) * 3f, _y, q, 28f), "10x", "rate10");
            _y += 34f;
            ValueBar(x, width, "\u5c04\u901f\u6ed1\u6761", TrainerSettings.FireRateMultiplier, 1f, 20f, "slider:rate");
            _y += 6f;

            Heading(x, "\u5236\u5bfc");
            Switch(x, width, "\u5bfc\u5f39\u65e0\u9700\u9501\u5b9a\u65f6\u95f4", "Ctrl+F8", TrainerSettings.InstantMissileLock, "toggle:lock");
            Switch(x, width, "\u5b50\u5f39\u8ffd\u8e2a", "Ctrl+F9", TrainerSettings.BulletHoming, "toggle:homing");
            _y += 6f;

            Heading(x, "\u96c6\u675f\u70b8\u5f39\uff0850 \u679a Boom 50\uff09");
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
            Button(new Rect(x, _y, half, 30f), "\u6295\u653e 50 \u679a", "clusterdrop");
            Button(new Rect(x + half + 6f, _y, half, 30f), "\u5237\u65b0", "clusterrefresh");
            _y += 38f;

            Heading(x, "\u5916\u6302\u5bfc\u5f39");
            var targets = StrikeSystem.GetTargets();
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), "targets: " + targets.Count, LabelStyle);
            _y += 22f;
            Button(new Rect(x, _y, half, 28f), "\u53d1\u5c04\u5bfc\u5f39", "strikefire");
            Button(new Rect(x + half + 6f, _y, half, 28f), "\u751f\u6210 3 \u67b6 AI", "strikespawnai");
            _y += 34f;
        }

        private static void DrawVision(float x, float width)
        {
            Heading(x, "视野");
            Switch(x, width, "自由视角", "Ctrl+F6", TrainerSettings.FreeCamera, "toggle:freecam");
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), "中键拖动旋转  WASD 平移  Q/E 升降  滚轮缩放", LabelStyle);
            _y += 24f;
            Button(new Rect(x, _y, width, 28f), "视角复位", "recenter");
            _y += 34f;
            Switch(x, width, "透视所有 AI 机", "Ctrl+F7", TrainerSettings.XrayAI, "toggle:xray");
            Switch(x, width, "隐身（AI 无法锁定）", "Ctrl+F13", TrainerSettings.Invisible, "toggle:invisible");
            if (XrayAIFeature.Labels.Count == 0) GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), "场景内没有 AI 飞机", LabelStyle);
            _y += 22f;
            for (int i = 0; i < XrayAIFeature.Labels.Count && i < 6; i++)
            {
                GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), "· " + XrayAIFeature.Labels[i], LabelStyle);
                _y += 20f;
            }
        }

        private static void DrawNumbers(float x, float width)
        {
            Heading(x, "步进大小（速度/高度按钮一次变化多少）");
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f),
                "当前：速度 " + TrainerSettings.SpeedBoostKnots.ToString("0") + " 节 / 高度 " + TrainerSettings.AltitudeBoostFeet.ToString("0") + " ft", LabelStyle);
            _y += 24f;
            float q = (width - 18f) / 4f;
            Button(new Rect(x, _y, q, 28f), "10节/100ft", "step10");
            Button(new Rect(x + (q + 6f), _y, q, 28f), "50节/500ft", "step50");
            Button(new Rect(x + (q + 6f) * 2f, _y, q, 28f), "100节/1000ft", "step100");
            Button(new Rect(x + (q + 6f) * 3f, _y, q, 28f), "200节/2000ft", "step200");
            _y += 38f;

            Heading(x, "全局重力");
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), "当前倍率：" + TrainerSettings.GravityScale.ToString("0.0") + " g", LabelStyle);
            _y += 24f;
            Button(new Rect(x, _y, q, 28f), "0g 失重", "grav0");
            Button(new Rect(x + (q + 6f), _y, q, 28f), "0.5g", "grav05");
            Button(new Rect(x + (q + 6f) * 2f, _y, q, 28f), "1g 正常", "grav1");
            Button(new Rect(x + (q + 6f) * 3f, _y, q, 28f), "2g", "grav2");
            _y += 38f;

            Heading(x, "玩家飞机质量");
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), "当前倍率：" + TrainerSettings.MassScale.ToString("0.00") + "x", LabelStyle);
            _y += 24f;
            Button(new Rect(x, _y, q, 28f), "0.5x 轻", "mass05");
            Button(new Rect(x + (q + 6f), _y, q, 28f), "1x 原始", "mass1");
            Button(new Rect(x + (q + 6f) * 2f, _y, q, 28f), "2x", "mass2");
            Button(new Rect(x + (q + 6f) * 3f, _y, q, 28f), "5x 重", "mass5");
            _y += 34f;
            ValueBar(x, width, "质量滑条", TrainerSettings.MassScale, 0.1f, 10f, "slider:mass");
        }


        private static void DrawFun(float x, float width)
        {
            Heading(x, "时间");
            float q = (width - 18f) / 4f;
            Button(new Rect(x, _y, q, 28f), "慢动作 0.25x", "time025");
            Button(new Rect(x + q + 6f, _y, q, 28f), "0.5x", "time05");
            Button(new Rect(x + (q + 6f) * 2f, _y, q, 28f), "正常 1x", "time1");
            Button(new Rect(x + (q + 6f) * 3f, _y, q, 28f), "快进 2x", "time2");
            _y += 36f;

            Heading(x, "烟花与特效（不需要目标）");
            float half = (width - 6f) / 2f;
            Button(new Rect(x, _y, half, 30f), "烟花绽放", "funfireworks");
            Button(new Rect(x + half + 6f, _y, half, 30f), "烟花表演连放", "funshow");
            _y += 36f;
            Button(new Rect(x, _y, half, 30f), "彩带雨", "funconfetti");
            Button(new Rect(x + half + 6f, _y, half, 30f), "彩虹尾迹", "funrainbow");
            _y += 36f;
            Button(new Rect(x, _y, width, 30f), "气球升空", "funballoons");
            _y += 38f;

            Heading(x, "物理玩具");
            Button(new Rect(x, _y, half, 30f), "重力切换（正常/反转/零）", "fungravity");
            Button(new Rect(x + half + 6f, _y, half, 30f), "机身四散", "funscatter");
            _y += 38f;

            Heading(x, "打靶娱乐（需要目标）");
            var targets = StrikeSystem.GetTargets();
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), "当前目标 " + targets.Count + " 个", LabelStyle);
            _y += 22f;
            Button(new Rect(x, _y, half, 30f), "全弹齐射（每目标5发）", "funbarrage");
            Button(new Rect(x + half + 6f, _y, half, 30f), "传送到目标后方", "funteleport");
            _y += 36f;
            Button(new Rect(x, _y, width, 28f), "在目标处放烟花", "funfireworksat");
            _y += 38f;

            Heading(x, "说明");
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), "烟花、彩带、气球都不需要目标，随时可用", LabelStyle);
            _y += 20f;
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), "慢动作只改时间流速，重开关卡自动恢复", LabelStyle);
            _y += 20f;
        }


        private static void DrawChaos(float x, float width)
        {
            float half = (width - 6f) / 2f;
            float q = (width - 18f) / 4f;

            Heading(x, "建造（点一下就在机头前方生成）");
            Button(new Rect(x, _y, half, 30f), "造一座城市", "bldcity");
            Button(new Rect(x + half + 6f, _y, half, 30f), "造金字塔", "bldpyramid");
            _y += 36f;
            Button(new Rect(x, _y, half, 30f), "造砖墙（撞穿）", "bldwall");
            Button(new Rect(x + half + 6f, _y, half, 30f), "放弹簧台", "bldbouncer");
            _y += 36f;
            Button(new Rect(x, _y, half, 30f), "方块雨", "bldrain");
            Button(new Rect(x + half + 6f, _y, half, 30f), "清理建筑", "bldclear");
            _y += 40f;

            Heading(x, "飞机整活");
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f),
                "尺寸 " + TrainerSettings.PlaneScale.ToString("0.00") + "x", LabelStyle);
            _y += 22f;
            Button(new Rect(x, _y, q, 26f), "0.3x 迷你", "pscale03");
            Button(new Rect(x + q + 6f, _y, q, 26f), "1x", "pscale1");
            Button(new Rect(x + (q + 6f) * 2f, _y, q, 26f), "2x", "pscale2");
            Button(new Rect(x + (q + 6f) * 3f, _y, q, 26f), "4x 巨无霸", "pscale4");
            _y += 34f;
            Button(new Rect(x, _y, half, 30f), "火箭弹射 +80m/s", "launch");
            Button(new Rect(x + half + 6f, _y, half, 30f), "疯狂旋转（开/关）", "spin");
            _y += 36f;
            Button(new Rect(x, _y, half, 30f), "空中悬停（开/关）", "freeze");
            Button(new Rect(x + half + 6f, _y, half, 30f), "世界翻转", "upside");
            _y += 40f;

            Heading(x, "提示");
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), "建筑是真实物理体，可以撞碎、可以被爆炸推倒", LabelStyle);
            _y += 20f;
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), "造得太多会掉帧，点「清理建筑」可一次清空", LabelStyle);
            _y += 20f;
        }

        private static void DrawSettings(float x, float width)
        {
            Heading(x, "菜单键");
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), "当前：" + TrainerSettings.MenuKey, LabelStyle);
            _y += 24f;
            string[] keys = { "F1", "F2", "F3", "F4", "F5", "Insert", "Delete", "Home" };
            float kw = (width - 28f) / 4f;
            for (int i = 0; i < keys.Length; i++)
                Button(new Rect(x + (i % 4) * (kw + 6f), _y + (i / 4) * 32f, kw, 28f), keys[i], "key:" + keys[i]);
            _y += 32f * 2 + 6f;

            Heading(x, "状态");
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), "补丁：" + Patcher.Applied.Count + " 成功 / " + Patcher.Failed.Count + " 失败", LabelStyle);
            _y += 22f;
            for (int i = 0; i < Patcher.Failed.Count && i < 5; i++)
            {
                GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), "× " + Patcher.Failed[i], LabelStyle);
                _y += 20f;
            }
            GUI.Label(new Rect(x + 30f, _y, width - 30f, 20f), "日志：LocalLow/Jundroo/SimplePlanes/Trainer.log", LabelStyle);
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
                    ShowToast("飞机速度 " + v.ToString("0") + " 节");
                }
            }
            else if (id == "altText")
            {
                if (float.TryParse(TrainerSettings.InputAltitude, out v))
                {
                    TrainerFeatures.SetAltitude(v);
                    ShowToast("高度 " + v.ToString("0") + " ft");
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
