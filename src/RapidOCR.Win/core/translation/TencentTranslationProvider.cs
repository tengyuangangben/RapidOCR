// 文件名: TencentTranslationProvider.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-22
// 功能描述: 腾讯云机器翻译 TMT 实现。按 TC3-HMAC-SHA256 签名调用 TextTranslate，
//           逐行请求以保持原文行结构，超长行自动分段
// 作用域: RapidOCR.Win 翻译模块内部
// 依赖关系: System.Net.Http、System.Security.Cryptography、腾讯云 TMT

using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace RapidOCR.Win.Core.Translation
{
    internal sealed class TencentTranslationProvider : ITranslationProvider
    {
        private const string Host = "tmt.tencentcloudapi.com";
        private const string Endpoint = "https://" + Host;
        private const string Service = "tmt";
        private const string Action = "TextTranslate";
        private const string Version = "2018-03-21";
        private const string ContentType = "application/json; charset=utf-8";
        private const int MaxTextLength = 1800;

        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(60) };

        public string DisplayName => "腾讯云翻译";

        public async Task<IReadOnlyList<string>> TranslateLinesAsync(
            Config config,
            IReadOnlyList<string> lines,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(config.TencentSecretId) || string.IsNullOrWhiteSpace(config.TencentSecretKey))
                throw new InvalidOperationException("未配置腾讯云 SecretId 或 SecretKey，请在「设置 → 翻译」中填写。");

            var source = TranslationLanguages.ToTencent(config.TranslationSourceLang, isSource: true);
            var target = TranslationLanguages.ToTencent(config.TranslationTargetLang, isSource: false);
            var region = string.IsNullOrWhiteSpace(config.TencentRegion) ? "ap-guangzhou" : config.TencentRegion.Trim();

            var results = new List<string>(lines.Count);
            foreach (var line in lines)
            {
                var builder = new StringBuilder();
                foreach (var piece in SplitByLength(line, MaxTextLength))
                {
                    builder.Append(await TranslateOneAsync(
                        config.TencentSecretId.Trim(),
                        config.TencentSecretKey.Trim(),
                        region,
                        piece,
                        source,
                        target,
                        cancellationToken).ConfigureAwait(false));
                }
                results.Add(builder.ToString());
            }
            return results;
        }

        private static async Task<string> TranslateOneAsync(
            string secretId,
            string secretKey,
            string region,
            string text,
            string source,
            string target,
            CancellationToken cancellationToken)
        {
            var payload = JsonSerializer.Serialize(new Dictionary<string, object>
            {
                ["SourceText"] = text,
                ["Source"] = source,
                ["Target"] = target,
                ["ProjectId"] = 0
            });

            var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var authorization = BuildAuthorization(secretId, secretKey, payload, timestamp);

            using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
            request.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json")
            {
                CharSet = "utf-8"
            };
            request.Headers.TryAddWithoutValidation("Authorization", authorization);
            request.Headers.TryAddWithoutValidation("X-TC-Action", Action);
            request.Headers.TryAddWithoutValidation("X-TC-Timestamp", timestamp.ToString());
            request.Headers.TryAddWithoutValidation("X-TC-Version", Version);
            request.Headers.TryAddWithoutValidation("X-TC-Region", region);

            using var response = await SendAsync(request, cancellationToken).ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException($"腾讯云翻译请求失败（HTTP {(int)response.StatusCode}）：{Shorten(body)}");

            using var document = JsonDocument.Parse(body);
            if (!document.RootElement.TryGetProperty("Response", out var responseElement))
                throw new InvalidOperationException("腾讯云翻译返回内容无法解析。");

            if (responseElement.TryGetProperty("Error", out var errorElement))
            {
                var code = errorElement.TryGetProperty("Code", out var codeElement)
                    ? codeElement.GetString() ?? string.Empty
                    : string.Empty;
                var message = errorElement.TryGetProperty("Message", out var messageElement)
                    ? messageElement.GetString() ?? string.Empty
                    : string.Empty;
                throw new InvalidOperationException(DescribeError(code, message));
            }

            if (responseElement.TryGetProperty("TargetText", out var targetElement))
                return targetElement.GetString() ?? string.Empty;

            throw new InvalidOperationException("腾讯云翻译未返回译文，请检查语言配置。");
        }

        /// <summary>统一包装网络错误，避免界面出现英文底层异常。</summary>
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
                throw new InvalidOperationException("腾讯云翻译请求超时，请检查网络或稍后重试。");
            }
            catch (HttpRequestException exception)
            {
                throw new InvalidOperationException("无法连接腾讯云翻译服务：" + exception.Message);
            }
        }

        /// <summary>按 TC3-HMAC-SHA256 规范生成 Authorization 头。</summary>
        private static string BuildAuthorization(string secretId, string secretKey, string payload, long timestamp)
        {
            var date = DateTimeOffset.FromUnixTimeSeconds(timestamp).UtcDateTime.ToString("yyyy-MM-dd");
            var hashedPayload = Sha256Hex(payload);
            var canonicalRequest =
                $"POST\n/\n\ncontent-type:{ContentType}\nhost:{Host}\n\ncontent-type;host\n{hashedPayload}";
            var credentialScope = $"{date}/{Service}/tc3_request";
            var stringToSign =
                $"TC3-HMAC-SHA256\n{timestamp}\n{credentialScope}\n{Sha256Hex(canonicalRequest)}";

            var secretDate = HmacSha256(Encoding.UTF8.GetBytes("TC3" + secretKey), date);
            var secretService = HmacSha256(secretDate, Service);
            var secretSigning = HmacSha256(secretService, "tc3_request");
            var signature = Convert.ToHexString(HmacSha256(secretSigning, stringToSign)).ToLowerInvariant();

            return $"TC3-HMAC-SHA256 Credential={secretId}/{credentialScope}, " +
                   $"SignedHeaders=content-type;host, Signature={signature}";
        }

        private static string Sha256Hex(string value)
        {
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
        }

        private static byte[] HmacSha256(byte[] key, string value)
        {
            return HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(value));
        }

        /// <summary>按字符长度切分超长文本，避免在代理对中间截断。</summary>
        private static IEnumerable<string> SplitByLength(string text, int maxLength)
        {
            if (text.Length <= maxLength)
            {
                yield return text;
                yield break;
            }

            var offset = 0;
            while (offset < text.Length)
            {
                var length = Math.Min(maxLength, text.Length - offset);
                if (offset + length < text.Length && char.IsHighSurrogate(text[offset + length - 1]))
                    length--;
                if (length <= 0) length = 1;
                yield return text.Substring(offset, length);
                offset += length;
            }
        }

        private static string DescribeError(string code, string message)
        {
            return code switch
            {
                "AuthFailure.SignatureFailure" => "腾讯云签名校验失败，请检查 SecretKey 是否正确。",
                "AuthFailure.SecretIdNotFound" => "腾讯云 SecretId 不存在，请检查密钥配置。",
                "AuthFailure.TokenFailure" => "腾讯云临时密钥失效，请重新生成。",
                "FailedOperation.NoFreeAmount" => "腾讯云翻译免费额度已用完，请充值或切换平台。",
                "FailedOperation.ServiceIsolate" => "腾讯云翻译服务未开通或被隔离，请前往控制台检查。",
                "LimitExceeded.LimitExceeded" => "腾讯云翻译请求过于频繁，请稍后重试。",
                "UnsupportedOperation.TextTooLong" => "本次翻译文本过长，请缩短选区后重试。",
                "InvalidParameterValue" => "腾讯云翻译参数有误，请检查语言设置。",
                _ => $"腾讯云翻译失败（{code}）：{message}"
            };
        }

        private static string Shorten(string value)
        {
            return value.Length > 300 ? value.Substring(0, 300) : value;
        }
    }
}
