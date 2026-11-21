// 文件名: ITranslationProvider.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-22
// 功能描述: 翻译服务提供方抽象与工厂：按配置返回模联 / 百度 / 腾讯云实现，
//           让翻译流程与具体平台解耦
// 作用域: RapidOCR.Win 模块内部
// 依赖关系: Config、各平台实现类

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace RapidOCR.Win.Core.Translation
{
    /// <summary>翻译平台统一接口。输入为非空行集合，返回数量应与输入一一对应。</summary>
    internal interface ITranslationProvider
    {
        string DisplayName { get; }

        Task<IReadOnlyList<string>> TranslateLinesAsync(
            Config config,
            IReadOnlyList<string> lines,
            CancellationToken cancellationToken);
    }

    /// <summary>根据配置创建翻译平台实现，未识别的值回退到模联平台。</summary>
    internal static class TranslationProviderFactory
    {
        private static readonly ITranslationProvider Platform = new ModlinkTranslationProvider();
        private static readonly ITranslationProvider Baidu = new BaiduTranslationProvider();
        private static readonly ITranslationProvider Tencent = new TencentTranslationProvider();

        public static ITranslationProvider Resolve(Config config)
        {
            var provider = (config.TranslationProvider ?? string.Empty).Trim().ToLowerInvariant();
            return provider switch
            {
                "baidu" => Baidu,
                "tencent" => Tencent,
                _ => Platform
            };
        }

        /// <summary>把配置值转换成界面下拉框索引。</summary>
        public static int ToIndex(string? provider)
        {
            return (provider ?? string.Empty).Trim().ToLowerInvariant() switch
            {
                "baidu" => 1,
                "tencent" => 2,
                _ => 0
            };
        }

        /// <summary>把界面下拉框索引转换成配置值。</summary>
        public static string FromIndex(int index)
        {
            return index switch
            {
                1 => "baidu",
                2 => "tencent",
                _ => "platform"
            };
        }
    }
}
