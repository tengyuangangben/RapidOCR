// 文件名: SettingsForm.Pages.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-22
// 功能描述: 设置窗口四个页面：通用、翻译服务、AI 解释、支持作者。
//           页面由圆角卡片组成，翻译页按提供方动态切换凭据表单
// 作用域: RapidOCR.Win 界面层（设置窗口专用）
// 依赖关系: SettingsForm 外壳字段、ThemeControls、Config

using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using RapidOCR.Win.Core;

namespace RapidOCR.Win.UI
{
    internal sealed partial class SettingsForm
    {
        private const string SupportEmail = "syncmeet@outlook.com";

        private void BuildPages()
        {
            _contentHost.Dock = DockStyle.Fill;
            _contentHost.Padding = new Padding(30, 20, 26, 16);
            _contentHost.BackColor = ThemeManager.Palette.Window;

            _pages[0] = BuildGeneralPage();
            _pages[1] = BuildTranslationPage();
            _pages[2] = BuildAiPage();
            _pages[3] = BuildHotkeyPage();
            _pages[4] = BuildSupportPage();

            foreach (var page in _pages)
            {
                page.Visible = false;
                _contentHost.Controls.Add(page);
            }
            _pages[0].Visible = true;
        }

        private Panel BuildGeneralPage()
        {
            var page = CreatePage("通用设置", "快捷键、启动行为与整体外观");

            var appearance = CreateCard("外观", 66, 120);
            appearance.Controls.Add(CreateFieldLabel("主题", 18, 52));
            _themeSegment.Items = ThemeModes.DisplayNames;
            _themeSegment.Location = new Point(110, 46);
            _themeSegment.Size = new Size(330, 36);
            _themeSegment.SelectionChanged += (_, __) =>
            {
                if (_loading) return;
                ThemeManager.SetMode(ThemeModes.All[Math.Max(0, _themeSegment.SelectedIndex)]);
            };
            appearance.Controls.Add(_themeSegment);
            appearance.Controls.Add(CreateHint("跟随系统会实时响应 Windows 明暗模式切换。", 18, 92));

            var behavior = CreateCard("缓存与启动", 200, 120);
            _cleanImagesCheckBox.Location = new Point(18, 50);
            _cleanLogsCheckBox.Location = new Point(300, 50);
            _autoStartCheckBox.Location = new Point(18, 86);
            _toolbarVisibleCheckBox.Location = new Point(300, 86);
            behavior.Controls.AddRange(new Control[]
            {
                _cleanImagesCheckBox, _cleanLogsCheckBox, _autoStartCheckBox, _toolbarVisibleCheckBox
            });

            page.Controls.AddRange(new Control[] { appearance, behavior });
            return page;
        }

        private Panel BuildTranslationPage()
        {
            var page = CreatePage("翻译服务", "选择平台并配置密钥，默认使用模联平台");

            var providerCard = CreateCard("服务提供方", 78, 142);
            providerCard.Controls.Add(CreateFieldLabel("平台", 18, 56));
            _translationProviderCombo.Location = new Point(110, 50);
            _translationProviderCombo.Width = 340;
            _translationProviderCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _translationProviderCombo.Items.AddRange(new object[]
            {
                "模联平台（默认）",
                "百度翻译开放平台",
                "腾讯云机器翻译 TMT"
            });
            _translationProviderCombo.SelectedIndex = 0;
            _translationProviderCombo.SelectedIndexChanged += (_, __) => UpdateTranslationProviderState();
            providerCard.Controls.Add(_translationProviderCombo);

            _providerHint.AutoSize = false;
            _providerHint.Location = new Point(18, 90);
            _providerHint.Size = new Size(560, 40);
            _providerHint.Tag = "muted";
            _providerHint.Font = new Font("Microsoft YaHei UI", 8.5F);
            providerCard.Controls.Add(_providerHint);

            var credentials = CreateCard("连接参数", 234, 250);
            BuildPlatformPanel();
            BuildBaiduPanel();
            BuildTencentPanel();
            credentials.Controls.AddRange(new Control[] { _platformPanel, _baiduPanel, _tencentPanel });

            var parameters = CreateCard("翻译参数", 498, 190);
            parameters.Controls.Add(CreateFieldLabel("源语言", 18, 56));
            ConfigureLanguageCombo(_sourceLanguageComboBox, 110, 50, 180, Config.SourceLanguages);
            parameters.Controls.Add(_sourceLanguageComboBox);

            parameters.Controls.Add(CreateFieldLabel("目标语言", 330, 56));
            ConfigureLanguageCombo(_targetLanguageComboBox, 420, 50, 156, Config.TargetLanguages);
            parameters.Controls.Add(_targetLanguageComboBox);

            parameters.Controls.Add(CreateFieldLabel("显示方式", 18, 100));
            _translationDisplayModeComboBox.Location = new Point(110, 94);
            _translationDisplayModeComboBox.Width = 180;
            _translationDisplayModeComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
            _translationDisplayModeComboBox.Items.AddRange(new object[] { "仅译文", "原文对照" });
            parameters.Controls.Add(_translationDisplayModeComboBox);
            parameters.Controls.Add(CreateHint("语言使用全称，不同平台会自动转换为对应代码。", 18, 136, 560, 32));

            page.Controls.AddRange(new Control[] { providerCard, credentials, parameters });
            return page;
        }

