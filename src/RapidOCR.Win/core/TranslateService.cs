// 文件名: TranslateService.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-21
// 功能描述: 平台翻译服务客户端，按 asr-sdk-python 相同的 REST 协议调用 POST /v1/translate；
//           支持单段翻译与按行批量翻译，便于翻译浮窗保留原文行结构
// 作用域: RapidOCR.Win 模块内部
// 依赖关系: System.Net.Http、System.Text.Json、模联平台网关

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace RapidOCR.Win.Core
{
    internal sealed class TranslateService
    {
        // 复用 HttpClient，避免频繁创建导致端口耗尽
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(120) };

        /// <summary>
        /// 翻译单段文本。目标语言必须传语言全称（如「中文」「英语」），源语言为「自动识别」时省略。
        /// </summary>
        public async Task<string> TranslateAsync(Config config, string text, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(text))
                throw new InvalidOperationException("没有可翻译的文本。");

            var translations = await RequestAsync(config, text, cancellationToken).ConfigureAwait(false);
            var first = translations.FirstOrDefault(item => !string.IsNullOrWhiteSpace(item));
            if (first == null)
                throw new InvalidOperationException("翻译服务未返回译文，请检查模型与语言配置。");
            return first;
        }

        /// <summary>
        /// 按行批量翻译。空行不发送，译文会按原始行位置回填；
        /// 若模型不支持批量或返回数量不匹配，自动回退为整段翻译。
        /// </summary>
        public async Task<IReadOnlyList<string>> TranslateLinesAsync(
            Config config,
            IReadOnlyList<string> lines,
            CancellationToken cancellationToken)
        {
            var output = new List<string>(new string[lines.Count]);
            if (lines.Count == 0) return output;

            var nonEmptyLines = new List<(int Index, string Text)>();
            for (var index = 0; index < lines.Count; index++)
            {
                if (!string.IsNullOrWhiteSpace(lines[index]))
                    nonEmptyLines.Add((index, lines[index].Trim()));
            }
            if (nonEmptyLines.Count == 0) return output;

            try
            {
                var batchTranslations = await RequestAsync(
                    config,
                    nonEmptyLines.Select(item => item.Text).ToList(),
                    cancellationToken).ConfigureAwait(false);

                if (batchTranslations.Count == nonEmptyLines.Count)
                {
                    for (var index = 0; index < nonEmptyLines.Count; index++)
                        output[nonEmptyLines[index].Index] = batchTranslations[index];
                    return output;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                // 批量接口不被当前模型支持时，继续走整段翻译回退
            }

            var joinedText = string.Join("\n", nonEmptyLines.Select(item => item.Text));
            var translatedText = await TranslateAsync(config, joinedText, cancellationToken).ConfigureAwait(false);
            var translatedLines = translatedText.Replace("\r\n", "\n").Split('\n');
            if (translatedLines.Length == nonEmptyLines.Count)
            {
                for (var index = 0; index < nonEmptyLines.Count; index++)
                    output[nonEmptyLines[index].Index] = translatedLines[index];
                return output;
            }

            // 无法按行对齐时返回整段译文，由浮窗以单块形式展示
            return new List<string> { translatedText };
        }

        /// <summary>统一构造并发送翻译请求，input 支持字符串或字符串数组。</summary>
        private static async Task<List<string>> RequestAsync(
            Config config,
            object input,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(config.PlatformBaseUrl))
                throw new InvalidOperationException("未配置平台接口地址，请先在设置中填写。");
            if (string.IsNullOrWhiteSpace(config.PlatformApiKey))
                throw new InvalidOperationException("未配置平台 API Key，请先在设置中填写。");

            var endpoint = ResolveEndpoint(config.PlatformBaseUrl, "/v1/translate");
            var payload = new Dictionary<string, object?>
            {
                ["model"] = string.IsNullOrWhiteSpace(config.TranslationModel) ? "hymt2-translate" : config.TranslationModel,
                ["input"] = input,
                ["target_lang"] = string.IsNullOrWhiteSpace(config.TranslationTargetLang) ? "中文" : config.TranslationTargetLang
            };

            var sourceLanguage = (config.TranslationSourceLang ?? string.Empty).Trim();
            if (!string.IsNullOrEmpty(sourceLanguage) && sourceLanguage != "自动识别")
                payload["source_lang"] = sourceLanguage;

            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config.PlatformApiKey);

            using var response = await Http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException(DescribeHttpError(response.StatusCode, body));

            try
            {
                using var document = JsonDocument.Parse(body);
                if (document.RootElement.TryGetProperty("data", out var dataElement)
                    && dataElement.ValueKind == JsonValueKind.Array)
                {
                    var translations = new List<string>();
                    foreach (var item in dataElement.EnumerateArray())
                    {
                        if (item.TryGetProperty("text", out var textElement))
                            translations.Add(textElement.GetString() ?? string.Empty);
                    }
                    return translations;
                }
            }
            catch (JsonException)
            {
                throw new InvalidOperationException("翻译服务返回内容无法解析。");
            }

            throw new InvalidOperationException("翻译服务未返回译文，请检查模型与语言配置。");
        }

        /// <summary>
        /// 解析接口地址：既支持只填网关根地址，也支持填写完整端点。
        /// </summary>
        private static string ResolveEndpoint(string baseUrl, string endpointPath)
        {
            var url = baseUrl.Trim().TrimEnd('/');
            if (url.EndsWith("/v1/translate", StringComparison.OrdinalIgnoreCase)
                || url.EndsWith("/translate", StringComparison.OrdinalIgnoreCase))
                return url;

            if (url.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
                return url + "/translate";

            return url + endpointPath;
        }

        /// <summary>把网关错误转换为可直接展示的中文提示。</summary>
        private static string DescribeHttpError(HttpStatusCode statusCode, string body)
        {
            var detail = ExtractErrorDetail(body);
            return statusCode switch
            {
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "API Key 无效或无权限：" + detail,
                HttpStatusCode.PaymentRequired => "平台积分不足，无法完成翻译：" + detail,
                HttpStatusCode.NotFound => "翻译模型不存在，请检查模型名称：" + detail,
                HttpStatusCode.TooManyRequests => "请求过于频繁或已限流，请稍后重试：" + detail,
                HttpStatusCode.BadRequest => "翻译请求参数有误：" + detail,
                _ when (int)statusCode >= 500 => "翻译服务暂时不可用：" + detail,
                _ => $"翻译失败（HTTP {(int)statusCode}）：" + detail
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
