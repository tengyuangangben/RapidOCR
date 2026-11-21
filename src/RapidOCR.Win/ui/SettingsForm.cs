// 文件名: SettingsForm.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-21
// 功能描述: 设置窗口，按「通用 / 翻译 / AI」三个标签页配置 OCR 与新增功能的独立快捷键、
//           平台翻译服务、自定义 LLM 接口及会话上下文上限
// 作用域: RapidOCR.Win 界面层
// 依赖关系: Config、HotkeyInput、HotkeyUtils

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using RapidOCR.Win.Core;

namespace RapidOCR.Win.UI
{
    internal sealed class SettingsForm : Form
    {
        private readonly HotkeyInput _ocrHotkeyInput = new();
        private readonly HotkeyInput _screenshotHotkeyInput = new();
        private readonly HotkeyInput _selectionHotkeyInput = new();
        private readonly HotkeyInput _aiHotkeyInput = new();

        private readonly TextBox _platformUrlTextBox = new();
        private readonly TextBox _platformKeyTextBox = new();
        private readonly TextBox _translationModelTextBox = new();
        private readonly ComboBox _sourceLanguageComboBox = new();
        private readonly ComboBox _targetLanguageComboBox = new();
        private readonly ComboBox _translationDisplayModeComboBox = new();

        private readonly ComboBox _aiProviderComboBox = new();
        private readonly TextBox _aiUrlTextBox = new();
        private readonly TextBox _aiKeyTextBox = new();
        private readonly TextBox _aiModelTextBox = new();
        private readonly NumericUpDown _aiContextTokensInput = new();
        private readonly TextBox _aiSystemPromptTextBox = new();
        private readonly Label _aiHintLabel = new();

        private readonly CheckBox _cleanImagesCheckBox = new()
        {
            Text = "清理截图缓存",
            AutoSize = false,
            Width = 160,
            Height = 24
        };

        private readonly CheckBox _cleanLogsCheckBox = new()
        {
            Text = "清理识别输出",
            AutoSize = false,
            Width = 160,
            Height = 24
        };

        private readonly CheckBox _autoStartCheckBox = new() { Text = "开机自启动", AutoSize = true };

        private readonly CheckBox _toolbarVisibleCheckBox = new()
        {
            Text = "显示桌面浮窗工具栏",
            AutoSize = false,
            Width = 240,
            Height = 24
        };

        private readonly List<HotkeyBinding> _initialBindings = new();

        private static readonly string[] ProviderKeys = { "platform", "openai", "anthropic" };

        public Config Result { get; }

        public SettingsForm(Config config)
        {
            Result = config;

            Text = "RapidOCR 设置";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(604, 600);
            BackColor = Color.White;
            Font = new Font("Microsoft YaHei UI", 9F);

            var titleLabel = new Label
            {
                Text = "RapidOCR 设置",
                Font = new Font("Microsoft YaHei UI", 18F, FontStyle.Bold),
                ForeColor = Color.FromArgb(25, 45, 100),
                AutoSize = true,
                Location = new Point(14, 10)
            };
            var subtitleLabel = new Label
            {
                Text = "OCR 识别 · 截图翻译 · 划词翻译 · AI 解释",
                ForeColor = Color.FromArgb(120, 128, 140),
                AutoSize = true,
                Location = new Point(16, 44)
            };

            var tabs = new TabControl
            {
                Location = new Point(12, 70),
                Size = new Size(580, 450)
            };
            tabs.TabPages.Add(BuildGeneralTab());
            tabs.TabPages.Add(BuildTranslationTab());
            tabs.TabPages.Add(BuildAiTab());

            var saveButton = new Button
            {
                Text = "保存",
                Size = new Size(90, 34),
                Location = new Point(370, 534),
                BackColor = Color.FromArgb(58, 110, 200),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            saveButton.FlatAppearance.BorderSize = 0;
            saveButton.Click += OnSaveClicked;

            var cancelButton = new Button
            {
                Text = "取消",
                Size = new Size(90, 34),
                Location = new Point(480, 534),
                FlatStyle = FlatStyle.Flat
            };
            cancelButton.Click += (_, __) => { DialogResult = DialogResult.Cancel; Close(); };

            var footerLabel = new Label
            {
                Text = "作者：bobo    版本：V1.2.1    密钥仅保存在本机 settings.json",
                ForeColor = Color.FromArgb(150, 156, 166),
                AutoSize = true,
                Location = new Point(14, 574)
            };

            Controls.AddRange(new Control[]
            {
                titleLabel, subtitleLabel, tabs, saveButton, cancelButton, footerLabel
            });

            AcceptButton = saveButton;
            CancelButton = cancelButton;

            // 必须在所有子控件创建完成后再启用 DPI 缩放，否则只会放大窗体、不放大子控件布局
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);

            LoadValues(config);
        }

