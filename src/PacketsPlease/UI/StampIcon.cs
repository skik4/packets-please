using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using PacketsPlease.Core;
using PacketsPlease.Scene;

namespace PacketsPlease.UI
{
    /// <summary>The tray icon: a stamp whose colour shows the state.</summary>
    static class StampIcon
    {
        struct Set { public int Body, High, Low, Pad; }

        static Set Of(Mode mode)
        {
            switch (mode)
            {
                case Mode.On: return new Set { Body = 0x5C8A34, High = 0xA5CB74, Low = 0x36531E, Pad = 0x8FA872 };
                case Mode.Off: return new Set { Body = 0x6E6F65, High = 0xA3A49B, Low = 0x42433C, Pad = 0x85867B };
                case Mode.Problem: return new Set { Body = 0xC23B28, High = 0xEE8370, Low = 0x741D12, Pad = 0xC08073 };
                default: return new Set { Body = 0xC98F22, High = 0xF0CC74, Low = 0x7C5510, Pad = 0xC2A766 };
            }
        }

        public static Bitmap Draw(Mode mode, int size)
        {
            var c = Of(mode);
            var grid = size < 24 ? 16 : 32;
            var px = new int[grid * grid];
            void P(string path, int color) => Shapes.Fill(px, grid, grid, path, 0, 0, color);
            if (grid == 16)
            {
                P("M5 0h6v1h1v3h-1v1h-6v-1h-1v-3h1z", 0x8A5C33);
                P("M5 1h4v1h-4z", 0xC79A66);
                P("M7 5h2v3h-2z", 0xA3A49B);
                P("M1 8h14v5h-14z", c.Body);
                P("M1 8h14v1h-14z", c.High);
                P("M2 14h12v2h-12z", c.Pad);
            }
            else
            {
                P("M11 0h10v1h2v2h1v4h-1v2h-2v1h-10v-1h-2v-2h-1v-4h1v-2h2z", 0x1A120B);
                P("M11 1h10v1h2v5h-2v2h-10v-2h-2v-5h2z", 0x7A5430);
                P("M11 2h8v1h-8zM10 3h1v2h-1z", 0xC79A66);
                P("M11 7h10v2h-10z", 0x4C321B);
                P("M13 10h6v6h-6z", 0x1A1A17);
                P("M14 10h4v5h-4z", 0x6E6F65);
                P("M14 10h2v5h-2z", 0xB3B4A8);
                P("M1 15h30v12h-30z", 0x121110);
                P("M2 16h28v10h-28z", c.Body);
                P("M2 16h28v1h-28zM2 17h1v8h-1z", c.High);
                P("M2 24h28v2h-28zM29 17h1v8h-1z", c.Low);
                P("M4 28h24v3h-24z", 0x121110);
                P("M4 28h24v1h-24z", c.Low);
            }
            return Resize(px, grid, size);
        }

        // averaging by area: the icon loses no lines at 20 and 24 dots
        static Bitmap Resize(int[] px, int from, int to)
        {
            const int n = 8;
            var picture = new Bitmap(to, to, PixelFormat.Format32bppArgb);
            for (var y = 0; y < to; y++)
                for (var x = 0; x < to; x++)
                {
                    int r = 0, g = 0, b = 0, a = 0;
                    for (var j = 0; j < n; j++)
                        for (var i = 0; i < n; i++)
                        {
                            var p = px[(int)((y + (j + 0.5) / n) * from / to) * from + (int)((x + (i + 0.5) / n) * from / to)];
                            if (p == 0) continue;
                            r += p >> 16 & 255;
                            g += p >> 8 & 255;
                            b += p & 255;
                            a++;
                        }
                    if (a > 0) picture.SetPixel(x, y, Color.FromArgb(a * 255 / (n * n), r / a, g / a, b / a));
                }
            return picture;
        }

        public static Icon Make(Mode mode, int size)
        {
            using (var picture = Draw(mode, size))
            {
                var handle = picture.GetHicon();
                try { using (var borrowed = Icon.FromHandle(handle)) return (Icon)borrowed.Clone(); }
                finally { DestroyIcon(handle); }
            }
        }

        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    }
}
