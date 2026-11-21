// 文件名: HotkeyManager.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-21
// 功能描述: 在单个隐藏原生窗口上注册与管理多个全局热键，按热键 ID 分发到对应业务回调
// 作用域: RapidOCR.Win 模块内部
// 依赖关系: user32.dll（RegisterHotKey / UnregisterHotKey）、HotkeyBinding

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RapidOCR.Win.Core
{
    /// <summary>Win32 RegisterHotKey 的修饰键定义。</summary>
    [Flags]
    internal enum Modifiers : uint
    {
        None = 0,
        Alt = 0x0001,
        Control = 0x0002,
        Shift = 0x0004,
        Win = 0x0008
    }

    /// <summary>全局热键 ID 常量，保持固定值便于排查冲突。</summary>
    internal static class HotkeyIds
    {
        public const int Ocr = 4101;
        public const int ScreenshotTranslate = 4102;
        public const int SelectionTranslate = 4103;
        public const int AiExplain = 4104;
    }

    /// <summary>
    /// 多热键管理器。必须在带消息循环的 UI 线程创建，WM_HOTKEY 才能正常派发。
    /// </summary>
    internal sealed class HotkeyManager : NativeWindow, IDisposable
    {
        private const int WmHotkey = 0x0312;
        private readonly Dictionary<int, Action> _handlers = new();
        private bool _disposed;

        public HotkeyManager()
        {
            CreateHandle(new CreateParams());
        }

        /// <summary>
        /// 注册或替换一个热键。返回 false 表示组合键被系统或其他程序占用。
        /// </summary>
        public bool TryRegister(int id, HotkeyBinding binding, Action handler)
        {
            if (_disposed) return false;
            Unregister(id);
            var success = RegisterHotKey(Handle, id, (uint)binding.ToModifiers(), (uint)binding.ToKey());
            if (success) _handlers[id] = handler;
            return success;
        }

        public void Unregister(int id)
        {
            if (!_handlers.ContainsKey(id)) return;
            try { UnregisterHotKey(Handle, id); } catch { }
            _handlers.Remove(id);
        }

        public void UnregisterAll()
        {
            foreach (var id in new List<int>(_handlers.Keys)) Unregister(id);
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == WmHotkey)
            {
                var id = message.WParam.ToInt32();
                if (_handlers.TryGetValue(id, out var handler))
                {
                    // 回调内的异常不能穿透到消息循环，否则会导致托盘程序异常退出
                    try { handler(); }
                    catch { }
                }
            }
            base.WndProc(ref message);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            UnregisterAll();
            try { DestroyHandle(); } catch { }
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    }
}