        private void BuildPlatformPanel()
        {
            _platformPanel.Location = new Point(0, 48);
            _platformPanel.Size = new Size(600, 194);

            _platformPanel.Controls.Add(CreateFieldLabel("接口地址", 18, 10));
            ConfigureInput(_platformUrlTextBox, 120, 4, 456);
            _platformPanel.Controls.Add(_platformUrlTextBox);

            _platformPanel.Controls.Add(CreateFieldLabel("API Key", 18, 54));
            ConfigureInput(_platformKeyTextBox, 120, 48, 456);
            _platformKeyTextBox.UseSystemPasswordChar = true;
            _platformPanel.Controls.Add(_platformKeyTextBox);

            _platformPanel.Controls.Add(CreateFieldLabel("翻译模型", 18, 98));
            ConfigureInput(_translationModelTextBox, 120, 92, 260);
            _platformPanel.Controls.Add(_translationModelTextBox);

            _platformPanel.Controls.Add(CreateHint("示例：http://192.168.1.10:8100，可填完整 /v1/translate 端点。", 120, 128, 456, 36));
        }

        private void BuildBaiduPanel()
        {
            _baiduPanel.Location = new Point(0, 48);
            _baiduPanel.Size = new Size(600, 194);
            _baiduPanel.Visible = false;

            _baiduPanel.Controls.Add(CreateFieldLabel("AppID", 18, 10));
            ConfigureInput(_baiduAppIdTextBox, 120, 4, 260);
            _baiduPanel.Controls.Add(_baiduAppIdTextBox);

            _baiduPanel.Controls.Add(CreateFieldLabel("密钥", 18, 54));
            ConfigureInput(_baiduSecretTextBox, 120, 48, 456);
            _baiduSecretTextBox.UseSystemPasswordChar = true;
            _baiduPanel.Controls.Add(_baiduSecretTextBox);

            _baiduPanel.Controls.Add(CreateHint(
                "在百度翻译开放平台申请通用翻译 API，填写 AppID 与密钥；语言会自动转换为百度代码。",
                120, 88, 456, 44));
        }

        private void BuildTencentPanel()
        {
            _tencentPanel.Location = new Point(0, 48);
            _tencentPanel.Size = new Size(600, 194);
            _tencentPanel.Visible = false;

            _tencentPanel.Controls.Add(CreateFieldLabel("SecretId", 18, 10));
            ConfigureInput(_tencentSecretIdTextBox, 120, 4, 456);
            _tencentPanel.Controls.Add(_tencentSecretIdTextBox);

            _tencentPanel.Controls.Add(CreateFieldLabel("SecretKey", 18, 54));
            ConfigureInput(_tencentSecretKeyTextBox, 120, 48, 456);
            _tencentSecretKeyTextBox.UseSystemPasswordChar = true;
            _tencentPanel.Controls.Add(_tencentSecretKeyTextBox);

            _tencentPanel.Controls.Add(CreateFieldLabel("地域", 18, 98));
            ConfigureInput(_tencentRegionTextBox, 120, 92, 260);
            _tencentPanel.Controls.Add(_tencentRegionTextBox);

            _tencentPanel.Controls.Add(CreateHint(
                "在腾讯云机器翻译控制台创建密钥；地域默认 ap-guangzhou，可按需修改。",
                120, 128, 456, 36));
        }

