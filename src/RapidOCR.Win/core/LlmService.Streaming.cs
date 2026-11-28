// 文件名: LlmService.Streaming.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-22
// 功能描述: LLM 流式回复。直接解析 OpenAI / Anthropic 的 SSE 数据流，
//           通过回调实时输出增量文本；服务端不支持流式时自动回退普通请求
// 作用域: RapidOCR.Win 模块内部
// 依赖关系: System.Net.Http、System.Text.Json、LlmService

using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace RapidOCR.Win.Core
{
    internal sealed partial class LlmService
    {
        // 流式请求不设整体超时，由 CancellationToken 控制停止
        private static readonly HttpClient StreamHttp = new() { Timeout = Timeout.InfiniteTimeSpan };

        /// <summary>
        /// 流式发送对话请求。onDelta 可能在后台线程被调用，界面层需自行切换到 UI 线程。
        /// </summary>
        public async Task StreamAsync(
            Config config,
            IReadOnlyList<ChatMessage> messages,
            Action<string> onDelta,
            CancellationToken cancellationToken)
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

            var received = false;
            void Emit(string text)
            {
                if (string.IsNullOrEmpty(text)) return;
                received = true;
                onDelta(text);
            }

            try
            {
                if (protocol == "anthropic")
                {
                    await StreamAnthropicAsync(baseUrl, apiKey, config.AiModel, systemPrompt, messages, Emit, cancellationToken)
                        .ConfigureAwait(false);
                }
                else
                {
                    await StreamOpenAiAsync(baseUrl, apiKey, config.AiModel, systemPrompt, messages, Emit, cancellationToken)
                        .ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception streamError) when (!received)
            {
                // 部分网关不支持 stream 参数，回退为普通请求一次性返回
                var full = await SendAsync(config, messages, cancellationToken).ConfigureAwait(false);
                if (string.IsNullOrEmpty(full))
                    throw new InvalidOperationException("AI 服务未返回有效回复。", streamError);
                onDelta(full);
            }
        }

        private static async Task StreamOpenAiAsync(
            string baseUrl,
            string apiKey,
            string model,
            string systemPrompt,
            IReadOnlyList<ChatMessage> messages,
            Action<string> onDelta,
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
                ["messages"] = payloadMessages,
                ["stream"] = true
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));

            using var response = await StreamHttp
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                throw new InvalidOperationException(DescribeHttpError(response.StatusCode, errorBody));
            }

            if (!IsEventStream(response))
            {
                // 服务端忽略了 stream 参数，按普通响应解析
                var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                var content = ParseOpenAiContent(body);
                if (!string.IsNullOrEmpty(content)) onDelta(content);
                return;
            }

            using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            while (!reader.EndOfStream)
            {
                var line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
                if (line == null) break;
                if (line.Length == 0 || !line.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) continue;

                var data = line.Substring(5).Trim();
                if (data == "[DONE]") break;
                if (data.Length == 0) continue;

                var delta = ParseOpenAiDelta(data);
                if (delta != null) onDelta(delta);
            }
        }

        private static async Task StreamAnthropicAsync(
            string baseUrl,
            string apiKey,
            string model,
            string systemPrompt,
            IReadOnlyList<ChatMessage> messages,
            Action<string> onDelta,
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
                ["messages"] = payloadMessages,
                ["stream"] = true
            };
            if (!string.IsNullOrWhiteSpace(systemPrompt)) payload["system"] = systemPrompt;

            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
            };
            request.Headers.TryAddWithoutValidation("x-api-key", apiKey);
            request.Headers.TryAddWithoutValidation("anthropic-version", "2023-06-01");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));

            using var response = await StreamHttp
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                throw new InvalidOperationException(DescribeHttpError(response.StatusCode, errorBody));
            }

            if (!IsEventStream(response))
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                var content = ParseAnthropicContent(body);
                if (!string.IsNullOrEmpty(content)) onDelta(content);
                return;
            }

            using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            while (!reader.EndOfStream)
            {
                var line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
                if (line == null) break;
                if (line.Length == 0 || !line.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) continue;

                var data = line.Substring(5).Trim();
                if (data.Length == 0) continue;

                var (delta, finished) = ParseAnthropicStreamEvent(data);
                if (!string.IsNullOrEmpty(delta)) onDelta(delta);
                if (finished) break;
            }
        }

        private static bool IsEventStream(HttpResponseMessage response)
        {
            var mediaType = response.Content.Headers.ContentType?.MediaType;
            return string.Equals(mediaType, "text/event-stream", StringComparison.OrdinalIgnoreCase);
        }

        private static string? ParseOpenAiDelta(string data)
        {
            try
            {
                using var document = JsonDocument.Parse(data);
                var root = document.RootElement;

                if (root.TryGetProperty("error", out var error))
                {
                    var message = error.ValueKind == JsonValueKind.Object
                        && error.TryGetProperty("message", out var messageElement)
                        ? messageElement.GetString()
                        : error.ToString();
                    throw new InvalidOperationException("AI 服务返回错误：" + message);
                }

                if (!root.TryGetProperty("choices", out var choices)
                    || choices.ValueKind != JsonValueKind.Array
                    || choices.GetArrayLength() == 0)
                    return null;

                var choice = choices[0];
                if (!choice.TryGetProperty("delta", out var delta)) return null;
                if (!delta.TryGetProperty("content", out var content)) return null;

                if (content.ValueKind == JsonValueKind.String)
                    return content.GetString();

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

                return null;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static (string? Delta, bool Finished) ParseAnthropicStreamEvent(string data)
        {
            try
            {
                using var document = JsonDocument.Parse(data);
                var root = document.RootElement;
                var type = root.TryGetProperty("type", out var typeElement) ? typeElement.GetString() : null;

                if (type == "content_block_delta"
                    && root.TryGetProperty("delta", out var delta)
                    && delta.TryGetProperty("text", out var text))
                {
                    return (text.GetString(), false);
                }

                if (type == "error")
                {
                    var message = root.TryGetProperty("error", out var error)
                        && error.TryGetProperty("message", out var messageElement)
                        ? messageElement.GetString()
                        : "未知错误";
                    throw new InvalidOperationException("AI 服务返回错误：" + message);
                }

                return (null, type == "message_stop");
            }
            catch (JsonException)
            {
                return (null, false);
            }
        }
    }
}
