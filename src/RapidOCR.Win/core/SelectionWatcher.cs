// 文件名: SelectionWatcher.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-21
// 功能描述: 基于 WH_MOUSE_LL 的全局鼠标拖选记录器。常驻监听左键拖选，仅记录最近的选区矩形，
//           不主动触发任何操作；用户按下划词翻译快捷键时再读取该矩形
// 作用域: RapidOCR.Win 模块内部
// 依赖关系: user32.dll（SetWindowsHookEx / WindowFromPoint / UnhookWindowsHookEx）

using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;

namespace RapidOCR.Win.Core
{
    internal sealed class SelectionWatcher : IDisposable
    {
        private const int WhMouseLowLevel = 14;
        private const int WmLeftButtonDown = 0x0201;
        private const int WmLeftButtonUp = 0x0202;
        private const int WmMouseMove = 0x0200;
        private const int MinimumDragPixels = 8;

        private readonly LowLevelMouseProc _hookProcedure;
        private IntPtr _hookHandle = IntPtr.Zero;
        private bool _isDragging;
        private bool _ignoreCurrentDrag;
        private int _startX;
        private int _startY;

        private Rectangle _lastSelection = Rectangle.Empty;
        private DateTime _lastSelectionAtUtc = DateTime.MinValue;

        public SelectionWatcher()
        {
            // 保存委托引用，防止被垃圾回收导致回调崩溃
            _hookProcedure = HookCallback;
        }

        public bool IsActive => _hookHandle != IntPtr.Zero;

        /// <summary>安装全局鼠标钩子。必须在带消息循环的 UI 线程调用。</summary>
        public void Start()
        {
            if (IsActive) return;

            _hookHandle = SetWindowsHookEx(WhMouseLowLevel, _hookProcedure, GetModuleHandle(null), 0);
            if (_hookHandle == IntPtr.Zero)
                throw new Win32Exception(Marshal.GetLastWin32Error(), "安装全局鼠标钩子失败");
        }

        public void Stop()
        {
            if (!IsActive) return;
            UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
            _isDragging = false;
            _ignoreCurrentDrag = false;
        }

        /// <summary>
        /// 读取最近一次有效拖选。超过 maxAge 视为过期，避免误翻译很久之前的选区。
        /// </summary>
        public bool TryGetRecentSelection(TimeSpan maxAge, out Rectangle region)
        {
            region = _lastSelection;
            if (_lastSelection.Width < MinimumDragPixels || _lastSelection.Height < MinimumDragPixels)
                return false;
            if (_lastSelectionAtUtc == DateTime.MinValue)
                return false;
            return DateTime.UtcNow - _lastSelectionAtUtc <= maxAge;
        }

        private IntPtr HookCallback(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0)
            {
                try
                {
                    var message = wParam.ToInt32();
                    var data = Marshal.PtrToStructure<MouseHookStruct>(lParam);

                    switch (message)
                    {
                        case WmLeftButtonDown:
                            // 按鼠标落点判断是否属于本程序窗口，避免拖动工具栏/设置窗时污染选区
                            _ignoreCurrentDrag = IsOwnProcessWindow(data.Point.X, data.Point.Y);
                            if (!_ignoreCurrentDrag)
                            {
                                _isDragging = true;
                                _startX = data.Point.X;
                                _startY = data.Point.Y;
                            }
                            break;

                        case WmLeftButtonUp when _isDragging:
                            _isDragging = false;
                            if (_ignoreCurrentDrag)
                            {
                                _ignoreCurrentDrag = false;
                                break;
                            }
                            RecordSelectionIfValid(data.Point.X, data.Point.Y);
                            break;
                    }
                }
                catch
                {
                    // 钩子回调异常不能影响系统输入
                }
            }

            return CallNextHookEx(_hookHandle, code, wParam, lParam);
        }

        private void RecordSelectionIfValid(int endX, int endY)
        {
            var left = Math.Min(_startX, endX);
            var top = Math.Min(_startY, endY);
            var width = Math.Abs(endX - _startX);
            var height = Math.Abs(endY - _startY);
            if (width < MinimumDragPixels || height < MinimumDragPixels) return;

            _lastSelection = new Rectangle(left, top, width, height);
            _lastSelectionAtUtc = DateTime.UtcNow;
        }

        /// <summary>鼠标落点是否位于本程序窗口，包括浮窗工具栏、设置窗和翻译浮窗。</summary>
        private static bool IsOwnProcessWindow(int x, int y)
        {
            try
            {
                var window = WindowFromPoint(new MousePoint { X = x, Y = y });
                if (window == IntPtr.Zero) return false;
                GetWindowThreadProcessId(window, out var processId);
                return processId == (uint)Environment.ProcessId;
            }
            catch
            {
                return false;
            }
        }

        public void Dispose()
        {
            Stop();
        }

        private delegate IntPtr LowLevelMouseProc(int code, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct MousePoint
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MouseHookStruct
        {
            public MousePoint Point;
            public uint MouseData;
            public uint Flags;
            public uint Time;
            public UIntPtr ExtraInfo;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc callback, IntPtr moduleHandle, uint threadId);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnhookWindowsHookEx(IntPtr hookHandle);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hookHandle, int code, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandle(string? moduleName);

        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(MousePoint point);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr windowHandle, out uint processId);
    }
}
