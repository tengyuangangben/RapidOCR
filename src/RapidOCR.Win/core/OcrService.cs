// 文件名: OcrService.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-21
// 功能描述: RapidOCR 引擎定位、命令行调用、识别结果降级重试与排版重建，
//           从主程序抽离后同时服务截图识别、截图翻译与划词翻译
// 作用域: RapidOCR.Win 模块内部
// 依赖关系: RapidOCR-json.exe 离线引擎、System.Drawing、System.Text.Json

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;

namespace RapidOCR.Win.Core
{
    /// <summary>OCR 识别出的单个文本块，Box 为四点多边形坐标。</summary>
    internal sealed record OcrItem(string Text, PointF[] Box, float Score);

    /// <summary>一次完整识别的结果，同时提供原始文本块、按行文本、纯文本与 HTML。</summary>
    internal sealed record OcrOutcome(List<OcrItem> Items, List<string> Lines, string PlainText, string Html);

    internal sealed class OcrService
    {
        private readonly string _dataRoot;

        public OcrService(string dataRoot)
        {
            _dataRoot = dataRoot;
        }

        /// <summary>
        /// 识别指定图片。若识别行数不足 4 行，会再对原图与灰度增强图重试并取行数最多者，
        /// 与旧版本行为保持一致。
        /// </summary>
        public OcrOutcome Recognize(string imagePath)
        {
            var enginePath = FindEngine();
            if (enginePath == null)
                throw new InvalidOperationException("缺少 RapidOCR 引擎（RapidOCR_json.exe）");

            var workingDirectory = Path.GetDirectoryName(enginePath)!;
            EnsureModelAliases(workingDirectory);

            // 与原流程一致：先按最长边缩放，再交给引擎识别
            var normalizedPath = NormalizeForOcr(imagePath);
            var items = RunRapidOcr(BuildStartInfo(enginePath, workingDirectory, normalizedPath));

            if (CountUniqueLines(items) < 4)
            {
                var retryItems = RunRapidOcr(BuildStartInfo(enginePath, workingDirectory, normalizedPath));
                var enhancedPath = EnhanceForOcr(normalizedPath);
                var enhancedItems = RunRapidOcr(BuildStartInfo(enginePath, workingDirectory, enhancedPath));

                var best = items;
                if (CountUniqueLines(retryItems) > CountUniqueLines(best)) best = retryItems;
                if (CountUniqueLines(enhancedItems) > CountUniqueLines(best)) best = enhancedItems;
                items = best;
            }

            var lines = BuildLines(items);
            return new OcrOutcome(items, lines, string.Join(Environment.NewLine, lines), BuildHtml(lines));
        }

        /// <summary>查找带 models 目录的完整引擎包，找不到时回退到精简 exe。</summary>
        public string? FindEngine()
        {
            var baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
            var preferred = new List<string>();
            var fallback = new List<string>();

            var directory = new DirectoryInfo(baseDirectory);
            for (var level = 0; level < 6 && directory != null; level++)
            {
                preferred.Add(Path.Combine(directory.FullName, "scripts", "tools", "rapidocr", "win7_x64_RapidOCR-json", "RapidOCR-json.exe"));
                preferred.Add(Path.Combine(directory.FullName, "scripts", "tools", "rapid_extracted", "win7_x64_RapidOCR-json", "RapidOCR-json.exe"));
                fallback.Add(Path.Combine(directory.FullName, "scripts", "tools", "RapidOCR_json.exe"));
                directory = directory.Parent;
            }

            preferred.Add(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "OCRApp", "rapidocr", "RapidOCR_json.exe"));
            fallback.Add(Path.Combine(baseDirectory, "RapidOCR_json.exe"));

            foreach (var path in preferred)
            {
                if (!File.Exists(path)) continue;
                var exeDirectory = Path.GetDirectoryName(path)!;
                if (Directory.Exists(Path.Combine(exeDirectory, "models"))) return path;
            }

            return fallback.FirstOrDefault(File.Exists);
        }

