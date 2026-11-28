// 文件名: AiExplainForm.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-21（原始版本），2026-11-22 重构为气泡式流式对话
// 功能描述: AI 解释窗口外壳。支持截图与选中文字两种上下文，采用气泡式对话、
//           流式 Markdown 输出与明暗主题；聊天内容仅保存在内存
// 作用域: RapidOCR.Win 界面层
// 依赖关系: LlmService、ChatSession、ChatBubbleControl、ThemeManager

using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Windows.Forms;
using RapidOCR.Win.Core;

namespace RapidOCR.Win.UI
{
    internal sealed partial class AiExplainForm : Form, IThemeAware
    {
        private readonly Config _config;
        private readonly LlmService _llmService = new();

        private readonly Panel _headerPanel = new();
        private readonly PictureBox _logoBox = new();
        private readonly Label _titleLabel = new();
        private readonly Label _subtitleLabel = new();
        private readonly ThemedButton _clearButton = new();
        private readonly Panel _contextHost = new();
        private readonly ThemedCard _contextCard = new();
        private readonly PictureBox _contextThumb = new();
        private readonly Label _contextTypeLabel = new();
        private readonly Label _contextPreviewLabel = new();
        private readonly FlowLayoutPanel _transcript = new();
        private readonly Panel _composerHost = new();
        private readonly ThemedCard _composerCard = new();
        private readonly TextBox _questionBox = new();
        private readonly ThemedButton _sendButton = new();
        private readonly ThemedButton _stopButton = new();
        private readonly Label _composerHint = new();

        private ChatSession _session;
        private ChatImage? _contextImage;
        private string? _contextText;
        private Bitmap? _previewImage;
        private bool _closed;

        /// <summary>截图上下文。</summary>
        public AiExplainForm(Config config, Bitmap screenshot) : this(config)
        {
            SetContextImage(screenshot);
            ResetChat();
        }

        /// <summary>选中文字上下文。</summary>
        public AiExplainForm(Config config, string selectedText) : this(config)
        {
            SetContextText(selectedText);
            ResetChat();
        }

        private AiExplainForm(Config config)
        {
            _config = config;
            _session = new ChatSession(null, null);

            Text = "AI 解释 - RapidOCR";
            Icon = AppIcon.Small;
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(900, 740);
            MinimumSize = new Size(660, 560);
            TopMost = true;
            Font = new Font("Microsoft YaHei UI", 9.5F);
            BackColor = ThemeManager.Palette.Window;
            DoubleBuffered = true;

            BuildHeader();
            BuildContext();
            BuildTranscript();
            BuildComposer();

            // 停靠顺序：先 Fill，再 Bottom/Top；后添加的控件优先占位
            Controls.Add(_transcript);
            Controls.Add(_composerHost);
            Controls.Add(_contextHost);
            Controls.Add(_headerPanel);

            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);

            ThemeManager.Apply(this);
            ThemeManager.ThemeChanged += OnThemeChanged;
            FormClosed += OnFormClosedEvent;
            Shown += (_, __) =>
            {
                // AutoScale 完成后再按实际尺寸重排，避免位置被重复缩放
                LayoutHeader();
                LayoutContext();
                LayoutComposer();
                RelayoutBubbles();
                _questionBox.Focus();
            };
        }

        private void BuildHeader()
        {
            _headerPanel.Dock = DockStyle.Top;
            _headerPanel.Height = 66;
            _headerPanel.BackColor = ThemeManager.Palette.Window;
            _headerPanel.Paint += (_, e) =>
            {
                using var pen = new Pen(ThemeManager.Palette.Border);
                e.Graphics.DrawLine(pen, 0, _headerPanel.Height - 1, _headerPanel.Width, _headerPanel.Height - 1);
            };

            _logoBox.Location = new Point(20, 18);
            _logoBox.Size = new Size(32, 32);
            _logoBox.SizeMode = PictureBoxSizeMode.Zoom;
            _logoBox.BackColor = ThemeManager.Palette.Window;
            _logoBox.Image = AppIcon.CreateBitmap(128);

            _titleLabel.Text = "AI 解释";
            _titleLabel.AutoSize = true;
            _titleLabel.Location = new Point(62, 10);
            _titleLabel.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Bold);

            _subtitleLabel.AutoSize = true;
            _subtitleLabel.Location = new Point(64, 38);
            _subtitleLabel.Font = new Font("Microsoft YaHei UI", 8.5F);
            _subtitleLabel.Tag = "muted";

            _clearButton.Text = "清空对话";
            _clearButton.Size = new Size(92, 32);
            _clearButton.Subtle = false;
            _clearButton.Font = new Font("Microsoft YaHei UI", 9F);
            _clearButton.Click += (_, __) => ResetChat();

