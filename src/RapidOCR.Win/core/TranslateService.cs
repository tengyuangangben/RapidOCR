// 文件名: TranslateService.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-21（原始版本），2026-11-22 支持多翻译平台
// 功能描述: 翻译服务门面。按配置选择模联 / 百度 / 腾讯云实现，支持单段与按行批量翻译；
//           批量结果无法对齐时自动回退整段翻译
// 作用域: RapidOCR.Win 模块内部
// 依赖关系: Config、Translation 命名空间下的各平台实现

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RapidOCR.Win.Core.Translation;

namespace RapidOCR.Win.Core
{
    internal sealed class TranslateService
    {
        /// <summary>翻译单段文本，返回第一段非空译文。</summary>
        public async Task<string> TranslateAsync(Config config, string text, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(text))
                throw new InvalidOperationException("没有可翻译的文本。");

            var provider = TranslationProviderFactory.Resolve(config);
            var translations = await provider.TranslateLinesAsync(
                config,
                new[] { text },
                cancellationToken).ConfigureAwait(false);

            var first = translations.FirstOrDefault(item => !string.IsNullOrWhiteSpace(item));
            if (first == null)
                throw new InvalidOperationException("翻译服务未返回译文，请检查模型与语言配置。");
            return first;
        }

        /// <summary>
        /// 按行批量翻译。空行不发送，译文按原始行位置回填；
        /// 若平台返回数量不匹配，则自动回退为整段翻译并尽量恢复行结构。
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

            var provider = TranslationProviderFactory.Resolve(config);
            var texts = nonEmptyLines.Select(item => item.Text).ToList();

            try
            {
                var batch = await provider.TranslateLinesAsync(config, texts, cancellationToken).ConfigureAwait(false);
                if (batch.Count == nonEmptyLines.Count)
                {
                    for (var index = 0; index < nonEmptyLines.Count; index++)
                        output[nonEmptyLines[index].Index] = batch[index];
                    return output;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                // 批量翻译失败时继续尝试整段翻译，由整段请求给出最终错误信息
            }

            var joinedText = string.Join("\n", texts);
            var fallback = await provider.TranslateLinesAsync(
                config,
                new[] { joinedText },
                cancellationToken).ConfigureAwait(false);
            var translatedText = string.Join("\n", fallback);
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
    }
}
