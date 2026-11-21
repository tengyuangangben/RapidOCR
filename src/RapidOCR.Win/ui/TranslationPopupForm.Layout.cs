// 文件名: TranslationPopupForm.Layout.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-21
// 功能描述: 翻译浮窗的尺寸自适应逻辑。翻译结果返回后按内容测量所需宽高，
//           自动扩展或收缩窗口；同时把窗口约束在当前屏幕工作区内
// 作用域: RapidOCR.Win 界面层（翻译浮窗专用）
// 依赖关系: System.Windows.Forms、System.Drawing

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace RapidOCR.Win.UI
{
    internal sealed partial class TranslationPopupForm
    {
        /// <summary>当前窗口 DPI 相对 96 的缩放倍数，用于计算最小可读尺寸。</summary>
        private float UiScale => DeviceDpi > 0 ? DeviceDpi / 96F : 1F;

        /// <summary>切换到纯文本视图，并按文本内容自动调整窗口尺寸。</summary>
        private void ShowPlainText(string text, Color color, bool isError = false)
        {
            _plainTextIsError = isError;
            _textBox.Visible = true;
            _textBox.ForeColor = color;
            _textBox.Text = text;
            FitPlainText(text);
        }

        /// <summary>测量纯文本所需宽度与换行后的高度，自动调整窗口。</summary>
        private void FitPlainText(string text)
        {
            var lines = SplitLines(text).ToList();
            var maxLineWidth = MeasureMaxLineWidth(lines, _textBox.Font);
            var desiredWidth = maxLineWidth
                + _contentPanel.Padding.Horizontal
                + SystemInformation.VerticalScrollBarWidth
                + Padding.Horizontal
                + (int)Math.Round(10 * UiScale);
            ApplyWidth(desiredWidth, maxLogicalWidth: 560);
            _contentPanel.PerformLayout();

            var wrapWidth = Math.Max(
                (int)Math.Round(120 * UiScale),
                _textBox.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 4);
            var textHeight = string.IsNullOrEmpty(text)
                ? 0
                : TextRenderer.MeasureText(
                    text,
                    _textBox.Font,
                    new Size(wrapWidth, int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl).Height;

            var desiredHeight = _headerPanel.Height
                + _footerPanel.Height
                + _contentPanel.Padding.Vertical
                + textHeight
                + Padding.Vertical
                + (int)Math.Round(10 * UiScale);
            ApplyHeight(desiredHeight);
            _contentPanel.PerformLayout();

            // 内容未超出可视区域时隐藏滚动条，避免小窗口里出现无意义的滚动条
            var availableHeight = _textBox.ClientSize.Height;
            var scrollBars = textHeight > availableHeight ? ScrollBars.Vertical : ScrollBars.None;
            if (_textBox.ScrollBars != scrollBars)
            {
                // 切换滚动条会重建句柄，重建后文本可能被整体选中，这里主动清除选区
                _textBox.ScrollBars = scrollBars;
                _textBox.SelectionStart = 0;
                _textBox.SelectionLength = 0;
            }

            ClampToWorkingArea();
        }

        /// <summary>
        /// 原文对照模式：先按最长原文/译文句子计算双列宽度，再按表格实际高度调整窗口，
        /// 避免窗口默认很大却只显示一两行内容。
        /// </summary>
        private void FitBilingualView()
        {
            if (IsDisposed) return;

            _textBox.Visible = false;
            var maxOriginal = MeasureMaxLineWidth(_sourceLines, _cellFont);
            var maxTranslated = MeasureMaxLineWidth(_translatedLines, _cellFont);
            // 双列宽度不再按最长句无限放大：内容较短时窗口更紧凑，超长句在列内换行
            var longestLine = Math.Max(maxOriginal, maxTranslated);
            var desiredWidth = Math.Max(
                (int)Math.Round(420 * UiScale),
                Math.Min(
                    longestLine + (int)Math.Round(80 * UiScale),
                    (int)Math.Round(680 * UiScale)));

            ApplyWidth(desiredWidth, maxLogicalWidth: 680);
            _contentPanel.PerformLayout();
            BuildBilingualLayout();
            if (_bilingualTable == null) return;

            _bilingualTable.PerformLayout();
            var tableHeight = Math.Max(
                _bilingualTable.Height,
                _bilingualTable.GetPreferredSize(new Size(_bilingualTable.Width, 0)).Height);
            var desiredHeight = _headerPanel.Height
                + _footerPanel.Height
                + _contentPanel.Padding.Vertical
                + tableHeight
                + Padding.Vertical
                + (int)Math.Round(6 * UiScale);

            ApplyHeight(desiredHeight);
            ClampToWorkingArea();
        }

        /// <summary>按内容期望宽度设置窗口宽度，并限制在可读范围、指定上限与屏幕宽度内。</summary>
        private void ApplyWidth(int desiredWidth, int maxLogicalWidth)
        {
            var work = Screen.FromControl(this).WorkingArea;
            var minWidth = Math.Max(MinimumSize.Width, (int)Math.Round(320 * UiScale));
            var maxWidth = Math.Max(minWidth, Math.Min(
                work.Width - (int)Math.Round(40 * UiScale),
                (int)Math.Round(maxLogicalWidth * UiScale)));
            var width = Math.Max(minWidth, Math.Min(desiredWidth, maxWidth));
            if (Width != width) Width = width;
        }

        /// <summary>按内容期望高度设置窗口高度，最高不超过工作区的 80%，超出后内部滚动。</summary>
        private void ApplyHeight(int desiredHeight)
        {
            var work = Screen.FromControl(this).WorkingArea;
            var minHeight = Math.Max(MinimumSize.Height, (int)Math.Round(150 * UiScale));
            var maxHeight = Math.Max(minHeight, (int)Math.Round(work.Height * 0.8));
            var height = Math.Max(minHeight, Math.Min(desiredHeight, maxHeight));
            if (Height != height) Height = height;
        }

        /// <summary>窗口自动变大后重新贴回工作区，避免超出屏幕右下边缘。</summary>
        private void ClampToWorkingArea()
        {
            if (!Visible) return;

            var work = Screen.FromControl(this).WorkingArea;
            var left = Math.Min(Math.Max(Left, work.Left), Math.Max(work.Left, work.Right - Width));
            var top = Math.Min(Math.Max(Top, work.Top), Math.Max(work.Top, work.Bottom - Height));
            if (left != Left || top != Top) Location = new Point(left, top);
        }

        /// <summary>测量多行文本中最宽一行所占像素宽度。</summary>
        private static int MeasureMaxLineWidth(IEnumerable<string> lines, Font font)
        {
            var maxWidth = 0;
            foreach (var line in lines)
            {
                var content = string.IsNullOrEmpty(line) ? " " : line;
                var width = TextRenderer.MeasureText(
                    content,
                    font,
                    new Size(4096, 4096),
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width;
                if (width > maxWidth) maxWidth = width;
            }
            return maxWidth;
        }

        private static IEnumerable<string> SplitLines(string text)
        {
            return text.Replace("\r\n", "\n").Split('\n');
        }
    }
}
