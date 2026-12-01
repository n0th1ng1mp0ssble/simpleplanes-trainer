using System;
using System.IO;
using UnityEngine;

namespace SpTrainer
{
    /// <summary>
    /// 设置持久化。默认值全部按“开了就能用”配置；保存做了防抖，避免频繁写盘互相覆盖。
    /// </summary>
    internal static class TrainerSettings
    {
        internal static bool InfiniteAmmo = true;
        internal static bool Invincible = true;
        internal static bool NoFuelUse = true;
        internal static bool FixAircraft = true;
        internal static bool FreeFlight = false;
        internal static bool FreeCamera = false;
        internal static bool XrayAI = true;
        internal static bool InstantMissileLock = true;
        internal static bool BulletHoming = true;
        internal static bool DamageOverride = true;
        internal static bool RapidFire = true;
        internal static bool PlayerAi = false;
        internal static bool Invisible = false;
        internal static bool InfiniteFlares = true;
        internal static float CustomSpeedKnots = 0f;
        internal static float CustomAltitudeFeet = 0f;
        internal static bool ControlShips = false;
        internal static float ShipSpeedKnots = 0f;
        internal static float ShipHeading = 0f;
        internal static float ShipStepKnots = 35f;
        internal static float ShipStepDegrees = 15f;
        internal static float CarrierScale = 1f;
        internal static float CarrierHeight = 0f;
        internal static bool CarrierInvincible = true;
        internal static float CarrierStepHeight = 2f;
        internal static float PlaneScale = 1f;
        /// <summary>0 = 中文, 1 = English.</summary>
        internal static int Language = 0;
        internal static Vector3 PlaneBaseScale = Vector3.zero;
        internal static float PlaneBaseMass = 0f;
        internal static string InputHeading = "";
        internal static string InputShipSpeed = "";
        internal static string InputSpeed = "" ;
        internal static string InputAltitude = "";
        internal static float GravityScale = 1f;
        internal static float MassScale = 1f;
        internal static float FireRateMultiplier = 1f;

        internal static float DamageMultiplier = 5f;
        internal static float ExplosionMultiplier = 3f;
        internal static float HomingStrength = 0.35f;
        internal static float HomingConeDegrees = 35f;
        internal static float SpeedBoostKnots = 100f;
        internal static float AltitudeBoostFeet = 1000f;
        internal static KeyCode MenuKey = KeyCode.F1;
        internal static bool FullRebuildOnRepair = true;

        private static float _saveAfter;
        private static bool _savePending;

        private static string ConfigPath
        {
            get { return Path.Combine(Application.persistentDataPath, "Trainer.json"); }
        }

        [Serializable]
        private sealed class Data
        {
            public bool InfiniteAmmo = true;
            public bool Invincible = true;
            public bool NoFuelUse = true;
            public bool FixAircraft = true;
            public bool FreeFlight;
            public bool FreeCamera;
            public bool XrayAI = true;
            public bool InstantMissileLock = true;
            public bool BulletHoming = true;
            public bool DamageOverride = true;
            public bool RapidFire = true;
            public bool PlayerAi;
            public bool Invisible;
            public bool InfiniteFlares = true;
            public float CustomSpeedKnots;
            public float CustomAltitudeFeet;
            public float GravityScale = 1f;
            public float MassScale = 1f;
            public float FireRateMultiplier = 1f;
            public float DamageMultiplier = 5f;
            public float ExplosionMultiplier = 3f;
            public float HomingStrength = 0.35f;
            public float HomingConeDegrees = 35f;
            public float SpeedBoostKnots = 100f;
            public float AltitudeBoostFeet = 1000f;
            public int Language;
            public string MenuKey = "F1";
            public bool FullRebuildOnRepair = true;
        }

