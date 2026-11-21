// 文件名: TranslationPopupForm.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-21
// 功能描述: 翻译结果浮窗。支持拖拽移动、仅译文/原文对照两种显示方式；
//           原文对照模式按 OCR 行结构左右对齐展示，避免译文挤成一段
// 作用域: RapidOCR.Win 界面层
// 依赖关系: System.Windows.Forms、System.Drawing、user32.dll（拖动窗口）

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RapidOCR.Win.UI
{
    internal sealed partial class TranslationPopupForm : Form, IThemeAware
    {
        private const int WmNcLButtonDown = 0x00A1;
        private const int HtCaption = 0x0002;
        private const string StatusTip = "Esc 关闭 · 可拖动/缩放";

        private readonly List<string> _sourceLines;
        private readonly List<string> _translatedLines = new();
        private readonly bool _bilingual;
        private readonly string _targetLanguage;

        private readonly Panel _contentPanel = new();
        private readonly TextBox _textBox = new();
        private readonly Label _statusLabel = new();
        private readonly ThemedButton _copyButton = new();
        private readonly Panel _headerPanel = new();
        private readonly Panel _footerPanel;
        private readonly Font _cellFont = new("Microsoft YaHei UI", 10F);
        private readonly ThemedButton _closeButton = new();
        private TableLayoutPanel? _bilingualTable;
        private string _copyTarget = string.Empty;
        private bool _plainTextIsError;

        public TranslationPopupForm(IReadOnlyList<string> sourceLines, string targetLanguage, string displayMode)
        {
            _sourceLines = sourceLines.Count > 0 ? sourceLines.ToList() : new List<string>();
            _targetLanguage = string.IsNullOrWhiteSpace(targetLanguage) ? "中文" : targetLanguage;
            _bilingual = string.Equals(displayMode, "bilingual", StringComparison.OrdinalIgnoreCase);

            Icon = AppIcon.Load(32);
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            // 默认窗口先给较小尺寸，翻译结果返回后再按内容自动扩展
            Size = _bilingual ? new Size(520, 280) : new Size(400, 220);
            MinimumSize = new Size(340, 150);
            BackColor = Color.FromArgb(28, 32, 40);
            Padding = new Padding(1);
            Font = new Font("Microsoft YaHei UI", 9F);

            BuildHeader();
            BuildContent();
            BuildFooter();
            _footerPanel = BuildFooterPanel();

            Controls.Add(_contentPanel);
            Controls.Add(_footerPanel);
            Controls.Add(_headerPanel);

            // 无边框窗口自行处理边缘拖动缩放
            EnableResizeSupport();

            // 子控件全部就绪后再启用 DPI 缩放，避免只缩放窗体不缩放布局
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);

            ThemeManager.Apply(this);
            ThemeManager.ThemeChanged += OnThemeChanged;
            FormClosed += (_, __) => ThemeManager.ThemeChanged -= OnThemeChanged;

            KeyPreview = true;
            KeyDown += (_, eventArgs) =>
            {
                if (eventArgs.KeyCode == Keys.Escape) Close();
            };
        }

        private void OnThemeChanged(object? sender, EventArgs e)
        {
            ThemeManager.Apply(this);
        }

        public void ApplyTheme(ThemePalette palette)
        {
            BackColor = palette.Card;
            _contentPanel.BackColor = palette.Card;
            _headerPanel.BackColor = palette.SurfaceAlt;
            _footerPanel.BackColor = palette.Card;

            _textBox.BackColor = palette.Card;
            _textBox.ForeColor = _plainTextIsError ? palette.Error : palette.TextPrimary;

            _statusLabel.ForeColor = palette.TextSecondary;
            _statusLabel.Tag = "muted";
            _copyButton.Primary = true;
            _closeButton.Primary = false;

            if (_bilingualTable != null)
            {
                _bilingualTable.BackColor = palette.Card;
            }

            Invalidate(true);
        }

        private void BuildHeader()
        {
            _headerPanel.Dock = DockStyle.Top;
            _headerPanel.Height = 36;
            _headerPanel.BackColor = ThemeManager.Palette.SurfaceAlt;
            _headerPanel.Cursor = Cursors.SizeAll;
            _headerPanel.MouseDown += OnHeaderMouseDown;

            var titleLabel = new Label
            {
                Text = $"翻译 · {_targetLanguage} · {(_bilingual ? "原文对照" : "仅译文")}",
                ForeColor = ThemeManager.Palette.TextPrimary,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(12, 0, 0, 0),
                Cursor = Cursors.SizeAll
            };
            titleLabel.MouseDown += OnHeaderMouseDown;

            var dragHint = new Label
            {
                Text = "按住拖动",
                ForeColor = ThemeManager.Palette.TextMuted,
                Dock = DockStyle.Right,
                Width = 76,
                TextAlign = ContentAlignment.MiddleRight,
                Cursor = Cursors.SizeAll
            };
            dragHint.MouseDown += OnHeaderMouseDown;

            // 右上角关闭按钮，使用停靠布局避免高 DPI 或缩放后位置漂移
            _closeButton.Text = "×";
            _closeButton.Primary = false;
            _closeButton.Subtle = true;
            _closeButton.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold);
            _closeButton.Dock = DockStyle.Right;
            _closeButton.Width = 42;
            _closeButton.TabStop = false;
            _closeButton.Cursor = Cursors.Hand;
            _closeButton.Click += (_, __) => Close();

            // 先加 Fill，再加 Right：后添加的按钮优先占据右侧，关闭按钮始终贴在最右
            _headerPanel.Controls.Add(titleLabel);
            _headerPanel.Controls.Add(dragHint);
            _headerPanel.Controls.Add(_closeButton);
        }

        private void BuildContent()
        {
            _contentPanel.Dock = DockStyle.Fill;
            _contentPanel.AutoScroll = true;
            _contentPanel.Padding = new Padding(12, 6, 12, 6);
            _contentPanel.BackColor = ThemeManager.Palette.Card;

            _textBox.Dock = DockStyle.Fill;
            _textBox.Multiline = true;
            _textBox.ReadOnly = true;
            _textBox.ScrollBars = ScrollBars.Vertical;
            _textBox.BorderStyle = BorderStyle.None;
            _textBox.BackColor = ThemeManager.Palette.Card;
            _textBox.ForeColor = ThemeManager.Palette.TextPrimary;
            _textBox.Font = new Font("Microsoft YaHei UI", 11F);
            _textBox.Text = "翻译中…";
            _textBox.Tag = "custom";
            _contentPanel.Controls.Add(_textBox);
        }

        private void BuildFooter()
        {
            _copyButton.Text = "复制译文";
            _copyButton.Primary = true;
            _copyButton.Size = new Size(88, 30);
            _copyButton.Dock = DockStyle.Right;
            _copyButton.Cursor = Cursors.Hand;
            _copyButton.Enabled = false;
            _copyButton.Click += OnCopyClicked;

            _statusLabel.AutoSize = false;
            _statusLabel.Dock = DockStyle.Fill;
            _statusLabel.ForeColor = ThemeManager.Palette.TextSecondary;
            _statusLabel.Tag = "muted";
            _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            _statusLabel.Text = StatusTip;
        }

        private Panel BuildFooterPanel()
        {
            var footerPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 46,
                Padding = new Padding(12, 7, 12, 9)
            };
            footerPanel.Controls.Add(_statusLabel);
            footerPanel.Controls.Add(_copyButton);
            return footerPanel;
        }

        /// <summary>把浮窗放到选区或光标附近，并保证不超出当前屏幕工作区。</summary>
        public void ShowNear(Rectangle anchor)
        {
            // 先以透明状态显示，待 DPI 缩放完成后再按实际尺寸定位，避免闪到屏幕左上角
            Opacity = 0;
            Show();

            var screen = Screen.FromRectangle(anchor);
            var workingArea = screen.WorkingArea;

            var x = anchor.Right + 10;
            if (x + Width > workingArea.Right) x = anchor.Left - Width - 10;
            if (x < workingArea.Left) x = workingArea.Left + 8;

            var y = anchor.Top;
            if (y + Height > workingArea.Bottom) y = workingArea.Bottom - Height - 8;
            if (y < workingArea.Top) y = workingArea.Top + 8;

            Location = new Point(x, y);
            Opacity = 1;
            Activate();
        }

        /// <summary>按行填充译文。原文对照模式会按行生成左右两列，并按内容自动调整窗口大小。</summary>
        public void SetResult(IReadOnlyList<string> translatedLines)
        {
            if (IsDisposed) return;

            _translatedLines.Clear();
            _translatedLines.AddRange(translatedLines);
            _copyTarget = string.Join(Environment.NewLine, _translatedLines);
            _copyButton.Enabled = !string.IsNullOrWhiteSpace(_copyTarget);
            _statusLabel.Text = StatusTip;

            if (_bilingual)
            {
                FitBilingualView();
            }
            else
            {
                ShowPlainText(_copyTarget, Color.White);
            }
        }

        public void SetError(string message)
        {
            if (IsDisposed) return;

            _translatedLines.Clear();
            _copyTarget = string.Empty;
            _copyButton.Enabled = false;
            if (_bilingualTable != null)
            {
                _contentPanel.Controls.Remove(_bilingualTable);
                _bilingualTable.Dispose();
                _bilingualTable = null;
            }
            ShowPlainText("翻译失败：" + message, ThemeManager.Palette.Error, isError: true);
            _statusLabel.Text = "请检查平台配置或网络";
        }

        /// <summary>
        /// 构建左右对照表格。每行高度由左右文本中较高者决定，从而保持原文与译文的行对应关系。
        /// </summary>
        private void BuildBilingualLayout()
        {
            _textBox.Visible = false;
            if (_bilingualTable != null)
            {
                _contentPanel.Controls.Remove(_bilingualTable);
                _bilingualTable.Dispose();
                _bilingualTable = null;
            }

            var pairs = BuildLinePairs();
            var availableWidth = Math.Max(
                320,
                _contentPanel.ClientSize.Width - _contentPanel.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth - 4);
            var columnWidth = Math.Max(150, (availableWidth - 16) / 2);

            var table = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = ThemeManager.Palette.Card,
                Location = new Point(_contentPanel.Padding.Left, _contentPanel.Padding.Top),
                Width = columnWidth * 2 + 16,
                ColumnCount = 2,
                RowCount = pairs.Count + 1
            };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, columnWidth));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, columnWidth));
            // 表头使用自适应行高，避免高 DPI 下固定高度把「原文/译文」下半部分裁掉
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            table.Controls.Add(CreateHeaderLabel("原文"), 0, 0);
            table.Controls.Add(CreateHeaderLabel("译文"), 1, 0);

            for (var index = 0; index < pairs.Count; index++)
            {
                var pair = pairs[index];
                var row = index + 1;
                table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                table.Controls.Add(CreateCellLabel(pair.Original, columnWidth, "muted"), 0, row);
                table.Controls.Add(CreateCellLabel(pair.Translated, columnWidth, null), 1, row);
            }

            _bilingualTable = table;
            _contentPanel.Controls.Add(table);
            table.BringToFront();
            // 表格及其单元格也支持拖动窗口边缘调整大小
            HookResize(table);
            foreach (Control cell in table.Controls) HookResize(cell);
            _statusLabel.Text = StatusTip;
        }

        private List<(string Original, string Translated)> BuildLinePairs()
        {
            if (_translatedLines.Count == _sourceLines.Count)
            {
                var pairs = new List<(string, string)>();
                for (var index = 0; index < _sourceLines.Count; index++)
                    pairs.Add((_sourceLines[index], _translatedLines[index]));
                return pairs;
            }

            // 批量翻译无法按行对齐时，退化为整段左右对照
            var originalText = string.Join(" ", _sourceLines.Where(line => !string.IsNullOrWhiteSpace(line)));
            var translatedText = string.Join(Environment.NewLine, _translatedLines);
            return new List<(string, string)> { (originalText, translatedText) };
        }

        private static Label CreateHeaderLabel(string text)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                ForeColor = ThemeManager.Palette.TextMuted,
                Tag = "muted",
                Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold),
                Margin = new Padding(4, 2, 4, 6)
            };
        }

        private Label CreateCellLabel(string text, int columnWidth, string? role)
        {
            return new Label
            {
                Text = string.IsNullOrEmpty(text) ? " " : text,
                AutoSize = true,
                MaximumSize = new Size(columnWidth - 10, 0),
                ForeColor = role == "muted"
                    ? ThemeManager.Palette.TextSecondary
                    : ThemeManager.Palette.TextPrimary,
                Tag = role,
                Font = _cellFont,
                Margin = new Padding(4, 3, 4, 3)
            };
        }

        private void OnHeaderMouseDown(object? sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            // 鼠标位于窗口边缘时交给缩放逻辑，避免拖动与缩放同时触发
            if (HitTestEdges() != ResizeEdges.None) return;
            ReleaseCapture();
            SendMessage(Handle, WmNcLButtonDown, (IntPtr)HtCaption, IntPtr.Zero);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            ApplyRoundedRegion();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            ApplyRoundedRegion();
        }

        /// <summary>给无边框浮窗加圆角，视觉更接近系统浮层。</summary>
        private void ApplyRoundedRegion()
        {
            if (ClientSize.Width <= 0 || ClientSize.Height <= 0) return;
            const int radius = 10;
            using var path = new GraphicsPath();
            var width = ClientSize.Width;
            var height = ClientSize.Height;
            path.AddArc(0, 0, radius * 2, radius * 2, 180, 90);
            path.AddArc(width - radius * 2, 0, radius * 2, radius * 2, 270, 90);
            path.AddArc(width - radius * 2, height - radius * 2, radius * 2, radius * 2, 0, 90);
            path.AddArc(0, height - radius * 2, radius * 2, radius * 2, 90, 90);
            path.CloseFigure();
            var previousRegion = Region;
            Region = new Region(path);
            previousRegion?.Dispose();
        }

        private void OnCopyClicked(object? sender, EventArgs e)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(_copyTarget)) return;
                Clipboard.SetText(_copyTarget);
                _statusLabel.Text = "已复制到剪贴板";
            }
            catch
            {
                _statusLabel.Text = "复制失败";
            }
        }

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int message, IntPtr wParam, IntPtr lParam);
    }
}
