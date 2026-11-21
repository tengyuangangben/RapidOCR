// 文件名: ChatSession.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-21
// 功能描述: 单次 AI 会话的内存上下文管理，保存首轮截图与问答轮次，
//           按用户配置的 token 上限裁剪历史，不写入任何磁盘文件
// 作用域: RapidOCR.Win 模块内部
// 依赖关系: LlmService 中的 ChatMessage / ChatImage

using System;
using System.Collections.Generic;

namespace RapidOCR.Win.Core
{
    /// <summary>粗略 token 估算器。中文按 1 字 1 token，其余按 4 字符 1 token 估算。</summary>
    internal static class TokenEstimator
    {
        public static int Estimate(string? text)
        {
            if (string.IsNullOrEmpty(text)) return 0;

            var cjkCount = 0;
            var otherCount = 0;
            foreach (var character in text)
            {
                if (character >= 0x2E80) cjkCount++;
                else otherCount++;
            }
            return cjkCount + (otherCount + 3) / 4;
        }
    }

    /// <summary>
    /// 会话上下文仅保存在内存：首轮用户消息携带截图，后续追问按顺序拼接；
    /// 聊天窗口关闭后对象被丢弃，不做任何持久化。
    /// </summary>
    internal sealed class ChatSession
    {
        // 多模态图片的 token 占用按固定值估算，用于上下文裁剪
        private const int ImageTokenEstimate = 1200;
        private const int MessageOverheadTokens = 6;

        private readonly ChatImage _image;
        private readonly List<(string Question, string Answer)> _turns = new();

        public ChatSession(ChatImage image)
        {
            _image = image;
        }

        public int TurnCount => _turns.Count;

        /// <summary>
        /// 构造本次请求消息。超出上下文上限时从第二轮开始丢弃最早的问答，
        /// 始终保留带截图的首轮与当前提问。
        /// </summary>
        public IReadOnlyList<ChatMessage> BuildMessages(string question, int maxContextTokens, string systemPrompt)
        {
            var budget = Math.Max(1024, maxContextTokens);
            List<ChatMessage> messages;

            while (true)
            {
                messages = Build(question);
                if (Estimate(messages, systemPrompt) <= budget) break;
                if (_turns.Count <= 1) break;
                _turns.RemoveAt(1);
            }

            return messages;
        }

        /// <summary>请求成功后登记本轮问答。</summary>
        public void Commit(string question, string answer)
        {
            _turns.Add((question, answer));
        }

        /// <summary>窗口关闭时清空引用，帮助垃圾回收尽快释放图片与文本。</summary>
        public void Clear()
        {
            _turns.Clear();
        }

        private List<ChatMessage> Build(string question)
        {
            var messages = new List<ChatMessage>();

            if (_turns.Count == 0)
            {
                messages.Add(new ChatMessage("user", question, _image));
                return messages;
            }

            for (var index = 0; index < _turns.Count; index++)
            {
                var turn = _turns[index];
                // 截图只跟随首轮消息，避免重复传输大图
                messages.Add(new ChatMessage("user", turn.Question, index == 0 ? _image : null));
                messages.Add(new ChatMessage("assistant", turn.Answer));
            }

            messages.Add(new ChatMessage("user", question));
            return messages;
        }

        private static int Estimate(IReadOnlyList<ChatMessage> messages, string systemPrompt)
        {
            var total = TokenEstimator.Estimate(systemPrompt);
            foreach (var message in messages)
            {
                total += TokenEstimator.Estimate(message.Text) + MessageOverheadTokens;
                if (message.Image != null) total += ImageTokenEstimate;
            }
            return total;
        }
    }
}
