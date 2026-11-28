// 文件名: AiExplainForm.Chat.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-22
// 功能描述: AI 解释窗口的对话逻辑：气泡管理、流式接收与增量 Markdown 渲染、
//           停止生成、会话提交与滚动跟随
// 作用域: RapidOCR.Win 界面层（AI 解释窗口专用）
// 依赖关系: AiExplainForm 外壳、ChatBubbleControl、LlmService、ChatSession

using System;
using System.Drawing;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using RapidOCR.Win.Core;

namespace RapidOCR.Win.UI
{
    internal sealed partial class AiExplainForm
    {
        private readonly System.Windows.Forms.Timer _streamTimer = new() { Interval = 140 };
        private readonly object _streamLock = new();
        private readonly StringBuilder _streamBuffer = new();

        private CancellationTokenSource _cancellation = new();
        private ChatBubbleControl? _answerBubble;
        private string _activeQuestion = string.Empty;
        private bool _busy;
        private int _renderedLength;
        private int _streamGeneration;
        private bool _stickToBottom = true;
        private bool _autoScrolling;

        /// <summary>清空当前对话并重新建立内存会话，保留当前上下文。</summary>
        private void ResetChat()
        {
            CancelStreaming();
            _streamGeneration++;

            _session = new ChatSession(_contextImage, _contextText);
            _busy = false;
            _answerBubble = null;
            _stickToBottom = true;
            _sendButton.Enabled = true;
            _stopButton.Visible = false;
            _questionBox.Clear();
            lock (_streamLock) _streamBuffer.Clear();
            _renderedLength = 0;

            _transcript.SuspendLayout();
            while (_transcript.Controls.Count > 0)
            {
                var control = _transcript.Controls[0];
                _transcript.Controls.RemoveAt(0);
                control.Dispose();
            }
            _transcript.ResumeLayout();

            var hint = _contextImage != null
                ? "截图已载入。输入问题后按 Ctrl+Enter 发送，可继续追问。"
                : "选中文字已载入。输入问题后按 Ctrl+Enter 发送，可继续追问。";
            AddBubble(isUser: false, hint, markdown: true);
            UpdateSubtitle();
            if (!_closed && !IsDisposed) _questionBox.Focus();
        }

        private async Task AskAsync()
        {
            if (_busy || _closed || IsDisposed) return;

            var question = _questionBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(question))
            {
                question = _contextImage != null
                    ? "请解释这张截图中的内容。"
                    : "请解释这段文字的含义。";
            }

            _questionBox.Clear();
            _stickToBottom = true;
            AddBubble(isUser: true, question, markdown: false);

            var answer = new ChatBubbleControl(false, string.Empty);
            _transcript.Controls.Add(answer);
            answer.SetAvailableWidth(CalculateBubbleWidth());
            answer.SetText(string.Empty, markdown: true, streaming: true);
            _answerBubble = answer;
            _transcript.PerformLayout();
            ScrollToBottom(answer);

            _activeQuestion = question;
            _busy = true;
            _sendButton.Enabled = false;
            _stopButton.Visible = true;
            _renderedLength = 0;
            lock (_streamLock) _streamBuffer.Clear();

            var messages = _session.BuildMessages(question, _config.AiMaxContextTokens, _config.AiSystemPrompt);
            _cancellation = new CancellationTokenSource();
            var generation = ++_streamGeneration;

            _streamTimer.Tick -= OnStreamTick;
            _streamTimer.Tick += OnStreamTick;
            _streamTimer.Start();
            UpdateSubtitle("正在生成…");

            try
            {
                await _llmService.StreamAsync(
                    _config,
                    messages,
                    AppendStreamDelta,
                    _cancellation.Token);
                FinishStreaming(generation, error: null, canceled: false);
            }
            catch (OperationCanceledException)
            {
                FinishStreaming(generation, error: null, canceled: true);
            }
            catch (Exception exception)
            {
                FinishStreaming(generation, exception.Message, canceled: false);
            }
        }

