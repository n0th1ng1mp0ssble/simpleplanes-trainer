using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEngine;

namespace SpTrainer
{
    /// <summary>
    /// 关键按键读取。RawKeys 里的 vk 必须与 Unity KeyCode 数值一致——Unity 的字母键
    /// KeyCode 使用大写 ASCII（W=87），GetAsyncKeyState 也接受大写 VK，这里显式定义避免混淆。
    /// </summary>
    internal static class RawKeys
    {
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        private const int VK_SHIFT = 0x10, VK_CONTROL = 0x11;
        private const int VK_MBUTTON = 0x04;
        private const int VK_LBUTTON = 0x01;
        private const int VK_MENU = 0x12;

        // 显式虚拟键码，避免依赖 Unity KeyCode 的数值
        private const int VK_A = 0x41, VK_D = 0x44, VK_E = 0x45, VK_Q = 0x51, VK_S = 0x53, VK_W = 0x57;
        private const int VK_SPACE = 0x20, VK_CTRL = 0x11, VK_SHIFT_L = 0xA0, VK_SHIFT_R = 0xA1;

        internal static int Raw(int vk)
        {
            try { return GetAsyncKeyState(vk); }
            catch { return 0; }
        }

        internal static bool Down(int vk)
        {
            return (Raw(vk) & 0x8000) != 0;
        }

        internal static bool Down(KeyCode key)
        {
            return Down((int)key);
        }

        /// <summary>同帧轮询用：down 为按住，pressed 为这一帧刚按下。</summary>
        internal static bool DownW { get { return Down(VK_W) || Input.GetKey(KeyCode.W); } }
        internal static bool DownA { get { return Down(VK_A) || Input.GetKey(KeyCode.A); } }
        internal static bool DownS { get { return Down(VK_S) || Input.GetKey(KeyCode.S); } }
        internal static bool DownD { get { return Down(VK_D) || Input.GetKey(KeyCode.D); } }
        internal static bool DownQ { get { return Down(VK_Q) || Input.GetKey(KeyCode.Q); } }
        internal static bool DownE { get { return Down(VK_E) || Input.GetKey(KeyCode.E); } }
        internal static bool DownSpace { get { return Down(VK_SPACE) || Input.GetKey(KeyCode.Space); } }

        internal static bool Shift
        {
            get
            {
                return Down(VK_SHIFT) || Down(VK_SHIFT_L) || Down(VK_SHIFT_R) ||
                       Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            }
        }

        internal static bool Alt { get { return Down(VK_MENU) || Down(0xA4) || Down(0xA5); } }

        internal static bool Control
        {
            get { return Down(VK_CTRL) || Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl); }
        }

        private static bool _leftState;

        /// <summary>Edge-detected left mouse press from the Win32 key state.</summary>
        private static readonly System.Collections.Generic.Dictionary<int, bool> PrevState =
            new System.Collections.Generic.Dictionary<int, bool>();

        /// <summary>Edge-detected press for an arbitrary virtual key.</summary>
        internal static bool PressedOnce(int vk)
        {
            bool now = Down(vk);
            bool was;
            PrevState.TryGetValue(vk, out was);
            PrevState[vk] = now;
            return now && !was;
        }

        internal static bool LeftMouseHeld()
        {
            return Down(VK_LBUTTON) || Input.GetMouseButton(0);
        }

        internal static bool LeftMousePressed()
        {
            bool now = Down(VK_LBUTTON);
            bool pressed = now && !_leftState;
            _leftState = now;
            return pressed;
        }

        internal static bool MiddleMouse
        {
            get { return Down(VK_MBUTTON) || Input.GetMouseButton(2); }
        }

        /// <summary>WASD/QE 的位移方向（已归一化前先取原始分量，由调用方归一化）。</summary>
        internal static Vector3 MoveInput()
        {
            var v = Vector3.zero;
            if (DownW) v.z += 1f;
            if (DownS) v.z -= 1f;
            if (DownD) v.x += 1f;
            if (DownA) v.x -= 1f;
            if (DownE) v.y += 1f;
            if (DownQ) v.y -= 1f;
            return v;
        }

        internal static string Probe()
        {
            return "W=" + Raw(VK_W) + " A=" + Raw(VK_A) + " S=" + Raw(VK_S) + " D=" + Raw(VK_D) +
                   " Q=" + Raw(VK_Q) + " E=" + Raw(VK_E) + " inpW=" + Input.GetKey(KeyCode.W);
        }

        [DllImport("user32.dll")]
        internal static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        internal static extern int GetWindowThreadProcessId(IntPtr hWnd, out int processId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowTextW(IntPtr hWnd, System.Text.StringBuilder text, int count);

        internal static string ForegroundTitle()
        {
            try
            {
                IntPtr h = GetForegroundWindow();
                int pid;
                GetWindowThreadProcessId(h, out pid);
                var sb = new System.Text.StringBuilder(128);
                GetWindowTextW(h, sb, 128);
                return pid + ":" + sb;
            }
            catch { return "n/a"; }
        }
    }
}
