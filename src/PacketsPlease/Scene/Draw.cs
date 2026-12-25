using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;

namespace PacketsPlease.Scene
{
    /// <summary>
    /// A sheet of dots. Coordinates are in units of two dots; drawing is precise to half a unit.
    /// Each cell holds a colour key, "." means empty: one picture is easy to recolour.
    /// </summary>
    sealed class Layer
    {
        public readonly int Width, Height;
        public readonly char[][] Grid;

        public Layer(double w, double h)
        {
            Width = (int)(w * 2);
            Height = (int)(h * 2);
            Grid = new char[Height][];
            for (var y = 0; y < Height; y++)
            {
                Grid[y] = new char[Width];
                for (var x = 0; x < Width; x++) Grid[y][x] = '.';
            }
        }

        static int R(double v) => (int)Floor(v + 0.5);

        /// <summary>A dot in coordinates of the dots themselves.</summary>
        public void Raw(double x, double y, char ch)
        {
            if (x >= 0 && x < Width && y >= 0 && y < Height) Grid[(int)y][(int)x] = ch;
        }

        /// <summary>A function picks the colour of every dot in the area; '\0' leaves the dot as it was.</summary>
        public void Area(double x, double y, double w, double h, Func<double, double, int, int, char> paint)
        {
            int x0 = R(x * 2), y0 = R(y * 2), x1 = Min(Width, x0 + R(w * 2)), y1 = Min(Height, y0 + R(h * 2));
            for (var j = Max(0, y0); j < y1; j++)
                for (var i = Max(0, x0); i < x1; i++)
                {
                    var c = paint(i / 2.0, j / 2.0, i, j);
                    if (c != '\0') Grid[j][i] = c;
                }
        }

        public void Area(double x, double y, double w, double h, Func<double, double, char> paint) => Area(x, y, w, h, (u, v, i, j) => paint(u, v));

        public void Rect(double x, double y, double w, double h, char ch)
        {
            int x0 = R(x * 2), y0 = R(y * 2), x1 = Min(Width, x0 + R(w * 2)), y1 = Min(Height, y0 + R(h * 2));
            for (var j = Max(0, y0); j < y1; j++)
                for (var i = Max(0, x0); i < x1; i++) Grid[j][i] = ch;
        }

        public void Px(double x, double y, char ch) => Raw(R(x * 2), R(y * 2), ch);

        /// <summary>A grid of dots, density from 0 to 16.</summary>
        public void Dith(double x, double y, double w, double h, char ch, Func<double, double, double> level) =>
            Area(x, y, w, h, (u, v, i, j) => Draw.Bayer[j & 3][i & 3] < level(u, v) ? ch : '\0');

        /// <summary>A blend between colours: the function returns a tone from 0 to 1, NaN leaves the dot as it was.</summary>
        public void Ramp(double x, double y, double w, double h, string keys, Func<double, double, double> tone, double amp = 0) =>
            Area(x, y, w, h, (u, v, i, j) =>
            {
                var t = tone(u, v);
                return double.IsNaN(t) ? '\0' : keys[(int)Draw.Clamp(Floor(t * keys.Length + (Draw.Bayer[j & 3][i & 3] / 16.0 - 0.47) * amp), 0, keys.Length - 1)];
            });

        public void Put(char[][] art, double x, double y)
        {
            int left = R(x * 2), top = R(y * 2);
            for (var j = 0; j < art.Length; j++)
                for (var i = 0; i < art[j].Length; i++)
                    if (art[j][i] != '.') Raw(left + i, top + j, art[j][i]);
        }

        public void Word(string text, double x, double y, char ch, double k = 1, double step = 6)
        {
            for (var n = 0; n < text.Length; n++)
            {
                if (!Draw.Font.TryGetValue(text[n], out var rows)) continue;
                for (var j = 0; j < 7; j++)
                    for (var i = 0; i < 5; i++)
                        if ((rows[j] >> 4 - i & 1) != 0) Rect(x + (n * step + i) * k, y + j * k, k, k, ch);
            }
        }

        public void Line(double x0, double y0, double x1, double y1, double t, char ch)
        {
            var n = Max(1, R(Max(Abs(x1 - x0), Abs(y1 - y0)) * 2));
            for (var i = 0; i <= n; i++) Rect(x0 + (x1 - x0) * i / n - t / 2, y0 + (y1 - y0) * i / n - t / 2, t, t, ch);
        }

        /// <summary>A line of small illegible text.</summary>
        public void Text(double x, double y, double w, char ch, Func<double> rnd)
        {
            int at = R(x * 2), top = R(y * 2), end = at + R(w * 2);
            while (at < end - 3)
            {
                var letters = 2 + (int)(rnd() * 7);
                for (var c = 0; c < letters && at < end - 3; c++)
                {
                    var kind = (int)(rnd() * 6);
                    for (var j = 0; j < 5; j++)
                    {
                        if (kind != 3 || j == 0) Raw(at, top + j, ch);
                        if (kind < 4 && kind != 2) Raw(at + 2, top + j, ch);
                    }
                    if (kind != 4) Raw(at + 1, top + kind % 3 * 2, ch);
                    if (kind > 3)
                    {
                        Raw(at + 1, top + 4, ch);
                        Raw(at + 2, top + 4, ch);
                        Raw(at + 1, top, ch);
                    }
                    at += 4;
                }
                at += 4;
            }
        }
    }

