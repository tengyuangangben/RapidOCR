// 文件名: ClipboardSelectionService.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-21
// 功能描述: 选中文本读取服务。优先向当前前台应用发送 Ctrl+C 获取真实选中文本，
//           支持双击/三击/键盘选区；读取后恢复原剪贴板内容
// 作用域: RapidOCR.Win 模块内部
// 依赖关系: user32.dll（GetForegroundWindow / keybd_event / 剪贴板序列号）、System.Windows.Forms.Clipboard

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RapidOCR.Win.Core
{
    internal static class ClipboardSelectionService
    {
        private const int VkShift = 0x10;
        private const int VkControl = 0x11;
        private const int VkMenu = 0x12;
        private const int VkLWin = 0x5B;
        private const int VkRWin = 0x5C;
        private const int VkC = 0x43;
        private const uint KeyEventKeyUp = 0x0002;

        private static readonly HashSet<string> TerminalProcessNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "windowsterminal", "conhost", "cmd", "powershell", "pwsh",
            "mintty", "putty", "wt", "bash", "wsl"
        };

        /// <summary>
        /// 尝试读取当前前台应用中选中的文本。无法读取时返回 null，由调用方回退到区域 OCR。
        /// 必须在 STA/UI 线程调用。
        /// </summary>
        public static async Task<string?> TryGetSelectedTextAsync()
        {
            var foregroundWindow = GetForegroundWindow();
            if (foregroundWindow == IntPtr.Zero) return null;

            GetWindowThreadProcessId(foregroundWindow, out var processId);
            if (processId == 0 || processId == (uint)Environment.ProcessId) return null;
            if (IsTerminalProcess(processId)) return null;

            // 快捷键触发时修饰键可能仍被按住，先等待释放，避免发出 Ctrl+Shift+C 等组合
            var modifierDeadline = DateTime.UtcNow.AddMilliseconds(900);
            while (DateTime.UtcNow < modifierDeadline && IsAnyModifierDown())
                await Task.Delay(30);
            if (IsAnyModifierDown()) return null;

            IDataObject? clipboardBackup = SnapshotClipboard();
            string? backupText = null;
            try { if (Clipboard.ContainsText()) backupText = Clipboard.GetText(); } catch { }

            var sequenceBefore = GetClipboardSequenceNumber();
            SendCtrlC();

            string? selectedText = null;
            var pollDeadline = DateTime.UtcNow.AddMilliseconds(800);
            while (DateTime.UtcNow < pollDeadline)
            {
                await Task.Delay(50);
                if (GetClipboardSequenceNumber() == sequenceBefore) continue;

                try
                {
                    if (Clipboard.ContainsText())
                    {
                        var text = Clipboard.GetText();
                        if (!string.IsNullOrWhiteSpace(text))
                        {
                            selectedText = text.Trim();
                            break;
                        }
                    }
                }
                catch
                {
                    // 剪贴板被其他程序占用时继续等待
                }
            }

            RestoreClipboard(clipboardBackup, backupText);
            return selectedText;
        }

        /// <summary>
        /// 把剪贴板内容快照到新的 DataObject。不能直接保存 GetDataObject 的返回值，
        /// 因为它可能引用系统剪贴板，Ctrl+C 后会失效。
        /// </summary>
        private static IDataObject? SnapshotClipboard()
        {
            var snapshot = new DataObject();
            var hasData = false;

            try
            {
                if (Clipboard.ContainsText())
                {
                    snapshot.SetText(Clipboard.GetText());
                    hasData = true;
                }
            }
            catch { }

            try
            {
                if (Clipboard.ContainsImage())
                {
                    var image = Clipboard.GetImage();
                    if (image != null)
                    {
                        snapshot.SetImage(image);
                        hasData = true;
                    }
                }
            }
            catch { }

            try
            {
                if (Clipboard.ContainsFileDropList())
                {
                    snapshot.SetFileDropList(Clipboard.GetFileDropList());
                    hasData = true;
                }
            }
            catch { }

            try
            {
                if (Clipboard.ContainsData(DataFormats.Rtf))
                {
                    var rtf = Clipboard.GetData(DataFormats.Rtf);
                    if (rtf != null)
                    {
                        snapshot.SetData(DataFormats.Rtf, rtf);
                        hasData = true;
                    }
                }
            }
            catch { }

            try
            {
                if (Clipboard.ContainsData(DataFormats.Html))
                {
                    var html = Clipboard.GetData(DataFormats.Html);
                    if (html != null)
                    {
                        snapshot.SetData(DataFormats.Html, html);
                        hasData = true;
                    }
                }
            }
            catch { }

            return hasData ? snapshot : null;
        }

        private static void RestoreClipboard(IDataObject? clipboardBackup, string? backupText)
        {
            // 优先恢复快照（可保留文本、图片、文件、HTML 等格式）
            if (clipboardBackup != null)
            {
                try { Clipboard.SetDataObject(clipboardBackup, true); } catch { }
            }

            // 某些情况下 SetDataObject 会写入空数据，文本内容再做一次兜底恢复
            if (!string.IsNullOrEmpty(backupText))
            {
                try
                {
                    if (!Clipboard.ContainsText() || !string.Equals(Clipboard.GetText(), backupText, StringComparison.Ordinal))
                        Clipboard.SetText(backupText);
                }
                catch { }
            }
        }

        private static bool IsTerminalProcess(uint processId)
        {
            try
            {
                var process = Process.GetProcessById((int)processId);
                return TerminalProcessNames.Contains(process.ProcessName);
            }
            catch
            {
                return false;
            }
        }

        private static bool IsAnyModifierDown()
        {
            return IsKeyDown(VkShift)
                || IsKeyDown(VkControl)
                || IsKeyDown(VkMenu)
                || IsKeyDown(VkLWin)
                || IsKeyDown(VkRWin);
        }

        private static bool IsKeyDown(int virtualKey)
        {
            return (GetAsyncKeyState(virtualKey) & 0x8000) != 0;
        }

        private static void SendCtrlC()
        {
            keybd_event(VkControl, 0, 0, UIntPtr.Zero);
            keybd_event(VkC, 0, 0, UIntPtr.Zero);
            keybd_event(VkC, 0, KeyEventKeyUp, UIntPtr.Zero);
            keybd_event(VkControl, 0, KeyEventKeyUp, UIntPtr.Zero);
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr windowHandle, out uint processId);

        [DllImport("user32.dll")]
        private static extern uint GetClipboardSequenceNumber();

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int virtualKey);

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte virtualKey, byte scanCode, uint flags, UIntPtr extraInfo);
    }
}
