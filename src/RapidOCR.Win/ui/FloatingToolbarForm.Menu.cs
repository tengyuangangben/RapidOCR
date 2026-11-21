// 文件名: FloatingToolbarForm.Menu.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-21
// 功能描述: 悬浮球右键菜单的深色样式、无激活窗口下的外部点击/Esc 自动关闭逻辑
// 作用域: RapidOCR.Win 界面层
// 依赖关系: FloatingToolbarForm.cs 中的事件与状态

using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RapidOCR.Win.UI
{
    internal sealed partial class FloatingToolbarForm
    {
        private ContextMenuStrip BuildContextMenu()
        {
            var menu = new ContextMenuStrip
            {
                ShowImageMargin = false
            };
            menu.Items.Add(new ToolStripMenuItem("设置"));
            menu.Items[0].Click += (_, __) => SettingsRequested?.Invoke(this, EventArgs.Empty);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("隐藏悬浮球"));
            menu.Items[2].Click += (_, __) => HideRequested?.Invoke(this, EventArgs.Empty);
            ThemeManager.ApplyMenu(menu);
            return menu;
        }

        /// <summary>主题切换后刷新右键菜单配色。</summary>
        private void ApplyMenuTheme()
        {
            if (_contextMenu != null && !_contextMenu.IsDisposed)
            {
                ThemeManager.ApplyMenu(_contextMenu);
            }
        }

        /// <summary>无激活窗口上的右键菜单不会因点击外部自动关闭，用轻量定时器补齐。</summary>
        private void OnMenuWatchdogTick(object? sender, EventArgs e)
        {
            if (!_contextMenu.Visible)
            {
                _menuWatchdog.Stop();
                return;
            }

            if (IsEscapeDown()
                || (Control.MouseButtons == MouseButtons.Left && !_contextMenu.Bounds.Contains(Cursor.Position)))
            {
                _contextMenu.Close();
            }
        }

        private static bool IsEscapeDown()
        {
            return (GetAsyncKeyState(0x1B) & 0x8000) != 0;
        }

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int virtualKey);
    }
}
