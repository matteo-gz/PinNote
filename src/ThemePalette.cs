using System.Windows.Media;

namespace PinNote
{
    public sealed class ThemePalette
    {
        public readonly string Name;
        public readonly SolidColorBrush WindowBg;
        public readonly SolidColorBrush HeaderBg;
        public readonly SolidColorBrush WindowBorder;
        public readonly SolidColorBrush InputBg;
        public readonly SolidColorBrush InputBorder;
        public readonly SolidColorBrush RowHoverBg;
        public readonly SolidColorBrush PrimaryText;
        public readonly SolidColorBrush SecondaryText;
        public readonly SolidColorBrush DoneText;
        public readonly SolidColorBrush AccentBrush;
        public readonly SolidColorBrush PinActiveBg;
        public readonly SolidColorBrush PinActiveFg;
        public readonly SolidColorBrush ButtonHoverBg;
        public readonly SolidColorBrush SwatchBrush;

        private ThemePalette(
            string name,
            string windowBg,
            string headerBg,
            string windowBorder,
            string inputBg,
            string inputBorder,
            string rowHoverBg,
            string primaryText,
            string secondaryText,
            string doneText,
            string accent,
            string pinActiveBg,
            string pinActiveFg,
            string buttonHoverBg,
            string swatch)
        {
            Name = name;
            WindowBg = MakeFrozenBrush(windowBg);
            HeaderBg = MakeFrozenBrush(headerBg);
            WindowBorder = MakeFrozenBrush(windowBorder);
            InputBg = MakeFrozenBrush(inputBg);
            InputBorder = MakeFrozenBrush(inputBorder);
            RowHoverBg = MakeFrozenBrush(rowHoverBg);
            PrimaryText = MakeFrozenBrush(primaryText);
            SecondaryText = MakeFrozenBrush(secondaryText);
            DoneText = MakeFrozenBrush(doneText);
            AccentBrush = MakeFrozenBrush(accent);
            PinActiveBg = MakeFrozenBrush(pinActiveBg);
            PinActiveFg = MakeFrozenBrush(pinActiveFg);
            ButtonHoverBg = MakeFrozenBrush(buttonHoverBg);
            SwatchBrush = MakeFrozenBrush(swatch);
        }

        private static SolidColorBrush MakeFrozenBrush(string hex)
        {
            Color c = (Color)ColorConverter.ConvertFromString(hex);
            SolidColorBrush brush = new SolidColorBrush(c);
            brush.Freeze();
            return brush;
        }

        public static readonly ThemePalette[] All = new ThemePalette[]
        {
            // 0: 经典暖阳黄
            new ThemePalette(
                "暖阳黄",
                "#FFFDF3",
                "#FFF3B8",
                "#DEC978",
                "#FFFFFF",
                "#E5D58E",
                "#FFF6CC",
                "#262216",
                "#786F52",
                "#A69E82",
                "#C88A00",
                "#2E2918",
                "#FFF8D6",
                "#F2E29B",
                "#F4C430"),

            // 1: 护眼薄荷绿
            new ThemePalette(
                "薄荷绿",
                "#F4FCF7",
                "#D6F2E0",
                "#9AD1B0",
                "#FFFFFF",
                "#B5DFC6",
                "#E5F7EC",
                "#192B20",
                "#597A66",
                "#8BA695",
                "#1B8A4B",
                "#1B3B28",
                "#E8F9EE",
                "#BFE6CE",
                "#34B368"),

            // 2: 清爽晴空蓝
            new ThemePalette(
                "晴空蓝",
                "#F4F9FE",
                "#D6E9FA",
                "#99C2E6",
                "#FFFFFF",
                "#B5D4F0",
                "#E5F1FC",
                "#182636",
                "#58738F",
                "#8AA0B8",
                "#1967D2",
                "#1A334D",
                "#E8F3FE",
                "#BDD9F2",
                "#3B8EEA"),

            // 3: 极夜深灰（暗色模式）
            new ThemePalette(
                "极夜灰",
                "#1E2025",
                "#282B33",
                "#3E434F",
                "#16181C",
                "#383D48",
                "#292D36",
                "#ECEFF4",
                "#8E96A4",
                "#616875",
                "#5E9EFF",
                "#5E9EFF",
                "#12151A",
                "#363B46",
                "#5E9EFF")
        };

        public static ThemePalette Get(int index)
        {
            if (index < 0 || index >= All.Length)
            {
                return All[0];
            }
            return All[index];
        }

        public static SolidColorBrush WithAlpha(SolidColorBrush baseBrush, byte alpha)
        {
            if (alpha >= 255)
            {
                return baseBrush;
            }
            Color c = baseBrush.Color;
            SolidColorBrush b = new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));
            b.Freeze();
            return b;
        }
    }
}