        internal static void Load()
        {
            // 主开关一律从“全开”起步：旧版本会把配置文件写成全关，导致玩家进游戏发现功能没生效。
            InfiniteAmmo = true;
            Invincible = true;
            NoFuelUse = true;
            FixAircraft = true;
            XrayAI = true;
            InstantMissileLock = true;
            BulletHoming = true;
            DamageOverride = true;
            RapidFire = true;
            FreeFlight = false;
            FreeCamera = false;
            PlayerAi = false;
            Invisible = false;

            try
            {
                if (File.Exists(ConfigPath))
                {
                    Data d = JsonUtility.FromJson<Data>(File.ReadAllText(ConfigPath));
                    if (d != null)
                    {
                        Language = d.Language;
                        // 只恢复可调数值与菜单键，不回滚主开关
                        DamageMultiplier = Mathf.Clamp(d.DamageMultiplier, 0.5f, 100f);
                        ExplosionMultiplier = Mathf.Clamp(d.ExplosionMultiplier, 0.5f, 20f);
                        HomingStrength = Mathf.Clamp(d.HomingStrength, 0.05f, 1f);
                        HomingConeDegrees = Mathf.Clamp(d.HomingConeDegrees, 5f, 180f);
                        SpeedBoostKnots = Mathf.Clamp(d.SpeedBoostKnots, 1f, 10000f);
                        AltitudeBoostFeet = Mathf.Clamp(d.AltitudeBoostFeet, 1f, 100000f);
                        KeyCode key;
                        if (Enum.TryParse(d.MenuKey, out key)) MenuKey = key;
                        FullRebuildOnRepair = d.FullRebuildOnRepair;
                    }
                }
            }
            catch (Exception ex) { Log.Write("settings load failed: " + ex.Message); }

            Log.Write("settings ready: ammo=" + InfiniteAmmo + " invincible=" + Invincible +
                      " fuel=" + NoFuelUse + " repair=" + FixAircraft + " xray=" + XrayAI);
        }

        /// <summary>请求保存（防抖 0.5 秒，避免每个 UI 交互都写盘）。</summary>
        internal static void Save()
        {
            _savePending = true;
            if (_saveAfter <= 0f) _saveAfter = Time.realtimeSinceStartup + 0.5f;
        }

        internal static void FlushIfDue()
        {
            if (!_savePending) return;
            if (Time.realtimeSinceStartup < _saveAfter) return;
            _savePending = false;
            _saveAfter = 0f;
            WriteNow();
        }

        internal static void WriteNow()
        {
            try
            {
                var d = new Data
                {
                    InfiniteAmmo = InfiniteAmmo, Invincible = Invincible, NoFuelUse = NoFuelUse,
                    FixAircraft = FixAircraft, FreeFlight = FreeFlight, FreeCamera = FreeCamera,
                    XrayAI = XrayAI, InstantMissileLock = InstantMissileLock, BulletHoming = BulletHoming,
                    DamageOverride = DamageOverride, RapidFire = RapidFire, PlayerAi = PlayerAi,
                    DamageMultiplier = DamageMultiplier, ExplosionMultiplier = ExplosionMultiplier,
                    HomingStrength = HomingStrength, HomingConeDegrees = HomingConeDegrees,
                    SpeedBoostKnots = SpeedBoostKnots, AltitudeBoostFeet = AltitudeBoostFeet,
                    Language = Language, MenuKey = MenuKey.ToString(), FullRebuildOnRepair = FullRebuildOnRepair
                };
                File.WriteAllText(ConfigPath, JsonUtility.ToJson(d, true));
            }
            catch (Exception ex) { Log.Write("settings save failed: " + ex.Message); }
        }
    }

    internal static class Lazy
    {
        private static readonly System.Collections.Generic.Dictionary<string, Type> _types =
            new System.Collections.Generic.Dictionary<string, Type>();

        internal static Type T(string fullName)
        {
            Type t;
            if (_types.TryGetValue(fullName, out t)) return t;
            t = Patcher.FindType(fullName);
            _types[fullName] = t;
            return t;
        }

        internal static void Clear() { _types.Clear(); }
    }
}
