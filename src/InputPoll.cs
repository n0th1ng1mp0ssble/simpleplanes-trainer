using System;
using UnityEngine;

namespace SpTrainer
{
    /// <summary>
    /// 菜单与自由飞行共用的按键读取。RawKeys 的 DownW 等属性直接用虚拟键码查询，
    /// 与 Unity 的 KeyCode.W 数值一致（87）。
    /// </summary>
    internal static class InputPoll
    {
        internal static bool W { get { return RawKeys.DownW; } }
        internal static bool A { get { return RawKeys.DownA; } }
        internal static bool S { get { return RawKeys.DownS; } }
        internal static bool D { get { return RawKeys.DownD; } }
        internal static bool Q { get { return RawKeys.DownQ; } }
        internal static bool E { get { return RawKeys.DownE; } }
        internal static bool Shift { get { return RawKeys.Shift; } }

        internal static Vector3 Direction()
        {
            var v = Vector3.zero;
            if (W) v.z += 1f;
            if (S) v.z -= 1f;
            if (D) v.x += 1f;
            if (A) v.x -= 1f;
            if (E) v.y += 1f;
            if (Q) v.y -= 1f;
            return v;
        }

        internal static string Describe()
        {
            return RawKeys.Probe();
        }
    }
}
