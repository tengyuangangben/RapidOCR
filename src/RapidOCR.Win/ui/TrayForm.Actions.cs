// 文件名: TrayForm.Actions.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-21
// 功能描述: 托盘主窗体的功能动作部分，负责截图识别、截图翻译、划词翻译、AI 解释的具体流程编排；
//           划词翻译采用「先拖选内容，再按快捷键」的直接触发方式
// 作用域: RapidOCR.Win 界面层
// 依赖关系: TrayForm.cs 中的字段与基础方法、core 下的截图/OCR/翻译/LLM 服务

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using RapidOCR.Win.Core;

namespace RapidOCR.Win.UI
{
    internal sealed partial class TrayForm
    {
        /// <summary>原有能力：截图识别并把排版文本写入剪贴板。</summary>
        private async Task StartOcrAsync()
        {
            if (_capturing) return;
            _capturing = true;
            var toolbarWasVisible = HideToolbarForCapture();
            string? captureFile = null;

            try
            {
                var capture = await CaptureService.CaptureBySystemSnipAsync();
                if (capture.Canceled) return;
                var bitmap = capture.Image;
                if (bitmap == null)
                {
                    ShowBalloon("未检测到截图");
                    return;
                }

                using (bitmap) captureFile = CaptureService.SaveCapture(bitmap, Path.Combine(_appRoot, "captures"));
                var file = captureFile;
                var outcome = await Task.Run(() => _ocrService.Recognize(file));

                if (outcome.Items.Count == 0)
                {
                    ClipboardService.SetTextAndHtml(string.Empty, "<html><body></body></html>", _appRoot);
                    ShowBalloon("未识别到文字");
                }
                else
                {
                    ClipboardService.SetTextAndHtml(outcome.PlainText, outcome.Html, _appRoot);
                    ShowBalloon("文本已复制到剪贴板");
                }
            }
            catch (Exception exception)
            {
                ShowBalloon("识别失败: " + exception.Message);
                AppendErrorLog(exception.ToString());
            }
            finally
            {
                // 每次识别结束立即删除本次截图与缩放/增强临时图，不受清理开关影响
                TryDeleteCaptureFiles(captureFile);
                RestoreToolbar(toolbarWasVisible);
                _capturing = false;
            }
        }

        /// <summary>截图翻译：系统截图 → OCR → 平台翻译 → 结果浮窗。</summary>
        private async Task StartScreenshotTranslateAsync()
        {
            if (_capturing) return;
            _capturing = true;
            var toolbarWasVisible = HideToolbarForCapture();
            string? captureFile = null;

            try
            {
                var capture = await CaptureService.CaptureBySystemSnipAsync();
                if (capture.Canceled) return;
                var bitmap = capture.Image;
                if (bitmap == null)
                {
                    ShowBalloon("未检测到截图");
                    return;
                }

                using (bitmap) captureFile = CaptureService.SaveCapture(bitmap, Path.Combine(_appRoot, "captures"));
                var file = captureFile;
                var outcome = await Task.Run(() => _ocrService.Recognize(file));

                if (outcome.Lines.Count == 0 || string.IsNullOrWhiteSpace(outcome.PlainText))
                {
                    ShowBalloon("未识别到文字");
                    return;
                }

                ShowTranslationPopup(outcome.Lines, new Rectangle(Cursor.Position, new Size(1, 1)));
            }
            catch (Exception exception)
            {
                ShowBalloon("截图翻译失败: " + exception.Message);
                AppendErrorLog("screenshot_translate_failed: " + exception);
            }
            finally
            {
                TryDeleteCaptureFiles(captureFile);
                RestoreToolbar(toolbarWasVisible);
                _capturing = false;
            }
        }

        /// <summary>AI 解释：优先解释当前选中文字，未选中文字时截图解释；可基于上下文多轮追问。</summary>
        private async Task StartAiExplainAsync()
        {
            if (_capturing) return;
            _capturing = true;
            var toolbarWasVisible = HideToolbarForCapture();

            try
            {
                // 优先读取真实选中文字：有选区时直接进入划词解释，不拉起系统截图
                var selectedText = await ClipboardSelectionService.TryGetSelectedTextAsync();
                if (!string.IsNullOrWhiteSpace(selectedText))
                {
                    ShowAiExplainWithText(selectedText);
                    return;
                }

                var capture = await CaptureService.CaptureBySystemSnipAsync();
                if (capture.Canceled) return;
                var bitmap = capture.Image;
                if (bitmap == null)
                {
                    ShowBalloon("未检测到截图");
                    return;
                }

                using (bitmap)
                {
                    if (_aiForm is { IsDisposed: false })
                    {
                        _aiForm.ReplaceImage(bitmap);
                        _aiForm.Activate();
                    }
                    else
                    {
                        _aiForm = new AiExplainForm(_config, bitmap);
                        _aiForm.FormClosed += (_, __) => _aiForm = null;
                        _aiForm.Show();
                        _aiForm.Activate();
                    }
                }
            }
            catch (Exception exception)
            {
                ShowBalloon("AI 解释失败: " + exception.Message);
                AppendErrorLog("ai_explain_failed: " + exception);
            }
            finally
            {
                RestoreToolbar(toolbarWasVisible);
                _capturing = false;
            }
        }

