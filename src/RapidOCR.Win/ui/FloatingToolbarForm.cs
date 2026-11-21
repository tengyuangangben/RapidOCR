// 文件名: FloatingToolbarForm.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-21
// 功能描述: 桌面悬浮球工具栏。默认仅显示圆形 R 主图标，鼠标悬停时以径向/磁吸方式
//           展开截图识别、截图翻译、划词翻译、AI 解释与设置按钮；展开方向优先右侧，
//           并根据主图标位置自动选择不被屏幕边缘遮挡的扇形方向
// 作用域: RapidOCR.Win 界面层
// 依赖关系: System.Windows.Forms、System.Drawing、GDI+ 自绘

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RapidOCR.Win.UI
{
    internal sealed partial class FloatingToolbarForm : Form, IThemeAware
    {
        private sealed record ToolbarAction(string Glyph, string Name, Action Invoke);

        // 展开方向优先右侧（0°），其次上下微调，最后左右反向
        private static readonly int[] PreferredAngles =
        {
            0, 15, -15, 30, -30, 45, -45, 60, -60, 75, -75,
            90, -90, 105, -105, 120, -120, 135, -135, 150, -150, 165, -165, 180
        };

        private const double FanSpreadDegrees = 120;

        private readonly System.Windows.Forms.Timer _hoverTimer = new() { Interval = 100 };
        private readonly System.Windows.Forms.Timer _menuWatchdog = new() { Interval = 100 };
        private readonly ContextMenuStrip _contextMenu;
        private readonly List<Rectangle> _menuCircles = new();
        private readonly List<Point> _menuCenters = new();
        private readonly ToolbarAction[] _actions;

        private Point _mainCenterScreen;
        private Rectangle _mainCircle;
        private Rectangle _expandedScreenBounds;
        private bool _expanded;
        private bool _dragging;
        private bool _potentialDrag;
        private bool _wasExpandedOnMouseDown;
        private bool _positionInitialized;
        private Point _dragStartScreen;
        private Point _dragOffset;
        private DateTime _lastInsideUtc = DateTime.UtcNow;
        private DateTime _suppressHoverUntil = DateTime.MinValue;
        private int _hoverIndex = -2;

        private float _scale = 1F;
        private int _mainDiameter = 60;
        private int _menuDiameter = 44;
        private int _orbitRadius = 100;

        public event EventHandler? OcrRequested;
        public event EventHandler? ScreenshotTranslateRequested;
        public event EventHandler? SelectionTranslateRequested;
        public event EventHandler? AiExplainRequested;
        public event EventHandler? SettingsRequested;
        public event EventHandler? HideRequested;
        public event EventHandler? PositionChanged;

        public FloatingToolbarForm()
        {
            Icon = AppIcon.Load(32);
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(18, 20, 28);
            AutoScaleMode = AutoScaleMode.None;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint
                | ControlStyles.UserPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw,
                true);

            _actions = new[]
            {
                new ToolbarAction("识", "截图识别", () => OcrRequested?.Invoke(this, EventArgs.Empty)),
                new ToolbarAction("译", "截图翻译", () => ScreenshotTranslateRequested?.Invoke(this, EventArgs.Empty)),
                new ToolbarAction("划", "划词翻译", () => SelectionTranslateRequested?.Invoke(this, EventArgs.Empty)),
                new ToolbarAction("AI", "AI 解释", () => AiExplainRequested?.Invoke(this, EventArgs.Empty)),
                new ToolbarAction("⚙", "设置", () => SettingsRequested?.Invoke(this, EventArgs.Empty))
            };

            _contextMenu = BuildContextMenu();
            _contextMenu.Opened += (_, __) =>
            {
                _suppressHoverUntil = DateTime.UtcNow.AddMinutes(5);
                _menuWatchdog.Start();
            };
            _contextMenu.Closed += (_, __) =>
            {
                _menuWatchdog.Stop();
                _suppressHoverUntil = DateTime.UtcNow.AddMilliseconds(300);
            };
            _menuWatchdog.Tick += OnMenuWatchdogTick;
            FormClosed += (_, __) =>
            {
                ThemeManager.ThemeChanged -= OnThemeChanged;
                _menuWatchdog.Dispose();
                _contextMenu.Dispose();
            };

            _hoverTimer.Tick += OnHoverTimerTick;
            _hoverTimer.Start();

            ThemeManager.Apply(this);
            ThemeManager.ThemeChanged += OnThemeChanged;

            _mainCenterScreen = new Point(180, 180);
            UpdateMetrics();
            LayoutCollapsed();

            Shown += (_, __) =>
            {
                UpdateMetrics();
                if (!_positionInitialized) ApplySavedPosition(-1, -1);
                else LayoutCollapsed();
            };
        }

        /// <summary>保存的主图标左上角坐标，供主程序持久化。</summary>
        public Point MainIconScreenLocation => new(
            _mainCenterScreen.X - _mainDiameter / 2,
            _mainCenterScreen.Y - _mainDiameter / 2);

        private void OnThemeChanged(object? sender, EventArgs e)
        {
            ThemeManager.Apply(this);
        }

        public void ApplyTheme(ThemePalette palette)
        {
            BackColor = palette.Window;
            ApplyMenuTheme();
            Invalidate();
        }

        /// <summary>按保存坐标放置主图标；坐标失效时回退到主屏右侧居中。</summary>
        public void ApplySavedPosition(int left, int top)
        {
            UpdateMetrics();
            var virtualScreen = SystemInformation.VirtualScreen;
            var isValid = left >= virtualScreen.Left
                && top >= virtualScreen.Top
                && left <= virtualScreen.Right - _mainDiameter
                && top <= virtualScreen.Bottom - _mainDiameter;

            Point center;
            if (isValid)
            {
                center = new Point(left + _mainDiameter / 2, top + _mainDiameter / 2);
            }
            else
            {
                var work = Screen.PrimaryScreen?.WorkingArea ?? virtualScreen;
                // 默认放在屏幕左侧竖直居中，让悬停菜单优先向右侧展开
                center = new Point(work.Left + _mainDiameter / 2 + 24, work.Top + work.Height / 2);
            }

            _positionInitialized = true;
            SetMainCenter(center);
        }

        private void UpdateMetrics()
        {
            _scale = DeviceDpi > 0 ? DeviceDpi / 96F : 1F;
            if (_scale < 0.75F) _scale = 0.75F;
            _mainDiameter = (int)Math.Round(60 * _scale);
            _menuDiameter = (int)Math.Round(44 * _scale);
            _orbitRadius = (int)Math.Round(100 * _scale);
        }

        private void SetMainCenter(Point center)
        {
            var work = Screen.FromPoint(center).WorkingArea;
            var half = _mainDiameter / 2;
            center.X = Math.Min(Math.Max(center.X, work.Left + half), work.Right - half);
            center.Y = Math.Min(Math.Max(center.Y, work.Top + half), work.Bottom - half);
            _mainCenterScreen = center;
            LayoutCollapsed();
        }

        private void LayoutCollapsed()
        {
            _expanded = false;
            _expandedScreenBounds = Rectangle.Empty;
            _menuCenters.Clear();
            _menuCircles.Clear();

            var half = _mainDiameter / 2;
            var bounds = new Rectangle(
                _mainCenterScreen.X - half,
                _mainCenterScreen.Y - half,
                _mainDiameter,
                _mainDiameter);
            if (Bounds != bounds) Bounds = bounds;

            _mainCircle = new Rectangle(0, 0, _mainDiameter, _mainDiameter);
            _hoverIndex = -2;
            ApplyRegion();
            Invalidate();
        }

        private void Expand()
        {
            if (_expanded) return;

            var centers = ComputeMenuCenters();
            if (centers == null || centers.Count != _actions.Length) return;

            _menuCenters.Clear();
            _menuCenters.AddRange(centers);
            _expanded = true;

            var expandedBounds = CalculateExpandedBounds();
            if (Bounds != expandedBounds) Bounds = expandedBounds;
            // 以系统实际接受的窗口矩形为准，避免窗口被系统微调后悬停区域与绘制区域错位
            _expandedScreenBounds = Bounds;

            RebuildLocalCircles();
            ApplyRegion();
            BringToFront();
            _lastInsideUtc = DateTime.UtcNow;
            Invalidate();
        }

        private void Collapse()
        {
            if (!_expanded)
            {
                LayoutCollapsed();
                return;
            }
            LayoutCollapsed();
        }

        /// <summary>
        /// 计算五个菜单按钮的屏幕中心。优先选择朝右的扇形；若图标会超出当前屏幕工作区，
        /// 则依次尝试其他方向，最终选择越界最少的方向并做边界收敛。
        /// </summary>
        private List<Point>? ComputeMenuCenters()
        {
            var work = Screen.FromPoint(_mainCenterScreen).WorkingArea;
            var margin = (int)Math.Round(8 * _scale);
            var menuRadius = _menuDiameter / 2F;
            var bestPenalty = double.MaxValue;
            List<Point>? best = null;

            foreach (var centerAngle in PreferredAngles)
            {
                var centers = new List<Point>();
                var step = FanSpreadDegrees / (_actions.Length - 1);
                for (var index = 0; index < _actions.Length; index++)
                {
                    var angle = centerAngle - FanSpreadDegrees / 2 + index * step;
                    var radians = angle * Math.PI / 180;
                    centers.Add(new Point(
                        _mainCenterScreen.X + (int)Math.Round(Math.Cos(radians) * _orbitRadius),
                        _mainCenterScreen.Y + (int)Math.Round(Math.Sin(radians) * _orbitRadius)));
                }

                var penalty = 0D;
                foreach (var center in centers)
                {
                    if (center.X - menuRadius < work.Left + margin) penalty += work.Left + margin - (center.X - menuRadius);
                    if (center.X + menuRadius > work.Right - margin) penalty += center.X + menuRadius - (work.Right - margin);
                    if (center.Y - menuRadius < work.Top + margin) penalty += work.Top + margin - (center.Y - menuRadius);
                    if (center.Y + menuRadius > work.Bottom - margin) penalty += center.Y + menuRadius - (work.Bottom - margin);
                }

                if (penalty <= 0) return centers;
                if (penalty < bestPenalty)
                {
                    bestPenalty = penalty;
                    best = centers;
                }
            }

            // 极端小屏/贴边情况下收敛到工作区内，保证按钮可见
            if (best != null)
            {
                for (var index = 0; index < best.Count; index++)
                {
                    var center = best[index];
                    center.X = Math.Min(Math.Max(center.X, work.Left + (int)menuRadius + margin), work.Right - (int)menuRadius - margin);
                    center.Y = Math.Min(Math.Max(center.Y, work.Top + (int)menuRadius + margin), work.Bottom - (int)menuRadius - margin);
                    best[index] = center;
                }
            }

            return best;
        }

        private Rectangle CalculateExpandedBounds()
        {
            var mainRadius = _mainDiameter / 2;
            var menuRadius = _menuDiameter / 2;
            var padding = (int)Math.Round(8 * _scale);

            var minX = _mainCenterScreen.X - mainRadius;
            var minY = _mainCenterScreen.Y - mainRadius;
            var maxX = _mainCenterScreen.X + mainRadius;
            var maxY = _mainCenterScreen.Y + mainRadius;

            foreach (var center in _menuCenters)
            {
                minX = Math.Min(minX, center.X - menuRadius);
                minY = Math.Min(minY, center.Y - menuRadius);
                maxX = Math.Max(maxX, center.X + menuRadius);
                maxY = Math.Max(maxY, center.Y + menuRadius);
            }

            return new Rectangle(
                minX - padding,
                minY - padding,
                maxX - minX + padding * 2,
                maxY - minY + padding * 2);
        }

        private void RebuildLocalCircles()
        {
            var mainRadius = _mainDiameter / 2;
            var menuRadius = _menuDiameter / 2;
            var offsetX = _mainCenterScreen.X - _expandedScreenBounds.Left;
            var offsetY = _mainCenterScreen.Y - _expandedScreenBounds.Top;

            _mainCircle = new Rectangle(
                offsetX - mainRadius,
                offsetY - mainRadius,
                _mainDiameter,
                _mainDiameter);

            _menuCircles.Clear();
            foreach (var center in _menuCenters)
            {
                _menuCircles.Add(new Rectangle(
                    center.X - _expandedScreenBounds.Left - menuRadius,
                    center.Y - _expandedScreenBounds.Top - menuRadius,
                    _menuDiameter,
                    _menuDiameter));
            }
        }

        private void OnHoverTimerTick(object? sender, EventArgs e)
        {
            if (!Visible || _dragging) return;

            var now = DateTime.UtcNow;
            if (now < _suppressHoverUntil) return;

            var cursor = Cursor.Position;
            var hoverArea = Rectangle.Inflate(_expandedScreenBounds, (int)Math.Round(12 * _scale), (int)Math.Round(12 * _scale));
            var inside = _expanded
                ? hoverArea.Contains(cursor) || _hoverIndex >= 0
                : IsInsideCircle(_mainCircleScreenBounds(), cursor);

            if (inside)
            {
                _lastInsideUtc = now;
                if (!_expanded) Expand();
            }
            else if (_expanded && (now - _lastInsideUtc).TotalMilliseconds >= 800)
            {
                LayoutCollapsed();
            }
        }

        private Rectangle _mainCircleScreenBounds()
        {
            var half = _mainDiameter / 2;
            return new Rectangle(
                _mainCenterScreen.X - half,
                _mainCenterScreen.Y - half,
                _mainDiameter,
                _mainDiameter);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            if (DateTime.UtcNow < _suppressHoverUntil) return;
            _lastInsideUtc = DateTime.UtcNow;
            if (!_expanded) Expand();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            if (_dragging)
            {
                var center = new Point(
                    Cursor.Position.X - _dragOffset.X,
                    Cursor.Position.Y - _dragOffset.Y);
                SetMainCenter(center);
                return;
            }

            if (_potentialDrag)
            {
                if (Math.Abs(Cursor.Position.X - _dragStartScreen.X) + Math.Abs(Cursor.Position.Y - _dragStartScreen.Y) > 4 * _scale)
                {
                    _dragging = true;
                    _potentialDrag = false;
                }
                else
                {
                    return;
                }
            }

            UpdateHover(e.Location);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);

            if (e.Button == MouseButtons.Right)
            {
                // 展开状态下右键主球也要能打开菜单；WS_EX_NOACTIVATE 下改为手动弹出
                if (HitTest(e.Location) >= -1) _contextMenu.Show(this, e.Location);
                return;
            }

            if (e.Button != MouseButtons.Left) return;

            var hit = HitTest(e.Location);
            if (hit != -1) return;

            _wasExpandedOnMouseDown = _expanded;
            _potentialDrag = true;
            _dragStartScreen = Cursor.Position;
            _dragOffset = new Point(
                Cursor.Position.X - _mainCenterScreen.X,
                Cursor.Position.Y - _mainCenterScreen.Y);
            Capture = true;
            LayoutCollapsed();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;

            var wasDragging = _dragging;
            _dragging = false;
            _potentialDrag = false;
            Capture = false;

            if (wasDragging)
            {
                _suppressHoverUntil = DateTime.UtcNow.AddMilliseconds(500);
                PositionChanged?.Invoke(this, EventArgs.Empty);
                return;
            }

            var hit = HitTest(e.Location);
            if (hit == -1)
            {
                if (_wasExpandedOnMouseDown)
                {
                    _suppressHoverUntil = DateTime.UtcNow.AddMilliseconds(800);
                    LayoutCollapsed();
                }
                else
                {
                    Expand();
                    _lastInsideUtc = DateTime.UtcNow;
                }
                return;
            }

            if (hit >= 0 && hit < _actions.Length)
            {
                var action = _actions[hit];
                LayoutCollapsed();
                _suppressHoverUntil = DateTime.UtcNow.AddMilliseconds(500);
                action.Invoke();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hoverIndex = -2;
            Invalidate();
        }
    }
}
