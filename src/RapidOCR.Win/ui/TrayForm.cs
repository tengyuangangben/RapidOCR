// 文件名: TrayForm.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-21
// 功能描述: 托盘主窗体生命周期与基础能力，包括托盘菜单、多热键注册、设置入口、
//           缓存清理、开机自启与托盘图标恢复；具体功能动作见 TrayForm.Actions.cs
// 作用域: RapidOCR.Win 界面层
// 依赖关系: core 下的配置、热键、OCR、翻译、划词监听服务，ui 下的设置与结果窗口

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;
using RapidOCR.Win.Core;

namespace RapidOCR.Win.UI
{
    internal sealed partial class TrayForm : Form
    {
        private readonly NotifyIcon _notify;
        private readonly ContextMenuStrip _menu;
        private readonly ToolStripMenuItem _selectionMenuItem;
        private readonly ToolStripMenuItem _toolbarMenuItem;
        private readonly string _appRoot;
        private readonly HotkeyManager _hotkeys = new();
        private readonly OcrService _ocrService;
        private readonly TranslateService _translateService = new();
        private readonly SelectionWatcher _selectionWatcher = new();

        private Config _config;
        private TaskbarWatcher? _taskbarWatcher;
        private TranslationPopupForm? _translationPopup;
        private AiExplainForm? _aiForm;
        private FloatingToolbarForm? _toolbar;
        private bool _capturing;
        private bool _selectionBusy;

        public TrayForm()
        {
            ShowInTaskbar = false;
            WindowState = FormWindowState.Minimized;
            Opacity = 0;
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            Icon = AppIcon.Small;
            Load += OnLoaded;
            FormClosing += OnFormClosing;

            _appRoot = PickDataRoot();
            Directory.CreateDirectory(_appRoot);
            Directory.CreateDirectory(Path.Combine(_appRoot, "logs"));
            Directory.CreateDirectory(Path.Combine(_appRoot, "captures"));

            _config = Config.Load(Path.Combine(_appRoot, "settings.json"));
            ThemeManager.Initialize(_config.Theme);
            if (_config.CleanImagesOnStart || _config.CleanLogsOnStart) CleanCache();

            _ocrService = new OcrService(_appRoot);

            _notify = new NotifyIcon { Text = "RapidOCR" };
            _menu = new ContextMenuStrip();
            _selectionMenuItem = new ToolStripMenuItem("划词翻译");
            _toolbarMenuItem = new ToolStripMenuItem("浮窗工具栏");

            _menu.Items.Add(new ToolStripMenuItem("截图识别", null, (_, __) => _ = StartOcrAsync()));
            _menu.Items.Add(new ToolStripMenuItem("截图翻译", null, (_, __) => _ = StartScreenshotTranslateAsync()));
            _menu.Items.Add(_selectionMenuItem);
            _menu.Items.Add(new ToolStripMenuItem("AI 解释（截图 / 划词）", null, (_, __) => _ = StartAiExplainAsync()));
            _menu.Items.Add(_toolbarMenuItem);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(new ToolStripMenuItem("设置", null, (_, __) => ShowSettings()));
            _menu.Items.Add(new ToolStripMenuItem("退出", null, (_, __) => Exit()));

            _selectionMenuItem.Click += (_, __) => _ = TranslateLastSelectionAsync();
            _toolbarMenuItem.Click += (_, __) => SetToolbarVisible(!_config.ToolbarVisible);
            ThemeManager.ApplyMenu(_menu);
            ThemeManager.ThemeChanged += (_, __) => ThemeManager.ApplyMenu(_menu);
        }

        private void OnLoaded(object? sender, EventArgs e)
        {
            _notify.Icon = AppIcon.Load(32);
            _notify.Visible = true;
            _notify.ContextMenuStrip = _menu;

            RegisterHotkeys();
            ApplyAutoStart(_config.AutoStart);
            StartSelectionWatcher();
            ApplyToolbarVisibility();
            ShowBalloon("RapidOCR 已启动 (托盘图标可右键设置)");

            _taskbarWatcher = new TaskbarWatcher(() =>
            {
                try
                {
                    _notify.Visible = false;
                    _notify.Visible = true;
                }
                catch { }
            });
        }

        /// <summary>常驻监听鼠标拖选，只记录选区，不主动触发翻译。</summary>
        private void StartSelectionWatcher()
        {
            try
            {
                _selectionWatcher.Start();
            }
            catch (Exception exception)
            {
                ShowBalloon("划词选区监听启动失败：" + exception.Message);
                AppendErrorLog("selection_hook_failed: " + exception);
            }
        }