            _headerPanel.Controls.AddRange(new Control[]
            {
                _logoBox, _titleLabel, _subtitleLabel, _clearButton
            });
            _headerPanel.Resize += (_, __) => LayoutHeader();
            LayoutHeader();
        }

        private void LayoutHeader()
        {
            var scale = DeviceDpi / 96F;
            var margin = (int)Math.Round(20 * scale);
            _clearButton.Location = new Point(
                Math.Max(220, _headerPanel.ClientSize.Width - _clearButton.Width - margin),
                Math.Max(0, (_headerPanel.Height - _clearButton.Height) / 2));
        }

        private void BuildContext()
        {
            _contextHost.Dock = DockStyle.Top;
            _contextHost.Height = 88;
            _contextHost.Padding = new Padding(18, 8, 18, 8);
            _contextHost.BackColor = ThemeManager.Palette.Window;

            _contextCard.Dock = DockStyle.Fill;
            _contextCard.BackColor = ThemeManager.Palette.Card;

            _contextThumb.Location = new Point(14, 10);
            _contextThumb.Size = new Size(64, 48);
            _contextThumb.SizeMode = PictureBoxSizeMode.Zoom;
            _contextThumb.BackColor = ThemeManager.Palette.SurfaceAlt;
            _contextThumb.Visible = false;

            _contextTypeLabel.AutoSize = true;
            _contextTypeLabel.Location = new Point(90, 12);
            _contextTypeLabel.Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold);

            _contextPreviewLabel.AutoSize = false;
            _contextPreviewLabel.Location = new Point(90, 36);
            _contextPreviewLabel.Size = new Size(600, 24);
            _contextPreviewLabel.Font = new Font("Microsoft YaHei UI", 8.5F);
            _contextPreviewLabel.Tag = "muted";
            _contextPreviewLabel.AutoEllipsis = true;

            _contextCard.Controls.AddRange(new Control[]
            {
                _contextThumb, _contextTypeLabel, _contextPreviewLabel
            });
            _contextCard.Resize += (_, __) => LayoutContext();
            _contextHost.Controls.Add(_contextCard);
            LayoutContext();
        }

        private void LayoutContext()
        {
            var scale = DeviceDpi / 96F;
            var width = _contextCard.ClientSize.Width;
            var hasImage = _contextImage != null;
            _contextThumb.Visible = hasImage;
            if (hasImage)
            {
                _contextThumb.SetBounds(
                    (int)Math.Round(14 * scale), (int)Math.Round(10 * scale),
                    (int)Math.Round(64 * scale), (int)Math.Round(48 * scale));
                _contextTypeLabel.Location = new Point((int)Math.Round(92 * scale), (int)Math.Round(12 * scale));
                _contextPreviewLabel.Location = new Point((int)Math.Round(92 * scale), (int)Math.Round(36 * scale));
                _contextPreviewLabel.Size = new Size(
                    Math.Max((int)Math.Round(120 * scale), width - (int)Math.Round(108 * scale)),
                    (int)Math.Round(24 * scale));
            }
            else
            {
                _contextTypeLabel.Location = new Point((int)Math.Round(16 * scale), (int)Math.Round(10 * scale));
                _contextPreviewLabel.Location = new Point((int)Math.Round(16 * scale), (int)Math.Round(32 * scale));
                _contextPreviewLabel.Size = new Size(
                    Math.Max((int)Math.Round(120 * scale), width - (int)Math.Round(32 * scale)),
                    (int)Math.Round(38 * scale));
            }
        }

        private void BuildTranscript()
        {
            _transcript.Dock = DockStyle.Fill;
            _transcript.FlowDirection = FlowDirection.TopDown;
            _transcript.WrapContents = false;
            _transcript.AutoScroll = true;
            _transcript.Padding = new Padding(18, 8, 18, 8);
            _transcript.BackColor = ThemeManager.Palette.Window;
            _transcript.Resize += (_, __) => RelayoutBubbles();
            _transcript.Scroll += (_, __) =>
            {
                if (!_autoScrolling) _stickToBottom = IsNearTranscriptBottom();
            };
        }

        private void BuildComposer()
        {
            _composerHost.Dock = DockStyle.Bottom;
            _composerHost.Height = 122;
            _composerHost.Padding = new Padding(18, 8, 18, 12);
            _composerHost.BackColor = ThemeManager.Palette.Window;

            _composerCard.Dock = DockStyle.Fill;
            _composerCard.BackColor = ThemeManager.Palette.Card;

            _composerHint.Text = "Ctrl+Enter 发送 · 留空使用默认问题";
            _composerHint.AutoSize = true;
            _composerHint.Location = new Point(16, 68);
            _composerHint.Font = new Font("Microsoft YaHei UI", 8F);
            _composerHint.Tag = "muted";

            _questionBox.Multiline = true;
            _questionBox.BorderStyle = BorderStyle.None;
            _questionBox.ScrollBars = ScrollBars.None;
            _questionBox.Font = new Font("Microsoft YaHei UI", 10.5F);
            _questionBox.Tag = "custom";
            _questionBox.KeyDown += OnQuestionKeyDown;

            _sendButton.Text = "发送";
            _sendButton.Primary = true;
            _sendButton.Size = new Size(84, 36);
            _sendButton.Click += (_, __) => _ = AskAsync();

            _stopButton.Text = "停止";
            _stopButton.Danger = true;
            _stopButton.Size = new Size(84, 36);
            _stopButton.Visible = false;
            _stopButton.Click += (_, __) => CancelStreaming();

            _composerCard.Controls.AddRange(new Control[]
            {
                _questionBox, _sendButton, _stopButton, _composerHint
            });
            _composerCard.Resize += (_, __) => LayoutComposer();
            _composerHost.Controls.Add(_composerCard);
            LayoutComposer();
        }

        private void LayoutComposer()
        {
            var scale = DeviceDpi / 96F;
            var width = _composerCard.ClientSize.Width;
            var height = _composerCard.ClientSize.Height;
            var buttonLeft = Math.Max((int)Math.Round(120 * scale), width - (int)Math.Round(100 * scale));
            _questionBox.SetBounds(
                (int)Math.Round(16 * scale), (int)Math.Round(12 * scale),
                Math.Max((int)Math.Round(120 * scale), buttonLeft - (int)Math.Round(28 * scale)),
                Math.Max((int)Math.Round(36 * scale), height - (int)Math.Round(40 * scale)));
            _sendButton.Location = new Point(buttonLeft, (int)Math.Round(10 * scale));
            _stopButton.Location = new Point(buttonLeft, (int)Math.Round(10 * scale));
            _composerHint.Location = new Point(
                (int)Math.Round(16 * scale),
                Math.Max((int)Math.Round(10 * scale), height - (int)Math.Round(24 * scale)));
        }

        private void OnQuestionKeyDown(object? sender, KeyEventArgs eventArgs)
        {
            if (eventArgs.KeyCode == Keys.Enter && eventArgs.Control)
            {
                eventArgs.SuppressKeyPress = true;
                _ = AskAsync();
            }
        }

        private void OnThemeChanged(object? sender, EventArgs e)
        {
            ThemeManager.Apply(this);
        }

        public void ApplyTheme(ThemePalette palette)
        {
            BackColor = palette.Window;
            ForeColor = palette.TextPrimary;
            _headerPanel.BackColor = palette.Window;
            _contextHost.BackColor = palette.Window;
            _transcript.BackColor = palette.Window;
            _composerHost.BackColor = palette.Window;
            _logoBox.BackColor = palette.Window;
            _contextThumb.BackColor = palette.SurfaceAlt;
            _questionBox.BackColor = palette.Card;
            _questionBox.ForeColor = palette.TextPrimary;
            _headerPanel.Invalidate();
        }

        private void SetContextImage(Bitmap screenshot)
        {
            _contextText = null;
            _contextImage = CreateChatImage(screenshot);

            _previewImage?.Dispose();
            _previewImage = new Bitmap(screenshot);
            _contextThumb.Image = _previewImage;
            _contextThumb.Visible = true;
            _contextTypeLabel.Text = "截图上下文";
            _contextPreviewLabel.Text = "已载入屏幕截图，可针对图片内容提问。";
            LayoutContext();
            UpdateSubtitle();
        }

        private void SetContextText(string selectedText)
        {
            _contextText = selectedText.Trim();
            _contextImage = null;
            _previewImage?.Dispose();
            _previewImage = null;
            _contextThumb.Image = null;
            _contextThumb.Visible = false;
            _contextTypeLabel.Text = "选中文字";
            var preview = _contextText.Replace("\r", " ").Replace("\n", " ").Trim();
            if (preview.Length > 180) preview = preview.Substring(0, 180) + "…";
            _contextPreviewLabel.Text = preview;
            LayoutContext();
            UpdateSubtitle();
        }

        public void ReplaceImage(Bitmap screenshot)
        {
            if (IsDisposed) return;
            CancelStreaming();
            SetContextImage(screenshot);
            ResetChat();
        }

        public void ReplaceTextContext(string selectedText)
        {
            if (IsDisposed) return;
            CancelStreaming();
            SetContextText(selectedText);
            ResetChat();
        }

        private void UpdateSubtitle(string? status = null)
        {
            var mode = _contextImage != null ? "截图上下文" : "选中文字";
            var model = string.IsNullOrWhiteSpace(_config.AiModel) ? "未配置模型" : _config.AiModel;
            _subtitleLabel.Text = string.IsNullOrEmpty(status)
                ? $"{mode} · {model} · 仅本次会话"
                : $"{status} · {model}";
        }

        private void OnFormClosedEvent(object? sender, FormClosedEventArgs eventArgs)
        {
            _closed = true;
            CancelStreaming();
            ThemeManager.ThemeChanged -= OnThemeChanged;
            _session.Clear();
            _previewImage?.Dispose();
            _previewImage = null;
            if (_logoBox.Image != null)
            {
                _logoBox.Image.Dispose();
                _logoBox.Image = null;
            }
        }

        private static ChatImage CreateChatImage(Bitmap screenshot)
        {
            using var stream = new MemoryStream();
            screenshot.Save(stream, ImageFormat.Png);
            return new ChatImage("image/png", Convert.ToBase64String(stream.ToArray()));
        }
    }
}
