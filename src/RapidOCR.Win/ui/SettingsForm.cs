// 文件名: SettingsForm.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-21（原始版本），2026-11-22 现代主题重构
// 功能描述: 设置窗口外壳。采用无边框圆角窗口 + 左侧导航 + 卡片式内容区，
//           负责主题预览/恢复、配置读写、快捷键与翻译平台校验
// 作用域: RapidOCR.Win 界面层
// 依赖关系: Config、ThemeManager、ThemeControls、HotkeyInput、TranslationProviderFactory

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using RapidOCR.Win.Core;
using RapidOCR.Win.Core.Translation;

namespace RapidOCR.Win.UI
{
    internal sealed partial class SettingsForm : Form, IThemeAware
    {
        private const int WmNcLButtonDown = 0x00A1;
        private const int HtCaption = 0x0002;

        private static readonly string[] ProviderKeys = { "platform", "openai", "anthropic" };

        private readonly string _originalTheme;
        private bool _loading = true;
        private bool _saving;

        private readonly Panel _headerPanel = new();
        private readonly Panel _navPanel = new();
        private readonly Panel _footerPanel = new();
        private readonly Panel _contentHost = new();
        private readonly PictureBox _brandLogo = new();
        private readonly Label _appTitle = new();
        private readonly Label _appSubtitle = new();
        private readonly Label _navCaption = new();
        private readonly Label _versionLabel = new();
        private readonly Label _footerHint = new();
        private readonly ThemedButton _closeButton = new();
        private readonly ThemedButton _saveButton = new();
        private readonly ThemedButton _cancelButton = new();
        private readonly NavItem[] _navItems = new NavItem[5];
        private readonly Panel[] _pages = new Panel[5];

        private readonly HotkeyInput _ocrHotkeyInput = new();
        private readonly HotkeyInput _screenshotHotkeyInput = new();
        private readonly HotkeyInput _selectionHotkeyInput = new();
        private readonly HotkeyInput _aiHotkeyInput = new();

        private readonly SegmentedControl _themeSegment = new();
        private readonly CheckBox _cleanImagesCheckBox = new() { Text = "清理截图缓存", AutoSize = true };
        private readonly CheckBox _cleanLogsCheckBox = new() { Text = "清理识别输出", AutoSize = true };
        private readonly CheckBox _autoStartCheckBox = new() { Text = "开机自启动", AutoSize = true };
        private readonly CheckBox _toolbarVisibleCheckBox = new() { Text = "显示桌面浮窗工具栏", AutoSize = true };

        private readonly ComboBox _translationProviderCombo = new();
        private readonly Label _providerHint = new();
        private readonly Panel _platformPanel = new();
        private readonly Panel _baiduPanel = new();
        private readonly Panel _tencentPanel = new();
        private readonly TextBox _platformUrlTextBox = new();
        private readonly TextBox _platformKeyTextBox = new();
        private readonly TextBox _translationModelTextBox = new();
        private readonly TextBox _baiduAppIdTextBox = new();
        private readonly TextBox _baiduSecretTextBox = new();
        private readonly TextBox _tencentSecretIdTextBox = new();
        private readonly TextBox _tencentSecretKeyTextBox = new();
        private readonly TextBox _tencentRegionTextBox = new();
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

        private readonly PictureBox _qrPicture = new();
        private readonly Panel _qrPanel = new();
        private readonly Label _emailStatus = new();
        private readonly System.Windows.Forms.Timer _emailStatusTimer = new() { Interval = 2200 };

        private readonly List<HotkeyBinding> _initialBindings = new();

        public Config Result { get; }

        public SettingsForm(Config config)
        {
            Result = config;
            _originalTheme = ThemeModes.Normalize(config.Theme);

            Text = "RapidOCR 设置";
            Icon = AppIcon.Small;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = true;
            ClientSize = new Size(900, 660);
            BackColor = ThemeManager.Palette.Window;
            Font = new Font("Microsoft YaHei UI", 9.5F);
            DoubleBuffered = true;

            BuildHeader();
            BuildNav();
            BuildFooter();
            BuildPages();

            // 停靠顺序：先 Fill，再 Left/Bottom/Top；后添加的控件优先占位
            Controls.Add(_contentHost);
            Controls.Add(_navPanel);
            Controls.Add(_footerPanel);
            Controls.Add(_headerPanel);

            AcceptButton = _saveButton;
            CancelButton = _cancelButton;

            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);