        private TabPage BuildGeneralTab()
        {
            var page = CreatePage("通用");

            var hotkeyGroup = CreateGroup("OCR 识别快捷键", 10, 12, 540, 92);
            hotkeyGroup.Controls.Add(CreateLabel("组合键", 16, 36));
            _ocrHotkeyInput.Location = new Point(90, 32);
            hotkeyGroup.Controls.Add(_ocrHotkeyInput);
            hotkeyGroup.Controls.Add(CreateHint("OCR 结果会自动复制到剪贴板，默认 Ctrl+Shift+A。", 16, 66));

            var cleanGroup = CreateGroup("缓存清理", 10, 114, 540, 72);
            _cleanImagesCheckBox.Location = new Point(16, 28);
            _cleanLogsCheckBox.Location = new Point(200, 28);
            cleanGroup.Controls.Add(_cleanImagesCheckBox);
            cleanGroup.Controls.Add(_cleanLogsCheckBox);

            var startupGroup = CreateGroup("启动设置", 10, 196, 540, 64);
            _autoStartCheckBox.Location = new Point(16, 26);
            _toolbarVisibleCheckBox.Location = new Point(220, 26);
            startupGroup.Controls.Add(_autoStartCheckBox);
            startupGroup.Controls.Add(_toolbarVisibleCheckBox);

            page.Controls.Add(hotkeyGroup);
            page.Controls.Add(cleanGroup);
            page.Controls.Add(startupGroup);
            page.Controls.Add(CreateHint("提示：保存时会统一校验四个快捷键是否冲突或重复。", 16, 278));
            return page;
        }

        private TabPage BuildTranslationTab()
        {
            var page = CreatePage("翻译");

            var serviceGroup = CreateGroup("平台服务（翻译与平台 LLM 共用）", 10, 12, 540, 138);
            serviceGroup.Controls.Add(CreateLabel("接口地址", 16, 32));
            ConfigureTextBox(_platformUrlTextBox, 96, 28, 424);
            serviceGroup.Controls.Add(_platformUrlTextBox);
            serviceGroup.Controls.Add(CreateLabel("API Key", 16, 64));
            ConfigureTextBox(_platformKeyTextBox, 96, 60, 424);
            _platformKeyTextBox.UseSystemPasswordChar = true;
            serviceGroup.Controls.Add(_platformKeyTextBox);
            serviceGroup.Controls.Add(CreateHint("示例：http://192.168.1.10:8100（可填完整 /v1/translate 端点）", 16, 96));

            var translationGroup = CreateGroup("翻译参数", 10, 160, 540, 130);
            translationGroup.Controls.Add(CreateLabel("模型", 16, 32));
            ConfigureTextBox(_translationModelTextBox, 96, 28, 200);
            translationGroup.Controls.Add(_translationModelTextBox);
            translationGroup.Controls.Add(CreateLabel("源语言", 16, 66));
            ConfigureLanguageComboBox(_sourceLanguageComboBox, 96, 62, 180, Config.SourceLanguages);
            translationGroup.Controls.Add(_sourceLanguageComboBox);
            translationGroup.Controls.Add(CreateLabel("目标语言", 310, 66));
            ConfigureLanguageComboBox(_targetLanguageComboBox, 390, 62, 130, Config.TargetLanguages);
            translationGroup.Controls.Add(_targetLanguageComboBox);

            translationGroup.Controls.Add(CreateLabel("显示方式", 310, 32));
            _translationDisplayModeComboBox.Location = new Point(390, 28);
            _translationDisplayModeComboBox.Width = 130;
            _translationDisplayModeComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
            _translationDisplayModeComboBox.Items.AddRange(new object[] { "仅译文", "原文对照" });
            translationGroup.Controls.Add(_translationDisplayModeComboBox);

            translationGroup.Controls.Add(CreateHint("语言需使用全称，如：中文、英语、日语；源语言选「自动识别」由模型判断。", 16, 100));

            var hotkeyGroup = CreateGroup("独立快捷键", 10, 300, 540, 120);
            hotkeyGroup.Controls.Add(CreateLabel("截图翻译", 16, 30));
            _screenshotHotkeyInput.Location = new Point(96, 26);
            hotkeyGroup.Controls.Add(_screenshotHotkeyInput);
            hotkeyGroup.Controls.Add(CreateLabel("划词翻译", 16, 66));
            _selectionHotkeyInput.Location = new Point(96, 62);
            hotkeyGroup.Controls.Add(_selectionHotkeyInput);
            hotkeyGroup.Controls.Add(CreateHint("先拖选要翻译的内容，再按快捷键直接翻译。", 16, 96));

            page.Controls.Add(serviceGroup);
            page.Controls.Add(translationGroup);
            page.Controls.Add(hotkeyGroup);
            return page;
        }

