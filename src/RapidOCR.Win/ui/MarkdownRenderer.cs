// 文件名: MarkdownRenderer.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-21
// 功能描述: 轻量 Markdown 渲染器，将 LLM 返回的 Markdown 文本渲染到 RichTextBox，
//           支持标题、粗体/斜体、行内代码、代码块、列表、引用、分隔线与简单表格
// 作用域: RapidOCR.Win 界面层（AI 解释窗口专用）
// 依赖关系: System.Windows.Forms、System.Drawing、System.Text.RegularExpressions

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace RapidOCR.Win.UI
{
    internal sealed class MarkdownRenderer : IDisposable
    {
        private static readonly Color TextColor = Color.FromArgb(32, 32, 32);
        private static readonly Color HeadingColor = Color.FromArgb(28, 56, 120);
        private static readonly Color MutedColor = Color.FromArgb(110, 118, 130);
        private static readonly Color LinkColor = Color.FromArgb(0, 102, 204);
        private static readonly Color InlineCodeColor = Color.FromArgb(165, 55, 45);
        private static readonly Color InlineCodeBackground = Color.FromArgb(242, 243, 247);
        private static readonly Color CodeBlockColor = Color.FromArgb(55, 60, 68);
        private static readonly Color CodeBlockBackground = Color.FromArgb(244, 246, 250);

        private static readonly string[] InlineMarkers = { "***", "___", "**", "__", "~~", "`", "*", "_", "[", "\\" };

        private readonly RichTextBox _box;
        private readonly Dictionary<(float Size, FontStyle Style, bool Mono), Font> _fonts = new();
        private bool _disposed;

        public MarkdownRenderer(RichTextBox box)
        {
            _box = box;
        }

        /// <summary>渲染一段完整的 Markdown 文本，追加到 RichTextBox 末尾。</summary>
        public void Append(string markdown)
        {
            if (_disposed || string.IsNullOrEmpty(markdown)) return;

            var lines = markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var index = 0;
            while (index < lines.Length)
            {
                var rawLine = lines[index];
                var trimmed = rawLine.TrimStart();

                if (IsCodeFence(trimmed))
                {
                    index = AppendCodeBlock(lines, index);
                    continue;
                }

                if (string.IsNullOrWhiteSpace(rawLine))
                {
                    AppendNewLine();
                    index++;
                    continue;
                }

                if (TryAppendHeading(trimmed))
                {
                    index++;
                    continue;
                }

                if (IsHorizontalRule(trimmed))
                {
                    AppendText("────────────────────────", 10F, FontStyle.Regular, MutedColor);
                    AppendNewLine();
                    index++;
                    continue;
                }

                if (trimmed.StartsWith(">"))
                {
                    AppendText("│ ", 10F, FontStyle.Regular, MutedColor);
                    AppendInline(trimmed.TrimStart('>').TrimStart(), 10F, FontStyle.Italic, MutedColor);
                    AppendNewLine();
                    index++;
                    continue;
                }

                if (TryAppendListItem(trimmed))
                {
                    index++;
                    continue;
                }

                if (trimmed.StartsWith("|") && trimmed.Contains('|'))
                {
                    index = AppendTable(lines, index);
                    continue;
                }

                AppendInline(rawLine.TrimEnd(), 10F, FontStyle.Regular, TextColor);
                AppendNewLine();
                index++;
            }

            _box.ScrollToCaret();
        }

        private int AppendCodeBlock(string[] lines, int start)
        {
            var language = lines[start].TrimStart().TrimStart('`', '~').Trim();
            if (!string.IsNullOrWhiteSpace(language))
            {
                AppendText(language + Environment.NewLine, 9F, FontStyle.Regular, MutedColor, true, CodeBlockBackground);
            }

            var index = start + 1;
            while (index < lines.Length && !IsCodeFence(lines[index].TrimStart()))
            {
                AppendText(lines[index] + Environment.NewLine, 9.5F, FontStyle.Regular, CodeBlockColor, true, CodeBlockBackground);
                index++;
            }
            if (index < lines.Length) index++;

            AppendNewLine();
            return index;
        }

        private bool TryAppendHeading(string trimmed)
        {
            var match = Regex.Match(trimmed, @"^(#{1,6})\s+(.*)$");
            if (!match.Success) return false;

            var level = match.Groups[1].Value.Length;
            var size = level switch
            {
                1 => 15.5F,
                2 => 14F,
                3 => 12.5F,
                4 => 11.5F,
                5 => 11F,
                _ => 10.5F
            };

            AppendInline(match.Groups[2].Value, size, FontStyle.Bold, HeadingColor);
            AppendNewLine();
            if (level <= 2) AppendNewLine();
            return true;
        }

        private bool TryAppendListItem(string trimmed)
        {
            var match = Regex.Match(trimmed, @"^(\s*)([-*+]|\d+[.)])\s+(.*)$");
            if (!match.Success) return false;

            var indent = Math.Min(match.Groups[1].Value.Length, 8);
            var marker = match.Groups[2].Value;
            var isBullet = marker.Length == 1;
            AppendText(new string(' ', indent) + (isBullet ? "• " : marker + " "), 10F, FontStyle.Regular, MutedColor);
            AppendInline(match.Groups[3].Value, 10F, FontStyle.Regular, TextColor);
            AppendNewLine();
            return true;
        }

        private int AppendTable(string[] lines, int start)
        {
            var rows = new List<List<string>>();
            var index = start;
            while (index < lines.Length)
            {
                var trimmed = lines[index].Trim();
                if (!trimmed.StartsWith("|") || !trimmed.Contains('|')) break;

                if (Regex.IsMatch(trimmed, @"^\|?\s*:?-{3,}:?\s*(\|\s*:?-{3,}:?\s*)+\|?$"))
                {
                    index++;
                    continue;
                }

                var cells = trimmed.Trim('|').Split('|').Select(cell => cell.Trim()).ToList();
                if (cells.Count > 0) rows.Add(cells);
                index++;
            }

            if (rows.Count == 0) return start + 1;

            var headers = rows[0];
            var dataRows = rows.Skip(1).ToList();

            // 两列表格最常见：按「字段：值」渲染，比强行对齐更易读
            if (headers.Count == 2 && dataRows.Count > 0)
            {
                foreach (var row in dataRows)
                {
                    AppendText("• ", 10F, FontStyle.Regular, MutedColor);
                    AppendInline(row.ElementAtOrDefault(0) ?? string.Empty, 10F, FontStyle.Bold, TextColor);
                    AppendText("：", 10F, FontStyle.Regular, TextColor);
                    AppendInline(row.ElementAtOrDefault(1) ?? string.Empty, 10F, FontStyle.Regular, TextColor);
                    AppendNewLine();
                }
            }
            else
            {
                AppendInline(string.Join("  |  ", headers), 10F, FontStyle.Bold, TextColor);
                AppendNewLine();
                foreach (var row in dataRows)
                {
                    AppendInline(string.Join("  |  ", row), 10F, FontStyle.Regular, TextColor);
                    AppendNewLine();
                }
            }

            AppendNewLine();
            return index;
        }

        /// <summary>
        /// 解析行内 Markdown。为避免过度复杂，粗体/斜体内部不再嵌套其他格式，
        /// 但代码、链接、删除线等常见语法均可正常渲染。
        /// </summary>
        private void AppendInline(string text, float size, FontStyle style, Color color)
        {
            if (string.IsNullOrEmpty(text)) return;

            var index = 0;
            while (index < text.Length)
            {
                if (!TryFindMarker(text, index, out var markerIndex, out var marker))
                {
                    AppendText(text.Substring(index), size, style, color);
                    return;
                }

                if (markerIndex > index)
                    AppendText(text.Substring(index, markerIndex - index), size, style, color);

                index = markerIndex;

                if (marker == "\\")
                {
                    if (index + 1 < text.Length)
                    {
                        AppendText(text.Substring(index + 1, 1), size, style, color);
                        index += 2;
                    }
                    else
                    {
                        AppendText("\\", size, style, color);
                        index++;
                    }
                    continue;
                }

                if (marker == "`")
                {
                    var codeEnd = text.IndexOf('`', index + 1);
                    if (codeEnd > index + 1)
                    {
                        AppendText(text.Substring(index + 1, codeEnd - index - 1), 9.5F, FontStyle.Regular,
                            InlineCodeColor, true, InlineCodeBackground);
                        index = codeEnd + 1;
                        continue;
                    }
                }

                if (marker is "***" or "___")
                {
                    var boldItalicEnd = text.IndexOf(marker, index + 3, StringComparison.Ordinal);
                    if (boldItalicEnd > index + 3)
                    {
                        AppendText(text.Substring(index + 3, boldItalicEnd - index - 3), size,
                            style | FontStyle.Bold | FontStyle.Italic, color);
                        index = boldItalicEnd + 3;
                        continue;
                    }
                }

                if (marker is "**" or "__")
                {
                    var boldEnd = text.IndexOf(marker, index + 2, StringComparison.Ordinal);
                    if (boldEnd > index + 2)
                    {
                        AppendText(text.Substring(index + 2, boldEnd - index - 2), size,
                            style | FontStyle.Bold, color);
                        index = boldEnd + 2;
                        continue;
                    }
                }

                if (marker == "~~")
                {
                    var strikeEnd = text.IndexOf("~~", index + 2, StringComparison.Ordinal);
                    if (strikeEnd > index + 2)
                    {
                        AppendText(text.Substring(index + 2, strikeEnd - index - 2), size,
                            style | FontStyle.Strikeout, color);
                        index = strikeEnd + 2;
                        continue;
                    }
                }

                if (marker is "*" or "_")
                {
                    var italicEnd = text.IndexOf(marker, index + 1, StringComparison.Ordinal);
                    if (italicEnd > index + 1)
                    {
                        AppendText(text.Substring(index + 1, italicEnd - index - 1), size,
                            style | FontStyle.Italic, color);
                        index = italicEnd + 1;
                        continue;
                    }
                }

                if (marker == "[")
                {
                    var closeBracket = text.IndexOf(']', index + 1);
                    if (closeBracket > index + 1
                        && closeBracket + 1 < text.Length
                        && text[closeBracket + 1] == '(')
                    {
                        var closeParen = text.IndexOf(')', closeBracket + 2);
                        if (closeParen > closeBracket + 1)
                        {
                            var linkText = text.Substring(index + 1, closeBracket - index - 1);
                            var url = text.Substring(closeBracket + 2, closeParen - closeBracket - 2);
                            AppendText(linkText, size, style | FontStyle.Underline, LinkColor);
                            if (!string.IsNullOrWhiteSpace(url)
                                && !string.Equals(url, linkText, StringComparison.Ordinal))
                            {
                                AppendText(" (" + url + ")", 8.5F, FontStyle.Regular, MutedColor);
                            }
                            index = closeParen + 1;
                            continue;
                        }
                    }
                }

                // 没有成对标记时按普通文本输出
                AppendText(marker, size, style, color);
                index += marker.Length;
            }
        }

        private static bool TryFindMarker(string text, int start, out int index, out string marker)
        {
            index = -1;
            marker = string.Empty;

            foreach (var candidate in InlineMarkers)
            {
                var found = text.IndexOf(candidate, start, StringComparison.Ordinal);
                if (found < 0) continue;
                if (index < 0 || found < index || (found == index && candidate.Length > marker.Length))
                {
                    index = found;
                    marker = candidate;
                }
            }

            return index >= 0;
        }

        private void AppendText(string text, float size, FontStyle style, Color color, bool mono = false, Color? background = null)
        {
            if (string.IsNullOrEmpty(text)) return;

            _box.SelectionStart = _box.TextLength;
            _box.SelectionLength = 0;
            _box.SelectionFont = GetFont(size, style, mono);
            _box.SelectionColor = color;
            _box.SelectionBackColor = background ?? _box.BackColor;
            _box.AppendText(text);
        }

        private void AppendNewLine()
        {
            AppendText(Environment.NewLine, 10F, FontStyle.Regular, TextColor);
        }

        private Font GetFont(float size, FontStyle style, bool mono)
        {
            var key = (size, style, mono);
            if (_fonts.TryGetValue(key, out var font)) return font;

            font = new Font(mono ? "Consolas" : "Microsoft YaHei UI", size, style);
            _fonts[key] = font;
            return font;
        }

        private static bool IsCodeFence(string trimmedLine)
        {
            return trimmedLine.StartsWith("```") || trimmedLine.StartsWith("~~~");
        }

        private static bool IsHorizontalRule(string trimmedLine)
        {
            return Regex.IsMatch(trimmedLine, @"^(-{3,}|\*{3,}|_{3,})$");
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            foreach (var font in _fonts.Values) font.Dispose();
            _fonts.Clear();
        }
    }
}
