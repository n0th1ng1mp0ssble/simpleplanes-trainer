using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEngine;

namespace SpTrainer
{
    /// <summary>
    /// Reliable keyboard capture for the menu's numeric input boxes.
    ///
    /// The previous version relied on a shared edge-detection dictionary that was only polled while
    /// a field had focus, so the first poll after focusing swallowed the first keystroke and keys
    /// pressed while unfocused left stale state behind. This version keeps its own previous-state
    /// table, polls every frame, and translates both the top-row digits and the numpad.
    /// </summary>
    internal static class KeyTyping
    {
        private static readonly Dictionary<int, bool> Prev = new Dictionary<int, bool>();
        private static readonly int[] DigitVks =
        {
            0x30, 0x31, 0x32, 0x33, 0x34, 0x35, 0x36, 0x37, 0x38, 0x39,   // 0-9 top row
            0x60, 0x61, 0x62, 0x63, 0x64, 0x65, 0x66, 0x67, 0x68, 0x69    // 0-9 numpad
        };

        private static readonly char[] DigitChars =
        {
            '0', '1', '2', '3', '4', '5', '6', '7', '8', '9',
            '0', '1', '2', '3', '4', '5', '6', '7', '8', '9'
        };

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vk);

        private static bool Down(int vk) { return (GetAsyncKeyState(vk) & 0x8000) != 0; }

        private static bool Edge(int vk)
        {
            bool now = Down(vk);
            bool was;
            Prev.TryGetValue(vk, out was);
            Prev[vk] = now;
            return now && !was;
        }

        /// <summary>Only used when NO field is focused, to keep stale edge state from piling up.</summary>
        internal static void PollIdle()
        {
            for (int i = 0; i < DigitVks.Length; i++) Edge(DigitVks[i]);
            Edge(0xBE); Edge(0x6E); Edge(0x6D); Edge(0xBD); Edge(0xBB); Edge(0x08); Edge(0x0D);
        }

        /// <summary>Returns the character produced this frame for the focused box, or '\0'.</summary>
        internal static char ReadChar()
        {
            for (int i = 0; i < DigitVks.Length; i++)
            {
                if (Edge(DigitVks[i])) return DigitChars[i];
            }
            if (Edge(0xBE)) return '.';   // OEM period
            if (Edge(0x6E)) return '.';   // numpad decimal
            if (Edge(0x6D)) return '-';   // numpad minus
            if (Edge(0xBD)) return '-';   // OEM minus
            if (Edge(0x08)) return '\b';
            if (Edge(0x0D)) return '\n';
            return '\0';
        }

        /// <summary>Edge-detected press for a gameplay key (used by ship control).</summary>
        internal static bool Pressed(int vk)
        {
            return Edge(vk);
        }

        internal static void Flush()
        {
            for (int i = 0; i < DigitVks.Length; i++) Edge(DigitVks[i]);
            Edge(0xBE); Edge(0x6E); Edge(0x6D); Edge(0xBD); Edge(0xBB); Edge(0x08); Edge(0x0D);
        }
    }
}