        private Panel BuildAiPage()
        {
            var page = CreatePage("AI 解释", "配置模型服务、上下文上限与系统提示词");

            var service = CreateCard("模型服务", 78, 314);
            service.Controls.Add(CreateFieldLabel("提供方", 18, 56));
            _aiProviderComboBox.Location = new Point(110, 50);
            _aiProviderComboBox.Width = 340;
            _aiProviderComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
            _aiProviderComboBox.Items.AddRange(new object[]
            {
                "模联平台（OpenAI 兼容）",
                "自定义 OpenAI 兼容",
                "自定义 Anthropic 兼容"
            });
            _aiProviderComboBox.SelectedIndexChanged += (_, __) => UpdateAiProviderState();
            service.Controls.Add(_aiProviderComboBox);

            service.Controls.Add(CreateFieldLabel("接口地址", 18, 100));
            ConfigureInput(_aiUrlTextBox, 120, 94, 456);
            service.Controls.Add(_aiUrlTextBox);

            service.Controls.Add(CreateFieldLabel("API Key", 18, 144));
            ConfigureInput(_aiKeyTextBox, 120, 138, 456);
            _aiKeyTextBox.UseSystemPasswordChar = true;
            service.Controls.Add(_aiKeyTextBox);

            service.Controls.Add(CreateFieldLabel("模型", 18, 188));
            ConfigureInput(_aiModelTextBox, 120, 182, 260);
            service.Controls.Add(_aiModelTextBox);

            _aiHintLabel.AutoSize = false;
            _aiHintLabel.Location = new Point(18, 226);
            _aiHintLabel.Size = new Size(560, 40);
            _aiHintLabel.Tag = "muted";
            _aiHintLabel.Font = new Font("Microsoft YaHei UI", 8.5F);
            service.Controls.Add(_aiHintLabel);

            var session = CreateCard("会话设置", 406, 230);
            session.Controls.Add(CreateFieldLabel("上下文上限", 18, 56));
            _aiContextTokensInput.Location = new Point(120, 50);
            _aiContextTokensInput.Width = 140;
            _aiContextTokensInput.Minimum = 1024;
            _aiContextTokensInput.Maximum = 262144;
            _aiContextTokensInput.Increment = 1024;
            _aiContextTokensInput.ThousandsSeparator = true;
            session.Controls.Add(_aiContextTokensInput);
            session.Controls.Add(CreateHint("token，仅本次会话有效，关闭窗口即清空。", 276, 50, 330, 28));

            session.Controls.Add(CreateFieldLabel("系统提示词", 18, 94));
            ConfigureInput(_aiSystemPromptTextBox, 18, 118, 558);
            _aiSystemPromptTextBox.Height = 82;
            _aiSystemPromptTextBox.Multiline = true;
            _aiSystemPromptTextBox.ScrollBars = ScrollBars.Vertical;
            session.Controls.Add(_aiSystemPromptTextBox);

            page.Controls.AddRange(new Control[] { service, session });
            return page;
        }

        private Panel BuildHotkeyPage()
        {
            var page = CreatePage("键侠专区", "所有功能的全局快捷键集中在这里，保存时统一校验");

            var hotkeyCard = CreateCard("全局快捷键", 66, 300);
            hotkeyCard.Controls.Add(CreateFieldLabel("OCR 识别", 18, 62));
            _ocrHotkeyInput.Location = new Point(130, 56);
            hotkeyCard.Controls.Add(_ocrHotkeyInput);

            hotkeyCard.Controls.Add(CreateFieldLabel("截图翻译", 18, 106));
            _screenshotHotkeyInput.Location = new Point(130, 100);
            hotkeyCard.Controls.Add(_screenshotHotkeyInput);

            hotkeyCard.Controls.Add(CreateFieldLabel("划词翻译", 18, 150));
            _selectionHotkeyInput.Location = new Point(130, 144);
            hotkeyCard.Controls.Add(_selectionHotkeyInput);

            hotkeyCard.Controls.Add(CreateFieldLabel("AI 解释", 18, 194));
            _aiHotkeyInput.Location = new Point(130, 188);
            hotkeyCard.Controls.Add(_aiHotkeyInput);

            hotkeyCard.Controls.Add(CreateHint(
                "点击输入框后按下组合键即可录入；Win 键需勾选右侧复选框。以后新增功能也会统一加入本页。",
                18, 234, 560, 44));

            var tips = CreateCard("小贴士", 380, 120);
            tips.Controls.Add(new Label
            {
                Text = "• 划词翻译：先选中文字，再按快捷键直接翻译。\r\n• AI 解释：有选中文字时优先解释选区，否则进入截图解释。\r\n• 保存时会统一校验四个快捷键是否重复或冲突。",
                AutoSize = false,
                Location = new Point(18, 50),
                Size = new Size(560, 56),
                Font = new Font("Microsoft YaHei UI", 9F),
                Tag = "muted"
            });

            page.Controls.AddRange(new Control[] { hotkeyCard, tips });
            return page;
        }

