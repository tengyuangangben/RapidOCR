// 文件名: ChatBubbleControl.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-22
// 功能描述: AI 对话气泡控件。用户消息右对齐强调色气泡，AI 回复左对齐卡片气泡，
//           支持 Markdown 增量渲染、流式更新、复制与明暗主题
// 作用域: RapidOCR.Win 界面层（AI 解释窗口专用）
// 依赖关系: ThemeManager、MarkdownRenderer、AppIcon、GDI+

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RapidOCR.Win.UI
{
    internal sealed class ChatBubbleControl : Panel, IThemeAware
    {
        private const int WmSetRedraw = 0x000B;

        private readonly bool _isUser;
        private readonly RichTextBox _content = new();
        private readonly PictureBox? _avatar;
        private readonly LinkLabel _copyLink = new();
        private readonly System.Windows.Forms.Timer _copyTimer = new() { Interval = 1600 };
        private readonly MarkdownRenderer? _markdownRenderer;
        private readonly string _timeText = DateTime.Now.ToString("HH:mm");

        private string _raw = string.Empty;
        private bool _streaming;
        private int _availableWidth = 600;
        private Rectangle _bubbleBounds;
        private int _bubbleLeft;
        private int _bubbleWidth;

        private float UiScale => DeviceDpi > 0 ? DeviceDpi / 96F : 1F;

        public string RawText => _raw;

        public ChatBubbleControl(bool isUser, string text)
        {
            _isUser = isUser;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint
                | ControlStyles.UserPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw,
                true);
            BackColor = ThemeManager.Palette.Window;
            Margin = new Padding(0, (int)Math.Round(4 * UiScale), 0, (int)Math.Round(4 * UiScale));
            Height = (int)Math.Round(44 * UiScale);

            _content.BorderStyle = BorderStyle.None;
            _content.ReadOnly = true;
            _content.ScrollBars = RichTextBoxScrollBars.None;
            _content.WordWrap = true;
            _content.DetectUrls = true;
            _content.TabStop = false;
            _content.Font = new Font("Microsoft YaHei UI", 10F);
            _content.Tag = "custom";
            Controls.Add(_content);

            if (!isUser)
            {
                _avatar = new PictureBox
                {
                    Location = new Point(0, 0),
                    Size = new Size((int)Math.Round(32 * UiScale), (int)Math.Round(32 * UiScale)),
                    SizeMode = PictureBoxSizeMode.Zoom,
                    BackColor = ThemeManager.Palette.Window
                };
                _avatar.Image = AppIcon.CreateBitmap(64);
                Controls.Add(_avatar);
                _markdownRenderer = new MarkdownRenderer(_content);

                _copyLink.Text = "复制";
                _copyLink.AutoSize = true;
                _copyLink.TabStop = false;
                _copyLink.Cursor = Cursors.Hand;
                _copyLink.Tag = "accent";
                _copyLink.LinkBehavior = LinkBehavior.HoverUnderline;
                _copyLink.Font = new Font("Microsoft YaHei UI", 8.5F);
                _copyLink.Visible = false;
                _copyLink.Click += OnCopyClicked;
                Controls.Add(_copyLink);
                _copyLink.BringToFront();
            }

            _copyTimer.Tick += (_, __) =>
            {
                _copyTimer.Stop();
                _copyLink.Text = "复制";
            };

            ApplyTheme(ThemeManager.Palette);
            SetText(text, markdown: !isUser, streaming: false);
        }

        public void SetAvailableWidth(int width)
        {
            var scale = UiScale;
            _availableWidth = Math.Max((int)Math.Round(320 * scale), width);
            if (Width != _availableWidth) Width = _availableWidth;
            Reflow();
        }

        /// <summary>更新内容。AI 消息使用 Markdown 渲染，用户消息按纯文本展示。</summary>
        public void SetText(string text, bool markdown, bool streaming)
        {
            _raw = text ?? string.Empty;
            _streaming = streaming;

            if (_isUser || !markdown)
            {
                _content.Text = _raw;
                ResetScrollToTop();
            }
            else
            {
                RenderMarkdown();
            }

            Reflow();
        }

        public void SetStreaming(bool streaming)
        {
            if (_streaming == streaming) return;
            _streaming = streaming;
            Reflow();
        }

        private void RenderMarkdown()
        {
            if (_markdownRenderer == null) return;

            if (_content.IsHandleCreated) SendMessage(_content.Handle, WmSetRedraw, IntPtr.Zero, IntPtr.Zero);
            try
            {
                _content.Clear();
                _markdownRenderer.Append(_raw);
            }
            finally
            {
                if (_content.IsHandleCreated) SendMessage(_content.Handle, WmSetRedraw, (IntPtr)1, IntPtr.Zero);
                _content.Invalidate();
            }
            ResetScrollToTop();
        }

        /// <summary>Markdown 渲染会把光标移到末尾，这里强制回到开头，避免标题被滚出可视区。</summary>
        private void ResetScrollToTop()
        {
            if (!_content.IsHandleCreated) return;
            _content.SelectionStart = 0;
            _content.SelectionLength = 0;
            _content.ScrollToCaret();
        }

        private void Reflow()
        {
            var scale = UiScale;
            var available = Math.Max((int)Math.Round(320 * scale), _availableWidth);
            var maxBubble = Math.Max((int)Math.Round(220 * scale), (int)(available * (_isUser ? 0.74F : 0.82F)));

            if (_isUser)
            {
                var textWidth = MeasureMaxLineWidth(_raw);
                _bubbleWidth = Math.Min(maxBubble, Math.Max((int)Math.Round(150 * scale), textWidth + (int)Math.Round(36 * scale)));
            }
            else
            {
                _bubbleWidth = maxBubble;
            }

            var avatarSize = (int)Math.Round(32 * scale);
            if (_avatar != null)
            {
                _avatar.Size = new Size(avatarSize, avatarSize);
                _avatar.Location = new Point(0, 0);
            }

            _bubbleLeft = _isUser ? available - _bubbleWidth : (_avatar != null ? (int)Math.Round(42 * scale) : 0);
            var contentWidth = Math.Max((int)Math.Round(80 * scale), _bubbleWidth - (int)Math.Round(32 * scale));
            _content.Width = contentWidth;

            if (!IsHandleCreated)
            {
                try { CreateControl(); } catch { }
            }
            if (!_content.IsHandleCreated)
            {
                try { _content.CreateControl(); } catch { }
            }

            if (!_content.IsHandleCreated)
            {
                Height = (int)Math.Round(88 * scale);
                return;
            }

            var contentHeight = MeasureContentHeight();
            var metaHeight = (int)Math.Round(26 * scale);
            var copyHeight = !_isUser && !_streaming && _raw.Length > 0 ? (int)Math.Round(24 * scale) : 0;
            var bubbleHeight = (int)Math.Round(8 * scale) + metaHeight + contentHeight + copyHeight + (int)Math.Round(8 * scale);

            _bubbleBounds = new Rectangle(_bubbleLeft, 0, _bubbleWidth, bubbleHeight);
            _content.SetBounds(
                _bubbleLeft + (int)Math.Round(16 * scale),
                (int)Math.Round(8 * scale) + metaHeight,
                contentWidth,
                contentHeight);

            if (!_isUser)
            {
                _copyLink.Visible = copyHeight > 0;
                if (_copyLink.Visible)
                {
                    var linkWidth = Math.Max((int)Math.Round(40 * scale), _copyLink.PreferredWidth);
                    var linkHeight = Math.Max((int)Math.Round(20 * scale), _copyLink.PreferredHeight);
                    _copyLink.SetBounds(
                        _bubbleLeft + _bubbleWidth - linkWidth - (int)Math.Round(14 * scale),
                        (int)Math.Round(8 * scale) + metaHeight + contentHeight + 2,
                        linkWidth, linkHeight);
                }
            }

            Height = bubbleHeight + Margin.Vertical;
            Invalidate();
        }

        private int MeasureContentHeight()
        {
            var length = _content.TextLength;
            var scale = UiScale;
            if (length == 0) return _content.Font.Height + (int)Math.Round(8 * scale);

            // 临时放大高度并回到顶部，避免内部滚动导致字符坐标失真，再按最后一个字符位置精确测量
            var previousHeight = _content.Height;
            var previousSelectionStart = _content.SelectionStart;
            try
            {
                _content.Height = (int)Math.Round(4000 * scale);
                _content.SelectionStart = 0;
                _content.SelectionLength = 0;
                _content.ScrollToCaret();

                var position = _content.GetPositionFromCharIndex(length - 1);
                if (position.Y > 0)
                {
                    return position.Y + _content.Font.Height + (int)Math.Round(10 * scale);
                }
            }
            finally
            {
                _content.Height = previousHeight;
                _content.SelectionStart = Math.Min(previousSelectionStart, length);
                _content.SelectionLength = 0;
            }

            // 坐标不可用时按行数估算，宁可略高也不要裁切
            var lineCount = _content.GetLineFromCharIndex(length - 1) + 1;
            var lineHeight = TextRenderer.MeasureText(
                "Ag", _content.Font, new Size(4000, 4000),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Height;
            var factor = _isUser ? 1.05F : 1.32F;
            var extra = _isUser ? 12 : 32;
            return (int)Math.Round(lineCount * lineHeight * factor) + (int)Math.Round(extra * scale);
        }

        private int MeasureMaxLineWidth(string text)
        {
            var max = 0;
            foreach (var line in text.Replace("\r\n", "\n").Split('\n'))
            {
                var width = TextRenderer.MeasureText(
                    string.IsNullOrEmpty(line) ? " " : line,
                    _content.Font,
                    new Size(4000, 4000),
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width;
                if (width > max) max = width;
            }
            return max;
        }

        public void ApplyTheme(ThemePalette palette)
        {
            BackColor = palette.Window;
            if (_avatar != null)
            {
                _avatar.BackColor = palette.Window;
            }

            var bubbleColor = _isUser ? palette.Accent : palette.Card;
            _content.BackColor = bubbleColor;
            _content.ForeColor = _isUser ? palette.AccentText : palette.TextPrimary;

            _copyLink.LinkColor = palette.Accent;
            _copyLink.ActiveLinkColor = palette.AccentHover;
            _copyLink.VisitedLinkColor = palette.Accent;
            _copyLink.BackColor = bubbleColor;

            if (!_isUser && _raw.Length > 0) RenderMarkdown();
            Reflow();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var palette = ThemeManager.Palette;
            var bubbleColor = _isUser ? palette.Accent : palette.Card;

            using (var brush = new SolidBrush(BackColor))
            {
                e.Graphics.FillRectangle(brush, ClientRectangle);
            }

            if (_bubbleBounds.Width <= 0 || _bubbleBounds.Height <= 0) return;

            var scale = UiScale;
            using (var path = ThemeGeometry.RoundedRectangle(_bubbleBounds, Math.Max(6, (int)Math.Round(14 * scale))))
            using (var brush = new SolidBrush(bubbleColor))
            {
                e.Graphics.FillPath(brush, path);
                if (!_isUser)
                {
                    using var pen = new Pen(palette.CardBorder, Math.Max(1F, scale));
                    e.Graphics.DrawPath(pen, path);
                }
            }

            var metaText = _isUser
                ? "你 · " + _timeText
                : "AI · " + (_streaming ? "正在生成…" : _timeText);
            using var metaFont = new Font("Microsoft YaHei UI", 8F);
            TextRenderer.DrawText(
                e.Graphics,
                metaText,
                metaFont,
                new Rectangle(
                    _bubbleLeft + (int)Math.Round(16 * scale),
                    (int)Math.Round(6 * scale),
                    _bubbleWidth - (int)Math.Round(32 * scale),
                    (int)Math.Round(20 * scale)),
                _isUser ? palette.AccentText : palette.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        private void OnCopyClicked(object? sender, EventArgs e)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(_raw)) return;
                Clipboard.SetText(_raw);
                _copyLink.Text = "已复制";
                _copyTimer.Stop();
                _copyTimer.Start();
            }
            catch
            {
                // 剪贴板被占用时保持原状
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _copyTimer.Dispose();
                _markdownRenderer?.Dispose();
                if (_avatar?.Image != null)
                {
                    _avatar.Image.Dispose();
                    _avatar.Image = null;
                }
            }
            base.Dispose(disposing);
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int message, IntPtr wParam, IntPtr lParam);
    }
}
