using System;
using UnityEngine;

namespace SpTrainer
{
    /// <summary>
    /// 备用开关：Unity 自带输入（Input.GetKey）在 BepInEx 插件里总是能读到，
    /// 作为被游戏输入系统拦掉的快捷键的兜底。默认 F1（F10 常被游戏占用/拦截）。
    /// </summary>
    internal static class InputWatch
    {
        private static bool _altHeld;

        internal static void Tick()
        {
            // F1：Unity 输入 + 系统输入 双通道判定
            bool f1 = Input.GetKey(KeyCode.F1) || RawKeys.Down(KeyCode.F1);
            if (f1 && !_altHeld)
            {
                _altHeld = true;
                MenuGui.Toggle();
                Log.Write("F1 toggle -> open=" + MenuGui.IsOpen);
            }
            else if (!f1) _altHeld = false;

            // 同时仍监听用户设置的菜单键（如果游戏没拦）
            int raw = RawKeys.Raw((int)TrainerSettings.MenuKey);
            if ((raw & 0x8000) != 0 && !MenuGui.MenuKeyLatched)
            {
                MenuGui.MenuKeyLatched = true;
                MenuGui.Toggle();
                Log.Write("menu key " + TrainerSettings.MenuKey + " -> open=" + MenuGui.IsOpen + " raw=" + raw);
            }
            else if ((raw & 0x8000) == 0) MenuGui.MenuKeyLatched = false;
        }
    }
}
