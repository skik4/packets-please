using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace PacketsPlease.UI
{
    /// <summary>The Handjet font embedded in the program, and drawing of text lines by the baseline.</summary>
    static class Letters
    {
        static readonly PrivateFontCollection Fonts = new PrivateFontCollection();
        static readonly Dictionary<float, Font> Sizes = new Dictionary<float, Font>();
        static readonly StringFormat Plain = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoClip };
        static readonly Graphics Ruler;
        static readonly float Ascent, CssAscent, CssDescent;

        static Letters()
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Handjet.ttf"))
            {
                var bytes = new byte[stream.Length];
                stream.Read(bytes, 0, bytes.Length);
                // the memory of the font must live as long as the program
                var memory = Marshal.AllocCoTaskMem(bytes.Length);
                Marshal.Copy(bytes, 0, memory, bytes.Length);
                Fonts.AddMemoryFont(memory, bytes.Length);
                uint count = 0;
                AddFontMemResourceEx(memory, (uint)bytes.Length, IntPtr.Zero, ref count);
            }
            var family = Fonts.Families[0];
            float em = family.GetEmHeight(FontStyle.Regular);
            Ascent = family.GetCellAscent(FontStyle.Regular) / em;
            CssAscent = 0.88235f;
            CssDescent = 0.23529f;
            Ruler = Graphics.FromImage(new Bitmap(1, 1));
            Ruler.TextRenderingHint = TextRenderingHint.AntiAlias;
        }

        public static Font Of(float size)
        {
            lock (Sizes)
            {
                if (!Sizes.TryGetValue(size, out var font)) Sizes[size] = font = new Font(Fonts.Families[0], size, FontStyle.Regular, GraphicsUnit.Pixel);
                return font;
            }
        }

        /// <summary>The same font for the text box: standard Windows controls find it under another name.</summary>
        public static IntPtr ForField(int height) => CreateFont(-height, 0, 0, 0, 600, 0, 0, 0, 1, 0, 0, 4, 0, "Handjet SemiBold");

        public static float Width(string text, float size, float spacing = 0)
        {
            lock (Ruler) return Ruler.MeasureString(text, Of(size), PointF.Empty, Plain).Width + spacing * text.Length;
        }

        /// <summary>Draws a line the way a browser does: centred in a line of the given height.</summary>
        public static void Draw(Graphics g, string text, float x, float y, float size, float line, Color color, float spacing = 0)
        {
            var top = y + (line - (CssAscent + CssDescent) * size) / 2 + (CssAscent - Ascent) * size;
            using (var brush = new SolidBrush(color))
            {
                if (spacing == 0) { g.DrawString(text, Of(size), brush, x, top, Plain); return; }
                foreach (var c in text)
                {
                    g.DrawString(c.ToString(), Of(size), brush, x, top, Plain);
                    x += Width(c.ToString(), size, spacing);
                }
            }
        }

        public static void Centered(Graphics g, string text, RectangleF box, float size, float line, Color color, float spacing = 0) =>
            Draw(g, text, box.X + (box.Width - Width(text, size, spacing) + spacing) / 2, box.Y + (box.Height - line) / 2, size, line, color, spacing);

        public static string Fit(string text, float size, float width)
        {
            if (Width(text, size) <= width) return text;
            while (text.Length > 1 && Width(text + "…", size) > width) text = text.Substring(0, text.Length - 1);
            return text.TrimEnd() + "…";
        }

        /// <summary>Splits text into lines by words.</summary>
        public static List<string> Wrap(string text, float size, float width)
        {
            var lines = new List<string>();
            foreach (var paragraph in text.Split('\n'))
            {
                var line = "";
                foreach (var part in paragraph.Split(' '))
                {
                    // a long path without spaces is cut by width
                    var word = part;
                    while (Width(word, size) > width)
                    {
                        if (line.Length > 0) { lines.Add(line); line = ""; }
                        var fits = word.Length - 1;
                        while (fits > 1 && Width(word.Substring(0, fits), size) > width) fits--;
                        var slash = word.LastIndexOf('\\', fits - 1);
                        if (slash > 0) fits = slash + 1;
                        lines.Add(word.Substring(0, fits));
                        word = word.Substring(fits);
                    }
                    var longer = line.Length == 0 ? word : line + " " + word;
                    if (line.Length > 0 && Width(longer, size) > width)
                    {
                        lines.Add(line);
                        line = word;
                    }
                    else line = longer;
                }
                lines.Add(line);
            }
            return lines;
        }

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateFont(int height, int width, int escapement, int orientation, int weight, int italic, int underline, int strike, int charset, int output, int clip, int quality, int pitch, string face);
        [DllImport("gdi32.dll")] static extern IntPtr AddFontMemResourceEx(IntPtr font, uint size, IntPtr reserved, ref uint count);
    }
}
