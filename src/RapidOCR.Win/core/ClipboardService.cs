// 文件名: ClipboardService.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-21
// 功能描述: 剪贴板写入服务，同时写入纯文本与 HTML Format，保留 OCR 排版以便粘贴到 Word/邮件
// 作用域: RapidOCR.Win 模块内部
// 依赖关系: System.Windows.Forms（DataObject / Clipboard）

using System;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace RapidOCR.Win.Core
{
    internal static class ClipboardService
    {
        /// <summary>
        /// 写入纯文本与 HTML 两种格式。HTML 采用 CF_HTML 规范并精确计算片段偏移。
        /// </summary>
        public static void SetTextAndHtml(string text, string fragmentHtml, string dataRoot)
        {
            try
            {
                var dataObject = new DataObject();
                dataObject.SetData(DataFormats.UnicodeText, text);
                dataObject.SetData(DataFormats.Text, text);

                var encoding = new UTF8Encoding(false);
                const string contentPrefix = "<html><body>\r\n<!--StartFragment-->";
                const string contentSuffix = "<!--EndFragment-->\r\n</body></html>";
                var content = contentPrefix + fragmentHtml + contentSuffix;
                var contentBytes = encoding.GetBytes(content);

                // CF_HTML 头部长度固定为占位串长度，偏移量按 UTF-8 字节计算
                const string headerTemplate =
                    "Version:0.9\r\n" +
                    "StartHTML:0000000000\r\n" +
                    "EndHTML:0000000000\r\n" +
                    "StartFragment:0000000000\r\n" +
                    "EndFragment:0000000000\r\n";
                var headerLength = encoding.GetByteCount(headerTemplate);

                var startHtml = headerLength;
                var startFragment = headerLength + encoding.GetByteCount(contentPrefix);
                var endFragment = startFragment + encoding.GetByteCount(fragmentHtml);
                var endHtml = startHtml + contentBytes.Length;

                var finalHeader = new StringBuilder();
                finalHeader.Append("Version:0.9\r\n");
                finalHeader.Append($"StartHTML:{startHtml:D10}\r\n");
                finalHeader.Append($"EndHTML:{endHtml:D10}\r\n");
                finalHeader.Append($"StartFragment:{startFragment:D10}\r\n");
                finalHeader.Append($"EndFragment:{endFragment:D10}\r\n");

                var finalContent = finalHeader + content;

                // 保留调试输出，便于排查粘贴排版问题
                try
                {
                    var logDirectory = Path.Combine(dataRoot, "logs");
                    Directory.CreateDirectory(logDirectory);
                    File.WriteAllText(Path.Combine(logDirectory, "clipboard.html"), finalContent, encoding);
                    File.WriteAllText(Path.Combine(logDirectory, "clipboard.txt"), text, encoding);
                }
                catch { }

                using var stream = new MemoryStream(encoding.GetBytes(finalContent));
                dataObject.SetData("HTML Format", stream);
                dataObject.SetData(DataFormats.Html, finalContent);

                Clipboard.SetDataObject(dataObject, true);
            }
            catch
            {
                // HTML 写入失败时保证纯文本可用
                try { Clipboard.SetText(text); } catch { }
            }
        }
    }
}