        /// <summary>按配置显示或隐藏桌面浮窗工具栏。</summary>
        private void ApplyToolbarVisibility()
        {
            if (_config.ToolbarVisible)
            {
                EnsureToolbar();
                if (_toolbar is { IsDisposed: false })
                {
                    if (!_toolbar.Visible) _toolbar.Show();
                    _toolbar.ApplySavedPosition(_config.ToolbarLeft, _config.ToolbarTop);
                }
            }
            else
            {
                if (_toolbar is { IsDisposed: false }) _toolbar.Hide();
            }

            _toolbarMenuItem.Checked = _config.ToolbarVisible;
        }

        private void EnsureToolbar()
        {
            if (_toolbar is { IsDisposed: false }) return;

            _toolbar = new FloatingToolbarForm();
            _toolbar.OcrRequested += (_, __) => _ = StartOcrAsync();
            _toolbar.ScreenshotTranslateRequested += (_, __) => _ = StartScreenshotTranslateAsync();
            _toolbar.SelectionTranslateRequested += (_, __) => _ = TranslateLastSelectionAsync();
            _toolbar.AiExplainRequested += (_, __) => _ = StartAiExplainAsync();
            _toolbar.SettingsRequested += (_, __) => ShowSettings();
            _toolbar.HideRequested += (_, __) => SetToolbarVisible(false);
            _toolbar.PositionChanged += (_, __) => SaveToolbarPosition();
            _toolbar.FormClosed += (_, __) => _toolbar = null;
        }

        private void SetToolbarVisible(bool visible)
        {
            _config.ToolbarVisible = visible;
            _config.Save(Path.Combine(_appRoot, "settings.json"));
            ApplyToolbarVisibility();
        }

        private void SaveToolbarPosition()
        {
            if (_toolbar is not { IsDisposed: false }) return;
            var location = _toolbar.MainIconScreenLocation;
            _config.ToolbarLeft = location.X;
            _config.ToolbarTop = location.Y;
            _config.Save(Path.Combine(_appRoot, "settings.json"));
        }

        /// <summary>注册四个独立热键，冲突时统一提示。</summary>
        private void RegisterHotkeys()
        {
            _hotkeys.UnregisterAll();
            var failed = new List<string>();

            var ocrBinding = _config.GetOcrHotkey();
            if (!_hotkeys.TryRegister(HotkeyIds.Ocr, ocrBinding, () => _ = StartOcrAsync()))
                failed.Add($"截图识别（{ocrBinding.DisplayText()}）");

            if (!_hotkeys.TryRegister(HotkeyIds.ScreenshotTranslate, _config.ScreenshotTranslateHotkey, () => _ = StartScreenshotTranslateAsync()))
                failed.Add($"截图翻译（{_config.ScreenshotTranslateHotkey.DisplayText()}）");

            if (!_hotkeys.TryRegister(HotkeyIds.SelectionTranslate, _config.SelectionTranslateHotkey, () => _ = TranslateLastSelectionAsync()))
                failed.Add($"划词翻译（{_config.SelectionTranslateHotkey.DisplayText()}）");

            if (!_hotkeys.TryRegister(HotkeyIds.AiExplain, _config.AiExplainHotkey, () => _ = StartAiExplainAsync()))
                failed.Add($"AI 解释（{_config.AiExplainHotkey.DisplayText()}）");

            if (failed.Count > 0)
                ShowBalloon("热键注册失败：" + string.Join("、", failed) + "，请在设置中更换");
        }

        private void ShowSettings()
        {
            _hotkeys.UnregisterAll();

            // 从置顶悬浮球打开时，先隐藏悬浮球并让设置窗口置顶，确保窗口出现在最前
            var toolbarWasVisible = _toolbar is { IsDisposed: false, Visible: true };
            if (toolbarWasVisible) _toolbar!.Hide();

            try
            {
                using var form = new SettingsForm(_config);
                form.TopMost = true;
                form.Shown += (_, __) =>
                {
                    try { SetForegroundWindow(form.Handle); } catch { }
                    form.Activate();
                    form.BringToFront();
                };

                var result = form.ShowDialog();

                if (result == DialogResult.OK)
                {
                    _config = form.Result;
                    _config.Save(Path.Combine(_appRoot, "settings.json"));
                    ThemeManager.SetMode(_config.Theme);
                    ApplyAutoStart(_config.AutoStart);
                    if (_config.CleanImagesOnStart) CleanCache();
                }
            }
            finally
            {
                ApplyToolbarVisibility();
            }

            RegisterHotkeys();
        }