        private TabPage BuildAiTab()
        {
            var page = CreatePage("AI");

            var serviceGroup = CreateGroup("模型服务", 10, 12, 540, 170);
            serviceGroup.Controls.Add(CreateLabel("提供方", 16, 32));
            _aiProviderComboBox.Location = new Point(96, 28);
            _aiProviderComboBox.Width = 250;
            _aiProviderComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
            _aiProviderComboBox.Items.AddRange(new object[]
            {
                "模联平台（OpenAI 兼容）",
                "自定义 OpenAI 兼容",
                "自定义 Anthropic 兼容"
            });
            _aiProviderComboBox.SelectedIndexChanged += (_, __) => UpdateProviderState();
            serviceGroup.Controls.Add(_aiProviderComboBox);

            serviceGroup.Controls.Add(CreateLabel("接口地址", 16, 58));
            ConfigureTextBox(_aiUrlTextBox, 96, 54, 424);
            serviceGroup.Controls.Add(_aiUrlTextBox);

            serviceGroup.Controls.Add(CreateLabel("API Key", 16, 88));
            ConfigureTextBox(_aiKeyTextBox, 96, 84, 424);
            _aiKeyTextBox.UseSystemPasswordChar = true;
            serviceGroup.Controls.Add(_aiKeyTextBox);

            serviceGroup.Controls.Add(CreateLabel("模型", 16, 118));
            ConfigureTextBox(_aiModelTextBox, 96, 114, 220);
            serviceGroup.Controls.Add(_aiModelTextBox);

            _aiHintLabel.AutoSize = false;
            _aiHintLabel.Size = new Size(504, 22);
            _aiHintLabel.Location = new Point(16, 142);
            _aiHintLabel.ForeColor = Color.FromArgb(120, 128, 140);
            serviceGroup.Controls.Add(_aiHintLabel);

            var sessionGroup = CreateGroup("会话设置", 10, 190, 540, 158);
            sessionGroup.Controls.Add(CreateLabel("上下文上限", 16, 30));
            _aiContextTokensInput.Location = new Point(96, 26);
            _aiContextTokensInput.Width = 120;
            _aiContextTokensInput.Minimum = 1024;
            _aiContextTokensInput.Maximum = 262144;
            _aiContextTokensInput.Increment = 1024;
            _aiContextTokensInput.ThousandsSeparator = true;
            sessionGroup.Controls.Add(_aiContextTokensInput);
            sessionGroup.Controls.Add(CreateHint("token，仅本次会话有效，关闭窗口即清空。", 230, 26, 290));

            sessionGroup.Controls.Add(CreateLabel("系统提示词", 16, 74));
            ConfigureTextBox(_aiSystemPromptTextBox, 16, 98, 504);
            _aiSystemPromptTextBox.Height = 52;
            _aiSystemPromptTextBox.Multiline = true;
            _aiSystemPromptTextBox.ScrollBars = ScrollBars.Vertical;
            sessionGroup.Controls.Add(_aiSystemPromptTextBox);

            var hotkeyGroup = CreateGroup("独立快捷键", 10, 356, 540, 62);
            hotkeyGroup.Controls.Add(CreateLabel("AI 解释", 16, 26));
            _aiHotkeyInput.Location = new Point(96, 22);
            hotkeyGroup.Controls.Add(_aiHotkeyInput);

            page.Controls.Add(serviceGroup);
            page.Controls.Add(sessionGroup);
            page.Controls.Add(hotkeyGroup);
            return page;
        }

