using System;
using System.Collections.Generic;

namespace SpTrainer
{
    /// <summary>
    /// Localisation layer.
    ///
    /// Every user-visible string goes through <see cref="T"/>, which looks the key up in the table
    /// for the current language. The language is stored in TrainerSettings and switched live from
    /// the 设置 / Settings page; missing keys fall back to the English text and then to the key
    /// itself, so a forgotten entry degrades to readable text instead of blank UI.
    /// </summary>
    internal static class Loc
    {
        internal enum Lang { ZH = 0, EN = 1 }

        private static readonly Dictionary<string, string[]> Table =
            new Dictionary<string, string[]>(StringComparer.Ordinal);

        /// <summary>Index 0 = 中文, index 1 = English.</summary>
        private static void Add(string key, string zh, string en)
        {
            Table[key] = new[] { zh, en };
        }

        internal static Lang Current
        {
            get { return TrainerSettings.Language == 1 ? Lang.EN : Lang.ZH; }
        }

        internal static string T(string key)
        {
            string[] pair;
            if (key != null && Table.TryGetValue(key, out pair))
            {
                string v = pair[(int)Current];
                if (!string.IsNullOrEmpty(v)) return v;
                return pair[1];
            }
            return key;
        }

        internal static string T(string key, params object[] args)
        {
            string fmt = T(key);
            try { return string.Format(fmt, args); }
            catch { return fmt; }
        }

        internal static void Toggle()
        {
            TrainerSettings.Language = TrainerSettings.Language == 1 ? 0 : 1;
            TrainerSettings.Save();
            MenuGui.ShowToast(T("set.lang_switched"));
        }

        internal static string LanguageName
        {
            get { return Current == Lang.EN ? "English" : "中文"; }
        }