            LoadValues(config);
            _loading = false;

            ThemeManager.Apply(this);
            Shown += (_, __) =>
            {
                LayoutChrome();
                ApplyRoundedRegion();
                SelectPage(0);
            };
            FormClosing += (_, __) =>
            {
                if (!_saving) RestoreOriginalTheme();
            };
            FormClosed += (_, __) =>
            {
                _emailStatusTimer.Stop();
                _emailStatusTimer.Dispose();
                _qrPicture.Image?.Dispose();
                _qrPicture.Image = null;
                _brandLogo.Image?.Dispose();
                _brandLogo.Image = null;
            };
        }

        private void BuildHeader()
        {
            _headerPanel.Dock = DockStyle.Top;
            _headerPanel.Height = 58;
            _headerPanel.Cursor = Cursors.SizeAll;
            _headerPanel.MouseDown += OnHeaderMouseDown;
            _headerPanel.Paint += (_, e) =>
            {
                using var pen = new Pen(ThemeManager.Palette.Border);
                e.Graphics.DrawLine(pen, 0, _headerPanel.Height - 1, _headerPanel.Width, _headerPanel.Height - 1);
            };

            _brandLogo.Location = new Point(22, 14);
            _brandLogo.Size = new Size(30, 30);
            _brandLogo.SizeMode = PictureBoxSizeMode.Zoom;
            _brandLogo.BackColor = ThemeManager.Palette.Window;
            _brandLogo.Cursor = Cursors.SizeAll;
            _brandLogo.MouseDown += OnHeaderMouseDown;
            _brandLogo.Image = AppIcon.CreateBitmap(128);

            _appTitle.Text = "RapidOCR 设置";
            _appTitle.AutoSize = true;
            _appTitle.Location = new Point(62, 9);
            _appTitle.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold);
            _appTitle.Cursor = Cursors.SizeAll;
            _appTitle.MouseDown += OnHeaderMouseDown;

            _appSubtitle.Text = "让识别与翻译更顺手";
            _appSubtitle.AutoSize = true;
            _appSubtitle.Location = new Point(64, 33);
            _appSubtitle.Font = new Font("Microsoft YaHei UI", 8.5F);
            _appSubtitle.Tag = "muted";
            _appSubtitle.Cursor = Cursors.SizeAll;
            _appSubtitle.MouseDown += OnHeaderMouseDown;

            _closeButton.Text = "✕";
            _closeButton.Primary = false;
            _closeButton.Subtle = true;
            _closeButton.Font = new Font("Microsoft YaHei UI", 10F);
            _closeButton.Size = new Size(36, 32);
            _closeButton.Location = new Point(ClientSize.Width - 54, 13);
            _closeButton.Click += (_, __) => CancelAndClose();