        private void Exit()
        {
            if (_config.CleanImagesOnExit || _config.CleanLogsOnExit) CleanCache();

            try { _selectionWatcher.Stop(); } catch { }
            try { if (_translationPopup is { IsDisposed: false }) _translationPopup.Close(); } catch { }
            try { if (_aiForm is { IsDisposed: false }) _aiForm.Close(); } catch { }
            try { if (_toolbar is { IsDisposed: false }) _toolbar.Close(); } catch { }

            _hotkeys.Dispose();
            try
            {
                _notify.Visible = false;
                _notify.Dispose();
            }
            catch { }
            _taskbarWatcher?.Dispose();
            try { Close(); } catch { }
        }

        private void OnFormClosing(object? sender, FormClosingEventArgs e)
        {
            try
            {
                _notify.Visible = false;
                _notify.Dispose();
            }
            catch { }
            _selectionWatcher.Stop();
            try { if (_toolbar is { IsDisposed: false }) _toolbar.Close(); } catch { }
            _hotkeys.Dispose();
        }

        private void CleanCache()
        {
            try
            {
                var captureDirectory = Path.Combine(_appRoot, "captures");
                if (Directory.Exists(captureDirectory)
                    && (_config.CleanImagesOnStart || _config.CleanImagesOnExit))
                {
                    foreach (var file in Directory.GetFiles(captureDirectory, "*.png"))
                    {
                        try { File.Delete(file); } catch { }
                    }
                }

                if (_config.CleanLogsOnStart || _config.CleanLogsOnExit)
                {
                    var lastOutput = Path.Combine(_appRoot, "rapidocr_last.txt");
                    try { File.WriteAllText(lastOutput, string.Empty); } catch { }
                }
            }
            catch { }
        }

        private void AppendErrorLog(string content)
        {
            try
            {
                var errorPath = Path.Combine(_appRoot, "logs", "errors.log");
                var line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n" + content + "\r\n\r\n";
                File.AppendAllText(errorPath, line, Encoding.UTF8);
            }
            catch { }
        }

        private void ShowBalloon(string text)
        {
            _notify.BalloonTipTitle = "OCR";
            _notify.BalloonTipText = text;
            _notify.ShowBalloonTip(2000);
        }

        private static bool IsWritable(string path)
        {
            try
            {
                Directory.CreateDirectory(path);
                var probeFile = Path.Combine(path, ".__perm_test");
                File.WriteAllText(probeFile, "x");
                File.Delete(probeFile);
                return true;
            }
            catch { return false; }
        }

        private static string PickDataRoot()
        {
            var baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
            var programData = Path.Combine(baseDirectory, "data");
            if (IsWritable(programData)) return programData;

            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var fallback = Path.Combine(localAppData, "RapidOCR", "data");
            Directory.CreateDirectory(fallback);
            return fallback;
        }

        private void ApplyAutoStart(bool enable)
        {
            try
            {
                using var runKey = Registry.CurrentUser.OpenSubKey(
                    "Software\\Microsoft\\Windows\\CurrentVersion\\Run", true);
                const string valueName = "RapidOCR.Win";
                var executablePath = Application.ExecutablePath;
                if (enable) runKey?.SetValue(valueName, '"' + executablePath + '"');
                else runKey?.DeleteValue(valueName, false);
            }
            catch { }
        }

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        /// <summary>删除原图及 OCR 服务产生的缩放图、增强图，避免缓存膨胀。</summary>
        private static void TryDeleteCaptureFiles(string? filePath)
        {
            if (string.IsNullOrEmpty(filePath)) return;

            var directory = Path.GetDirectoryName(filePath);
            var baseName = Path.GetFileNameWithoutExtension(filePath);
            var candidates = new List<string> { filePath };
            if (!string.IsNullOrEmpty(directory))
            {
                candidates.Add(Path.Combine(directory, baseName + "_scaled.png"));
                candidates.Add(Path.Combine(directory, baseName + "_enh.png"));
                candidates.Add(Path.Combine(directory, baseName + "_scaled_enh.png"));
            }

            foreach (var candidate in candidates)
            {
                try
                {
                    if (File.Exists(candidate)) File.Delete(candidate);
                }
                catch { }
            }
        }
    }
}
