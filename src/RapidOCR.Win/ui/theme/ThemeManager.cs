// 文件名: ThemeManager.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-22
// 功能描述: 全局主题管理器。负责 system/light/dark 三种模式解析、跟随 Windows 系统主题、
//           给普通 WinForms 控件统一着色，并向各窗口广播主题变化
// 作用域: RapidOCR.Win 界面层全局
// 依赖关系: ThemePalette、Microsoft.Win32、dwmapi.dll

using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace RapidOCR.Win.UI
{
    /// <summary>主题明暗变体。System 模式最终会解析为 Light 或 Dark。</summary>
    internal enum ThemeVariant
    {
        Light,
        Dark
    }

    /// <summary>可感知主题的控件或窗体。实现后由主题管理器在切换时回调。</summary>
    internal interface IThemeAware
    {
        void ApplyTheme(ThemePalette palette);
    }

    /// <summary>主题模式常量，与 settings.json 中的字符串保持一致。</summary>
    internal static class ThemeModes
    {
        public const string System = "system";
        public const string Light = "light";
        public const string Dark = "dark";

        public static readonly string[] All = { System, Light, Dark };
        public static readonly string[] DisplayNames = { "跟随系统", "浅色", "深色" };

        public static string Normalize(string? mode)
        {
            var value = (mode ?? string.Empty).Trim().ToLowerInvariant();
            return value is Light or Dark ? value : System;
        }

        public static int IndexOf(string? mode)
        {
            return Array.IndexOf(All, Normalize(mode));
        }
    }

    /// <summary>全局主题入口。所有窗口创建后都应调用 ThemeManager.Apply 完成着色。</summary>
    internal static class ThemeManager
    {
        private static bool _initialized;

        public static string Mode { get; private set; } = ThemeModes.System;
        public static ThemeVariant Variant { get; private set; } = ThemeVariant.Light;
        public static bool IsDark => Variant == ThemeVariant.Dark;
        public static ThemePalette Palette => IsDark ? ThemePalette.Dark : ThemePalette.Light;

        /// <summary>主题切换后触发，供托盘菜单、悬浮球等非窗体界面自行重绘。</summary>
        public static event EventHandler? ThemeChanged;

        /// <summary>程序启动时初始化一次，并开始监听系统主题变化。</summary>
        public static void Initialize(string? mode)
        {
            if (_initialized) return;

            Mode = ThemeModes.Normalize(mode);
            Variant = ResolveVariant();
            _initialized = true;
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        }

        /// <summary>设置主题模式并立即应用到所有已打开窗口。</summary>
        public static void SetMode(string? mode)
        {
            Mode = ThemeModes.Normalize(mode);
            Variant = ResolveVariant();
            _initialized = true;
            ApplyOpenForms();
            ThemeChanged?.Invoke(null, EventArgs.Empty);
        }

        /// <summary>按当前配色递归给控件树着色。</summary>
        public static void Apply(Control root)
        {
            if (root is IThemeAware aware)
            {
                aware.ApplyTheme(Palette);
            }
            else
            {
                ApplyStandard(root);
            }

            if (root is Form form)
            {
                ApplyTitleBar(form);
            }

            foreach (Control child in root.Controls)
            {
                Apply(child);
            }
        }

        /// <summary>统一给右键菜单换肤，兼容深色与浅色主题。</summary>
        public static void ApplyMenu(ContextMenuStrip menu)
        {
            menu.BackColor = Palette.Menu;
            menu.ForeColor = Palette.MenuText;
            menu.Renderer = new ToolStripProfessionalRenderer(new ThemedMenuColorTable(Palette));
            foreach (ToolStripItem item in menu.Items)
            {
                ApplyMenuItem(item);
            }
        }

        private static void ApplyMenuItem(ToolStripItem item)
        {
            item.ForeColor = Palette.MenuText;
            if (item is ToolStripMenuItem menuItem)
            {
                foreach (ToolStripItem child in menuItem.DropDownItems)
                {
                    ApplyMenuItem(child);
                }
            }
        }

        private static void ApplyOpenForms()
        {
            var forms = Application.OpenForms;
            for (var index = forms.Count - 1; index >= 0; index--)
            {
                var form = forms[index];
                if (form == null || form.IsDisposed || form.Disposing) continue;
                Apply(form);
                form.Invalidate(true);
            }
        }

        private static void ApplyStandard(Control control)
        {
            var palette = Palette;
            switch (control)
            {
                case Form form:
                    form.BackColor = palette.Window;
                    form.ForeColor = palette.TextPrimary;
                    break;

                case TextBox textBox:
                    if (textBox.Tag as string == "custom") break;
                    textBox.BackColor = palette.Input;
                    textBox.ForeColor = palette.TextPrimary;
                    if (textBox.BorderStyle == BorderStyle.Fixed3D) textBox.BorderStyle = BorderStyle.FixedSingle;
                    break;

                case RichTextBox richTextBox:
                    if (richTextBox.Tag as string == "custom") break;
                    richTextBox.BackColor = palette.Card;
                    richTextBox.ForeColor = palette.TextPrimary;
                    break;

                case ComboBox comboBox:
                    StyleComboBox(comboBox, palette);
                    break;

                case NumericUpDown numeric:
                    numeric.BackColor = palette.Input;
                    numeric.ForeColor = palette.TextPrimary;
                    numeric.BorderStyle = BorderStyle.FixedSingle;
                    StyleNativeInput(numeric);
                    break;

                case CheckBox checkBox:
                    checkBox.ForeColor = palette.TextPrimary;
                    checkBox.BackColor = ResolveBackground(checkBox);
                    checkBox.FlatStyle = FlatStyle.Flat;
                    break;

                case RadioButton radio:
                    radio.ForeColor = palette.TextPrimary;
                    radio.BackColor = ResolveBackground(radio);
                    radio.FlatStyle = FlatStyle.Flat;
                    break;

                case GroupBox group:
                    group.ForeColor = palette.TextPrimary;
                    group.BackColor = palette.Card;
                    break;

                case Label label:
                    label.ForeColor = ResolveLabelColor(label);
                    break;

                case Button button when button.GetType() == typeof(Button):
                    StyleStandardButton(button, palette);
                    break;
            }
        }

        private static Color ResolveLabelColor(Label label)
        {
            var role = label.Tag as string;
            return role switch
            {
                "muted" => Palette.TextSecondary,
                "accent" => Palette.Accent,
                "danger" => Palette.Error,
                "success" => Palette.Success,
                _ => Palette.TextPrimary
            };
        }

        private static Color ResolveBackground(Control control)
        {
            var parentColor = control.Parent?.BackColor ?? Palette.Window;
            return parentColor.IsEmpty || parentColor == Color.Transparent ? Palette.Card : parentColor;
        }

        private static void StyleStandardButton(Button button, ThemePalette palette)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.BackColor = palette.Surface;
            button.ForeColor = palette.TextPrimary;
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.BorderColor = palette.Border;
            button.FlatAppearance.MouseOverBackColor = palette.SurfaceHover;
            button.FlatAppearance.MouseDownBackColor = palette.SurfaceHover;
            button.UseVisualStyleBackColor = false;
        }

        private static void StyleComboBox(ComboBox comboBox, ThemePalette palette)
        {
            comboBox.FlatStyle = FlatStyle.Flat;
            comboBox.BackColor = palette.Input;
            comboBox.ForeColor = palette.TextPrimary;
            comboBox.DrawMode = DrawMode.OwnerDrawFixed;
            comboBox.DrawItem -= OnComboDrawItem;
            comboBox.DrawItem += OnComboDrawItem;
            StyleNativeInput(comboBox);
        }

        /// <summary>让下拉框与数字框的原生箭头/滚动条跟随暗色主题。</summary>
        private static void StyleNativeInput(Control control)
        {
            control.HandleCreated -= OnInputHandleCreated;
            control.HandleCreated += OnInputHandleCreated;
            ApplyInputControlTheme(control);
        }

        private static void OnInputHandleCreated(object? sender, EventArgs e)
        {
            if (sender is Control control) ApplyInputControlTheme(control);
        }

        private static void ApplyInputControlTheme(Control control)
        {
            try
            {
                if (!control.IsHandleCreated) return;
                SetWindowTheme(control.Handle, IsDark ? "DarkMode_CFD" : "Explorer", null);
            }
            catch
            {
                // 旧系统不支持暗色控件主题时保持默认外观
            }
        }

        private static void OnComboDrawItem(object? sender, DrawItemEventArgs e)
        {
            if (sender is not ComboBox comboBox) return;

            var palette = Palette;
            var selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            using (var background = new SolidBrush(selected ? palette.MenuHover : palette.Input))
            {
                e.Graphics.FillRectangle(background, e.Bounds);
            }

            var text = e.Index >= 0 && e.Index < comboBox.Items.Count
                ? comboBox.Items[e.Index]?.ToString() ?? string.Empty
                : comboBox.Text;
            var bounds = new Rectangle(e.Bounds.X + 4, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 8), e.Bounds.Height);
            TextRenderer.DrawText(
                e.Graphics,
                text,
                comboBox.Font,
                bounds,
                palette.TextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            if ((e.State & DrawItemState.Focus) == DrawItemState.Focus)
            {
                e.DrawFocusRectangle();
            }
        }

        /// <summary>让可滚动容器的原生滚动条跟随明暗主题（Win11 生效，旧系统自动忽略）。</summary>
        public static void ApplyScrollBarTheme(Control control)
        {
            try
            {
                if (!control.IsHandleCreated) return;
                SetWindowTheme(control.Handle, IsDark ? "DarkMode_Explorer" : "Explorer", null);
            }
            catch
            {
                // 主题 API 不可用时保持系统默认滚动条
            }
        }

        /// <summary>让标准边框窗口的标题栏跟随明暗主题，减少白色标题栏割裂感。</summary>
        public static void ApplyTitleBar(Form form)
        {
            if (form.FormBorderStyle == FormBorderStyle.None) return;
            if (form.IsDisposed) return;

            try
            {
                var useDark = IsDark ? 1 : 0;
                var handle = form.Handle;
                // 20 为 Win10 1809+ / Win11 的深色标题栏属性，19 兼容早期版本
                if (DwmSetWindowAttribute(handle, 20, ref useDark, sizeof(int)) != 0)
                {
                    DwmSetWindowAttribute(handle, 19, ref useDark, sizeof(int));
                }
            }
            catch
            {
                // 系统不支持时保持默认标题栏，不影响功能
            }
        }

        private static void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
        {
            if (Mode != ThemeModes.System) return;

            var variant = ResolveVariant();
            if (variant == Variant) return;

            var form = Application.OpenForms.Count > 0 ? Application.OpenForms[0] : null;
            if (form is { IsHandleCreated: true } && !form.IsDisposed)
            {
                try
                {
                    form.BeginInvoke(new Action(() => ApplySystemChange(variant)));
                    return;
                }
                catch
                {
                    // 句柄已销毁时直接在当前线程刷新
                }
            }

            ApplySystemChange(variant);
        }

        private static void ApplySystemChange(ThemeVariant variant)
        {
            if (Mode != ThemeModes.System || variant == Variant) return;
            Variant = variant;
            ApplyOpenForms();
            ThemeChanged?.Invoke(null, EventArgs.Empty);
        }

        private static ThemeVariant ResolveVariant()
        {
            return Mode switch
            {
                ThemeModes.Light => ThemeVariant.Light,
                ThemeModes.Dark => ThemeVariant.Dark,
                _ => DetectSystemVariant()
            };
        }

        /// <summary>读取系统「应用模式」设置，无法读取时按浅色处理。</summary>
        private static ThemeVariant DetectSystemVariant()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                if (key?.GetValue("AppsUseLightTheme") is int value) {
                    return value == 0 ? ThemeVariant.Dark : ThemeVariant.Light;
                }
            }
            catch
            {
                // 注册表不可读时回退浅色
            }
            return ThemeVariant.Light;
        }

        private sealed class ThemedMenuColorTable : ProfessionalColorTable
        {
            private readonly ThemePalette _palette;

            public ThemedMenuColorTable(ThemePalette palette)
            {
                _palette = palette;
            }

            public override Color ToolStripDropDownBackground => _palette.Menu;
            public override Color ImageMarginGradientBegin => _palette.Menu;
            public override Color ImageMarginGradientMiddle => _palette.Menu;
            public override Color ImageMarginGradientEnd => _palette.Menu;
            public override Color MenuBorder => _palette.Border;
            public override Color MenuItemBorder => _palette.Accent;
            public override Color MenuItemSelected => _palette.MenuHover;
            public override Color MenuItemSelectedGradientBegin => _palette.MenuHover;
            public override Color MenuItemSelectedGradientEnd => _palette.MenuHover;
            public override Color SeparatorDark => _palette.Border;
            public override Color SeparatorLight => _palette.Border;
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr window, string? subAppName, string? subIdList);
    }
}
