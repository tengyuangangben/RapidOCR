// 文件名: HotkeyInput.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-21
// 功能描述: 快捷键捕获控件，文本框内按下按键即可记录组合键，Win 修饰键通过复选框设置
// 作用域: RapidOCR.Win 设置界面专用
// 依赖关系: HotkeyBinding

using System;
using System.Drawing;
using System.Windows.Forms;
using RapidOCR.Win.Core;

namespace RapidOCR.Win.UI
{
    internal sealed class HotkeyInput : UserControl, IThemeAware
    {
        private readonly TextBox _textBox = new()
        {
            ReadOnly = true,
            Width = 176,
            Height = 24,
            TextAlign = HorizontalAlignment.Center
        };

        private readonly CheckBox _winCheckBox = new()
        {
            Text = "Win",
            AutoSize = true
        };

        private HotkeyBinding _binding = new();

        public HotkeyInput()
        {
            Width = 266;
            Height = 28;

            _textBox.Location = new Point(0, 2);
            _winCheckBox.Location = new Point(188, 5);

            Controls.Add(_textBox);
            Controls.Add(_winCheckBox);

            _textBox.KeyDown += OnKeyDown;
            _winCheckBox.CheckedChanged += OnWinChanged;
        }

        /// <summary>返回当前绑定的副本，调用方修改不会影响控件内部状态。</summary>
        public HotkeyBinding Binding => _binding.Clone();

        public void ApplyTheme(ThemePalette palette)
        {
            BackColor = palette.Card;
            _textBox.BackColor = palette.Input;
            _textBox.ForeColor = palette.TextPrimary;
            _textBox.BorderStyle = BorderStyle.FixedSingle;
            _winCheckBox.BackColor = palette.Card;
            _winCheckBox.ForeColor = palette.TextPrimary;
        }

        public void LoadBinding(HotkeyBinding binding)
        {
            _binding = binding.Clone();
            _winCheckBox.Checked = _binding.Win;
            RefreshText();
        }

        private void OnWinChanged(object? sender, EventArgs e)
        {
            _binding.Win = _winCheckBox.Checked;
            RefreshText();
        }

        private void OnKeyDown(object? sender, KeyEventArgs e)
        {
            // Tab 用于焦点切换、Esc 用于关闭窗口，不当作快捷键捕获
            if (e.KeyCode is Keys.Tab or Keys.Escape) return;
            if (IsModifierKey(e.KeyCode))
            {
                e.SuppressKeyPress = true;
                return;
            }

            _binding.Ctrl = e.Control;
            _binding.Shift = e.Shift;
            _binding.Alt = e.Alt;
            _binding.KeyName = e.KeyCode.ToString();
            RefreshText();

            e.SuppressKeyPress = true;
            e.Handled = true;
        }

        private static bool IsModifierKey(Keys key)
        {
            return key is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin;
        }

        private void RefreshText()
        {
            _textBox.Text = _binding.DisplayText();
        }
    }
}
