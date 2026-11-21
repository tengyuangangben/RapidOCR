// 文件名: FloatingToolbarForm.Paint.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-21
// 功能描述: 悬浮球工具栏的绘制与窗口区域裁剪：主球渐变、菜单圆形按钮、悬停高亮与点击命中区域
// 作用域: RapidOCR.Win 界面层
// 依赖关系: FloatingToolbarForm.cs 中的状态字段与布局结果

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RapidOCR.Win.UI
{
    internal sealed partial class FloatingToolbarForm
    {
        /// <summary>把窗口可点击区域裁剪为若干圆形，圆形之间空白区域允许鼠标穿透。</summary>
        private void ApplyRegion()
        {
            var slop = (int)Math.Round(4 * _scale);
            using var path = new GraphicsPath();
            path.AddEllipse(_mainCircle);
            foreach (var circle in _menuCircles) path.AddEllipse(Inflate(circle, slop));

            var previous = Region;
            Region = new Region(path);
            previous?.Dispose();
        }

        private static Rectangle Inflate(Rectangle rectangle, int amount)
        {
            if (amount <= 0) return rectangle;
            return Rectangle.Inflate(rectangle, amount, amount);
        }

        private void UpdateHover(Point location)
        {
            var hit = HitTest(location);
            if (hit >= 0) _lastInsideUtc = DateTime.UtcNow;
            if (hit == _hoverIndex) return;
            _hoverIndex = hit;
            Invalidate();
        }

        /// <summary>圆形命中检测，带少量容差，便于点击菜单按钮边缘。</summary>
        private int HitTest(Point location)
        {
            var slop = (int)Math.Round(5 * _scale);
            if (IsInsideCircle(Inflate(_mainCircle, slop / 2), location)) return -1;
            for (var index = 0; index < _menuCircles.Count; index++)
            {
                if (IsInsideCircle(Inflate(_menuCircles[index], slop), location)) return index;
            }
            return -2;
        }

        private static bool IsInsideCircle(Rectangle circle, Point point)
        {
            var centerX = circle.Left + circle.Width / 2F;
            var centerY = circle.Top + circle.Height / 2F;
            var radius = circle.Width / 2F;
            var dx = point.X - centerX;
            var dy = point.Y - centerY;
            return dx * dx + dy * dy <= radius * radius;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(BackColor);

            if (_expanded)
            {
                for (var index = 0; index < _menuCircles.Count && index < _actions.Length; index++)
                    DrawMenuCircle(e.Graphics, index);
            }

            DrawMainSphere(e.Graphics);
        }

        /// <summary>主图标绘制为带高光的蓝色渐变球，中央为白色 R。</summary>
        private void DrawMainSphere(Graphics graphics)
        {
            using var path = new GraphicsPath();
            path.AddEllipse(_mainCircle);

            using var brush = new PathGradientBrush(path)
            {
                CenterColor = Color.FromArgb(105, 150, 255),
                SurroundColors = new[] { Color.FromArgb(20, 26, 44) },
                CenterPoint = new PointF(
                    _mainCircle.Left + _mainCircle.Width * 0.38F,
                    _mainCircle.Top + _mainCircle.Height * 0.32F)
            };
            graphics.FillPath(brush, path);

            using var rimPen = new Pen(Color.FromArgb(135, 175, 255), Math.Max(1F, 1.2F * _scale));
            graphics.DrawEllipse(rimPen, _mainCircle);

            var highlight = new RectangleF(
                _mainCircle.Left + _mainCircle.Width * 0.18F,
                _mainCircle.Top + _mainCircle.Height * 0.14F,
                _mainCircle.Width * 0.34F,
                _mainCircle.Height * 0.24F);
            using var highlightBrush = new SolidBrush(Color.FromArgb(110, 255, 255, 255));
            graphics.FillEllipse(highlightBrush, highlight);

            using var font = new Font("Segoe UI", 21F, FontStyle.Bold);
            TextRenderer.DrawText(
                graphics,
                "R",
                font,
                _mainCircle,
                Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        /// <summary>菜单按钮绘制为深色玻璃质感圆片，悬停时提高亮度并加强边框。</summary>
        private void DrawMenuCircle(Graphics graphics, int index)
        {
            var circle = _menuCircles[index];
            var hovered = _hoverIndex == index;

            var topColor = hovered ? Color.FromArgb(82, 118, 190) : Color.FromArgb(46, 54, 72);
            using var brush = new LinearGradientBrush(circle, topColor, Color.FromArgb(22, 26, 36), 90F);
            graphics.FillEllipse(brush, circle);

            using var pen = new Pen(
                hovered ? Color.FromArgb(165, 205, 255) : Color.FromArgb(82, 98, 126),
                Math.Max(1F, 1.1F * _scale));
            graphics.DrawEllipse(pen, circle);

            var glyph = _actions[index].Glyph;
            using var font = new Font(
                "Microsoft YaHei UI",
                glyph == "AI" ? 9.5F : 10.5F,
                FontStyle.Bold);
            TextRenderer.DrawText(
                graphics,
                glyph,
                font,
                circle,
                Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                parameters.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW：不进入 Alt+Tab
                parameters.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE：点击悬浮球不抢前台焦点，便于读取选中文本
                return parameters;
            }
        }
    }
}
