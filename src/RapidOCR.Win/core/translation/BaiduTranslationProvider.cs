// 文件名: BaiduTranslationProvider.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-22
// 功能描述: 百度翻译开放平台通用翻译 API 实现。使用 AppID + 密钥 + MD5 签名，
//           按行批量发送并尽量保持原文行结构
// 作用域: RapidOCR.Win 翻译模块内部
// 依赖关系: System.Net.Http、System.Security.Cryptography、百度翻译开放平台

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
    internal sealed class BaiduTranslationProvider : ITranslationProvider
    {
        private const string Endpoint = "https://fanyi-api.baidu.com/api/trans/vip/translate";
        private const int MaxChunkBytes = 4500;

        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(60) };

        public string DisplayName => "百度翻译";

        public async Task<IReadOnlyList<string>> TranslateLinesAsync(
            Config config,
            IReadOnlyList<string> lines,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(config.BaiduAppId) || string.IsNullOrWhiteSpace(config.BaiduSecretKey))
                throw new InvalidOperationException("未配置百度翻译 AppID 或密钥，请在「设置 → 翻译」中填写。");

            var from = TranslationLanguages.ToBaidu(config.TranslationSourceLang, isSource: true);
            var to = TranslationLanguages.ToBaidu(config.TranslationTargetLang, isSource: false);

            var translations = new List<string>();
            foreach (var chunk in BuildChunks(lines))
            {
                var chunkResults = await TranslateChunkAsync(
                    config.BaiduAppId.Trim(),
                    config.BaiduSecretKey.Trim(),
                    chunk,
                    from,
                    to,
                    cancellationToken).ConfigureAwait(false);
                translations.AddRange(chunkResults);
            }
            return translations;
        }

        /// <summary>按 UTF-8 字节数把多行合并成批量请求，避免超过百度 6000 字节上限。</summary>
        private static List<List<string>> BuildChunks(IReadOnlyList<string> lines)
        {
            var chunks = new List<List<string>>();
            var current = new List<string>();
            var currentBytes = 0;

            foreach (var line in lines)
            {
                var lineBytes = Encoding.UTF8.GetByteCount(line) + 1;
                if (current.Count > 0 && currentBytes + lineBytes > MaxChunkBytes)
                {
                    chunks.Add(current);
                    current = new List<string>();
                    currentBytes = 0;
                }

                current.Add(line);
                currentBytes += lineBytes;
            }

            if (current.Count > 0) chunks.Add(current);
            return chunks;
        }

        private static async Task<List<string>> TranslateChunkAsync(
            string appId,
            string secretKey,
            IReadOnlyList<string> lines,
            string from,
            string to,
            CancellationToken cancellationToken)
        {
            var query = string.Join("\n", lines);
            var salt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString() + Random.Shared.Next(100, 999);
            var sign = Md5Hex(appId + query + salt + secretKey);

            var form = new Dictionary<string, string>
            {
                ["q"] = query,
                ["from"] = from,
                ["to"] = to,
                ["appid"] = appId,
                ["salt"] = salt,
                ["sign"] = sign
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
            {
                Content = new FormUrlEncodedContent(form)
            };

            HttpResponseMessage response;
            try
            {
                response = await Http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new InvalidOperationException("百度翻译请求超时，请检查网络或稍后重试。");
            }
            catch (HttpRequestException exception)
            {
                throw new InvalidOperationException("无法连接百度翻译服务：" + exception.Message);
            }

            using (response)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

                if (!response.IsSuccessStatusCode)
                    throw new InvalidOperationException($"百度翻译请求失败（HTTP {(int)response.StatusCode}）：{Shorten(body)}");

                using var document = JsonDocument.Parse(body);
                var root = document.RootElement;

                if (root.TryGetProperty("error_code", out var codeElement))
                {
                    var code = codeElement.ToString();
                    var message = root.TryGetProperty("error_msg", out var messageElement)
                        ? messageElement.GetString() ?? string.Empty
                        : string.Empty;
                    throw new InvalidOperationException(DescribeError(code, message));
                }

                if (!root.TryGetProperty("trans_result", out var resultElement)
                    || resultElement.ValueKind != JsonValueKind.Array)
                {
                    throw new InvalidOperationException("百度翻译未返回译文，请检查语言配置。");
                }

                var results = new List<string>();
                foreach (var item in resultElement.EnumerateArray())
                {
                    results.Add(item.TryGetProperty("dst", out var dstElement)
                        ? dstElement.GetString() ?? string.Empty
                        : string.Empty);
                }

                // 百度通常按行返回；个别情况下只返回一个包含换行的整体译文
                if (results.Count == 1 && results[0].Contains('\n'))
                {
                    var split = results[0].Replace("\r\n", "\n").Split('\n');
                    if (split.Length == lines.Count)
                    {
                        return new List<string>(split);
                    }
                }

                return results;
            }
        }

        private static string Md5Hex(string value)
        {
            var bytes = MD5.HashData(Encoding.UTF8.GetBytes(value));
            var builder = new StringBuilder(bytes.Length * 2);
            foreach (var item in bytes) builder.Append(item.ToString("x2"));
            return builder.ToString();
        }

        private static string DescribeError(string code, string message)
        {
            return code switch
            {
                "52001" => "百度翻译请求超时，请稍后重试。",
                "52002" => "百度翻译系统错误，请稍后重试。",
                "52003" => "百度翻译 AppID 无效或未授权，请检查配置。",
                "54000" => "百度翻译必填参数为空，请检查语言与文本。",
                "54001" => "百度翻译签名错误，请检查 AppID 与密钥是否匹配。",
                "54003" => "百度翻译请求过于频繁，请稍后重试或降低划词频率。",
                "54004" => "百度翻译账户余额不足，请前往控制台充值。",
                "54005" => "本次翻译文本过长，请缩短选区后重试。",
                "58000" => "百度翻译拒绝了当前客户端 IP，请检查网络环境。",
                "58001" => "百度翻译不支持当前语言方向。",
                "58002" => "百度翻译服务已关闭，请前往控制台开启。",
                "90107" => "百度翻译账号未完成认证，请先完成企业/个人认证。",
                _ => $"百度翻译失败（{code}）：{message}"
            };
        }

        private static string Shorten(string value)
        {
            return value.Length > 300 ? value.Substring(0, 300) : value;
        }
    }
}
