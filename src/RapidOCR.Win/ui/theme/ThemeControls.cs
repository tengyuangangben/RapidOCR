// 文件名: ThemeControls.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-22
// 功能描述: 现代主题基础控件：圆角卡片、主/次按钮、左侧导航项与分段选择器，
//           全部基于 GDI+ 自绘并跟随 ThemeManager 明暗切换
// 作用域: RapidOCR.Win 界面层
// 依赖关系: ThemeManager、ThemePalette、GDI+

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RapidOCR.Win.UI
{
    /// <summary>圆角几何辅助。</summary>
    internal static class ThemeGeometry
    {
        public static GraphicsPath RoundedRectangle(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            var diameter = Math.Max(1, radius * 2);
            if (bounds.Width <= diameter || bounds.Height <= diameter)
            {
                path.AddRectangle(bounds);
                return path;
            }

            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    /// <summary>圆角卡片容器。标题绘制在左上角，子控件坐标从 ContentTop 开始排布。</summary>
    internal sealed class ThemedCard : Panel, IThemeAware
    {
        public string Title { get; set; } = string.Empty;
        public bool Emphasized { get; set; }
        public int CornerRadius { get; set; } = 14;

        /// <summary>子控件可用的起始 Y 坐标（相对卡片）。</summary>
        public int ContentTop => string.IsNullOrEmpty(Title) ? 16 : 50;

        public ThemedCard()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint
                | ControlStyles.UserPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw,
                true);
            BackColor = ThemeManager.Palette.Card;
        }

        public void ApplyTheme(ThemePalette palette)
        {
            BackColor = Emphasized ? palette.AccentSoft : palette.Card;
            Invalidate();
        }

        protected override void OnResize(EventArgs eventArgs)
        {
            base.OnResize(eventArgs);
            ApplyRegion();
        }

        protected override void OnHandleCreated(EventArgs eventArgs)
        {
            base.OnHandleCreated(eventArgs);
            ApplyRegion();
        }

        private void ApplyRegion()
        {
            if (Width <= 0 || Height <= 0) return;
            var radius = (int)Math.Round(CornerRadius * (DeviceDpi / 96F));
            using var path = ThemeGeometry.RoundedRectangle(new Rectangle(0, 0, Width, Height), radius);
            var previous = Region;
            Region = new Region(path);
            previous?.Dispose();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var palette = ThemeManager.Palette;
            var scale = DeviceDpi / 96F;

            using (var border = new Pen(Emphasized ? palette.Accent : palette.CardBorder, Math.Max(1F, scale)))
            {
                var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
                using var path = ThemeGeometry.RoundedRectangle(
                    bounds, (int)Math.Round(CornerRadius * scale));
                e.Graphics.DrawPath(border, path);
            }

            if (string.IsNullOrEmpty(Title)) return;

            var accentBar = new Rectangle(
                (int)Math.Round(18 * scale),
                (int)Math.Round(20 * scale),
                (int)Math.Round(4 * scale),
                (int)Math.Round(16 * scale));
            using (var accentPath = ThemeGeometry.RoundedRectangle(accentBar, Math.Max(1, (int)Math.Round(2 * scale))))
            using (var accentBrush = new SolidBrush(palette.Accent))
            {
                e.Graphics.FillPath(accentBrush, accentPath);
            }

            using var titleFont = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold);
            TextRenderer.DrawText(
                e.Graphics,
                Title,
                titleFont,
                new Rectangle(
                    (int)Math.Round(30 * scale),
                    (int)Math.Round(16 * scale),
                    Width - (int)Math.Round(60 * scale),
                    (int)Math.Round(26 * scale)),
                palette.TextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    /// <summary>主按钮（强调色）与次按钮（描边）统一实现。</summary>
    internal sealed class ThemedButton : Button, IThemeAware
    {
        private bool _hovered;
        private bool _pressed;

        public bool Primary { get; set; }
        public bool Danger { get; set; }

        /// <summary>无底色的图标式按钮，仅在悬停时显示浅色背景。</summary>
        public bool Subtle { get; set; }

        public ThemedButton()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint
                | ControlStyles.UserPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw,
                true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
            Height = 36;
            Font = new Font("Microsoft YaHei UI", 9.5F);
        }

        public void ApplyTheme(ThemePalette palette)
        {
            // 底色使用父容器颜色，圆角以外的区域才不会被强调色填满
            BackColor = ResolveSurroundingColor();
            ForeColor = Primary ? palette.AccentText : palette.TextPrimary;
            Invalidate();
        }

        private Color ResolveSurroundingColor()
        {
            var parent = Parent;
            while (parent != null)
            {
                var color = parent.BackColor;
                if (!color.IsEmpty && color != Color.Transparent) return color;
                parent = parent.Parent;
            }
            return ThemeManager.Palette.Window;
        }

        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            BackColor = ResolveSurroundingColor();
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hovered = false;
            _pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            _pressed = true;
            Invalidate();
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _pressed = false;
            Invalidate();
            base.OnMouseUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var palette = ThemeManager.Palette;

            // 先铺满父容器底色，避免圆角与底边残留按钮背色
            using (var backgroundBrush = new SolidBrush(BackColor))
            {
                e.Graphics.FillRectangle(backgroundBrush, ClientRectangle);
            }

            Color background;
            Color foreground;
            if (!Enabled)
            {
                background = palette.SurfaceAlt;
                foreground = palette.TextMuted;
            }
            else if (Primary)
            {
                background = _pressed || _hovered ? palette.AccentHover : palette.Accent;
                foreground = palette.AccentText;
            }
            else if (Danger)
            {
                background = _pressed || _hovered ? Color.FromArgb(40, palette.Error) : palette.Surface;
                foreground = palette.Error;
            }
            else if (Subtle)
            {
                background = _pressed || _hovered
                    ? palette.SurfaceHover
                    : Parent?.BackColor ?? palette.Surface;
                foreground = palette.TextPrimary;
            }
            else
            {
                background = _pressed || _hovered ? palette.SurfaceHover : palette.Surface;
                foreground = palette.TextPrimary;
            }

            var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
            var scale = DeviceDpi / 96F;
            var radius = Math.Max(4, (int)Math.Round(9 * scale));
            using (var path = ThemeGeometry.RoundedRectangle(bounds, radius))
            using (var brush = new SolidBrush(background))
            {
                e.Graphics.FillPath(brush, path);
                if ((!Primary && !Subtle) || (!Enabled))
                {
                    using var pen = new Pen(palette.Border, Math.Max(1F, scale));
                    e.Graphics.DrawPath(pen, path);
                }
                else if (Subtle && (_hovered || _pressed))
                {
                    using var pen = new Pen(palette.Border, Math.Max(1F, scale));
                    e.Graphics.DrawPath(pen, path);
                }
            }

            if (Focused && Enabled)
            {
                var focusBounds = Rectangle.Inflate(bounds, -2, -2);
                using var focusPath = ThemeGeometry.RoundedRectangle(focusBounds, Math.Max(3, radius - 2));
                using var focusPen = new Pen(palette.Accent, 1F) { DashStyle = DashStyle.Dot };
                e.Graphics.DrawPath(focusPen, focusPath);
            }

            TextRenderer.DrawText(
                e.Graphics,
                Text,
                Font,
                ClientRectangle,
                foreground,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    /// <summary>设置窗口左侧导航项：图标 + 文本 + 选中强调条。</summary>
    internal sealed class NavItem : Control, IThemeAware
    {
        private readonly Font _glyphFont = new("Segoe MDL2 Assets", 11.5F);
        private bool _hovered;

        public string Glyph { get; set; } = "\uE713";
        public bool Selected { get; set; }

        public NavItem()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint
                | ControlStyles.UserPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw,
                true);
            Cursor = Cursors.Hand;
            Font = new Font("Microsoft YaHei UI", 10F);
            Height = 46;
        }

        public void ApplyTheme(ThemePalette palette)
        {
            ForeColor = palette.TextPrimary;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hovered = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var palette = ThemeManager.Palette;
            var scale = DeviceDpi / 96F;
            var bounds = new Rectangle(0, 0, Width - 1, Height - 1);

            if (Selected || _hovered)
            {
                using var path = ThemeGeometry.RoundedRectangle(bounds, Math.Max(4, (int)Math.Round(10 * scale)));
                using var brush = new SolidBrush(Selected ? palette.Card : palette.SurfaceHover);
                e.Graphics.FillPath(brush, path);
            }

            var textColor = Selected ? palette.Accent : palette.TextSecondary;
            TextRenderer.DrawText(
                e.Graphics,
                Glyph,
                _glyphFont,
                new Rectangle(
                    (int)Math.Round(16 * scale), 0,
                    (int)Math.Round(24 * scale), Height),
                textColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            using var textFont = new Font(Font, Selected ? FontStyle.Bold : FontStyle.Regular);
            TextRenderer.DrawText(
                e.Graphics,
                Text,
                textFont,
                new Rectangle(
                    (int)Math.Round(48 * scale), 0,
                    Width - (int)Math.Round(60 * scale), Height),
                Selected ? palette.TextPrimary : textColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            if (Selected)
            {
                var bar = new Rectangle(
                    0,
                    (Height - (int)Math.Round(20 * scale)) / 2,
                    (int)Math.Round(3 * scale),
                    (int)Math.Round(20 * scale));
                using var barPath = ThemeGeometry.RoundedRectangle(bar, Math.Max(1, (int)Math.Round(2 * scale)));
                using var barBrush = new SolidBrush(palette.Accent);
                e.Graphics.FillPath(barBrush, barPath);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _glyphFont.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>三段式选择器，用于「跟随系统 / 浅色 / 深色」等少量互斥选项。</summary>
    internal sealed class SegmentedControl : Control, IThemeAware
    {
        private int _hoverIndex = -1;

        public string[] Items { get; set; } = Array.Empty<string>();
        public int SelectedIndex { get; set; }
        public event EventHandler? SelectionChanged;

        public SegmentedControl()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint
                | ControlStyles.UserPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw,
                true);
            Height = 36;
            Cursor = Cursors.Hand;
            Font = new Font("Microsoft YaHei UI", 9.5F);
        }

        public void ApplyTheme(ThemePalette palette)
        {
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var index = HitTest(e.X);
            if (index != _hoverIndex)
            {
                _hoverIndex = index;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hoverIndex = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Items.Length > 0)
            {
                var index = HitTest(e.X);
                if (index >= 0 && index != SelectedIndex)
                {
                    SelectedIndex = index;
                    Invalidate();
                    SelectionChanged?.Invoke(this, EventArgs.Empty);
                }
            }
            base.OnMouseDown(e);
        }

        private int HitTest(int x)
        {
            if (Items.Length == 0 || Width <= 0) return -1;
            var index = x * Items.Length / Width;
            return Math.Min(Math.Max(index, 0), Items.Length - 1);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var palette = ThemeManager.Palette;
            var scale = DeviceDpi / 96F;
            var bounds = new Rectangle(0, 0, Width - 1, Height - 1);

            using (var track = ThemeGeometry.RoundedRectangle(bounds, Math.Max(4, (int)Math.Round(10 * scale))))
            using (var trackBrush = new SolidBrush(palette.SurfaceAlt))
            {
                e.Graphics.FillPath(trackBrush, track);
                using var border = new Pen(palette.Border, Math.Max(1F, scale));
                e.Graphics.DrawPath(border, track);
            }

            if (Items.Length == 0) return;

            var inset = Math.Max(2, (int)Math.Round(3 * scale));
            var segmentWidth = (float)Width / Items.Length;
            for (var index = 0; index < Items.Length; index++)
            {
                var left = (int)Math.Round(index * segmentWidth);
                var right = (int)Math.Round((index + 1) * segmentWidth);
                var segment = new Rectangle(left + inset, inset, right - left - inset * 2, Height - inset * 2 - 1);

                if (index == SelectedIndex)
                {
                    using var thumb = ThemeGeometry.RoundedRectangle(segment, Math.Max(3, (int)Math.Round(8 * scale)));
                    using var thumbBrush = new SolidBrush(palette.Accent);
                    e.Graphics.FillPath(thumbBrush, thumb);
                }
                else if (index == _hoverIndex)
                {
                    using var hover = ThemeGeometry.RoundedRectangle(segment, Math.Max(3, (int)Math.Round(8 * scale)));
                    using var hoverBrush = new SolidBrush(palette.SurfaceHover);
                    e.Graphics.FillPath(hoverBrush, hover);
                }

                TextRenderer.DrawText(
                    e.Graphics,
                    Items[index],
                    Font,
                    segment,
                    index == SelectedIndex ? palette.AccentText : palette.TextSecondary,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }
    }
}