        private Panel BuildSupportPage()
        {
            var page = CreatePage("支持作者", "如果这个工具帮到了你，欢迎请作者喝一杯奶茶");

            var hero = new ThemedCard
            {
                Emphasized = true,
                Location = new Point(4, 66),
                Size = new Size(600, 112)
            };
            hero.Controls.Add(new Label
            {
                Text = "好工具，值得被更多人用上",
                AutoSize = true,
                Location = new Point(24, 16),
                Font = new Font("Microsoft YaHei UI", 14F, FontStyle.Bold),
                Tag = "accent"
            });
            hero.Controls.Add(new Label
            {
                Text = "RapidOCR 始终免费、离线、无广告。你的每一次支持，都会变成下一个版本的动力：\r\n更多翻译平台、更顺手的交互，以及更少的打扰。",
                AutoSize = false,
                Location = new Point(24, 52),
                Size = new Size(550, 52),
                Font = new Font("Microsoft YaHei UI", 9.5F),
                Tag = "muted"
            });

            var support = new ThemedCard
            {
                Location = new Point(4, 190),
                Size = new Size(600, 310)
            };

            _qrPanel.Location = new Point(22, 20);
            _qrPanel.Size = new Size(250, 136);
            _qrPanel.BackColor = Color.White;
            _qrPanel.Paint += (_, e) =>
            {
                using var pen = new Pen(ThemeManager.Palette.Border);
                e.Graphics.DrawRectangle(pen, 0, 0, _qrPanel.Width - 1, _qrPanel.Height - 1);
            };

            _qrPicture.Dock = DockStyle.Fill;
            _qrPicture.SizeMode = PictureBoxSizeMode.Zoom;
            _qrPicture.BackColor = Color.White;
            _qrPicture.Padding = new Padding(4);
            LoadSupportQrCode();
            _qrPanel.Controls.Add(_qrPicture);
            support.Controls.Add(_qrPanel);

            support.Controls.Add(new Label
            {
                Text = "请作者喝杯奶茶",
                AutoSize = true,
                Location = new Point(296, 20),
                Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold)
            });

            support.Controls.Add(new Label
            {
                Text = "如果 RapidOCR 帮你节省了时间，欢迎扫码支持。\r\n\r\n每一份心意，都会用于新功能开发、翻译平台接入与体验打磨。\r\n\r\n感谢你让工具继续免费、无广告地分享。",
                AutoSize = false,
                Location = new Point(296, 52),
                Size = new Size(284, 112),
                Font = new Font("Microsoft YaHei UI", 9F),
                Tag = "muted"
            });

            support.Controls.Add(new Label
            {
                Text = "合作 / 反馈 / 定制需求",
                AutoSize = true,
                Location = new Point(296, 168),
                Font = new Font("Microsoft YaHei UI", 8.5F),
                Tag = "muted"
            });

            var emailLink = new Label
            {
                Text = SupportEmail,
                AutoSize = true,
                Location = new Point(296, 188),
                Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Underline),
                Tag = "accent",
                Cursor = Cursors.Hand
            };
            emailLink.Click += (_, __) => OpenSupportEmail();
            support.Controls.Add(emailLink);

            var copyEmail = new ThemedButton
            {
                Text = "复制邮箱",
                Size = new Size(112, 32),
                Location = new Point(296, 214)
            };
            copyEmail.Click += (_, __) => CopySupportEmail();
            support.Controls.Add(copyEmail);

            _emailStatus.Text = "已复制到剪贴板";
            _emailStatus.AutoSize = true;
            _emailStatus.Location = new Point(416, 222);
            _emailStatus.Tag = "success";
            _emailStatus.Font = new Font("Microsoft YaHei UI", 8.5F);
            _emailStatus.Visible = false;
            support.Controls.Add(_emailStatus);
            _emailStatusTimer.Tick += (_, __) =>
            {
                _emailStatus.Visible = false;
                _emailStatusTimer.Stop();
            };

