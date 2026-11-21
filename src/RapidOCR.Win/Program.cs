// 文件名: Program.cs
// 作 者: AI自动生成
// 创建时间: 2026-07-24（原始版本），2026-11-21 扩展翻译与 AI 解释
// 功能描述: 程序入口，初始化高 DPI 模式并启动托盘主窗体
// 作用域: RapidOCR.Win 模块入口
// 依赖关系: ui/TrayForm.cs

using System;
using System.Windows.Forms;
using RapidOCR.Win.UI;

namespace RapidOCR.Win
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            // 物理像素坐标对划词选区与区域截图至关重要，先声明 Per-Monitor V2
            try { Application.SetHighDpiMode(HighDpiMode.PerMonitorV2); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new TrayForm());
        }
    }
}
