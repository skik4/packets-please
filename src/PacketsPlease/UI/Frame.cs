using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace PacketsPlease.UI
{
    /// <summary>
    /// Кадр в точках экрана. Целые масштабы повторяют точку, дробные смешивают соседние по площади,
    /// поэтому линии остаются ровными и при 125, и при 150 процентах. Пересчитывается только изменившаяся часть.
    /// </summary>
    sealed class Frame : IDisposable
    {
        readonly int fromWidth, fromHeight;
        readonly int[] shown, pixels;
        readonly GCHandle pin;
        readonly Cell[] columns, rows;
        bool fresh = true;

        struct Cell { public int A, B, Weight; }

        public readonly double Scale;
        public readonly int Width, Height;
        public readonly Bitmap Picture;

        public Frame(int fromWidth, int fromHeight, double scale)
        {
            this.fromWidth = fromWidth;
            this.fromHeight = fromHeight;
            Scale = scale;
            Width = (int)Math.Round(fromWidth * scale);
            Height = (int)Math.Round(fromHeight * scale);
            shown = new int[fromWidth * fromHeight];
            pixels = new int[Width * Height];
            pin = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            Picture = new Bitmap(Width, Height, Width * 4, PixelFormat.Format32bppRgb, pin.AddrOfPinnedObject());
            columns = Cells(Width, fromWidth, scale);
            rows = Cells(Height, fromHeight, scale);
        }

        // точка экрана накрывает одну или две исходные; вес второй — от 0 до 256
        static Cell[] Cells(int count, int from, double scale)
        {
            var cells = new Cell[count];
            for (var i = 0; i < count; i++)
            {
                double start = i / scale, end = (i + 1) / scale;
                var a = (int)Math.Floor(start + 1e-9);
                var b = Math.Min(from - 1, (int)Math.Ceiling(end - 1e-9) - 1);
                a = Math.Min(a, from - 1);
                cells[i] = new Cell { A = a, B = Math.Max(a, b), Weight = b > a ? (int)Math.Round((end - b) / (end - start) * 256) : 0 };
            }
            return cells;
        }

        /// <summary>Принимает новый кадр и возвращает изменившийся прямоугольник экрана.</summary>
        public Rectangle Take(int[] source)
        {
            int left = fromWidth, right = -1, top = fromHeight, bottom = -1;
            for (var y = 0; y < fromHeight; y++)
            {
                int row = y * fromWidth, a = 0, b = fromWidth - 1;
                if (!fresh)
                {
                    while (a <= b && shown[row + a] == source[row + a]) a++;
                    if (a > b) continue;
                    while (shown[row + b] == source[row + b]) b--;
                }
                left = Math.Min(left, a);
                right = Math.Max(right, b);
                top = Math.Min(top, y);
                bottom = y;
                Buffer.BlockCopy(source, (row + a) * 4, shown, (row + a) * 4, (b - a + 1) * 4);
            }
            fresh = false;
            if (right < 0) return Rectangle.Empty;

            var area = Rectangle.FromLTRB((int)Math.Floor(left * Scale), (int)Math.Floor(top * Scale), Math.Min(Width, (int)Math.Ceiling((right + 1) * Scale)), Math.Min(Height, (int)Math.Ceiling((bottom + 1) * Scale)));
            Resample(area);
            return area;
        }

        void Resample(Rectangle area)
        {
            for (var y = area.Top; y < area.Bottom; y++)
            {
                var v = rows[y];
                int above = v.A * fromWidth, below = v.B * fromWidth, to = y * Width;
                for (var x = area.Left; x < area.Right; x++)
                {
                    var h = columns[x];
                    int p = shown[above + h.A], q = shown[above + h.B], r = shown[below + h.A], s = shown[below + h.B];
                    pixels[to + x] = p == q && r == s && p == r ? p : Mix(Mix(p, q, h.Weight), Mix(r, s, h.Weight), v.Weight);
                }
            }
        }

        static int Mix(int a, int b, int weight)
        {
            if (weight == 0 || a == b) return a;
            int keep = 256 - weight;
            var rb = ((a & 0xFF00FF) * keep + (b & 0xFF00FF) * weight >> 8) & 0xFF00FF;
            var g = ((a & 0xFF00) * keep + (b & 0xFF00) * weight >> 8) & 0xFF00;
            return unchecked((int)0xFF000000) | rb | g;
        }

        public void Dispose()
        {
            Picture.Dispose();
            pin.Free();
        }
    }
}
