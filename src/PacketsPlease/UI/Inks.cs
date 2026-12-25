using System.Collections.Generic;
using System.Drawing;

namespace PacketsPlease.UI
{
    /// <summary>Window colours shared by the sheets, buttons and menus.</summary>
    static class Inks
    {
        static readonly Dictionary<int, SolidBrush> Brushes = new Dictionary<int, SolidBrush>();

        public static Color Rgb(int value) => Color.FromArgb(unchecked((int)0xFF000000) | value);

        public static SolidBrush Brush(int value)
        {
            lock (Brushes)
            {
                if (!Brushes.TryGetValue(value, out var brush)) Brushes[value] = brush = new SolidBrush(Rgb(value));
                return brush;
            }
        }

        public const int Paper = 0xCDC8AC, PaperText = 0x2B2822, PaperSoft = 0x4A4536, PaperLine = 0x8F8970, Field = 0xE2DDC6;
        public const int Open = 0x365226, Shut = 0x8A2B20, Waiting = 0x5A3D08;
        public const int Light = 0xE4DCC0, Bright = 0xF4EFD8, Dim = 0xB9B49B, Faint = 0xA39A84;
        public const int Focus = 0xE0B85C;
    }
}