            _headerPanel.Controls.AddRange(new Control[]
            {
                _brandLogo, _appTitle, _appSubtitle, _closeButton
            });
        }

        private void BuildNav()
        {
            _navPanel.Dock = DockStyle.Left;
            _navPanel.Width = 212;
            _navPanel.BackColor = ThemeManager.Palette.SurfaceAlt;

            _navCaption.Text = "配置中心";
            _navCaption.AutoSize = true;
            _navCaption.Location = new Point(22, 18);
            _navCaption.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
            _navCaption.Tag = "muted";

            var texts = new[] { "通用设置", "翻译服务", "AI 解释", "键侠专区", "支持作者" };
            var glyphs = new[] { "\uE713", "\uE8C1", "\uE8BD", "\uE765", "\uEB51" };
            for (var index = 0; index < _navItems.Length; index++)
            {
                var item = new NavItem
                {
                    Text = texts[index],
                    Glyph = glyphs[index],
                    Location = new Point(14, 46 + index * 52),
                    Size = new Size(184, 46)
                };
                var pageIndex = index;
                item.Click += (_, __) => SelectPage(pageIndex);
                _navItems[index] = item;
                _navPanel.Controls.Add(item);
            }

            _versionLabel.Text = "V1.4.1";
            _versionLabel.AutoSize = true;
            _versionLabel.Location = new Point(22, 500);
            _versionLabel.Tag = "muted";
            _versionLabel.Font = new Font("Microsoft YaHei UI", 8.5F);

            _navPanel.Controls.Add(_navCaption);
            _navPanel.Controls.Add(_versionLabel);
        }

        private void BuildFooter()
        {
            _footerPanel.Dock = DockStyle.Bottom;
            _footerPanel.Height = 66;
            _footerPanel.Paint += (_, e) =>
            {
                using var pen = new Pen(ThemeManager.Palette.Border);
                e.Graphics.DrawLine(pen, 0, 0, _footerPanel.Width, 0);
            };

            _footerHint.Text = "保存后立即生效，密钥仅保存在本机 settings.json";
            _footerHint.AutoSize = true;
            _footerHint.Location = new Point(26, 24);
            _footerHint.Tag = "muted";
            _footerHint.Font = new Font("Microsoft YaHei UI", 8.5F);

            _cancelButton.Text = "取消";
            _cancelButton.Size = new Size(88, 36);
            _cancelButton.Location = new Point(ClientSize.Width - 126, 15);
            _cancelButton.Click += (_, __) => CancelAndClose();

            _saveButton.Text = "保存设置";
            _saveButton.Primary = true;
            _saveButton.Size = new Size(108, 36);
            _saveButton.Location = new Point(ClientSize.Width - 244, 15);
            _saveButton.Click += OnSaveClicked;

            _footerPanel.Controls.AddRange(new Control[] { _footerHint, _cancelButton, _saveButton });
        }

        private void SelectPage(int index)
        {
            if (index < 0 || index >= _pages.Length) return;
            for (var i = 0; i < _pages.Length; i++)
            {
                if (_pages[i] == null) continue;
                _pages[i].Visible = i == index;
                if (_navItems[i] != null) _navItems[i].Selected = i == index;
            }
            ThemeManager.ApplyScrollBarTheme(_pages[index]);
        }

        private void OnHeaderMouseDown(object? sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            ReleaseCapture();
            SendMessage(Handle, WmNcLButtonDown, (IntPtr)HtCaption, IntPtr.Zero);
        }

        public void ApplyTheme(ThemePalette palette)
        {
            BackColor = palette.Window;
            ForeColor = palette.TextPrimary;
            _headerPanel.BackColor = palette.Window;
            _footerPanel.BackColor = palette.Window;
            _navPanel.BackColor = palette.SurfaceAlt;
            _contentHost.BackColor = palette.Window;
            _platformPanel.BackColor = palette.Card;
            _baiduPanel.BackColor = palette.Card;
            _tencentPanel.BackColor = palette.Card;
            _brandLogo.BackColor = palette.Window;
            _brandLogo.Invalidate();
            _headerPanel.Invalidate();
            _footerPanel.Invalidate();

            foreach (var page in _pages)
            {
                if (page != null)
                {
                    page.BackColor = palette.Window;
                    ThemeManager.ApplyScrollBarTheme(page);
                }
            }

            _qrPanel.BackColor = Color.White;
        }

        private void ApplyRoundedRegion()
        {
            if (ClientSize.Width <= 0 || ClientSize.Height <= 0) return;
            using var path = ThemeGeometry.RoundedRectangle(
                new Rectangle(0, 0, ClientSize.Width, ClientSize.Height), 18);
            var previous = Region;
            Region = new Region(path);
            previous?.Dispose();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            LayoutChrome();
            ApplyRoundedRegion();
        }

        /// <summary>按面板实际尺寸重新摆放关闭、保存、取消与版本标签，兼容高 DPI 缩放。</summary>
        private void LayoutChrome()
        {
            if (_headerPanel.ClientSize.Width <= 0) return;

            _closeButton.Location = new Point(
                _headerPanel.ClientSize.Width - _closeButton.Width - 18,
                Math.Max(0, (_headerPanel.Height - _closeButton.Height) / 2));

            if (_footerPanel.ClientSize.Width > 0)
            {
                var top = Math.Max(0, (_footerPanel.Height - _saveButton.Height) / 2);
                _saveButton.Location = new Point(
                    _footerPanel.ClientSize.Width - _saveButton.Width - 18, top);
                _cancelButton.Location = new Point(
                    _saveButton.Left - _cancelButton.Width - 12, top);
            }

            if (_navPanel.ClientSize.Height > 0)
            {
                _versionLabel.Location = new Point(
                    22, Math.Max(0, _navPanel.ClientSize.Height - _versionLabel.Height - 18));
            }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                parameters.ClassStyle |= 0x00020000; // CS_DROPSHADOW：无边框窗口保留投影
                return parameters;
            }
        }

        private void LoadValues(Config config)
        {
            _themeSegment.SelectedIndex = ThemeModes.IndexOf(config.Theme);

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

            _translationProviderCombo.SelectedIndex =
                TranslationProviderFactory.ToIndex(config.TranslationProvider);
            _platformUrlTextBox.Text = config.PlatformBaseUrl;
            _platformKeyTextBox.Text = config.PlatformApiKey;
            _translationModelTextBox.Text = config.TranslationModel;
            _baiduAppIdTextBox.Text = config.BaiduAppId;
            _baiduSecretTextBox.Text = config.BaiduSecretKey;
            _tencentSecretIdTextBox.Text = config.TencentSecretId;
            _tencentSecretKeyTextBox.Text = config.TencentSecretKey;
            _tencentRegionTextBox.Text = config.TencentRegion;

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

            UpdateTranslationProviderState();
            UpdateAiProviderState();
        }

        private void OnSaveClicked(object? sender, EventArgs e)
        {
            var providerIndex = Math.Max(0, _translationProviderCombo.SelectedIndex);
            if (providerIndex == 1
                && (string.IsNullOrWhiteSpace(_baiduAppIdTextBox.Text)
                    || string.IsNullOrWhiteSpace(_baiduSecretTextBox.Text)))
            {
                MessageBox.Show(this, "请填写百度翻译的 AppID 与密钥。", "翻译配置",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _baiduAppIdTextBox.Focus();
                return;
            }
            if (providerIndex == 2
                && (string.IsNullOrWhiteSpace(_tencentSecretIdTextBox.Text)
                    || string.IsNullOrWhiteSpace(_tencentSecretKeyTextBox.Text)))
            {
                MessageBox.Show(this, "请填写腾讯云的 SecretId 与 SecretKey。", "翻译配置",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _tencentSecretIdTextBox.Focus();
                return;
            }

            var bindings = new List<(HotkeyBinding Binding, string Name)>
            {
                (_ocrHotkeyInput.Binding, "OCR 识别"),
                (_screenshotHotkeyInput.Binding, "截图翻译"),
                (_selectionHotkeyInput.Binding, "划词翻译"),
                (_aiHotkeyInput.Binding, "AI 解释")
            };

            if (HotkeysChanged(bindings) && !HotkeyUtils.ValidateAll(bindings, out var error))
            {
                MessageBox.Show(this, error, "快捷键冲突", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            ApplyValues(bindings);
            _saving = true;
            ThemeManager.SetMode(Result.Theme);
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

            Result.Theme = ThemeModes.All[Math.Max(0, _themeSegment.SelectedIndex)];
            Result.CleanImagesOnStart = _cleanImagesCheckBox.Checked;
            Result.CleanImagesOnExit = _cleanImagesCheckBox.Checked;
            Result.CleanLogsOnStart = _cleanLogsCheckBox.Checked;
            Result.CleanLogsOnExit = _cleanLogsCheckBox.Checked;
            Result.AutoStart = _autoStartCheckBox.Checked;
            Result.ToolbarVisible = _toolbarVisibleCheckBox.Checked;

            Result.TranslationProvider =
                TranslationProviderFactory.FromIndex(_translationProviderCombo.SelectedIndex);
            Result.PlatformBaseUrl = _platformUrlTextBox.Text.Trim();
            Result.PlatformApiKey = _platformKeyTextBox.Text.Trim();
            Result.TranslationModel = DefaultIfEmpty(_translationModelTextBox.Text, "hymt2-translate");
            Result.BaiduAppId = _baiduAppIdTextBox.Text.Trim();
            Result.BaiduSecretKey = _baiduSecretTextBox.Text.Trim();
            Result.TencentSecretId = _tencentSecretIdTextBox.Text.Trim();
            Result.TencentSecretKey = _tencentSecretKeyTextBox.Text.Trim();
            Result.TencentRegion = DefaultIfEmpty(_tencentRegionTextBox.Text, "ap-guangzhou");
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

        private void CancelAndClose()
        {
            RestoreOriginalTheme();
            DialogResult = DialogResult.Cancel;
            Close();
        }

        private void RestoreOriginalTheme()
        {
            var selected = ThemeModes.All[Math.Max(0, _themeSegment.SelectedIndex)];
            if (ThemeModes.Normalize(selected) != _originalTheme)
            {
                ThemeManager.SetMode(_originalTheme);
            }
        }

        private static string DefaultIfEmpty(string? value, string fallback)
        {
            return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        }

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int message, IntPtr wParam, IntPtr lParam);
    }
}
