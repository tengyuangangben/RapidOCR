// 文件名: Config.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-21
// 功能描述: 应用配置模型与 settings.json 读写，涵盖 OCR、截图翻译、划词翻译、AI 解释的快捷键，
//           以及平台翻译服务与自定义 LLM 的连接参数
// 作用域: RapidOCR.Win 模块内部
// 依赖关系: System.Text.Json、System.Windows.Forms

using System;
using System.IO;
using System.Text.Json;
using System.Windows.Forms;

namespace RapidOCR.Win.Core
{
    /// <summary>
    /// 单个全局快捷键绑定。组合键由修饰键 + 主键组成，主键使用 Keys 枚举名称存储。
    /// </summary>
    internal sealed class HotkeyBinding
    {
        public bool Ctrl { get; set; }
        public bool Shift { get; set; }
        public bool Alt { get; set; }
        public bool Win { get; set; }
        public string KeyName { get; set; } = "A";

        /// <summary>创建一份独立副本，避免配置对象被界面控件直接改写。</summary>
        public HotkeyBinding Clone()
        {
            return new HotkeyBinding
            {
                Ctrl = Ctrl,
                Shift = Shift,
                Alt = Alt,
                Win = Win,
                KeyName = KeyName
            };
        }

        /// <summary>转换为 Win32 RegisterHotKey 所需的修饰键位标记。</summary>
        public Modifiers ToModifiers()
        {
            Modifiers modifiers = Modifiers.None;
            if (Ctrl) modifiers |= Modifiers.Control;
            if (Shift) modifiers |= Modifiers.Shift;
            if (Alt) modifiers |= Modifiers.Alt;
            if (Win) modifiers |= Modifiers.Win;
            return modifiers;
        }

        /// <summary>解析主键，非法名称回退到 A，避免注册阶段抛出异常。</summary>
        public Keys ToKey()
        {
            if (Enum.TryParse<Keys>(KeyName, true, out var key)) return key;
            return Keys.A;
        }

        /// <summary>生成用于界面展示的组合键文本，例如 Ctrl+Shift+F。</summary>
        public string DisplayText()
        {
            var parts = new System.Collections.Generic.List<string>();
            if (Ctrl) parts.Add("Ctrl");
            if (Shift) parts.Add("Shift");
            if (Alt) parts.Add("Alt");
            if (Win) parts.Add("Win");
            parts.Add(DisplayKeyName());
            return string.Join("+", parts);
        }

        private string DisplayKeyName()
        {
            if (string.IsNullOrWhiteSpace(KeyName)) return "A";
            // 数字键与常规字母直接展示，其余保留 Keys 枚举名称
            if (KeyName.Length == 2 && KeyName[0] == 'D' && char.IsDigit(KeyName[1]))
                return KeyName.Substring(1);
            return KeyName;
        }