        /// <summary>打开或复用 AI 窗口，以选中文字作为上下文。</summary>
        private void ShowAiExplainWithText(string selectedText)
        {
            if (_aiForm is { IsDisposed: false })
            {
                _aiForm.ReplaceTextContext(selectedText);
                _aiForm.Activate();
                return;
            }

            _aiForm = new AiExplainForm(_config, selectedText);
            _aiForm.FormClosed += (_, __) => _aiForm = null;
            _aiForm.Show();
            _aiForm.Activate();
        }

        /// <summary>
        /// 划词翻译：先尝试复制当前前台应用中的选中文本（支持双击/三击/键盘选区），
        /// 读取失败时回退到最近一次鼠标拖选区域做 OCR。
        /// </summary>
        private async Task TranslateLastSelectionAsync()
        {
            if (_selectionBusy) return;
            _selectionBusy = true;

            try
            {
                var selectedText = await ClipboardSelectionService.TryGetSelectedTextAsync();
                if (!string.IsNullOrWhiteSpace(selectedText))
                {
                    var lines = SplitSelectedText(selectedText);
                    var anchor = _selectionWatcher.TryGetRecentSelection(TimeSpan.FromSeconds(120), out var recent)
                        ? recent
                        : new Rectangle(Cursor.Position, new Size(1, 1));
                    ShowTranslationPopup(lines, anchor);
                    return;
                }

                if (!_selectionWatcher.IsActive)
                {
                    ShowBalloon("划词选区监听未启动，请重启程序或检查权限");
                    return;
                }

                if (!_selectionWatcher.TryGetRecentSelection(TimeSpan.FromSeconds(120), out var region))
                {
                    ShowBalloon("未读取到选中文本，请拖选文本后再试");
                    return;
                }

                await TranslateRegionCoreAsync(region);
            }
            finally
            {
                _selectionBusy = false;
            }
        }

        private static List<string> SplitSelectedText(string text)
        {
            var lines = new List<string>();
            foreach (var rawLine in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                var line = rawLine.Trim();
                if (line.Length > 0) lines.Add(line);
            }

            if (lines.Count == 0) lines.Add(text.Trim());
            return lines;
        }

        /// <summary>区域 OCR 回退路径：抓取最近拖选区域，保留少量边距避免文字被裁。</summary>
        private async Task TranslateRegionCoreAsync(Rectangle region)
        {
            var toolbarWasVisible = HideToolbarForCapture();
            string? captureFile = null;

            try
            {
                var captureRect = Rectangle.Intersect(
                    Rectangle.Inflate(region, 3, 2),
                    SystemInformation.VirtualScreen);
                using var bitmap = CaptureService.CaptureRegion(captureRect);
                captureFile = CaptureService.SaveCapture(bitmap, Path.Combine(_appRoot, "captures"));
                var file = captureFile;
                var outcome = await Task.Run(() => _ocrService.Recognize(file));

                if (outcome.Lines.Count == 0 || string.IsNullOrWhiteSpace(outcome.PlainText))
                {
                    ShowBalloon("未识别到文字");
                    return;
                }

                ShowTranslationPopup(outcome.Lines, region);
            }
            catch (Exception exception)
            {
                ShowBalloon("划词翻译失败: " + exception.Message);
                AppendErrorLog("selection_translate_failed: " + exception);
            }
            finally
            {
                TryDeleteCaptureFiles(captureFile);
                RestoreToolbar(toolbarWasVisible);
            }
        }

        /// <summary>展示翻译浮窗，异步按行填充译文；窗口被关闭时不再回写界面。</summary>
        private async void ShowTranslationPopup(IReadOnlyList<string> sourceLines, Rectangle anchor)
        {
            TranslationPopupForm? popup = null;
            var lines = new List<string>(sourceLines);
            try
            {
                if (_translationPopup is { IsDisposed: false }) _translationPopup.Close();

                popup = new TranslationPopupForm(lines, _config.TranslationTargetLang, _config.TranslationDisplayMode);
                _translationPopup = popup;
                popup.FormClosed += (_, __) =>
                {
                    if (_translationPopup == popup) _translationPopup = null;
                };
                popup.ShowNear(anchor);

                var translations = await _translateService.TranslateLinesAsync(_config, lines, CancellationToken.None);
                if (!popup.IsDisposed) popup.SetResult(translations);
            }
            catch (Exception exception)
            {
                if (popup != null && !popup.IsDisposed) popup.SetError(exception.Message);
                AppendErrorLog("translate_failed: " + exception);
            }
        }

        /// <summary>截图期间临时隐藏工具栏，避免工具栏被截入选区。</summary>
        private bool HideToolbarForCapture()
        {
            if (_toolbar is { Visible: true })
            {
                _toolbar.Hide();
                return true;
            }
            return false;
        }

        private void RestoreToolbar(bool wasVisible)
        {
            if (!wasVisible || !_config.ToolbarVisible) return;
            if (_toolbar is { IsDisposed: false }) _toolbar.Show();
        }
    }
}
