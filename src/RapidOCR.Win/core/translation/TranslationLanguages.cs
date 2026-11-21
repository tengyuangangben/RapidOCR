// 文件名: TranslationLanguages.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-22
// 功能描述: 把界面使用的中文语言全称转换为百度、腾讯云翻译接口要求的语言代码
// 作用域: RapidOCR.Win 翻译模块内部
// 依赖关系: 无

using System;

namespace RapidOCR.Win.Core.Translation
{
    internal static class TranslationLanguages
    {
        private const string Auto = "自动识别";

        /// <summary>百度翻译语言代码。源语言允许 auto，目标语言不允许。</summary>
        public static string ToBaidu(string? language, bool isSource)
        {
            var name = Normalize(language);
            if (name == Auto) return isSource ? "auto" : "zh";

            return name switch
            {
                "中文" => "zh",
                "繁体中文" => "cht",
                "英语" => "en",
                "日语" => "jp",
                "韩语" => "kor",
                "法语" => "fra",
                "德语" => "de",
                "俄语" => "ru",
                "西班牙语" => "spa",
                "葡萄牙语" => "pt",
                "意大利语" => "it",
                "阿拉伯语" => "ara",
                "泰语" => "th",
                "越南语" => "vie",
                _ => throw new InvalidOperationException(
                    $"百度翻译暂不支持「{name}」，请在设置中更换语言或切换回模联平台。")
            };
        }

        /// <summary>腾讯云机器翻译语言代码。源语言允许 auto，目标语言不允许。</summary>
        public static string ToTencent(string? language, bool isSource)
        {
            var name = Normalize(language);
            if (name == Auto) return isSource ? "auto" : "zh";

            return name switch
            {
                "中文" => "zh",
                "繁体中文" => "zh-TW",
                "英语" => "en",
                "日语" => "jp",
                "韩语" => "kr",
                "法语" => "fr",
                "德语" => "de",
                "俄语" => "ru",
                "西班牙语" => "es",
                "葡萄牙语" => "pt",
                "意大利语" => "it",
                "阿拉伯语" => "ar",
                "泰语" => "th",
                "越南语" => "vi",
                _ => throw new InvalidOperationException(
                    $"腾讯云翻译暂不支持「{name}」，请在设置中更换语言或切换回模联平台。")
            };
        }

        private static string Normalize(string? language)
        {
            var value = (language ?? string.Empty).Trim();
            return string.IsNullOrEmpty(value) ? Auto : value;
        }
    }
}