        private void AppendStreamDelta(string delta)
        {
            if (string.IsNullOrEmpty(delta)) return;
            lock (_streamLock) _streamBuffer.Append(delta);
        }

        private void OnStreamTick(object? sender, EventArgs e)
        {
            if (_answerBubble == null || _answerBubble.IsDisposed) return;

            string text;
            lock (_streamLock)
            {
                if (_streamBuffer.Length == _renderedLength) return;
                _renderedLength = _streamBuffer.Length;
                text = _streamBuffer.ToString();
            }

            _answerBubble.SetText(text, markdown: true, streaming: true);
            _transcript.PerformLayout();
            ScrollToBottom(_answerBubble);
        }

        private void FinishStreaming(int generation, string? error, bool canceled)
        {
            _streamTimer.Stop();
            if (generation != _streamGeneration || _closed || IsDisposed) return;

            string final;
            lock (_streamLock) final = _streamBuffer.ToString();

            var hasContent = !string.IsNullOrWhiteSpace(final);
            if (!hasContent)
            {
                final = canceled
                    ? "（已停止生成）"
                    : string.IsNullOrEmpty(error) ? "（模型未返回内容）" : "（生成失败）";
            }

            if (_answerBubble is { IsDisposed: false })
            {
                _answerBubble.SetText(final, markdown: true, streaming: false);
            }

            if (hasContent)
            {
                _session.Commit(_activeQuestion, final);
            }

            _busy = false;
            _sendButton.Enabled = true;
            _stopButton.Visible = false;
            UpdateSubtitle(canceled ? "已停止生成" : null);
            if (!string.IsNullOrEmpty(error))
            {
                AddBubble(isUser: false, "请求失败：" + error, markdown: false);
            }

            _transcript.PerformLayout();
            if (_answerBubble != null) ScrollToBottom(_answerBubble);
            if (!_closed) _questionBox.Focus();
        }

        private void CancelStreaming()
        {
            try { _cancellation.Cancel(); } catch { }
            _streamTimer.Stop();
        }

        private ChatBubbleControl AddBubble(bool isUser, string text, bool markdown)
        {
            var bubble = new ChatBubbleControl(isUser, text);
            _transcript.Controls.Add(bubble);
            bubble.SetAvailableWidth(CalculateBubbleWidth());
            bubble.SetText(text, markdown, streaming: false);
            _transcript.PerformLayout();
            ScrollToBottom(bubble);
            return bubble;
        }

        private int CalculateBubbleWidth()
        {
            return Math.Max(
                320,
                _transcript.ClientSize.Width - _transcript.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth - 8);
        }

        private void RelayoutBubbles()
        {
            var width = CalculateBubbleWidth();
            foreach (Control control in _transcript.Controls)
            {
                if (control is ChatBubbleControl bubble) bubble.SetAvailableWidth(width);
            }
            _transcript.PerformLayout();
        }

        private void ScrollToBottom(Control? target)
        {
            if (!_stickToBottom) return;
            ScrollTranscriptToBottom();
        }

        /// <summary>把会话区滚动到最底部，让流式新增内容始终可见。</summary>
        private void ScrollTranscriptToBottom()
        {
            _transcript.PerformLayout();
            var viewport = _transcript.ClientSize.Height;
            var content = _transcript.DisplayRectangle.Height;
            var target = Math.Max(0, content - viewport);

            _autoScrolling = true;
            try
            {
                _transcript.AutoScrollPosition = new Point(0, target);
            }
            finally
            {
                _autoScrolling = false;
            }
        }

        private bool IsNearTranscriptBottom()
        {
            var viewport = _transcript.ClientSize.Height;
            var content = _transcript.DisplayRectangle.Height;
            if (content <= viewport) return true;

            var offset = -_transcript.AutoScrollPosition.Y;
            var threshold = (int)Math.Round(28 * DeviceDpi / 96F);
            return offset + viewport >= content - threshold;
        }
    }
}
