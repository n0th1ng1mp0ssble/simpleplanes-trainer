using System;
using UnityEngine;

namespace SpTrainer
{
    /// <summary>
    /// 屏幕左上角常驻的小按钮，永远可见、可直接点击打开菜单。
    /// 即使快捷键被游戏输入系统拦掉，也能靠鼠标打开菜单。
    /// </summary>
    internal static class MenuButton
    {
        private static readonly Rect ButtonRect = new Rect(8f, 8f, 96f, 60f);
        private static GUIStyle _style;

        internal static void OnGUI()
        {
            if (MenuGui.IsOpen) return;
            try
            {
                if (_style == null)
                {
                    _style = new GUIStyle(GUI.skin.button);
                    _style.fontSize = 13;
                    _style.alignment = TextAnchor.MiddleCenter;
                    _style.wordWrap = true;
                    if (MenuGui.Font != null) _style.font = MenuGui.Font;
                }
                GUI.Box(ButtonRect, "", GUI.skin.box);
                GUI.Label(ButtonRect, Loc.T("menubutton"), _style);
            }
            catch { }
        }

        internal static bool Hit(Vector2 point)
        {
            return ButtonRect.Contains(point);
        }
    }
}