        /// <summary>判断两个绑定是否完全一致，用于重复快捷键检测。</summary>
        public bool SameAs(HotkeyBinding? other)
        {
            if (other == null) return false;
            return Ctrl == other.Ctrl
                && Shift == other.Shift
                && Alt == other.Alt
                && Win == other.Win
                && string.Equals(KeyName, other.KeyName, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// 全局配置。旧版本 settings.json 只有 OCR 快捷键与清理开关，
    /// 新增字段全部带默认值，保证旧配置可直接加载。
    /// </summary>
    internal sealed class Config
    {
        // ---------- OCR 识别快捷键（保留旧字段以兼容历史配置） ----------
        public bool HotkeyCtrl { get; set; } = true;
        public bool HotkeyShift { get; set; } = true;
        public bool HotkeyAlt { get; set; }
        public bool HotkeyWin { get; set; }
        public string HotkeyKeyName { get; set; } = "A";

        // ---------- 缓存清理与启动 ----------
        public bool CleanImagesOnStart { get; set; } = true;
        public bool CleanImagesOnExit { get; set; } = true;
        public bool CleanLogsOnStart { get; set; } = true;
        public bool CleanLogsOnExit { get; set; } = true;
        public bool AutoStart { get; set; }

        // ---------- 新增功能的独立快捷键 ----------
        /// <summary>截图翻译快捷键，默认 Ctrl+Shift+F。</summary>
        public HotkeyBinding ScreenshotTranslateHotkey { get; set; } = new() { Ctrl = true, Shift = true, KeyName = "F" };

        /// <summary>划词翻译开关快捷键，默认 Ctrl+Shift+D。</summary>
        public HotkeyBinding SelectionTranslateHotkey { get; set; } = new() { Ctrl = true, Shift = true, KeyName = "D" };

        /// <summary>AI 解释快捷键，默认 Ctrl+Shift+E。</summary>
        public HotkeyBinding AiExplainHotkey { get; set; } = new() { Ctrl = true, Shift = true, KeyName = "E" };

        // ---------- 平台服务（翻译与平台 LLM 共用） ----------
        /// <summary>平台网关地址，例如 http://192.168.1.10:8100。</summary>
        public string PlatformBaseUrl { get; set; } = string.Empty;

        /// <summary>平台 API Key，仅保存在本机配置文件中。</summary>
        public string PlatformApiKey { get; set; } = string.Empty;

        // ---------- 界面主题 ----------
        /// <summary>界面主题：system（跟随系统）/ light（浅色）/ dark（深色）。</summary>
        public string Theme { get; set; } = "system";

        // ---------- 翻译参数 ----------
        /// <summary>翻译服务提供方：platform（模联，默认）/ baidu（百度）/ tencent（腾讯云）。</summary>
        public string TranslationProvider { get; set; } = "platform";

        public string TranslationModel { get; set; } = "hymt2-translate";
        public string TranslationSourceLang { get; set; } = "自动识别";
        public string TranslationTargetLang { get; set; } = "中文";

        /// <summary>百度翻译开放平台 AppID。</summary>
        public string BaiduAppId { get; set; } = string.Empty;

        /// <summary>百度翻译开放平台密钥。</summary>
        public string BaiduSecretKey { get; set; } = string.Empty;

        /// <summary>腾讯云 API 密钥 SecretId。</summary>
        public string TencentSecretId { get; set; } = string.Empty;

        /// <summary>腾讯云 API 密钥 SecretKey。</summary>
        public string TencentSecretKey { get; set; } = string.Empty;

        /// <summary>腾讯云机器翻译地域，默认广州。</summary>
        public string TencentRegion { get; set; } = "ap-guangzhou";

        /// <summary>翻译浮窗显示方式：translation（仅译文）/ bilingual（原文对照）。</summary>
        public string TranslationDisplayMode { get; set; } = "translation";

        // ---------- 桌面浮窗工具栏 ----------
        public bool ToolbarVisible { get; set; } = true;
        public int ToolbarLeft { get; set; } = -1;
        public int ToolbarTop { get; set; } = -1;

        // ---------- AI 解释参数 ----------
        /// <summary>LLM 提供方：platform（模联平台）/ openai（OpenAI 兼容）/ anthropic（Anthropic 兼容）。</summary>
        public string AiProvider { get; set; } = "platform";
        public string AiBaseUrl { get; set; } = string.Empty;
        public string AiApiKey { get; set; } = string.Empty;
        public string AiModel { get; set; } = "qwen3.8-27b";

        /// <summary>单次会话允许占用的上下文 token 上限，仅内存生效，关闭窗口即清空。</summary>
        public int AiMaxContextTokens { get; set; } = 8192;

        public string AiSystemPrompt { get; set; } = DefaultSystemPrompt;

        public const string DefaultSystemPrompt =
            "你是一名严谨、友好的屏幕内容讲解助手。请基于用户提供的截图和问题，用简体中文给出清晰、准确、简洁的解释；" +
            "涉及代码、公式或专业术语时说明含义；不确定时明确说明，不要编造。";

        /// <summary>源语言候选项，允许用户手动输入其他语言全称。</summary>
        public static readonly string[] SourceLanguages =
        {
            "自动识别", "中文", "繁体中文", "英语", "日语", "韩语", "法语", "德语",
            "俄语", "西班牙语", "葡萄牙语", "意大利语", "阿拉伯语", "泰语", "越南语"
        };

        /// <summary>目标语言候选项，翻译接口要求传语言全称。</summary>
        public static readonly string[] TargetLanguages =
        {
            "中文", "繁体中文", "英语", "日语", "韩语", "法语", "德语",
            "俄语", "西班牙语", "葡萄牙语", "意大利语", "阿拉伯语", "泰语", "越南语"
        };

        /// <summary>由旧字段构造 OCR 快捷键绑定，供统一注册与校验使用。</summary>
        public HotkeyBinding GetOcrHotkey()
        {
            return new HotkeyBinding
            {
                Ctrl = HotkeyCtrl,
                Shift = HotkeyShift,
                Alt = HotkeyAlt,
                Win = HotkeyWin,
                KeyName = HotkeyKeyName
            };
        }

        /// <summary>把界面上的 OCR 快捷键写回旧字段，保持 settings.json 兼容。</summary>
        public void SetOcrHotkey(HotkeyBinding binding)
        {
            HotkeyCtrl = binding.Ctrl;
            HotkeyShift = binding.Shift;
            HotkeyAlt = binding.Alt;
            HotkeyWin = binding.Win;
            HotkeyKeyName = string.IsNullOrWhiteSpace(binding.KeyName) ? "A" : binding.KeyName;
        }

        public static Config Load(string path)
        {
            Config? config = null;
            try
            {
                if (File.Exists(path))
                {
                    var json = File.ReadAllText(path);
                    config = JsonSerializer.Deserialize<Config>(json);
                }
            }
            catch
            {
                // 配置损坏时回退默认值，避免程序无法启动
            }

            config ??= new Config();
            config.Normalize();
            return config;
        }

        /// <summary>修正反序列化产生的空值或非法值，避免运行时出现空引用。</summary>
        private void Normalize()
        {
            ScreenshotTranslateHotkey ??= new HotkeyBinding { Ctrl = true, Shift = true, KeyName = "F" };
            SelectionTranslateHotkey ??= new HotkeyBinding { Ctrl = true, Shift = true, KeyName = "D" };
            AiExplainHotkey ??= new HotkeyBinding { Ctrl = true, Shift = true, KeyName = "E" };

            if (string.IsNullOrWhiteSpace(HotkeyKeyName)) HotkeyKeyName = "A";
            if (string.IsNullOrWhiteSpace(TranslationModel)) TranslationModel = "hymt2-translate";
            if (string.IsNullOrWhiteSpace(TranslationSourceLang)) TranslationSourceLang = "自动识别";
            if (string.IsNullOrWhiteSpace(TranslationTargetLang)) TranslationTargetLang = "中文";
            TranslationDisplayMode = string.Equals(TranslationDisplayMode, "bilingual", StringComparison.OrdinalIgnoreCase)
                ? "bilingual"
                : "translation";
            if (ToolbarLeft < -10000) ToolbarLeft = -1;
            if (ToolbarTop < -10000) ToolbarTop = -1;
            if (string.IsNullOrWhiteSpace(AiModel)) AiModel = "qwen3.8-27b";
            if (string.IsNullOrWhiteSpace(AiSystemPrompt)) AiSystemPrompt = DefaultSystemPrompt;
            if (AiMaxContextTokens < 1024) AiMaxContextTokens = 8192;

            var theme = (Theme ?? string.Empty).Trim().ToLowerInvariant();
            Theme = theme is "light" or "dark" ? theme : "system";

            var translationProvider = (TranslationProvider ?? string.Empty).Trim().ToLowerInvariant();
            TranslationProvider = translationProvider is "baidu" or "tencent" ? translationProvider : "platform";
            if (string.IsNullOrWhiteSpace(TencentRegion)) TencentRegion = "ap-guangzhou";
            BaiduAppId = (BaiduAppId ?? string.Empty).Trim();
            BaiduSecretKey = (BaiduSecretKey ?? string.Empty).Trim();
            TencentSecretId = (TencentSecretId ?? string.Empty).Trim();
            TencentSecretKey = (TencentSecretKey ?? string.Empty).Trim();
            TencentRegion = (TencentRegion ?? string.Empty).Trim();

            var provider = (AiProvider ?? string.Empty).Trim().ToLowerInvariant();
            AiProvider = provider is "openai" or "anthropic" ? provider : "platform";

            PlatformBaseUrl = (PlatformBaseUrl ?? string.Empty).Trim();
            PlatformApiKey = (PlatformApiKey ?? string.Empty).Trim();
            AiBaseUrl = (AiBaseUrl ?? string.Empty).Trim();
            AiApiKey = (AiApiKey ?? string.Empty).Trim();
        }

        public void Save(string path)
        {
            try
            {
                var dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
                var tempPath = path + ".tmp";
                File.WriteAllText(tempPath, json);
                if (File.Exists(path)) File.Replace(tempPath, path, null);
                else File.Move(tempPath, path);
            }
            catch
            {
                // 配置写入失败不阻断主流程，下次保存会再次尝试
            }
        }
    }
}