    static class Draw
    {
        public static readonly int[][] Bayer = { new[] { 0, 8, 2, 10 }, new[] { 12, 4, 14, 6 }, new[] { 3, 11, 1, 9 }, new[] { 15, 7, 13, 5 } };

        // a 5x7 font: seven rows per letter, each row is five bits in one character
        public static readonly Dictionary<char, int[]> Font = ReadFont(
            "А ehhvhhh Б vgguhhu В uhhuhhu Г vgggggg Д 6aaaavh Е vgguggv Ё avguggv Ж lle4ell З eh161he И hhjlphh Й 4hjlphh К hikokih Л 799999h М hrllhhh Н hhhvhhh О ehhhhhe П vhhhhhh Р uhhuggg С ehggghe Т v444444 У hhhf1he Ф 4elle44 Х hha4ahh Ц iiiiiv1 Ч hhhf111 Ш llllllv Щ llllv11 Ъ o88e99e Ы hhhpllp Ь ggguhhu Э eh171he Ю illtlli Я fhhf59h " +
            "0 ehjlphe 1 4c4444e 2 eh1248v 3 eh161he 4 26aiv22 5 vgu11he 6 68guhhe 7 v124444 8 ehhehhe 9 ehhf12c A ehhvhhh B uhhuhhu C ehggghe D uhhhhhu E vgguggv F vgguggg G ehgnhhe H hhhvhhh I e44444e J 72222ic K hikokih L ggggggv M hrllhhh N hhpljhh O ehhhhhe P uhhuggg Q ehhhlid R uhhukih S fgge11u T v444444 U hhhhhhe V hhhhha4 W hhhllla X hha4ahh Y hha4444 Z v1248gv . 00000cc - 000e000 : 0cc0cc0 / 1122448 < 0248420 , 00000c8");

        static Dictionary<char, int[]> ReadFont(string text)
        {
            var parts = text.Split(' ');
            var font = new Dictionary<char, int[]>();
            for (var i = 0; i < parts.Length; i += 2) font[parts[i][0]] = parts[i + 1].Select(c => c <= '9' ? c - '0' : c - 'a' + 10).ToArray();
            return font;
        }

        public static double Clamp(double v, double a, double b) => v < a ? a : v > b ? b : v;
        public static double Hypot(double a, double b) => Sqrt(a * a + b * b);
        public static double Round(double v) => Floor(v + 0.5);
        public static double Max(double a, double b, double c) => Math.Max(a, Math.Max(b, c));
        public static double Max(double a, double b, double c, double d) => Math.Max(Math.Max(a, b), Math.Max(c, d));
        public static double Min(double a, double b, double c, double d) => Math.Min(Math.Min(a, b), Math.Min(c, d));
        public static string Str(double v) => ((int)v).ToString();

        /// <summary>Repeatable noise: one seed always gives one picture.</summary>
        public static Func<double> Noise(int seed)
        {
            long value = seed;
            return () => (value = value * 16807 % 2147483647) / 2147483647.0;
        }

        // ---------- finished pictures ----------

        const int Kept = 160;
        static readonly Dictionary<string, object> Ready = new Dictionary<string, object>();

        /// <summary>A picture is computed once. When there are many, the old ones are forgotten.</summary>
        public static T Memo<T>(string key, Func<T> make)
        {
            lock (Ready)
            {
                if (Ready.TryGetValue(key, out var found)) return (T)found;
                var made = make();
                if (Ready.Count >= Kept) Ready.Clear();
                Ready[key] = made;
                return made;
            }
        }
    }

    static partial class Palette
    {
        public static int[] Read(string text)
        {
            var colors = new int[128];
            foreach (var part in text.Split(' ')) colors[part[0]] = Color(part.Substring(2));
            return colors;
        }

        static int Color(string hex) => unchecked((int)0xFF000000) | Convert.ToInt32(hex, 16);

        /// <summary>Colours of the face and clothes of one visitor.</summary>
        public static int[] Person(int who) => Draw.Memo("tone" + who, () =>
        {
            var f = Art.Folk[who];
            var colors = Read("x:0D0C0C w:D9D3BC y:A39D88 z:6A6657 t:" + f.Iris);
            Fill(colors, "abcde", f.Skin);
            Fill(colors, "fghi", f.Coat);
            Fill(colors, "jklm", f.Top);
            Fill(colors, "nop", f.Acc);
            Fill(colors, "rs", f.Lip);
            colors['q'] = colors['e'];
            colors['v'] = colors['d'];
            return colors;
        });

        /// <summary>A passport in the colours of the visitor's country.</summary>
        public static int[] PassportOf(int who) => Draw.Memo("cover colours" + who, () =>
        {
            var l = Art.LandOf(who);
            var colors = (int[])Passport.Clone();
            Fill(colors, "abcd", l.Cover);
            Fill(colors, "gG", l.Metal);
            Fill(colors, "pqrst", l.Page);
            return colors;
        });

        static void Fill(int[] colors, string keys, string values)
        {
            var parts = values.Split(' ');
            for (var i = 0; i < keys.Length; i++) colors[keys[i]] = Color(parts[i]);
        }
    }
}
