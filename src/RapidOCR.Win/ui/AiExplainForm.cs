// 文件名: AiExplainForm.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-21
// 功能描述: AI 解释窗口，展示框选截图、接收问题并支持多轮追问；
//           对话仅保存在内存，窗口关闭即清空
// 作用域: RapidOCR.Win 界面层
// 依赖关系: LlmService、ChatSession、Config

using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using RapidOCR.Win.Core;

namespace RapidOCR.Win.UI
{
    internal sealed class AiExplainForm : Form
    {
        private readonly Config _config;
        private readonly LlmService _llmService = new();
        private readonly PictureBox _previewBox = new();
        private readonly RichTextBox _outputBox = new();
        private readonly MarkdownRenderer _markdownRenderer;
        private readonly TextBox _questionBox = new();
        private readonly Button _askButton = new();
        private readonly Label _statusLabel = new();
        private CancellationTokenSource _cancellation = new();

        private ChatSession _session;
        private Bitmap? _previewImage;
        private bool _busy;
        private bool _closed;

        public AiExplainForm(Config config, Bitmap screenshot)
        {
            _config = config;
            _session = new ChatSession(CreateChatImage(screenshot));

            Text = "AI 解释 - RapidOCR";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(780, 640);
            MinimumSize = new Size(620, 480);
            TopMost = true;
            Font = new Font("Microsoft YaHei UI", 9F);
            BackColor = Color.White;

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(10)
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 176));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));

            var previewPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(244, 246, 249),
                Padding = new Padding(6),
                Margin = new Padding(0, 0, 0, 8)
            };
            _previewBox.Dock = DockStyle.Fill;
            _previewBox.SizeMode = PictureBoxSizeMode.Zoom;
            _previewBox.BackColor = Color.FromArgb(244, 246, 249);
            _previewImage = new Bitmap(screenshot);
            _previewBox.Image = _previewImage;
            previewPanel.Controls.Add(_previewBox);

            _outputBox.Dock = DockStyle.Fill;
            _outputBox.ReadOnly = true;
            _outputBox.BackColor = Color.FromArgb(250, 251, 253);
            _outputBox.BorderStyle = BorderStyle.FixedSingle;
            _outputBox.DetectUrls = true;
            _outputBox.Font = new Font("Microsoft YaHei UI", 10F);
            _outputBox.Margin = new Padding(0, 0, 0, 8);
            _markdownRenderer = new MarkdownRenderer(_outputBox);
            AppendMessage("【提示】", "截图已就绪。输入问题后点击“提问”，可直接追问。关闭窗口后本次对话自动清空。", Color.FromArgb(90, 98, 110));

            var inputPanel = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 6) };
            var inputHint = new Label
            {
                Text = "问题（Ctrl+Enter 发送，留空则默认解释截图内容）",
                Dock = DockStyle.Top,
                Height = 20,
                ForeColor = Color.FromArgb(90, 98, 110)
            };
            _questionBox.Dock = DockStyle.Fill;
            _questionBox.Multiline = true;
            _questionBox.ScrollBars = ScrollBars.Vertical;
            _questionBox.Font = new Font("Microsoft YaHei UI", 10F);
            _questionBox.KeyDown += OnQuestionKeyDown;
            inputPanel.Controls.Add(_questionBox);
            inputPanel.Controls.Add(inputHint);

            var buttonPanel = new Panel { Dock = DockStyle.Fill };
            _statusLabel.AutoSize = false;
            _statusLabel.Dock = DockStyle.Fill;
            _statusLabel.ForeColor = Color.FromArgb(120, 128, 140);
            _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            _statusLabel.Text = BuildStatusText();
            _statusLabel.Padding = new Padding(2, 0, 0, 0);

            _askButton.Text = "提问";
            _askButton.Size = new Size(88, 32);
            _askButton.Dock = DockStyle.Right;
            _askButton.BackColor = Color.FromArgb(58, 110, 200);
            _askButton.ForeColor = Color.White;
            _askButton.FlatStyle = FlatStyle.Flat;
            _askButton.FlatAppearance.BorderSize = 0;
            _askButton.Click += (_, __) => _ = AskAsync();

            var closeButton = new Button
            {
                Text = "关闭",
                Size = new Size(70, 32),
                Dock = DockStyle.Right,
                FlatStyle = FlatStyle.Flat
            };
            closeButton.Click += (_, __) => Close();

            buttonPanel.Controls.Add(_statusLabel);
            buttonPanel.Controls.Add(_askButton);
            buttonPanel.Controls.Add(closeButton);

            layout.Controls.Add(previewPanel, 0, 0);
            layout.Controls.Add(_outputBox, 0, 1);
            layout.Controls.Add(inputPanel, 0, 2);
            layout.Controls.Add(buttonPanel, 0, 3);
            Controls.Add(layout);

            // 子控件全部就绪后再启用 DPI 缩放，保证行列尺寸与字体同步放大
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);

            FormClosed += OnFormClosedEvent;
            Shown += (_, __) => _questionBox.Focus();
        }

        /// <summary>热键再次按下时替换截图并开启一轮新的内存会话。</summary>
        public void ReplaceImage(Bitmap screenshot)
        {
            if (IsDisposed) return;

            // 取消上一张截图仍在途的请求，避免旧回答写入新会话
            try { _cancellation.Cancel(); } catch { }
            _cancellation = new CancellationTokenSource();
            _busy = false;
            _askButton.Enabled = true;

            var newPreview = new Bitmap(screenshot);
            _previewBox.Image = newPreview;
            _previewImage?.Dispose();
            _previewImage = newPreview;

            _session.Clear();
            _session = new ChatSession(CreateChatImage(screenshot));
            _outputBox.Clear();
            _questionBox.Clear();
            AppendMessage("【提示】", "截图已更新，之前的对话已清空。", Color.FromArgb(90, 98, 110));
            _statusLabel.Text = BuildStatusText();
            _questionBox.Focus();
        }

        private async Task AskAsync()
        {
            if (_busy) return;

            var question = _questionBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(question)) question = "请解释这张截图中的内容。";

            _busy = true;
            _askButton.Enabled = false;
            _statusLabel.Text = "正在请求 AI…";
            AppendMessage("【你】", question, Color.FromArgb(0, 102, 204));
            _questionBox.Clear();

            try
            {
                var messages = _session.BuildMessages(question, _config.AiMaxContextTokens, _config.AiSystemPrompt);
                var answer = await _llmService.SendAsync(_config, messages, _cancellation.Token);
                if (string.IsNullOrWhiteSpace(answer)) answer = "（模型未返回内容）";
                AppendMarkdownAnswer(answer);
                _session.Commit(question, answer);
            }
            catch (OperationCanceledException)
            {
                // 窗口关闭导致的取消，无需提示
            }
            catch (Exception exception)
            {
                AppendMessage("【错误】", exception.Message, Color.Firebrick);
            }
            finally
            {
                _busy = false;
                if (!_closed && !IsDisposed)
                {
                    _askButton.Enabled = true;
                    _statusLabel.Text = BuildStatusText();
                    _questionBox.Focus();
                }
            }
        }

        private void OnQuestionKeyDown(object? sender, KeyEventArgs eventArgs)
        {
            if (eventArgs.KeyCode == Keys.Enter && eventArgs.Control)
            {
                eventArgs.SuppressKeyPress = true;
                _ = AskAsync();
            }
        }

        private void AppendMessage(string prefix, string content, Color color)
        {
            _outputBox.SelectionStart = _outputBox.TextLength;
            _outputBox.SelectionLength = 0;
            _outputBox.SelectionFont = _outputBox.Font;
            _outputBox.SelectionColor = color;
            _outputBox.AppendText(prefix + content + Environment.NewLine + Environment.NewLine);
            _outputBox.SelectionColor = _outputBox.ForeColor;
            _outputBox.ScrollToCaret();
        }

        /// <summary>AI 回答按 Markdown 渲染，标题、列表、代码块等会转为富文本样式。</summary>
        private void AppendMarkdownAnswer(string markdown)
        {
            _outputBox.SelectionStart = _outputBox.TextLength;
            _outputBox.SelectionLength = 0;
            _outputBox.SelectionFont = _outputBox.Font;
            _outputBox.SelectionColor = Color.FromArgb(0, 102, 204);
            _outputBox.AppendText("【AI】" + Environment.NewLine);
            _markdownRenderer.Append(markdown);
            _outputBox.SelectionStart = _outputBox.TextLength;
            _outputBox.SelectionLength = 0;
            _outputBox.SelectionFont = _outputBox.Font;
            _outputBox.SelectionColor = _outputBox.ForeColor;
            _outputBox.AppendText(Environment.NewLine);
            _outputBox.ScrollToCaret();
        }

        private string BuildStatusText()
        {
            return $"上下文上限 {_config.AiMaxContextTokens} token · 仅本次会话 · 关闭后自动清空";
        }

        private void OnFormClosedEvent(object? sender, FormClosedEventArgs eventArgs)
        {
            // 关闭即结束会话：取消在途请求并清空内存上下文
            _closed = true;
            _cancellation.Cancel();
            try { _markdownRenderer.Dispose(); } catch { }
            _session.Clear();
            _previewImage?.Dispose();
            _previewImage = null;
        }

        private static ChatImage CreateChatImage(Bitmap screenshot)
        {
            using var stream = new MemoryStream();
            screenshot.Save(stream, ImageFormat.Png);
            return new ChatImage("image/png", Convert.ToBase64String(stream.ToArray()));
        }
    }
}