        private void LoadValues(Config config)
        {
            _ocrHotkeyInput.LoadBinding(config.GetOcrHotkey());
            _screenshotHotkeyInput.LoadBinding(config.ScreenshotTranslateHotkey);
            _selectionHotkeyInput.LoadBinding(config.SelectionTranslateHotkey);
            _aiHotkeyInput.LoadBinding(config.AiExplainHotkey);

            _initialBindings.Add(config.GetOcrHotkey());
            _initialBindings.Add(config.ScreenshotTranslateHotkey.Clone());
            _initialBindings.Add(config.SelectionTranslateHotkey.Clone());
            _initialBindings.Add(config.AiExplainHotkey.Clone());

            _cleanImagesCheckBox.Checked = config.CleanImagesOnStart || config.CleanImagesOnExit;
            _cleanLogsCheckBox.Checked = config.CleanLogsOnStart || config.CleanLogsOnExit;
            _autoStartCheckBox.Checked = config.AutoStart;
            _toolbarVisibleCheckBox.Checked = config.ToolbarVisible;

            _platformUrlTextBox.Text = config.PlatformBaseUrl;
            _platformKeyTextBox.Text = config.PlatformApiKey;
            _translationModelTextBox.Text = config.TranslationModel;
            _sourceLanguageComboBox.Text = config.TranslationSourceLang;
            _targetLanguageComboBox.Text = config.TranslationTargetLang;
            _translationDisplayModeComboBox.SelectedIndex =
                string.Equals(config.TranslationDisplayMode, "bilingual", StringComparison.OrdinalIgnoreCase) ? 1 : 0;

            var providerIndex = Array.IndexOf(ProviderKeys, config.AiProvider);
            _aiProviderComboBox.SelectedIndex = providerIndex >= 0 ? providerIndex : 0;
            _aiUrlTextBox.Text = config.AiBaseUrl;
            _aiKeyTextBox.Text = config.AiApiKey;
            _aiModelTextBox.Text = config.AiModel;
            _aiContextTokensInput.Value = Math.Min(
                Math.Max(config.AiMaxContextTokens, (int)_aiContextTokensInput.Minimum),
                (int)_aiContextTokensInput.Maximum);
            _aiSystemPromptTextBox.Text = config.AiSystemPrompt;

            UpdateProviderState();
        }

        private void UpdateProviderState()
        {
            var isPlatform = _aiProviderComboBox.SelectedIndex <= 0;
            _aiUrlTextBox.Enabled = !isPlatform;
            _aiKeyTextBox.Enabled = !isPlatform;
            _aiHintLabel.Text = isPlatform
                ? "平台模式复用「翻译」页的地址与 Key。"
                : "填写兼容接口根地址或完整端点。";
        }