        private static ProcessStartInfo BuildStartInfo(string enginePath, string workingDirectory, string imagePath)
        {
            return new ProcessStartInfo
            {
                FileName = enginePath,
                Arguments = "--ensureAscii=1 --image_path=\"" + imagePath + "\"",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                WorkingDirectory = workingDirectory
            };
        }

        /// <summary>补齐部分引擎版本缺失的模型别名文件。</summary>
        private static void EnsureModelAliases(string engineDirectory)
        {
            try
            {
                var modelsDirectory = Path.Combine(engineDirectory, "models");
                if (!Directory.Exists(modelsDirectory)) return;

                var recV3 = Path.Combine(modelsDirectory, "ch_PP-OCRv3_rec_infer.onnx");
                if (!File.Exists(recV3))
                {
                    var recV4 = Path.Combine(modelsDirectory, "rec_ch_PP-OCRv4_infer.onnx");
                    if (File.Exists(recV4)) File.Copy(recV4, recV3, true);
                }

                var keys = Path.Combine(modelsDirectory, "ppocr_keys_v1.txt");
                if (!File.Exists(keys))
                {
                    var chineseDictionary = Path.Combine(modelsDirectory, "dict_chinese.txt");
                    if (File.Exists(chineseDictionary)) File.Copy(chineseDictionary, keys, true);
                }
            }
            catch
            {
                // 别名补齐失败不阻断识别，引擎自身会给出错误信息
            }
        }

        private List<OcrItem> RunRapidOcr(ProcessStartInfo startInfo)
        {
            try
            {
                using var process = Process.Start(startInfo)!;
                var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
                process.WaitForExit();

                try { File.WriteAllText(Path.Combine(_dataRoot, "rapidocr_last.txt"), output, Encoding.UTF8); } catch { }

                var json = ExtractJson(output);
                var items = new List<OcrItem>();
                if (string.IsNullOrEmpty(json)) return items;

                using var document = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true });
                var root = document.RootElement;
                if (!root.TryGetProperty("code", out var codeElement)) return items;
                if (codeElement.GetInt32() != 100) return items;
                if (!root.TryGetProperty("data", out var dataElement)) return items;

                foreach (var item in dataElement.EnumerateArray())
                {
                    var text = item.GetProperty("text").GetString() ?? string.Empty;
                    var box = item.GetProperty("box").EnumerateArray()
                        .Select(point => new PointF(point[0].GetSingle(), point[1].GetSingle()))
                        .ToArray();
                    var score = item.TryGetProperty("score", out var scoreElement) ? scoreElement.GetSingle() : 0f;
                    items.Add(new OcrItem(text, box, score));
                }

