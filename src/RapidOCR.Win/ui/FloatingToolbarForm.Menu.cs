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
                BackColor = Color.FromArgb(32, 36, 44),
                ForeColor = Color.White,
                ShowImageMargin = false,
                Renderer = new ToolStripProfessionalRenderer(new DarkMenuColorTable())
            };
            menu.Items.Add(new ToolStripMenuItem("设置") { ForeColor = Color.White });
            menu.Items[0].Click += (_, __) => SettingsRequested?.Invoke(this, EventArgs.Empty);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("隐藏悬浮球") { ForeColor = Color.White });
            menu.Items[2].Click += (_, __) => HideRequested?.Invoke(this, EventArgs.Empty);
            return menu;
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

        private sealed class DarkMenuColorTable : ProfessionalColorTable
        {
            private static readonly Color Background = Color.FromArgb(32, 36, 44);
            private static readonly Color Selected = Color.FromArgb(58, 74, 104);
            private static readonly Color Border = Color.FromArgb(64, 72, 88);

            public override Color ToolStripDropDownBackground => Background;
            public override Color ImageMarginGradientBegin => Background;
            public override Color ImageMarginGradientMiddle => Background;
            public override Color ImageMarginGradientEnd => Background;
            public override Color MenuBorder => Border;
            public override Color MenuItemBorder => Color.FromArgb(70, 100, 160);
            public override Color MenuItemSelected => Selected;
            public override Color MenuItemSelectedGradientBegin => Selected;
            public override Color MenuItemSelectedGradientEnd => Selected;
            public override Color SeparatorDark => Border;
            public override Color SeparatorLight => Border;
        }

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int virtualKey);
    }
}