            support.Controls.Add(new Label
            {
                Text = "RapidOCR V1.5.0 · 作者 bobo",
                AutoSize = true,
                Location = new Point(296, 268),
                Font = new Font("Microsoft YaHei UI", 8.5F),
                Tag = "muted"
            });

            page.Controls.Add(hero);
            page.Controls.Add(support);
            return page;
        }

        private void LoadSupportQrCode()
        {
            try
            {
                using var stream = typeof(SettingsForm).Assembly
                    .GetManifestResourceStream("RapidOCR.Win.Resources.saoma.png");
                if (stream == null) return;

                using var image = Image.FromStream(stream);
                _qrPicture.Image = new Bitmap(image);
            }
            catch
            {
                // 资源缺失时保持空白，不影响其他设置
            }
        }

        private void CopySupportEmail()
        {
            try
            {
                Clipboard.SetText(SupportEmail);
                _emailStatus.Text = "已复制到剪贴板";
                _emailStatus.Visible = true;
                _emailStatusTimer.Stop();
                _emailStatusTimer.Start();
            }
            catch
            {
                _emailStatus.Text = "复制失败，请手动选择邮箱";
                _emailStatus.Visible = true;
            }
        }

        private void OpenSupportEmail()
        {
            try
            {
                Process.Start(new ProcessStartInfo("mailto:" + SupportEmail) { UseShellExecute = true });
            }
            catch
            {
                CopySupportEmail();
            }
        }

        private void UpdateTranslationProviderState()
        {
            var index = Math.Max(0, _translationProviderCombo.SelectedIndex);
            _platformPanel.Visible = index == 0;
            _baiduPanel.Visible = index == 1;
            _tencentPanel.Visible = index == 2;
            _providerHint.Text = index switch
            {
                1 => "使用百度翻译开放平台通用翻译 API，需要 AppID 与密钥；密钥仅保存在本机。",
                2 => "使用腾讯云机器翻译 TMT，需要 SecretId 与 SecretKey；密钥仅保存在本机。",
                _ => "默认使用模联平台翻译模型，复用平台地址与 API Key，无需额外配置。"
            };
        }

        private void UpdateAiProviderState()
        {
            var isPlatform = _aiProviderComboBox.SelectedIndex <= 0;
            _aiUrlTextBox.Enabled = !isPlatform;
            _aiKeyTextBox.Enabled = !isPlatform;
            _aiHintLabel.Text = isPlatform
                ? "平台模式复用「翻译服务」页的地址与 Key。"
                : "填写兼容接口根地址或完整端点，模型需支持图片输入。";
        }

        private Panel CreatePage(string title, string subtitle)
        {
            var page = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = ThemeManager.Palette.Window
            };
            page.Controls.Add(new Label
            {
                Text = title,
                AutoSize = true,
                Location = new Point(4, 2),
                Font = new Font("Microsoft YaHei UI", 18F, FontStyle.Bold)
            });
            page.Controls.Add(new Label
            {
                Text = subtitle,
                AutoSize = true,
                Location = new Point(6, 42),
                Font = new Font("Microsoft YaHei UI", 9F),
                Tag = "muted"
            });
            return page;
        }

        private static ThemedCard CreateCard(string title, int y, int height)
        {
            return new ThemedCard
            {
                Title = title,
                Location = new Point(4, y),
                Size = new Size(600, height)
            };
        }

        private static Label CreateFieldLabel(string text, int x, int y)
        {
            return new Label { Text = text, AutoSize = true, Location = new Point(x, y) };
        }

        private static Label CreateHint(string text, int x, int y, int width = 560, int height = 22)
        {
            return new Label
            {
                Text = text,
                AutoSize = false,
                Location = new Point(x, y),
                Size = new Size(width, height),
                Font = new Font("Microsoft YaHei UI", 8.5F),
                Tag = "muted"
            };
        }

        private static void ConfigureInput(TextBox textBox, int x, int y, int width)
        {
            textBox.Location = new Point(x, y);
            textBox.Width = width;
            textBox.BorderStyle = BorderStyle.FixedSingle;
            textBox.Font = new Font("Microsoft YaHei UI", 9.5F);
        }

        private static void ConfigureLanguageCombo(ComboBox comboBox, int x, int y, int width, string[] items)
        {
            comboBox.Location = new Point(x, y);
            comboBox.Width = width;
            comboBox.DropDownStyle = ComboBoxStyle.DropDown;
            comboBox.Items.AddRange(items);
        }
    }
}
