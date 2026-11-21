// 文件名: AppIcon.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-22
// 功能描述: 统一读取内嵌的 OCRlogo.ico，供窗体、托盘图标与设置页品牌标识使用，
//           避免不同 DPI 或发布目录缺失图标文件时退回系统默认图标
// 作用域: RapidOCR.Win 界面层全局
// 依赖关系: OCRlogo.ico（嵌入资源）、System.Drawing

using System;
using System.Drawing;

namespace RapidOCR.Win.UI
{
    internal static class AppIcon
    {
        private const string ResourceName = "RapidOCR.Win.Resources.OCRlogo.ico";
        private static Icon? _small;

        /// <summary>窗体和托盘共用的小尺寸图标（32px），进程内只加载一次。</summary>
        public static Icon Small => _small ??= Load(32);

        /// <summary>按指定尺寸读取图标；资源缺失时回退到系统默认应用图标。</summary>
        public static Icon Load(int size)
        {
            try
            {
                using var stream = typeof(AppIcon).Assembly.GetManifestResourceStream(ResourceName);
                if (stream == null) return (Icon)SystemIcons.Application.Clone();
                return size > 0 ? new Icon(stream, size, size) : new Icon(stream);
            }
            catch
            {
                return (Icon)SystemIcons.Application.Clone();
            }
        }

        /// <summary>把图标转换成位图，用于设置窗口左上角的品牌标识。</summary>
        public static Bitmap? CreateBitmap(int size)
        {
            try
            {
                using var icon = Load(size);
                return icon.ToBitmap();
            }
            catch
            {
                return null;
            }
        }
    }
}
