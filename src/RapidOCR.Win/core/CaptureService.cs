// 文件名: CaptureService.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-21
// 功能描述: 屏幕取图服务，提供「复用系统截图工具取图」与「按屏幕矩形直接抓取」两种能力，
//           并对图像做 DPI/像素格式归一化，规避 GDI+ 常见问题
// 作用域: RapidOCR.Win 模块内部
// 依赖关系: System.Drawing、System.Windows.Forms、user32.dll（剪贴板序列号）

using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RapidOCR.Win.Core
{
    internal static class CaptureService
    {
        [DllImport("user32.dll")]
        private static extern uint GetClipboardSequenceNumber();

        /// <summary>
        /// 拉起 Windows 系统截图工具，等待截图写入剪贴板后取图。
        /// 必须在 UI 线程调用（剪贴板访问要求 STA）。超时返回 null。
        /// </summary>
        public static async Task<Bitmap?> CaptureBySystemSnipAsync(int timeoutSeconds = 25)
        {
            var sequenceStart = GetClipboardSequenceNumber();
            try { Clipboard.Clear(); } catch { }

            LaunchSystemSnip();

            var deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);
            while (DateTime.UtcNow < deadline)
            {
                // 使用异步等待，避免阻塞托盘消息循环
                await Task.Delay(150);

                var sequenceNow = GetClipboardSequenceNumber();
                if (sequenceNow == sequenceStart) continue;

                Image? clipboardImage = null;
                try
                {
                    if (Clipboard.ContainsImage()) clipboardImage = Clipboard.GetImage();
                }
                catch
                {
                    clipboardImage = null;
                }

                if (clipboardImage == null) continue;

                try { return Normalize(clipboardImage); }
                finally { clipboardImage.Dispose(); }
            }

            return null;
        }

        /// <summary>
        /// 直接抓取屏幕矩形区域（用于划词翻译）。矩形使用虚拟屏幕物理像素坐标。
        /// </summary>
        public static Bitmap CaptureRegion(Rectangle region)
        {
            var virtualScreen = SystemInformation.VirtualScreen;
            region = Rectangle.Intersect(region, virtualScreen);
            if (region.Width <= 0 || region.Height <= 0)
                throw new ArgumentException("选区无效，请重新拖选。", nameof(region));

            var bitmap = new Bitmap(region.Width, region.Height, PixelFormat.Format32bppArgb);
            try
            {
                using var graphics = Graphics.FromImage(bitmap);
                graphics.CopyFromScreen(region.Left, region.Top, 0, 0, region.Size, CopyPixelOperation.SourceCopy);
                return bitmap;
            }
            catch
            {
                bitmap.Dispose();
                throw;
            }
        }

        /// <summary>把截图保存为 PNG，返回完整文件路径。</summary>
        public static string SaveCapture(Bitmap bitmap, string captureDirectory)
        {
            Directory.CreateDirectory(captureDirectory);
            var fileName = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".png";
            var filePath = Path.Combine(captureDirectory, fileName);
            bitmap.Save(filePath, ImageFormat.Png);
            return filePath;
        }

        /// <summary>统一转换为 32bppArgb，避免部分显卡驱动下 GDI+ 保存失败。</summary>
        private static Bitmap Normalize(Image source)
        {
            var normalized = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);
            try
            {
                using var graphics = Graphics.FromImage(normalized);
                graphics.PageUnit = GraphicsUnit.Pixel;
                graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(source, 0, 0, source.Width, source.Height);
                return normalized;
            }
            catch
            {
                normalized.Dispose();
                throw;
            }
        }

        /// <summary>优先使用系统截图协议，失败时回退到经典截图工具。</summary>
        private static void LaunchSystemSnip()
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "ms-screenclip:")
                {
                    UseShellExecute = true
                });
            }
            catch
            {
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("snippingtool.exe")
                    {
                        UseShellExecute = true
                    });
                }
                catch
                {
                    // 两种方式都不可用时由上层提示「未检测到截图」
                }
            }
        }
    }
}
