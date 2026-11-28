// 文件名: CaptureService.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-21
// 功能描述: 屏幕取图服务，提供「复用系统截图工具取图」与「按屏幕矩形直接抓取」两种能力，
//           并对图像做 DPI/像素格式归一化，规避 GDI+ 常见问题
// 作用域: RapidOCR.Win 模块内部
// 依赖关系: System.Drawing、System.Windows.Forms、user32.dll（剪贴板序列号）

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RapidOCR.Win.Core
{
    /// <summary>系统截图的结果：Canceled 为 true 表示用户主动取消，调用方应静默结束。</summary>
    internal sealed record SnipCaptureResult(Bitmap? Image, bool Canceled)
    {
        public static SnipCaptureResult Success(Bitmap image) => new(image, false);
        public static SnipCaptureResult Cancel() => new(null, true);
        public static SnipCaptureResult Failure() => new(null, false);
    }

    internal static class CaptureService
    {
        [DllImport("user32.dll")]
        private static extern uint GetClipboardSequenceNumber();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out WindowRect rect);

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct WindowRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        /// <summary>
        /// 拉起 Windows 系统截图工具并等待截图写入剪贴板。
        /// 通过「截图工具前台窗口 + 全屏遮罩窗口是否可见」判断取消：
        /// 用户按 Esc 后遮罩消失且剪贴板没有新图片，立即返回取消。
        /// </summary>
        public static async Task<SnipCaptureResult> CaptureBySystemSnipAsync(int timeoutSeconds = 25)
        {
            var sequenceStart = GetClipboardSequenceNumber();
            var startedUtc = DateTime.UtcNow;

            LaunchSystemSnip();

            var deadline = startedUtc.AddSeconds(timeoutSeconds);
            var activitySeen = false;
            var lastActivityUtc = DateTime.MinValue;
            var lastOverlayCheckUtc = DateTime.MinValue;
            var overlayVisible = false;

            while (DateTime.UtcNow < deadline)
            {
                // 使用异步等待，避免阻塞托盘消息循环
                await Task.Delay(100);

                var image = TryReadClipboardImage(sequenceStart);
                if (image != null) return SnipCaptureResult.Success(image);

                var now = DateTime.UtcNow;
                if ((now - lastOverlayCheckUtc).TotalMilliseconds >= 150)
                {
                    lastOverlayCheckUtc = now;
                    overlayVisible = HasVisibleSnipOverlay();
                }

                // 只以全屏截图遮罩是否可见作为活动信号，避免 SnippingTool 进程常驻导致一直等到超时
                var activity = overlayVisible;
                if (activity)
                {
                    activitySeen = true;
                    lastActivityUtc = now;
                    continue;
                }

                // 截图遮罩已经消失，先给剪贴板一个短暂的写入窗口，再判定为取消
                if (activitySeen && (now - lastActivityUtc).TotalMilliseconds >= 250)
                {
                    var lateImage = await WaitForClipboardImageAsync(sequenceStart, 450).ConfigureAwait(true);
                    return lateImage != null ? SnipCaptureResult.Success(lateImage) : SnipCaptureResult.Cancel();
                }

                // 截图工具始终没有出现，视为启动失败或瞬间取消，静默结束
                if (!activitySeen && (now - startedUtc).TotalSeconds >= 6)
                {
                    return SnipCaptureResult.Cancel();
                }
            }

            return SnipCaptureResult.Failure();
        }

        private static async Task<Bitmap?> WaitForClipboardImageAsync(uint sequenceStart, int timeoutMilliseconds)
        {
            var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMilliseconds);
            while (DateTime.UtcNow < deadline)
            {
                var image = TryReadClipboardImage(sequenceStart);
                if (image != null) return image;
                await Task.Delay(60);
            }
            return null;
        }

        private static Bitmap? TryReadClipboardImage(uint sequenceStart)
        {
            if (GetClipboardSequenceNumber() == sequenceStart) return null;

            Image? clipboardImage = null;
            try
            {
                if (Clipboard.ContainsImage()) clipboardImage = Clipboard.GetImage();
            }
            catch
            {
                clipboardImage = null;
            }

            if (clipboardImage == null) return null;
            try { return Normalize(clipboardImage); }
            finally { clipboardImage.Dispose(); }
        }

        /// <summary>判断当前是否有覆盖屏幕的系统截图遮罩窗口。</summary>
        private static bool HasVisibleSnipOverlay()
        {
            var screens = Screen.AllScreens;
            var found = false;

            EnumWindows((window, _) =>
            {
                if (!IsWindowVisible(window)) return true;

                GetWindowThreadProcessId(window, out var processId);
                if (processId == 0) return true;

                string processName;
                try
                {
                    using var process = System.Diagnostics.Process.GetProcessById((int)processId);
                    processName = process.ProcessName;
                }
                catch
                {
                    return true;
                }

                if (!IsSnipProcessName(processName)) return true;
                if (!GetWindowRect(window, out var rect)) return true;

                var width = rect.Right - rect.Left;
                var height = rect.Bottom - rect.Top;
                foreach (var screen in screens)
                {
                    if (width >= screen.Bounds.Width * 0.8 && height >= screen.Bounds.Height * 0.8)
                    {
                        found = true;
                        return false;
                    }
                }

                return true;
            }, IntPtr.Zero);

            return found;
        }

        private static bool IsSnipProcessName(string processName)
        {
            return processName.Contains("SnippingTool", StringComparison.OrdinalIgnoreCase)
                || processName.Contains("ScreenSketch", StringComparison.OrdinalIgnoreCase)
                || processName.Contains("ScreenClipping", StringComparison.OrdinalIgnoreCase);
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
