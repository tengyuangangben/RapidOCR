// 文件名: ThemePalette.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-22
// 功能描述: 明暗主题调色板定义。集中管理设置窗口、翻译浮窗、AI 窗口、悬浮球与菜单的颜色，
//           避免各界面散落硬编码色值
// 作用域: RapidOCR.Win 界面层全局
// 依赖关系: System.Drawing

using System.Drawing;

namespace RapidOCR.Win.UI
{
    /// <summary>一套完整主题色。所有界面只允许从这里取色，保证明暗切换一致。</summary>
    internal sealed class ThemePalette
    {
        public Color Window { get; init; }
        public Color Surface { get; init; }
        public Color SurfaceAlt { get; init; }
        public Color SurfaceHover { get; init; }
        public Color Card { get; init; }
        public Color CardBorder { get; init; }
        public Color Border { get; init; }
        public Color TextPrimary { get; init; }
        public Color TextSecondary { get; init; }
        public Color TextMuted { get; init; }
        public Color Accent { get; init; }
        public Color AccentHover { get; init; }
        public Color AccentText { get; init; }
        public Color AccentSoft { get; init; }
        public Color Input { get; init; }
        public Color InputBorder { get; init; }
        public Color Menu { get; init; }
        public Color MenuText { get; init; }
        public Color MenuHover { get; init; }
        public Color Error { get; init; }
        public Color Success { get; init; }

        /// <summary>浅色主题：暖白纸感底色 + 墨色文字 + 松石绿强调色。</summary>
        public static readonly ThemePalette Light = new()
        {
            Window = Color.FromArgb(245, 244, 240),
            Surface = Color.FromArgb(255, 255, 255),
            SurfaceAlt = Color.FromArgb(238, 236, 230),
            SurfaceHover = Color.FromArgb(232, 229, 221),
            Card = Color.FromArgb(255, 255, 255),
            CardBorder = Color.FromArgb(228, 224, 214),
            Border = Color.FromArgb(214, 209, 198),
            TextPrimary = Color.FromArgb(27, 30, 36),
            TextSecondary = Color.FromArgb(90, 98, 112),
            TextMuted = Color.FromArgb(132, 138, 150),
            Accent = Color.FromArgb(15, 118, 110),
            AccentHover = Color.FromArgb(13, 101, 94),
            AccentText = Color.FromArgb(255, 255, 255),
            AccentSoft = Color.FromArgb(227, 241, 238),
            Input = Color.FromArgb(251, 251, 248),
            InputBorder = Color.FromArgb(212, 208, 198),
            Menu = Color.FromArgb(255, 255, 255),
            MenuText = Color.FromArgb(27, 30, 36),
            MenuHover = Color.FromArgb(232, 229, 221),
            Error = Color.FromArgb(180, 35, 24),
            Success = Color.FromArgb(6, 118, 71)
        };

        /// <summary>深色主题：石墨黑底 + 冷灰文字 + 薄荷绿强调色。</summary>
        public static readonly ThemePalette Dark = new()
        {
            Window = Color.FromArgb(16, 18, 22),
            Surface = Color.FromArgb(23, 26, 32),
            SurfaceAlt = Color.FromArgb(18, 20, 25),
            SurfaceHover = Color.FromArgb(33, 37, 45),
            Card = Color.FromArgb(24, 27, 34),
            CardBorder = Color.FromArgb(39, 44, 53),
            Border = Color.FromArgb(48, 54, 65),
            TextPrimary = Color.FromArgb(232, 234, 238),
            TextSecondary = Color.FromArgb(162, 170, 184),
            TextMuted = Color.FromArgb(111, 119, 132),
            Accent = Color.FromArgb(61, 214, 196),
            AccentHover = Color.FromArgb(91, 227, 211),
            AccentText = Color.FromArgb(11, 17, 22),
            AccentSoft = Color.FromArgb(28, 46, 44),
            Input = Color.FromArgb(30, 34, 42),
            InputBorder = Color.FromArgb(48, 54, 65),
            Menu = Color.FromArgb(27, 31, 39),
            MenuText = Color.FromArgb(232, 234, 238),
            MenuHover = Color.FromArgb(42, 48, 59),
            Error = Color.FromArgb(249, 112, 102),
            Success = Color.FromArgb(71, 205, 137)
        };
    }
}
