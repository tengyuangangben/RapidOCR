// 文件名: HotkeyUtils.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-21
// 功能描述: 全局快捷键冲突检测工具，供设置界面在保存前校验多个组合键是否与系统或其他程序冲突
// 作用域: RapidOCR.Win 模块内部
// 依赖关系: user32.dll（RegisterHotKey / UnregisterHotKey）

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RapidOCR.Win.Core
{
    internal static class HotkeyUtils
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        /// <summary>临时原生窗口，仅用于试注册热键。</summary>
        private sealed class TempWindow : NativeWindow, IDisposable
        {
            public TempWindow() { CreateHandle(new CreateParams()); }
            public void Dispose() { try { DestroyHandle(); } catch { } }
        }

        /// <summary>试注册单个热键并立即释放。</summary>
        public static bool TryRegister(Modifiers modifiers, Keys key)
        {
            try
            {
                using var temp = new TempWindow();
                var id = Guid.NewGuid().GetHashCode();
                var success = RegisterHotKey(temp.Handle, id, (uint)modifiers, (uint)key);
                if (success) UnregisterHotKey(temp.Handle, id);
                return success;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 校验一组快捷键：先检查彼此是否重复，再逐个试注册检测系统级冲突。
        /// error 返回可直接展示给用户的中文原因。
        /// </summary>
        public static bool ValidateAll(IReadOnlyList<(HotkeyBinding Binding, string Name)> items, out string error)
        {
            error = string.Empty;

            for (var i = 0; i < items.Count; i++)
            {
                for (var j = i + 1; j < items.Count; j++)
                {
                    if (items[i].Binding.SameAs(items[j].Binding))
                    {
                        error = $"{items[i].Name} 与 {items[j].Name} 使用了相同的组合键（{items[i].Binding.DisplayText()}），请修改其中一个。";
                        return false;
                    }
                }
            }

            try
            {
                using var temp = new TempWindow();
                var registeredIds = new List<int>();
                try
                {
                    for (var index = 0; index < items.Count; index++)
                    {
                        var id = 9000 + index;
                        var binding = items[index].Binding;
                        if (!RegisterHotKey(temp.Handle, id, (uint)binding.ToModifiers(), (uint)binding.ToKey()))
                        {
                            error = $"{items[index].Name}（{binding.DisplayText()}）与系统或其他程序冲突，请更换。";
                            return false;
                        }
                        registeredIds.Add(id);
                    }
                    return true;
                }
                finally
                {
                    foreach (var id in registeredIds) UnregisterHotKey(temp.Handle, id);
                }
            }
            catch
            {
                error = "快捷键校验失败，请重试。";
                return false;
            }
        }
    }
}