        private void OnSaveClicked(object? sender, EventArgs e)
        {
            var bindings = new List<(HotkeyBinding Binding, string Name)>
            {
                (_ocrHotkeyInput.Binding, "OCR 识别"),
                (_screenshotHotkeyInput.Binding, "截图翻译"),
                (_selectionHotkeyInput.Binding, "划词翻译"),
                (_aiHotkeyInput.Binding, "AI 解释")
            };

            // 仅在快捷键发生变化时做冲突校验，避免修改其他配置时被无关冲突阻断
            if (HotkeysChanged(bindings) && !HotkeyUtils.ValidateAll(bindings, out var error))
            {
                MessageBox.Show(this, error, "快捷键冲突", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            ApplyValues(bindings);
            DialogResult = DialogResult.OK;
            Close();
        }

        private bool HotkeysChanged(IReadOnlyList<(HotkeyBinding Binding, string Name)> bindings)
        {
            for (var index = 0; index < bindings.Count && index < _initialBindings.Count; index++)
            {
                if (!bindings[index].Binding.SameAs(_initialBindings[index])) return true;
            }
            return false;
        }

        private void ApplyValues(IReadOnlyList<(HotkeyBinding Binding, string Name)> bindings)
        {
            Result.SetOcrHotkey(bindings[0].Binding);
            Result.ScreenshotTranslateHotkey = bindings[1].Binding;
            Result.SelectionTranslateHotkey = bindings[2].Binding;
            Result.AiExplainHotkey = bindings[3].Binding;

            Result.CleanImagesOnStart = _cleanImagesCheckBox.Checked;
            Result.CleanImagesOnExit = _cleanImagesCheckBox.Checked;
            Result.CleanLogsOnStart = _cleanLogsCheckBox.Checked;
            Result.CleanLogsOnExit = _cleanLogsCheckBox.Checked;
            Result.AutoStart = _autoStartCheckBox.Checked;
            Result.ToolbarVisible = _toolbarVisibleCheckBox.Checked;

            Result.PlatformBaseUrl = _platformUrlTextBox.Text.Trim();
            Result.PlatformApiKey = _platformKeyTextBox.Text.Trim();
            Result.TranslationModel = DefaultIfEmpty(_translationModelTextBox.Text, "hymt2-translate");
            Result.TranslationSourceLang = DefaultIfEmpty(_sourceLanguageComboBox.Text, "自动识别");
            Result.TranslationTargetLang = DefaultIfEmpty(_targetLanguageComboBox.Text, "中文");
            Result.TranslationDisplayMode = _translationDisplayModeComboBox.SelectedIndex == 1 ? "bilingual" : "translation";

            var providerIndex = _aiProviderComboBox.SelectedIndex;
            Result.AiProvider = ProviderKeys[providerIndex >= 0 && providerIndex < ProviderKeys.Length ? providerIndex : 0];
            Result.AiBaseUrl = _aiUrlTextBox.Text.Trim();
            Result.AiApiKey = _aiKeyTextBox.Text.Trim();
            Result.AiModel = DefaultIfEmpty(_aiModelTextBox.Text, "qwen3.8-27b");
            Result.AiMaxContextTokens = (int)_aiContextTokensInput.Value;
            Result.AiSystemPrompt = DefaultIfEmpty(_aiSystemPromptTextBox.Text.Trim(), Config.DefaultSystemPrompt);
        }

        private static string DefaultIfEmpty(string? value, string fallback)
        {
            return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        }

        private static TabPage CreatePage(string text)
        {
            // 高 DPI 下内容超出页面时允许滚动，避免底部控件被裁切
            return new TabPage(text) { BackColor = Color.White, Padding = new Padding(4), AutoScroll = true };
        }

        private static GroupBox CreateGroup(string text, int x, int y, int width, int height)
        {
            return new GroupBox
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(width, height),
                ForeColor = Color.FromArgb(60, 68, 82)
            };
        }

        private static Label CreateLabel(string text, int x, int y)
        {
            return new Label { Text = text, AutoSize = true, Location = new Point(x, y) };
        }

        private static Label CreateHint(string text, int x, int y, int width = 510)
        {
            return new Label
            {
                Text = text,
                AutoSize = false,
                Size = new Size(width, 22),
                ForeColor = Color.FromArgb(130, 136, 148),
                Location = new Point(x, y)
            };
        }

        private static void ConfigureTextBox(TextBox textBox, int x, int y, int width)
        {
            textBox.Location = new Point(x, y);
            textBox.Width = width;
        }

        private static void ConfigureLanguageComboBox(ComboBox comboBox, int x, int y, int width, string[] items)
        {
            comboBox.Location = new Point(x, y);
            comboBox.Width = width;
            comboBox.DropDownStyle = ComboBoxStyle.DropDown;
            comboBox.Items.AddRange(items);
        }
    }
}
