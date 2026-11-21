// 文件名: ModlinkTranslationProvider.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-22
// 功能描述: 模联平台翻译实现，按 asr-sdk-python 相同协议调用 POST /v1/translate，
//           支持单段与数组输入，是默认翻译平台
// 作用域: RapidOCR.Win 翻译模块内部
// 依赖关系: System.Net.Http、System.Text.Json、模联平台网关

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace RapidOCR.Win.Core.Translation
{
    internal sealed class ModlinkTranslationProvider : ITranslationProvider
    {
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(120) };

        public string DisplayName => "模联平台";

        public async Task<IReadOnlyList<string>> TranslateLinesAsync(
            Config config,
            IReadOnlyList<string> lines,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(config.PlatformBaseUrl))
                throw new InvalidOperationException("未配置模联平台接口地址，请先在设置中填写。");
            if (string.IsNullOrWhiteSpace(config.PlatformApiKey))
                throw new InvalidOperationException("未配置模联平台 API Key，请先在设置中填写。");

            var endpoint = ResolveEndpoint(config.PlatformBaseUrl, "/v1/translate");
            var payload = new Dictionary<string, object?>
            {
                ["model"] = string.IsNullOrWhiteSpace(config.TranslationModel) ? "hymt2-translate" : config.TranslationModel,
                ["input"] = lines.Count == 1 ? lines[0] : lines,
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

            using var response = await SendAsync(request, cancellationToken).ConfigureAwait(false);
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

        /// <summary>统一包装网络错误，返回可直接展示的中文提示。</summary>
        private static async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            try
            {
                return await Http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new InvalidOperationException("模联平台翻译请求超时，请检查网络或接口地址。");
            }
            catch (HttpRequestException exception)
            {
                throw new InvalidOperationException("无法连接模联平台：" + exception.Message);
            }
        }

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