                return items;
            }
            catch
            {
                return new List<OcrItem>();
            }
        }

        /// <summary>从引擎输出中提取 JSON 主体，兼容 BOM、日志前缀与多行输出。</summary>
        private static string? ExtractJson(string output)
        {
            if (string.IsNullOrEmpty(output)) return null;
            var text = output.TrimStart('\uFEFF').Trim();

            var start = text.IndexOf('{');
            var end = text.LastIndexOf('}');
            if (start >= 0 && end > start) return text.Substring(start, end - start + 1);

            foreach (var line in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Reverse())
            {
                var trimmed = line.Trim();
                var lineStart = trimmed.IndexOf('{');
                var lineEnd = trimmed.LastIndexOf('}');
                if (lineStart >= 0 && lineEnd > lineStart)
                    return trimmed.Substring(lineStart, lineEnd - lineStart + 1);
            }

            return null;
        }

        /// <summary>按 Y 坐标聚类文本块，重建识别行。</summary>
        private static List<List<OcrItem>> GroupIntoLines(IReadOnlyList<OcrItem> items)
        {
            var sorted = items.OrderBy(item => item.Box[0].Y).ThenBy(item => item.Box[0].X).ToList();
            var averageHeight = sorted.Count > 0
                ? sorted.Average(item => Math.Abs(item.Box[3].Y - item.Box[0].Y))
                : 20f;
            var threshold = Math.Max(12f, averageHeight * 0.6f);

            var lines = new List<List<OcrItem>>();
            foreach (var item in sorted)
            {
                var placed = false;
                foreach (var line in lines)
                {
                    var lineY = line[0].Box[0].Y;
                    if (Math.Abs(lineY - item.Box[0].Y) <= threshold)
                    {
                        line.Add(item);
                        placed = true;
                        break;
                    }
                }
                if (!placed) lines.Add(new List<OcrItem> { item });
            }
            return lines;
        }

        private static string BuildHtml(IReadOnlyList<string> lines)
        {
            var builder = new StringBuilder();
            builder.Append("<div style='font-family:Segoe UI;font-size:14px;'>");
            foreach (var lineText in lines)
            {
                var text = string.IsNullOrWhiteSpace(lineText) ? "&nbsp;" : WebUtility.HtmlEncode(lineText);
                builder.Append("<div>").Append(text).Append("</div>");
            }
            builder.Append("</div>");
            return builder.ToString();
        }

        /// <summary>按坐标聚类后输出按行文本，供翻译浮窗保持原文行结构。</summary>
        private static List<string> BuildLines(IReadOnlyList<OcrItem> items)
        {
            var lines = new List<string>();
            foreach (var line in GroupIntoLines(items))
            {
                lines.Add(string.Join(" ", line.OrderBy(item => item.Box[0].X).Select(item => item.Text)));
            }
            return lines;
        }

        private static int CountUniqueLines(IReadOnlyList<OcrItem> items)
        {
            if (items.Count == 0) return 0;
            var averageHeight = items.Average(item => Math.Abs(item.Box[3].Y - item.Box[0].Y));
            var threshold = Math.Max(12f, averageHeight * 0.6f);
            var lineYs = new List<float>();
            foreach (var item in items.OrderBy(item => item.Box[0].Y))
            {
                var y = item.Box[0].Y;
                if (!lineYs.Any(value => Math.Abs(value - y) <= threshold)) lineYs.Add(y);
            }
            return lineYs.Count;
        }

        /// <summary>灰度化并拉伸对比度，作为低置信度场景的重试输入。</summary>
        private static string EnhanceForOcr(string filePath)
        {
            try
            {
                using var source = (Bitmap)Image.FromFile(filePath);
                var enhancedPath = Path.Combine(
                    Path.GetDirectoryName(filePath)!,
                    Path.GetFileNameWithoutExtension(filePath) + "_enh.png");
                using var target = new Bitmap(source.Width, source.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                for (var y = 0; y < source.Height; y++)
                {
                    for (var x = 0; x < source.Width; x++)
                    {
                        var color = source.GetPixel(x, y);
                        var gray = (int)(0.299 * color.R + 0.587 * color.G + 0.114 * color.B);
                        gray = Math.Max(0, Math.Min(255, (int)((gray - 128) * 1.2 + 128)));
                        target.SetPixel(x, y, Color.FromArgb(255, gray, gray, gray));
                    }
                }
                target.Save(enhancedPath, System.Drawing.Imaging.ImageFormat.Png);
                return enhancedPath;
            }
            catch
            {
                return filePath;
            }
        }

        /// <summary>超大图按最长边 2200px 缩放，降低检测耗时与内存占用。</summary>
        public static string NormalizeForOcr(string filePath)
        {
            try
            {
                using var source = (Bitmap)Image.FromFile(filePath);
                const int maxSide = 2200;
                var width = source.Width;
                var height = source.Height;
                var scale = 1.0;
                if (Math.Max(width, height) > maxSide)
                    scale = maxSide / (double)Math.Max(width, height);

                if (Math.Abs(scale - 1.0) <= 0.001) return filePath;

                var targetWidth = (int)Math.Round(width * scale);
                var targetHeight = (int)Math.Round(height * scale);
                var scaledPath = Path.Combine(
                    Path.GetDirectoryName(filePath)!,
                    Path.GetFileNameWithoutExtension(filePath) + "_scaled.png");
                using var target = new Bitmap(targetWidth, targetHeight, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using var graphics = Graphics.FromImage(target);
                graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(source, 0, 0, targetWidth, targetHeight);
                target.Save(scaledPath, System.Drawing.Imaging.ImageFormat.Png);
                return scaledPath;
            }
            catch
            {
                return filePath;
            }
        }
    }
}