        // ------------------------------------------------------------------ table
        static Loc()
        {
            // ---------- tabs
            Add("tab.common", "常用", "General");
            Add("tab.weapons", "武器", "Weapons");
            Add("tab.vision", "视野", "Vision");
            Add("tab.numbers", "数值", "Values");
            Add("tab.fun", "趣味", "Fun");
            Add("tab.chaos", "整活", "Sandbox");
            Add("tab.settings", "设置", "Settings");

            // ---------- common page
            Add("common.title", "常用", "General");
            Add("common.ammo", "无限弹药", "Infinite ammo");
            Add("common.invincible", "飞机无敌（含爆炸）", "God mode (incl. explosions)");
            Add("common.flares", "无限热诱弹", "Infinite flares");
            Add("common.fuel", "燃油 0 消耗", "Zero fuel use");
            Add("common.flight", "飞行", "Flight");
            Add("common.freeflight", "自由飞行（WASD/QE）", "Free flight (WASD/QE)");
            Add("common.playerai", "玩家 AI 自动驾驶", "Player autopilot");
            Add("common.spawnai", "生成 3 架 AI 对手", "Spawn 3 AI opponents");
            Add("common.seths", "设定速度 / 高度", "Set speed / altitude");
            Add("common.speed", "速度", "Speed");
            Add("common.altitude", "高度", "Altitude");
            Add("common.knots", "节", "kt");
            Add("common.speedup", "速度 +{0} 节", "Speed +{0} kt");
            Add("common.speeddown", "速度 -{0} 节", "Speed -{0} kt");
            Add("common.altup", "高度 +{0} ft", "Altitude +{0} ft");
            Add("common.altdown", "高度 -{0} ft", "Altitude -{0} ft");
            Add("common.ships", "舰船（USS Beast / 驱逐舰）", "Ships (USS Beast / destroyers)");
            Add("common.takeships", "接管舰船操控", "Take over ship control");
            Add("common.shiphint", "W/S 改速  A/D 转向  也可用下方输入框", "W/S change speed  A/D turn  (or use the fields below)");
            Add("common.heading", "航向", "Heading");
            Add("common.shipspeed", "舰速", "Ship speed");
            Add("common.deg", "度", "deg");
            Add("common.shipstop", "舰船停船", "Stop ships");
            Add("common.shipnorth", "航向归零", "Heading 000");
            Add("common.carrier", "航母（USS Beast）", "Carrier (USS Beast)");
            Add("common.carrierinv", "航母无敌（防沉没）", "Carrier invincible (no sinking)");
            Add("common.scale", "缩放", "Scale");
            Add("common.carrierreset", "航母复位", "Reset carrier");

            // ---------- weapons page
            Add("wpn.title", "武器", "Weapons");
            Add("wpn.damage", "伤害 / 爆炸范围倍率", "Damage / blast multiplier");
            Add("wpn.gundamage", "机枪机炮伤害", "Gun / cannon damage");
            Add("wpn.boom", "炸弹导弹威力", "Bomb / missile power");
            Add("wpn.rate", "射速", "Fire rate");
            Add("wpn.ratemaster", "极速射速总开关", "Fire-rate master switch");
            Add("wpn.rateslider", "射速滑条", "Fire-rate slider");
            Add("wpn.guide", "制导", "Guidance");
            Add("wpn.lock", "导弹无需锁定时间", "Instant missile lock");
            Add("wpn.homing", "子弹追踪", "Bullet homing");
            Add("wpn.cluster", "集束炸弹（50 枚 Boom 50）", "Cluster bomb (50 x Boom 50)");
            Add("wpn.notargets", "没有可打击目标（AI 机 / 航母 / 舰船）", "No targets (aircraft / carrier / ship)");
            Add("wpn.targets", "{0} 个目标  第 {1}/{2} 页", "{0} targets  page {1}/{2}");
            Add("wpn.nextpage", "下一页 >>", "next page >>");
            Add("wpn.drop", "投放 50 枚", "DROP 50 bombs");
            Add("wpn.refresh", "刷新", "Refresh");
            Add("wpn.missile", "外挂导弹", "Standalone missile");
            Add("wpn.missilecount", "目标数：{0}", "targets: {0}");
            Add("wpn.firemissile", "发射导弹", "Fire missile");
            Add("wpn.spawnai", "生成 3 架 AI", "Spawn 3 AI");

            // ---------- vision page
            Add("vis.title", "视野", "Vision");
            Add("vis.freecam", "自由视角", "Free camera");
            Add("vis.freecamhint", "中键拖动旋转  WASD 平移  Q/E 升降  滚轮缩放", "Middle-drag to look  WASD to pan  Q/E to rise  wheel to zoom");
            Add("vis.recenter", "视角复位", "Reset camera");
            Add("vis.xray", "透视所有 AI 机", "X-ray all AI aircraft");
            Add("vis.invisible", "隐身（AI 无法锁定）", "Invisible (AI cannot lock)");
            Add("vis.noai", "场景内没有 AI 飞机", "No AI aircraft in this level");

            // ---------- numbers page
            Add("num.step", "步进大小（速度/高度按钮一次变化多少）", "Step size (applied per speed/altitude click)");
            Add("num.stepnow", "当前：速度 {0} 节 / 高度 {1} ft", "Now: {0} kt / {1} ft");
            Add("num.gravity", "全局重力", "Global gravity");
            Add("num.gravitynow", "当前倍率：{0} g", "Current: {0} g");
            Add("num.g0", "0g 失重", "0g");
            Add("num.g05", "0.5g", "0.5g");
            Add("num.g1", "1g 正常", "1g normal");
            Add("num.g2", "2g", "2g");
            Add("num.mass", "玩家飞机质量", "Aircraft mass");
            Add("num.massnow", "当前倍率：{0}x", "Current: {0}x");
            Add("num.masslight", "0.5x 轻", "0.5x light");
            Add("num.massorig", "1x 原始", "1x default");
            Add("num.massheavy", "5x 重", "5x heavy");
            Add("num.massslider", "质量滑条", "Mass slider");

            // ---------- fun page
            Add("fun.time", "时间", "Time");
            Add("fun.slow025", "慢动作 0.25x", "Slow motion 0.25x");
            Add("fun.slow05", "0.5x", "0.5x");
            Add("fun.normal", "正常 1x", "Normal 1x");
            Add("fun.fast", "快进 2x", "Fast 2x");
            Add("fun.effects", "烟花与特效（不需要目标）", "Fireworks & effects (no target needed)");
            Add("fun.fireworks", "烟花绽放", "Fireworks");
            Add("fun.show", "烟花表演连放", "Fireworks show");
            Add("fun.confetti", "彩带雨", "Confetti");
            Add("fun.rainbow", "彩虹尾迹", "Rainbow trail");
            Add("fun.balloons", "气球升空", "Balloons");
            Add("fun.toys", "物理玩具", "Physics toys");
            Add("fun.gravity", "重力切换（正常/反转/零）", "Gravity cycle (normal / flip / zero)");
            Add("fun.scatter", "机身四散", "Scatter airframe");
            Add("fun.targets", "打靶娱乐（需要目标）", "Target practice (needs targets)");
            Add("fun.barrage", "全弹齐射（每目标5发）", "Full barrage (5 per target)");
            Add("fun.teleport", "传送到目标后方", "Teleport behind target");
            Add("fun.fireworksat", "在目标处放烟花", "Fireworks at target");
            Add("fun.note1", "烟花、彩带、气球都不需要目标，随时可用", "Fireworks, confetti and balloons need no target");
            Add("fun.note2", "慢动作只改时间流速，重开关卡自动恢复", "Slow motion only changes time scale; resets on level reload");
            Add("fun.targetcount", "当前目标 {0} 个", "{0} targets");

            // ---------- chaos page
            Add("chaos.build", "建造（点一下就在机头前方生成）", "Build (spawns ahead of your aircraft)");
            Add("chaos.city", "造一座城市", "Build a city");
            Add("chaos.pyramid", "造金字塔", "Build a pyramid");
            Add("chaos.wall", "造砖墙（撞穿）", "Build a brick wall");
            Add("chaos.bouncer", "放弹簧台", "Bouncer pad");
            Add("chaos.rain", "方块雨", "Block rain");
            Add("chaos.clear", "清理建筑", "Clear builds");
            Add("chaos.plane", "飞机整活", "Aircraft toys");
            Add("chaos.size", "尺寸 {0}x", "Size {0}x");
            Add("chaos.tiny", "0.3x 迷你", "0.3x tiny");
            Add("chaos.giant", "4x 巨无霸", "4x giant");
            Add("chaos.launch", "火箭弹射 +80m/s", "Rocket launch +80m/s");
            Add("chaos.spin", "疯狂旋转（开/关）", "Spin (on/off)");
            Add("chaos.freeze", "空中悬停（开/关）", "Hover (on/off)");
            Add("chaos.flip", "世界翻转", "Flip the world");
            Add("chaos.note1", "建筑是真实物理体，可以撞碎、可以被爆炸推倒", "Buildings are real physics bodies: smash them or blow them up");
            Add("chaos.note2", "造得太多会掉帧，点「清理建筑」可一次清空", "Too many bodies will drop frames; use Clear builds");

            // ---------- settings page
            Add("set.key", "菜单键", "Menu key");
            Add("set.keynow", "当前：{0}", "Current: {0}");
            Add("set.status", "状态", "Status");
            Add("set.patches", "补丁：{0} 成功 / {1} 失败", "Patches: {0} applied / {1} failed");
            Add("set.log", "日志：LocalLow/Jundroo/SimplePlanes/Trainer.log", "Log: LocalLow/Jundroo/SimplePlanes/Trainer.log");
            Add("set.lang", "语言 / Language", "Language / 语言");
            Add("set.langswitch", "切换到 {0}", "Switch to {0}");
            Add("set.lang_switched", "已切换语言 / Language switched", "Language switched / 已切换语言");

            Add("title", "SimplePlanes 修改器", "SimplePlanes Trainer");
            Add("title.drag", "拖动标题栏移动面板", "drag the title bar to move");
            Add("num.step1", "10节/100ft", "10kt/100ft");
            Add("num.step2", "50节/500ft", "50kt/500ft");
            Add("num.step3", "100节/1000ft", "100kt/1000ft");
            Add("num.step4", "200节/2000ft", "200kt/2000ft");
            Add("fun.note0", "说明", "Notes");
            Add("chaos.note0", "提示", "Notes");

            Add("menubutton", "修改器\nF1", "Trainer\nF1");
            Add("ship.status", "舰船 {0}（驱逐舰 {1} / 舰体 {2}）", "Ships {0} (destroyers {1} / hulls {2})");
            Add("carrier.status", "航母 {0} 艘   缩放 {1}x   离水 +{2} 米{3}", "Carriers {0}   scale {1}x   alt +{2} m{3}");
            Add("carrier.status.inv", "   无敌 ON", "   invincible ON");
            Add("diag.nolevel", "未在关卡中    AI: {0}", "Not in level    AI: {0}");
            Add("diag.status", "高度 {0} ft    空速 {1} kt    AI {2} 架", "ALT {0} ft    TAS {1} kt    AI {2}");
            Add("toast.spawn_ai", "已生成 {0} 架 AI 飞机", "Spawned {0} AI aircraft");
            Add("toast.no_spawn_api", "找不到 SpawnSandboxAi", "SpawnSandboxAi not found");
            Add("toast.aircraft_speed_concat", "空速 {0} 节 → {1} 节", "Airspeed {0} kt -> {1} kt");
            Add("toast.rebuilt", "已完整重建飞机", "Aircraft rebuilt");
            Add("toast.repaired", "已修复 {0} 个零件", "Repaired {0} parts");

            // ---------- footer
            Add("foot.allon", "全部开启", "All on");
            Add("foot.alloff", "全部关闭", "All off");
            Add("foot.save", "保存设置", "Save");

            // ---------- toasts
            Add("toast.notinlevel", "当前不在飞行关卡", "Not in a flight level");
            Add("toast.noplayer", "当前不在飞行关卡", "Not in a flight level");
            Add("toast.notarget", "附近没有目标", "No targets nearby");
            Add("toast.nocamera", "没有相机", "No camera");
            Add("toast.allon", "全部开启", "All on");
            Add("toast.alloff", "全部关闭", "All off");
            Add("toast.saved", "设置已保存", "Settings saved");
            Add("toast.spawned", "已生成目标", "Targets spawned");
            Add("toast.refreshed", "目标已刷新", "Targets refreshed");
            Add("toast.typehint", "输入数字后按回车", "Type a number, press Enter");
            Add("toast.typehint_speed", "输入速度后按回车或 OK", "Type speed, Enter to apply");
            Add("toast.typehint_alt", "输入高度后按回车或 OK", "Type altitude, Enter to apply");
            Add("toast.typehint_heading", "输入航向 0-359 后按回车", "Type heading 0-359, Enter to apply");
            Add("toast.typehint_shipspeed", "输入舰速（节）后按回车", "Type ship speed (kt), Enter to apply");
            Add("toast.aircraft_speed", "飞机速度 {0} 节", "Airspeed {0} kt");
            Add("toast.altitude", "高度 {0} ft", "Altitude {0} ft");
            Add("toast.air_speed_set", "空速 {0} 节", "Airspeed {0} kt");
            Add("toast.speed_boost", "空速 +{0} 节 → {1} 节", "Airspeed +{0} kt -> {1} kt");
            Add("toast.alt_boost", "高度 +{0} ft → {1} ft", "Altitude +{0} ft -> {1} ft");
            Add("toast.gravity", "重力 {0}g", "Gravity {0}g");
            Add("toast.mass", "质量 {0}x", "Mass {0}x");
            Add("toast.time", "时间流速 {0}x", "Time scale {0}x");
            Add("toast.freeflight_on", "自由飞行 开", "Free flight ON");
            Add("toast.freeflight_off", "自由飞行 关", "Free flight OFF");
            Add("toast.ammo_on", "无限弹药 开", "Infinite ammo ON");
            Add("toast.ammo_off", "无限弹药 关", "Infinite ammo OFF");
            Add("toast.inv_on", "飞机无敌 开", "God mode ON");
            Add("toast.inv_off", "飞机无敌 关", "God mode OFF");
            Add("toast.fuel_on", "燃油0消耗 开", "Zero fuel ON");
            Add("toast.fuel_off", "燃油0消耗 关", "Zero fuel OFF");
            Add("toast.flares_on", "无限热诱弹 开", "Infinite flares ON");
            Add("toast.flares_off", "无限热诱弹 关", "Infinite flares OFF");
            Add("toast.ai_on", "AI 代飞 开", "Autopilot ON");
            Add("toast.ai_off", "AI 代飞 关", "Autopilot OFF");
            Add("toast.cam_on", "自由视角 开", "Free camera ON");
            Add("toast.cam_off", "自由视角 关", "Free camera OFF");
            Add("toast.xray_on", "透视AI 开", "X-ray ON");
            Add("toast.xray_off", "透视AI 关", "X-ray OFF");
            Add("toast.invis_on", "隐身 开", "Invisible ON");
            Add("toast.invis_off", "隐身 关", "Invisible OFF");
            Add("toast.dmg_on", "伤害倍率 开", "Damage multiplier ON");
            Add("toast.dmg_off", "伤害倍率 关", "Damage multiplier OFF");
            Add("toast.lock_on", "瞬间锁定 开", "Instant lock ON");
            Add("toast.lock_off", "瞬间锁定 关", "Instant lock OFF");
            Add("toast.homing_on", "子弹追踪 开", "Bullet homing ON");
            Add("toast.homing_off", "子弹追踪 关", "Bullet homing OFF");
            Add("toast.rapid_on", "极速射速 开", "Fast fire ON");
            Add("toast.rapid_off", "极速射速 关", "Fast fire OFF");
            Add("toast.ships_on", "已接管舰船", "Ship control taken");
            Add("toast.ships_off", "取消接管舰船", "Ship control released");
            Add("toast.shipstop", "舰船已停止", "Ships stopped");
            Add("toast.shipheading", "航向 {0} 度", "Heading {0} deg");
            Add("toast.shipspeed", "舰速 {0} 节", "Ship speed {0} kt");
            Add("toast.shipstep", "舰船步进 {0}", "Ship step {0}");
            Add("toast.carrierinv_on", "航母无敌 ON", "Carrier invincible ON");
            Add("toast.carrierinv_off", "航母无敌 OFF", "Carrier invincible OFF");
            Add("toast.carrierscale", "航母缩放 {0}x（{1} 艘）", "Carrier scale {0}x ({1} ships)");
            Add("toast.carrierheight", "航母高度 {0} 米", "Carrier altitude {0} m");
            Add("toast.carrierreset", "航母已复位", "Carrier reset");
            Add("toast.cluster", "集束炸弹：{0} 枚 Boom 50 → {1}", "Cluster: {0} Boom 50 -> {1}");
            Add("toast.clusterfallback", "未找到 Boom 50，改用程序化集束爆炸", "No Boom 50 found, using scripted blasts");
            Add("toast.missile", "导弹已发射 → {0}", "Missile launched -> {0}");
            Add("toast.barrage", "齐射 {0} 枚导弹", "Barrage: {0} missiles");
            Add("toast.teleport", "已传送到目标后方", "Teleported behind target");
            Add("toast.fireworks", "烟花绽放！", "Fireworks!");
            Add("toast.show", "烟花表演开始！", "Fireworks show started!");
            Add("toast.confetti", "彩带雨！", "Confetti!");
            Add("toast.rainbow", "彩虹尾迹", "Rainbow trail");
            Add("toast.balloons", "气球升空！", "Balloons!");
            Add("toast.scatter", "机身四散（{0} 块）", "Airframe scattered ({0} bodies)");
            Add("toast.grav_flip", "重力反转（东西往上掉）", "Gravity flipped (things fall up)");
            Add("toast.grav_zero", "零重力", "Zero gravity");
            Add("toast.grav_normal", "重力恢复正常", "Gravity normal");
            Add("toast.city", "城市建好了：{0} 栋楼", "City built: {0} buildings");
            Add("toast.pyramid", "金字塔建成：{0} 块", "Pyramid built: {0} blocks");
            Add("toast.wall", "砖墙建成：{0} 块（撞穿它！）", "Wall built: {0} blocks (smash it!)");
            Add("toast.bouncer", "弹簧台已放置（撞上去会飞）", "Bouncer placed (hit it to fly)");
            Add("toast.rain", "方块雨！", "Block rain!");
            Add("toast.cleared", "已清理 {0} 个建筑对象", "Cleared {0} objects");
            Add("toast.plane_size", "飞机尺寸 {0}x（{1} 个刚体）", "Aircraft size {0}x ({1} bodies)");
            Add("toast.launch", "弹射！+{0} m/s", "Launch! +{0} m/s");
            Add("toast.spin_on", "机身疯狂旋转 开", "Spin ON");
            Add("toast.spin_off", "机身疯狂旋转 关", "Spin OFF");
            Add("toast.hover_on", "飞机悬停（冻结）", "Hover ON (frozen)");
            Add("toast.hover_off", "飞机解冻", "Hover OFF");
            Add("toast.world_flip", "世界翻转！", "World flipped!");
            Add("toast.spawn_ai_fail", "生成 AI 失败", "Failed to spawn AI");
            Add("toast.no_ai_manager", "AI 管理器未加载，请先进入关卡", "AI manager not loaded; enter a level first");
        }
    }
}
