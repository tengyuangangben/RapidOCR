// 文件名: LlmService.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-21
// 功能描述: LLM 对话客户端，统一支持模联平台（OpenAI 兼容）、自定义 OpenAI 兼容接口
//           与自定义 Anthropic 兼容接口，支持图片输入（多模态）
// 作用域: RapidOCR.Win 模块内部
// 依赖关系: System.Net.Http、System.Text.Json

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace RapidOCR.Win.Core
{
    /// <summary>随消息一起发送的截图，使用 base64 以兼容两种协议。</summary>
    internal sealed record ChatImage(string MediaType, string Base64);

    /// <summary>一条对话消息。Image 仅附加在首条用户消息上。</summary>
    internal sealed record ChatMessage(string Role, string Text, ChatImage? Image = null);

    internal sealed partial class LlmService
    {
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(180) };

        /// <summary>
        /// 发送对话请求并返回助手回复文本。历史裁剪由 ChatSession 负责，本方法只做协议适配。
        /// </summary>
        public async Task<string> SendAsync(Config config, IReadOnlyList<ChatMessage> messages, CancellationToken cancellationToken)
        {
            var provider = NormalizeProvider(config.AiProvider);
            var baseUrl = provider == "platform" ? config.PlatformBaseUrl : config.AiBaseUrl;
            var apiKey = provider == "platform" ? config.PlatformApiKey : config.AiApiKey;
            var protocol = provider == "anthropic" ? "anthropic" : "openai";

            if (string.IsNullOrWhiteSpace(baseUrl))
                throw new InvalidOperationException(provider == "platform"
                    ? "未配置平台接口地址，请先在设置中填写。"
                    : "未配置 AI 接口地址，请先在设置中填写。");
            if (string.IsNullOrWhiteSpace(apiKey))
                throw new InvalidOperationException(provider == "platform"
                    ? "未配置平台 API Key，请先在设置中填写。"
                    : "未配置 AI API Key，请先在设置中填写。");
            if (string.IsNullOrWhiteSpace(config.AiModel))
                throw new InvalidOperationException("未配置 AI 模型名称，请先在设置中填写。");

            var systemPrompt = string.IsNullOrWhiteSpace(config.AiSystemPrompt)
                ? Config.DefaultSystemPrompt
                : config.AiSystemPrompt;

            return protocol == "anthropic"
                ? await SendAnthropicAsync(baseUrl, apiKey, config.AiModel, systemPrompt, messages, cancellationToken).ConfigureAwait(false)
                : await SendOpenAiAsync(baseUrl, apiKey, config.AiModel, systemPrompt, messages, cancellationToken).ConfigureAwait(false);
        }

        private static async Task<string> SendOpenAiAsync(
            string baseUrl,
            string apiKey,
            string model,
            string systemPrompt,
            IReadOnlyList<ChatMessage> messages,
            CancellationToken cancellationToken)
        {
            var endpoint = ResolveOpenAiEndpoint(baseUrl);
            var payloadMessages = new List<Dictionary<string, object?>>();
            if (!string.IsNullOrWhiteSpace(systemPrompt))
                payloadMessages.Add(new Dictionary<string, object?> { ["role"] = "system", ["content"] = systemPrompt });

            foreach (var message in messages)
            {
                payloadMessages.Add(new Dictionary<string, object?>
                {
                    ["role"] = message.Role,
                    ["content"] = BuildOpenAiContent(message)
                });
            }

            var payload = new Dictionary<string, object?>
            {
                ["model"] = model,
                ["messages"] = payloadMessages
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

            using var response = await Http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException(DescribeHttpError(response.StatusCode, body));

            return ParseOpenAiContent(body);
        }

        private static async Task<string> SendAnthropicAsync(
            string baseUrl,
            string apiKey,
            string model,
            string systemPrompt,
            IReadOnlyList<ChatMessage> messages,
            CancellationToken cancellationToken)
        {
            var endpoint = ResolveAnthropicEndpoint(baseUrl);
            var payloadMessages = new List<Dictionary<string, object?>>();
            foreach (var message in messages)
            {
                payloadMessages.Add(new Dictionary<string, object?>
                {
                    ["role"] = message.Role,
                    ["content"] = BuildAnthropicContent(message)
                });
            }

            var payload = new Dictionary<string, object?>
            {
                ["model"] = model,
                ["max_tokens"] = 4096,
                ["messages"] = payloadMessages
            };
            if (!string.IsNullOrWhiteSpace(systemPrompt)) payload["system"] = systemPrompt;

            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
            };
            // 同时带上两种鉴权头，兼容 Anthropic 官方与常见兼容网关
            request.Headers.TryAddWithoutValidation("x-api-key", apiKey);
            request.Headers.TryAddWithoutValidation("anthropic-version", "2023-06-01");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

            using var response = await Http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException(DescribeHttpError(response.StatusCode, body));

            return ParseAnthropicContent(body);
        }

        /// <summary>
        /// OpenAI 消息内容：纯文本直接传字符串，带图时使用 text + image_url 数组，
        /// 图片以 data URL 传输，与 asr-sdk-python 的用法完全一致。
        /// </summary>
        private static object BuildOpenAiContent(ChatMessage message)
        {
            if (message.Image == null) return message.Text;

            return new object[]
            {
                new Dictionary<string, object?> { ["type"] = "text", ["text"] = message.Text },
                new Dictionary<string, object?>
                {
                    ["type"] = "image_url",
                    ["image_url"] = new Dictionary<string, object?>
                    {
                        ["url"] = $"data:{message.Image.MediaType};base64,{message.Image.Base64}"
                    }
                }
            };
        }

        /// <summary>Anthropic 消息内容：图片使用 base64 source 块，且图片放在文本之前。</summary>
        private static object BuildAnthropicContent(ChatMessage message)
        {
            if (message.Image == null) return message.Text;

            return new object[]
            {
                new Dictionary<string, object?>
                {
                    ["type"] = "image",
                    ["source"] = new Dictionary<string, object?>
                    {
                        ["type"] = "base64",
                        ["media_type"] = message.Image.MediaType,
                        ["data"] = message.Image.Base64
                    }
                },
                new Dictionary<string, object?> { ["type"] = "text", ["text"] = message.Text }
            };
        }

        private static string ParseOpenAiContent(string body)
        {
            try
            {
                using var document = JsonDocument.Parse(body);
                if (!document.RootElement.TryGetProperty("choices", out var choices)
                    || choices.ValueKind != JsonValueKind.Array
                    || choices.GetArrayLength() == 0)
                    throw new InvalidOperationException("AI 服务未返回有效回复。");

                var message = choices[0].GetProperty("message");
                if (!message.TryGetProperty("content", out var content)) return string.Empty;

                if (content.ValueKind == JsonValueKind.String)
                    return content.GetString() ?? string.Empty;

                if (content.ValueKind == JsonValueKind.Array)
                {
                    var builder = new StringBuilder();
                    foreach (var block in content.EnumerateArray())
                    {
                        if (block.TryGetProperty("text", out var text))
                            builder.Append(text.GetString());
                    }
                    return builder.ToString();
                }

                return string.Empty;
            }
            catch (JsonException)
            {
                throw new InvalidOperationException("AI 服务返回内容无法解析。");
            }
            catch (KeyNotFoundException)
            {
                throw new InvalidOperationException("AI 服务返回格式异常。");
            }
        }

        private static string ParseAnthropicContent(string body)
        {
            try
            {
                using var document = JsonDocument.Parse(body);
                if (!document.RootElement.TryGetProperty("content", out var content)
                    || content.ValueKind != JsonValueKind.Array)
                    throw new InvalidOperationException("AI 服务未返回有效回复。");

                var builder = new StringBuilder();
                foreach (var block in content.EnumerateArray())
                {
                    if (block.TryGetProperty("type", out var type)
                        && type.GetString() == "text"
                        && block.TryGetProperty("text", out var text))
                    {
                        builder.Append(text.GetString());
                    }
                }
                return builder.ToString();
            }
            catch (JsonException)
            {
                throw new InvalidOperationException("AI 服务返回内容无法解析。");
            }
        }

        private static string NormalizeProvider(string? provider)
        {
            var normalized = (provider ?? string.Empty).Trim().ToLowerInvariant();
            return normalized is "openai" or "anthropic" ? normalized : "platform";
        }

        /// <summary>兼容用户填写根地址、/v1 或完整端点三种形式。</summary>
        private static string ResolveOpenAiEndpoint(string baseUrl)
        {
            var url = baseUrl.Trim().TrimEnd('/');
            if (url.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase)) return url;
            if (url.EndsWith("/v1", StringComparison.OrdinalIgnoreCase)) return url + "/chat/completions";
            return url + "/v1/chat/completions";
        }

        private static string ResolveAnthropicEndpoint(string baseUrl)
        {
            var url = baseUrl.Trim().TrimEnd('/');
            if (url.EndsWith("/messages", StringComparison.OrdinalIgnoreCase)) return url;
            if (url.EndsWith("/v1", StringComparison.OrdinalIgnoreCase)) return url + "/messages";
            return url + "/v1/messages";
        }

        private static string DescribeHttpError(HttpStatusCode statusCode, string body)
        {
            var detail = ExtractErrorDetail(body);
            return statusCode switch
            {
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "API Key 无效或无权限：" + detail,
                HttpStatusCode.NotFound => "模型或接口不存在，请检查地址与模型名称：" + detail,
                HttpStatusCode.TooManyRequests => "请求过于频繁或已限流，请稍后重试：" + detail,
                HttpStatusCode.BadRequest => "AI 请求参数有误：" + detail,
                _ when (int)statusCode >= 500 => "AI 服务暂时不可用：" + detail,
                _ => $"AI 请求失败（HTTP {(int)statusCode}）：" + detail
            };
        }

        private static string ExtractErrorDetail(string body)
        {
            try
            {
                using var document = JsonDocument.Parse(body);
                var root = document.RootElement;
                if (root.TryGetProperty("detail", out var detail)) return detail.ToString();
                if (root.TryGetProperty("error", out var error))
                {
                    if (error.ValueKind == JsonValueKind.String) return error.GetString() ?? body;
                    if (error.TryGetProperty("message", out var message)) return message.GetString() ?? body;
                }
            }
            catch { }
            return body.Length > 300 ? body.Substring(0, 300) : body;
        }
    }
}
