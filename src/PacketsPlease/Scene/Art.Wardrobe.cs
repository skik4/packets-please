using System;
using static System.Math;
using static PacketsPlease.Scene.Draw;

namespace PacketsPlease.Scene
{
    /// <summary>Hair, headwear and clothes of the visitors who came later than the first eight.</summary>
    static partial class Art
    {
        /// <summary>What the drawing of a person has already measured.</summary>
        sealed class Sitter
        {
            public Layer P;
            public Folk F;
            public double W, H, Cy, Y0, Neck, Eyes, Mouth;
            public double Top => Cy - H;
            public Func<double, double> Edge, Shoulder;
            public Action<double, double, Func<double, double, double, double, char>> Lapel;
            public Func<double, double, double, double, char> Shirt;
            public void Hair(double x, double y, double w, double h, Func<double, double, double> tone) => P.Ramp(Hx + x, y, w, h, "jklm", (a, b) => tone(a - Hx + 0.25, b));
            public void Area(double x, double y, double w, double h, Func<double, double, char> key) => P.Area(Hx + x, y, w, h, (a, b) => key(a - Hx + 0.25, b));
        }

        // light comes from the upper left
        static double Shine(double d, double strand) => (d < -8 ? 0.72 : d < 0 ? 0.62 : d < 8 ? 0.42 : 0.22) + strand;
        static double Curl(double d, double y)
        {
            double r = Floor(y / 2.1), c = Floor((d + r % 2 * 1.1) / 2.2), n = Sin(r * 12.9898 + c * 78.233) * 43758.5453, u = (d + r % 2 * 1.1) / 2.2 - c - 0.5, v = y / 2.1 - r - 0.5;
            return (n - Floor(n) - 0.5) * 0.3 + (u * u + v * v > 0.2 ? -0.22 : u + v < 0 ? 0.2 : 0);
        }

        // half the width of the hair: a dome above, straight down from the temples
        static double Dome(Sitter t, double y, double more) => (t.W + more) * (y >= t.Cy ? 1 : Sqrt(Max(0, 1 - Pow((t.Cy - y) / (t.H + more), 2.6))));

        // black hair with a few thin dyed strands
        static char Dyed(double d, double tone) => d > -11.6 && d < -10.2 || d > -4.4 && d < -3.6 || d > 11.4 && d < 12.4 ? "nop"[(int)Clamp(Floor(tone * 3), 0, 2)] : "jklm"[(int)Clamp(Floor(tone * 4), 0, 3)];

        static void HairBehind(Sitter t)
        {
            switch (t.F.Hat)
            {
                case "afro":
                    t.Hair(-28, t.Cy - 33, 56, 50, (d, y) =>
                    {
                        double k = Hypot(d / 23.5, (y - t.Cy + 9) / 22.5) + Sin(Atan2(y - t.Cy + 9, d) * 23) * 0.012;
                        return k > 1 ? double.NaN : Shine(d + (y - t.Cy + 14) * 0.5, Curl(d, y));
                    });
                    break;
                case "slick":
                    // the inside of a turned-up collar
                    t.Area(-t.W - 4, t.Cy + t.H * 0.5, t.W * 2 + 8, 22, (d, y) => Abs(d) < t.W + 1 ? 'f' : '\0');
                    break;
                case "ponytail":
                    // the tail goes up from the crown and falls to the side
                    t.Hair(-30, t.Top - 12, 36, 50, (d, y) =>
                    {
                        double best = 9, at = 0;
                        for (var i = 0; i <= 24; i++)
                        {
                            double q = i / 24.0, x0 = -2 - 20.5 * Pow(q, 0.62) + 4 * q * q, v0 = t.Top - 2 - 6.5 * Sin(Min(1, q * 2.2) * PI * 0.62) + 31 * Pow(Max(0, q - 0.18), 1.35), r = q < 0.12 ? 2.6 : 4.8 - 4 * Pow(q, 2.4), k = Hypot(d - x0, y - v0) / r;
                            if (k < best) { best = k; at = q + (d - x0) * 0.1; }
                        }
                        return best > 1 ? double.NaN : 0.66 - at * 0.1 + (Sin((d + y * 0.2) * 1.9) > 0.5 ? -0.26 : 0.06) - (best > 0.86 ? 0.2 : 0);
                    });
                    t.Area(-7, t.Top - 7, 9, 8, (d, y) => Abs(d + 3.4) < 2.6 && Abs(y - t.Top + 3.6 - d * 0.3) < 1.2 ? d < -3.4 ? 'w' : 'y' : '\0');
                    break;
                case "split":
                    t.Area(-24, t.Top - 8, 48, 60, (d, y) => Abs(d) > Dome(t, y, 3.2) + Max(0, y - t.Cy) * 0.06 || y > t.Cy + t.H + 1 + Abs(Sin(d * 0.9)) * 2.4 ? '\0' : 'j');
                    foreach (var s in new[] { -1, 1 })
                        t.Area(s * 9 - 7, t.Top - 9, 14, 14, (d, y) =>
                        {
                            double u = d - s * 9, v = y - t.Top + 2.4, k = Hypot(u / 5.6, v / 5.2);
                            if (k > 1) return '\0';
                            double tone = 0.7 - u * 0.07 - v * 0.05 + (Abs(Sin(Atan2(v, u) + k * 4)) < 0.3 ? -0.35 : 0);
                            return "jklm"[(int)Clamp(Floor(tone * 4), 0, 3)];
                        });
                    break;
                case "bob":
                    t.Hair(-22, t.Top - 4, 44, 40, (d, y) => Abs(d) > Dome(t, y, 3.6) - Max(0, y - t.Cy - 8) * 0.12 || y > t.Cy + 15.5 ? double.NaN : 0.12);
                    break;
                case "curls":
                    t.Hair(-30, t.Top - 7, 60, 62, (d, y) =>
                    {
                        double v = y - t.Cy, w = v < -8 ? 22 * Sqrt(Max(0, 1 - Pow((v + 6) / 22, 2))) : 21 + Sin(v * 0.42) * 1.6 + Min(3, (v + 8) * 0.1);
                        return Abs(d) > w + Sin(y * 1.3 + d) * 0.5 || v > 27 + Sin(d * 1.1) * 1.5 ? double.NaN : Shine(d, Curl(d + Sin(y * 0.5), y * 0.8) - 0.1);
                    });
                    break;
                case "long":
                    t.Hair(-24, t.Top - 4, 48, 62, (d, y) => Abs(d) > Dome(t, y, 2.4) + Max(0, y - t.Cy) * 0.12 || y > t.Y0 + 13 + Sin(d * 1.6) ? double.NaN : 0.18);
                    break;
            }
        }

        static void Clothes(Sitter t)
        {
            double y0 = t.Y0, nk = t.Neck;
            var p = t.P;
            if (t.F.Mail)
            {
                // a letter in the breast pocket
                t.Area(17, y0 + 5, 11, 9, (d, y) =>
                {
                    double u = d - 18 - (y - y0 - 5) * 0.12, v = y - y0 - 6 - u * 0.14;
                    if (u >= 0 && u < 8 && v >= 0 && v < 5) return v < 0.6 || u < 0.6 || u > 7.4 ? Floor(u + v) % 2 == 0 ? 'o' : 'y' : Abs(v - Min(u, 8 - u) * 0.75) < 0.4 ? 'z' : 'y';
                    return v >= 5 && v < 5.8 && u > -0.8 && u < 8.6 ? 'f' : '\0';
                });
            }
            switch (t.F.Body)
            {
                case "track":
                    // a sports jacket: a zip, a collar, two stripes down the sleeves
                    t.Area(-48, y0 - 1, 96, 24, (d, y) =>
                    {
                        double a = Abs(d), v = y - y0, line = t.F.Sh * 0.5 + v * 0.75;
                        if (a > t.Shoulder(y) - 0.6) return '\0';
                        return Abs(a - line) < 0.8 || Abs(a - line - 2.6) < 0.8 ? 'p' : '\0';
                    });
                    t.Area(-14, y0 - 5, 28, 11, (d, y) =>
                    {
                        double a = Abs(d), v = y - y0, w = nk + 2.6 - Max(0, v) * 0.5;
                        if (a > w || v < -4.4 + a * 0.12) return '\0';
                        if (v < 1 && a < nk * 0.55 - (v + 4) * 0.5) return '\0';
                        return a > w - 0.6 ? 'f' : v < -3 + a * 0.12 ? 'p' : d < 0 ? 'o' : 'n';
                    });
                    p.Rect(Hx - 0.25, y0 + 1, 0.5, 22, 'f');
                    for (var y = y0 + 1.5; y < 78; y += 1) p.Rect(Hx - 0.5, y, 1, 0.5, 'p');
                    p.Rect(Hx + 0.5, y0 + 3, 1, 2, 'p');
                    break;
                case "polo":
                    // a sports shirt: a white collar, two buttons, a stripe over the shoulders
                    t.Area(-48, y0 - 0.5, 96, 24, (d, y) =>
                    {
                        double a = Abs(d), v = y - y0 - (a - nk) * 0.13;
                        return a > t.Shoulder(y) - 0.6 || a < nk + 2 ? '\0' : v > 4.4 && v < 6 ? d < 8 ? 'w' : 'y' : v > 6.6 && v < 7.4 ? d < 8 ? 'o' : 'n' : '\0';
                    });
                    t.Area(-14, y0 - 3, 28, 12, (d, y) =>
                    {
                        double a = Abs(d), v = y - y0, open = nk - 1.6 - Max(0, v) * 1.1;
                        if (v < 5 && a < open) return v < -0.5 ? '\0' : d < -1 ? 'c' : 'b';
                        if (a < open + 4.6 - Max(0, v) * 0.12 && v < 5.6 - a * 0.22 && v > -2.6 + a * 0.1) return a < open + 0.5 || v > 5 - a * 0.22 ? 'z' : d < 0 ? 'w' : 'y';
                        return a < 1 && v > 4 ? d < 0 ? 'h' : 'g' : '\0';
                    });
                    p.Rect(Hx - 0.5, y0 + 6, 0.5, 0.5, 'w');
                    break;
                case "leather":
                    t.Lapel(0.3, 9.5, (d, v, w, a) => a < 1.1 && v > 3 && v % 3 < 1.4 ? 'w' : d > w - 2.5 ? 'x' : d < 0 ? 'o' : 'n');
                    t.Area(-40, y0 + 1, 80, 22, (d, y) =>
                    {
                        double a = Abs(d), v = y - y0;
                        if (a > t.Shoulder(y) - 1.2) return '\0';
                        if (a > nk + 8 && a < t.F.Sh * 0.74 && Abs(v - 1.6 - (a - nk) * 0.2) < 2.4 && (Floor(a / 2.2) + Floor(v / 2.2)) % 2 == 0) return a % 2.2 < 1 && v % 2.2 < 1 ? 'w' : '\0';
                        // slanted zips
                        return a > 9 && a < 17 && Abs(v - 17 + (a - 9) * 0.45) < 0.45 ? Floor(d * 2) % 2 == 0 ? 'w' : 'z' : '\0';
                    });
                    break;
                case "cloak":
                    // a long black leather coat, a black shirt and a narrow tie
                    t.Lapel(0.34, 9, (d, v, w, a) => a < 1.3 + v * 0.05 ? d < 0 ? 'g' : 'f' : a > w - 1.6 ? 'j' : d < 0 ? 'l' : 'k');
                    t.Area(-nk - 3, y0 - 2, nk * 2 + 6, 3, (d, y) => 'f');
                    t.Area(-46, y0 + 1, 92, 22, (d, y) =>
                    {
                        double a = Abs(d), v = y - y0;
                        if (a > t.Shoulder(y) - 1.6) return '\0';
                        // light slides over the leather
                        if (d < 0 && a > 17 && Abs((a * 0.8 - v * 0.9 + 40) % 9 - 4.5) < 0.45 && Sin(a * 0.9) > -0.2) return 'i';
                        return d > 0 && a > 18 && Abs((a * 0.8 - v * 0.9 + 40) % 11 - 5) < 0.3 && Sin(a) > 0.3 ? 'h' : '\0';
                    });
                    break;
                case "trench":
                    // a silk scarf in an open collar, shoulder straps, two rows of buttons
                    t.Lapel(0.5, 8.5, (d, v, w, a) => Abs((d * 0.8 + v * 1.3 + 40) % 4 - 2) < 0.7 ? 'p' : d < 1 ? 'o' : 'n');
                    t.Area(-7, y0 - 1.5, 13, 7, (d, y) => { double k = Hypot((d + 1) / 4.6, (y - y0 - 1.6) / 2.8); return k > 1 ? '\0' : k > 0.82 ? 'n' : d < 0 ? 'p' : 'o'; });
                    foreach (var s in new[] { -1, 1 })
                    {
                        t.Area(s * (t.F.Sh * 0.68) - 6, y0 + 1, 12, 7, (d, y) =>
                        {
                            double a = Abs(d) - t.F.Sh * 0.68, v = y - y0 - 4.4 - a * 0.28;
                            return Abs(a) > 5 || Abs(v) > 1.5 ? '\0' : Abs(v) > 1 || Abs(a) > 4.5 ? 'f' : a < -3 && a > -4 && Abs(v) < 0.5 ? 'f' : s < 0 ? 'i' : 'g';
                        });
                        foreach (var v in new[] { 11, 16 }) { p.Rect(Hx + s * 7 - 1, y0 + v, 2, 2, 'f'); p.Rect(Hx + s * 7 - 1, y0 + v, 1.5, 1.5, 'i'); }
                    }
                    break;
                case "knit":
                    // a thick sweater: a ribbed collar and a band of pattern around the chest
                    t.Area(-48, y0 + 2, 96, 22, (d, y) =>
                    {
                        double a = Abs(d), v = y - y0 - a * 0.16, u = (d + 60) % 6;
                        if (a > t.Shoulder(y) - 0.8) return '\0';
                        if (v > 5 && v < 6 || v > 13 && v < 14) return d < 10 ? 'o' : 'n';
                        if (v > 7 && v < 12) return Abs(Abs(u - 3) - Abs(v - 9.5)) < 0.7 ? d < 8 ? 'p' : 'o' : '\0';
                        return Floor(v * 1) % 2 == 0 && Floor(d * 1) % 3 == 0 ? 'f' : '\0';
                    });
                    t.Area(-14, y0 - 5, 28, 9, (d, y) =>
                    {
                        double a = Abs(d), v = y - y0, w = nk + 2.4 - Max(0, v) * 0.7;
                        return a > w || v < -4 || v > 3 ? '\0' : a > w - 0.6 || v > 2.4 ? 'f' : Floor(d + 40) % 3 == 0 ? 'f' : d < -2 ? 'i' : d < 5 ? 'h' : 'g';
                    });
                    break;
                case "hoodie":
                    // a hood on the back, strings, faded stripes on the sleeves and two pins
                    t.Area(-17, y0 - 5, 34, 13, (d, y) =>
                    {
                        double a = Abs(d), v = y - y0, k = Hypot(d / 15.5, (v - 0.6) / 5.6);
                        if (k > 1 || a < nk + 0.6 - Max(0, v) * 0.9 && v < 5) return '\0';
                        return k > 0.9 ? 'f' : a < nk + 1.4 - Max(0, v) * 0.9 ? 'f' : d < -7 ? 'i' : d < 4 ? 'h' : 'g';
                    });
                    t.Area(-48, y0 + 1, 96, 22, (d, y) =>
                    {
                        double a = Abs(d), v = y - y0;
                        return a > t.Shoulder(y) - 0.8 || a < t.F.Sh * 0.72 ? '\0' : (v + a * 0.3) % 3.6 < 1.4 ? d < 0 ? 'm' : 'l' : '\0';
                    });
                    foreach (var s in new[] { -1, 1 }) { p.Rect(Hx + s * 3.6 - 0.5, y0 + 4.4, 1, 5, s < 0 ? 'w' : 'y'); p.Rect(Hx + s * 3.6 - 0.5, y0 + 9, 1, 1, 'z'); }
                    foreach (var (x, v, c) in new (double, double, char)[] { (-15.5, 5.4, 'y'), (-12.2, 7.6, 'o') }) { p.Rect(Hx + x - 1, y0 + v - 1, 2, 2, 'f'); p.Rect(Hx + x - 0.5, y0 + v - 1, 1.5, 1.5, c); }
                    break;
                case "skate":
                    // an open checked shirt over a white T-shirt
                    t.Area(-48, y0 - 0.5, 96, 24, (d, y) =>
                    {
                        double a = Abs(d), v = y - y0;
                        if (a > t.Shoulder(y) - 0.6) return '\0';
                        bool across = (v + 40) % 4.4 < 1.2, down = (a + 1) % 4.4 < 1.2;
                        return across && down ? 'p' : across || down ? d < 10 ? 'o' : 'n' : '\0';
                    });
                    t.Area(-14, y0 - 2, 28, 26, (d, y) =>
                    {
                        double a = Abs(d), v = y - y0, w = nk + 1.6 - v * 0.08, neck = nk - 1.4;
                        if (a > w + 1.6 || v < -1.6 + a * 0.05) return '\0';
                        if (Hypot(d / neck, (v + 1) / 3.6) < 1) return v < 0 ? '\0' : d < -1 ? 'c' : d < 3 ? 'b' : 'a';
                        return a > w ? 'f' : Hypot(d / (neck + 1), (v + 1) / 4.6) < 1 ? 'z' : d > w - 3 ? 'z' : d > 1 ? 'y' : 'w';
                    });
                    break;
                case "garden":
                    // a knitted cardigan over a flowered blouse
                    t.Lapel(0.4, 4.5, (d, v, w, a) =>
                    {
                        double r = Floor(v / 3.4), u = (d + 40 + r % 2 * 2.2) % 4.4 - 2.2, q = v % 3.4 - 1.7, k = Hypot(u, q);
                        return k < 0.5 ? 'p' : k < 1.3 ? d < 0 ? 's' : 'r' : k < 1.8 && u > 0 && q > 0 ? 'o' : d > w - 2.4 ? 'z' : d > 1 ? 'y' : 'w';
                    });
                    t.Area(-48, y0 + 3, 96, 20, (d, y) =>
                    {
                        double a = Abs(d), v = y - y0;
                        return a > t.Shoulder(y) - 1 || a < nk + 6 - v * 0.4 ? '\0' : Floor(a * 2) % 4 == 0 && Floor(v * 2) % 3 != 0 ? 'f' : '\0';
                    });
                    break;
                case "undershirt":
                    // a striped undershirt, a coat buttoned anyhow, a bottle in the pocket
                    t.Lapel(0.3, 8, (d, v, w, a) => Hypot(d / (nk - 0.6), (v + 0.6) / 3.8) < 1 ? v < 2 ? 'b' : 'c' : (v + d * 0.06) % 3 < 1.1 ? 'z' : Hypot(d - 3, (v - 9) * 1.4) < 2.2 ? 'y' : d > w - 2.4 ? 'y' : 'w');
                    t.Area(13, y0 + 0, 12, 18, (d, y) =>
                    {
                        double u = d - 18.4, v = y - y0, w = v < 5 ? 1.5 : Min(3.6, 1.5 + (v - 5) * 0.9);
                        if (v > 11) return Abs(u) < 6 && v < 12 ? 'f' : '\0';
                        return Abs(u) > w ? '\0' : v < 1.8 ? u < 0 ? 'w' : 'y' : u < -w + 1.1 ? 'p' : u > w - 1.1 ? 'n' : 'o';
                    });
                    p.Rect(Hx - 29, y0 + 9, 6, 6, 'i');
                    for (var i = 0; i < 6; i += 2) { p.Rect(Hx - 29 + i, y0 + 8.5, 1, 1, 'f'); p.Rect(Hx - 29 + i, y0 + 14.5, 1, 1, 'f'); p.Rect(Hx - 29.5, y0 + 9 + i, 1, 1, 'f'); p.Rect(Hx - 23.5, y0 + 9 + i, 1, 1, 'f'); }
                    break;
                case "pea":
                    // a sailor's coat over a striped shirt
                    t.Lapel(0.42, 9, (d, v, w, a) => v < 0.8 || Abs(v % 2.6 - 1.3) < 0.55 ? 'n' : d > w - 2.6 ? 'z' : d > 1 ? 'y' : 'w');
                    foreach (var s in new[] { -1, 1 })
                        foreach (var v in new[] { 12, 17 })
                        {
                            p.Rect(Hx + s * 9 - 1.2, y0 + v, 2.5, 2.5, 'f');
                            p.Rect(Hx + s * 9 - 1.2, y0 + v, 2, 2, 'p');
                            p.Rect(Hx + s * 9 - 0.2, y0 + v + 1, 0.5, 0.5, 'n');
                        }
                    break;
            }
        }

        static void HairInFront(Sitter t)
        {
            double T = t.Top, W = t.W, cy = t.Cy, y0 = t.Y0;
            var p = t.P;
            var f = t.F;
            double Skull(double d, double y, double more) => Hypot(d / (W + more), (y - cy) / (t.H + more));

            if (f.Freckles)
                foreach (var (x, y) in new (double, double)[] { (-9, 3), (-7, 4.5), (-10.5, 5), (-5, 3), (-8, 6.5), (5, 3.5), (7, 2.5), (8.5, 4.5), (6.5, 5.5), (-1.5, 1.5), (1.5, 2.5) }) p.Rect(Hx + x * W / 14, cy + y, 0.5, 0.5, x < 0 ? 'c' : 'b');

            if (f.Beard)
            {
                // cut short: it follows the jaw
                t.Hair(-18, cy + 2, 36, 28, (d, y) =>
                {
                    double a = Abs(d), v = y - cy, low = 11.8 - Pow(a / (W - 1), 2) * 10;
                    bool tash = y > t.Mouth - 4 + a * 0.2 && y < t.Mouth - 1 + a * 0.16 && a < 7.4;
                    if (v > t.H + 3 || a > t.Edge(y) + 0.6 && !(v > t.H - 3 && Hypot(d / 9, (v - t.H + 3) / 5.4) < 1) || v < low && !tash || Hypot(d / 4.6, (y - t.Mouth - 0.3) / 1.6) < 1) return double.NaN;
                    return Shine(d, Sin(d * 1.7 + Sin(y * 0.8) * 1.4) > 0.5 ? -0.2 : 0.02);
                });
            }

            if (f.Drunk)
            {
                // a red nose and a few red veins on the cheeks
                double b = cy + t.H * f.Nose[2], n = W * f.Nose[1] * 1.2;
                for (var y = (int)((b - 9) * 2); y < (b + 1.5) * 2; y++)
                    for (var x = (int)((Hx - W + 1) * 2); x < (Hx + W - 1) * 2; x++)
                    {
                        double d = x / 2.0 + 0.25 - Hx, v = y / 2.0 + 0.25 - b;
                        var c = p.Grid[y][x];
                        if (c != 'b' && c != 'c' && c != 'd' && c != 'e') continue;
                        if (Hypot((d - 0.3) / n, (v + 1.8) / 3) < 1) p.Raw(x, y, c == 'e' || c == 'd' ? 's' : 'r');
                        else if (Hypot((Abs(d) - W * 0.5) / 3.4, (v + 1.4) / 2) < 1 && (x + y * 3) % 7 == 0 && x % 2 == 0) p.Raw(x, y, c == 'e' || c == 'd' ? 's' : 'r');
                    }
            }

            switch (f.Hat)
            {
                case "split":
                    t.Area(-W - 6, T - 5, W * 2 + 12, 48, (d, y) =>
                    {
                        double a = Abs(d), v = y - T, fringe = 10.2 + Abs(Sin(d * 0.8 + 0.4)) * 1.8 - (a < 1 ? 2.6 : 0);
                        var side = v > 2 && a > t.Edge(Min(y, cy + 6)) - 1.8 && a < Dome(t, y, 3.2) + Max(0, y - cy) * 0.06 && y < cy + t.H - 1 + Abs(Sin(d * 0.9)) * 2.4;
                        if (a > Dome(t, y, 3.2) || v > fringe && !side) return side ? Dyed(d, 0.5) : '\0';
                        if (a < 0.4 && v < 7) return 'j';
                        return Dyed(d, 0.72 - (d + W) / (W * 5) + (Abs((d + 30) % 3 - 1.5) < 0.35 ? -0.34 : 0) + (Abs(v - 3.6 - a * a * 0.02) < 1.2 && !side ? 0.2 : 0) - (v > fringe - 1 && !side ? 0.3 : 0));
                    });
                    p.Rect(Hx + W * f.Nose[1] + 0.2, cy + t.H * f.Nose[2] - 0.4, 0.5, 1, 'w');
                    break;
                case "backwards":
                    // hair sticks out from under a cap put on backwards
                    t.Hair(-W - 4, T + 3, W * 2 + 8, 24, (d, y) =>
                    {
                        double a = Abs(d), v = y - T;
                        return a > t.Edge(y) - 2.2 + Max(0, v - 14) * 0.2 && a < t.Edge(y) + 2.4 + Sin(v * 1.1) * 0.7 && v < 20 + Sin(d * 2) ? Shine(d, Sin(v * 0.9 + a * 1.6) > 0.4 ? -0.2 : 0.1) : double.NaN;
                    });
                    t.Area(-W - 4, T - 8, W * 2 + 8, 19, (d, y) =>
                    {
                        double a = Abs(d), v = y - T, k = Hypot(d / (W + 1.8), (v - 5) / 11.4), low = 7.6 - a * a * 0.008;
                        if (v > low || v > 5 && a > W + 1.8 || v <= 5 && k > 1) return '\0';
                        // the opening over the strap
                        double hole = Hypot(d / 6, (v - 4.6) / 5);
                        if (v < 4.6 && hole < 1) return hole > 0.86 ? 'n' : Sin(d * 1.8 + v) > 0.3 ? 'l' : 'k';
                        if (v > 4.6) return v < 5.2 || v > low - 0.5 ? 'n' : a < 6 ? Abs(d % 2) < 0.6 ? 'n' : 'o' : d < 0 ? 'p' : 'o';
                        return Abs(a - 8.4 + v * 0.1) < 0.3 ? 'n' : d < -5 && v < 1 ? 'p' : d > 7 ? 'n' : 'o';
                    });
                    // a plaster on the cheek
                    t.Area(-13, cy + 3, 9, 6, (d, y) =>
                    {
                        double u = d + 8.4, v = y - cy - 5.6 + u * 0.35;
                        return Abs(u) > 3 || Abs(v) > 1.1 ? '\0' : Abs(u) < 0.9 ? 'y' : 'w';
                    });
                    break;
                case "panama":
                    // grey curls under a cotton sun hat
                    t.Area(-W - 4, cy - 12, W * 2 + 8, 20, (d, y) =>
                    {
                        double a = Abs(d), v = y - cy, e = t.Edge(y);
                        if (a < e - 2 + Sin(v * 1.3) * 0.7 || a > e + 2.2 + Sin(v * 1.1 + 1) * 0.9 || v > 6 + Sin(d * 2)) return '\0';
                        return Curl(d * 0.8, y * 0.8) < -0.05 ? 'z' : d < 0 ? 'w' : 'y';
                    });
                    t.Hair(-W - 10, T - 8, W * 2 + 20, 24, (d, y) =>
                    {
                        double a = Abs(d), v = y - T, k = Hypot(d / (W + 1.4), (v - 5) / 11.6), low = 8.8 + Pow(a / (W + 8), 2) * 3.6;
                        if (v < 4.4) return k > 1 ? double.NaN : Abs(a - 9 + v * 0.1) < 0.3 ? 0.05 : Shine(d, 0.14);
                        if (a > W + 1.2 + (v - 4.4) * 1.05 || v > low) return double.NaN;
                        // the brim is stitched in rows
                        double row = (v - 4.4) / (low - 4.4);
                        return row > 0.93 ? 0.04 : Abs(row - 0.4) < 0.05 || Abs(row - 0.7) < 0.05 ? Floor(d * 2) % 3 == 0 ? 0.6 : 0.2 : Shine(d, 0.2);
                    });
                    t.Area(-W - 2, T + 1.6, W * 2 + 4, 3, (d, y) => Hypot(d / (W + 1.4), (y - T - 5) / 11.6) > 1 ? '\0' : d < -6 ? 's' : 'r');
                    break;
                case "uncombed":
                    // little is left on the top, the rest sticks out
                    t.Hair(-W - 6, T - 6, W * 2 + 12, 32, (d, y) =>
                    {
                        double a = Abs(d), v = y - T, e = t.Edge(y), tuft = 2 + Sin(y * 1.5 + (d < 0 ? 0 : 2)) * 1.5;
                        var side = v > 3.5 && v < 19 && a > e - 2.4 && a < e + tuft;
                        var top = v < 5.4 + a * 0.32 + Sin(d * 1.4) * 1.3 && Hypot(d / (W + 0.8), (y - cy) / (t.H + 1.4)) < 1;
                        var lick = v < 3 && v > -4.4 && Abs(d - 2 - Sin(v * 0.7) * 1.6 + v * 0.9) < 0.7 || v < 2 && v > -3.4 && Abs(d + 5 - v * 0.8) < 0.6;
                        if (!side && !top && !lick) return double.NaN;
                        return Shine(d, Sin(d * 1.5 + y * 0.8) > 0.4 ? -0.24 : 0.08);
                    });
                    break;
                case "tousled":
                    t.Hair(-W - 5, T - 9, W * 2 + 10, 30, (d, y) =>
                    {
                        double a = Abs(d), v = y - T, crown = -5.4 + Pow(a / (W + 2), 2) * 7 - Abs(Sin(d * 0.55 + 0.6)) * 2.6, fringe = 8.4 + Sin(d * 0.75 + 0.8) * 2.4 + d * 0.12;
                        var lock1 = a > t.Edge(y) - 2.4 && a < t.Edge(y) + 1.6 && v < 17 + Sin(d * 2) * 1.5;
                        if (a > W + 2.4 || v < crown || v > fringe && !lock1) return double.NaN;
                        return Shine(d, Sin(d * 1.3 + v * 0.35 + Sin(v * 0.6) * 1.2) > 0.55 ? -0.26 : v > fringe - 0.8 ? -0.15 : 0.08);
                    });
                    break;
                case "ponytail":
                    // hair is pulled back, a sweatband keeps it off the forehead
                    t.Hair(-W - 3, T - 3, W * 2 + 6, 26, (d, y) =>
                    {
                        double a = Abs(d), v = y - T;
                        var lockOfHair = a > t.Edge(y) - 1 && a < t.Edge(y) + 0.9 && v < 17 + Sin(d) && v > 5;
                        if (Skull(d, y, 1.3) > 1 && !lockOfHair || v > 6.5 && !lockOfHair) return double.NaN;
                        return Shine(d, Sin((d + 3) * (1.25 - v * 0.05)) > 0.55 ? -0.24 : 0.1);
                    });
                    t.Area(-W - 3, T + 2, W * 2 + 6, 11, (d, y) =>
                    {
                        double a = Abs(d), v = y - T - 7 + a * a * 0.006;
                        if (a > t.Edge(y) + 1.4 || Abs(v) > 2.1) return '\0';
                        return Abs(v) < 0.6 ? d < 5 ? 'o' : 'n' : Abs(v) > 1.7 ? 'z' : d < 5 ? 'w' : 'y';
                    });
                    break;
                case "crest":
                    // the sides are shaved, what is left stands up
                    t.Area(-W - 1, T, W * 2 + 2, 16, (d, y) =>
                    {
                        double a = Abs(d), v = y - T;
                        return a > t.Edge(y) - 0.2 || v > 5.5 + a * 0.55 || a < 4 ? '\0' : (Floor(d * 2) + Floor(y * 2)) % 2 == 0 ? d < 0 ? 'b' : 'a' : d < 0 ? 'c' : 'b';
                    });
                    t.Hair(-12, T - 10, 24, 21, (d, y) =>
                    {
                        double a = Abs(d), v = y - T, w = v > 0 ? 4.8 - v * 0.1 : 4.8 - v * 0.46, crown = -6.4 - Abs(Sin(d * 0.62 + 1.2)) * 3 + a * 0.4;
                        if (a > w || v < crown || v > 6.4 + Sin(d * 1.5) * 1.6) return double.NaN;
                        return Shine(d * 1.6, Abs((d / (1.4 - v * 0.12) + 40) % 2.6 - 1.3) < 0.35 ? -0.3 : 0.1);
                    });
                    foreach (var v in new[] { 3.4, 5.2 }) p.Rect(Hx - W - 1.2 + (v - 3.4) * 0.3, cy + v, 1, 1, 'p');
                    p.Rect(Hx + W + 0.6, cy + 5, 1, 1, 'o');
                    break;
                case "flat":
                    t.Hair(-W - 3, T - 7, W * 2 + 6, 26, (d, y) =>
                    {
                        double a = Abs(d), v = y - T, side = W - 0.2 + Min(1, Max(0, v) * 0.2) - Pow(Max(0, 1 - (v + 3.4) / 3), 2) * 3;
                        var temple = a > t.Edge(y) - 1.4 && a < t.Edge(y) + 0.8 && v < 18;
                        if (a > side || v < -3.4 + a * a / 120 || v > 5.6 + (a > 9.5 ? (a - 9.5) * 1.5 : 0) && !temple) return double.NaN;
                        if (temple && v > 9) return (Floor(d * 2) + Floor(y * 2)) % 2 == 0 ? 0.05 : 0.35;
                        return Shine(d + v * 0.6, Curl(d * 1.25, y * 1.25) * 0.7);
                    });
                    break;
                case "afro":
                    t.Hair(-W - 4, T - 3, W * 2 + 8, 26, (d, y) =>
                    {
                        double a = Abs(d), v = y - T;
                        return v > 6.4 + a * a / 42 + Sin(d * 2.1) * 0.5 && !(a > t.Edge(y) - 1.4 && v < 19) || a > W + 3 ? double.NaN : Shine(d, Curl(d, y));
                    });
                    foreach (var s in new[] { -1, 1 })
                        t.Area(s * (W + 0.4) - 3, cy + 5, 6, 8, (d, y) => { double k = Hypot(d - s * (W + 0.4), y - cy - 8.4); return k < 2.5 && k > 1.3 ? s < 0 ? 'p' : 'o' : '\0'; });
                    break;
                case "bob":
                    t.Hair(-W - 6, T - 5, W * 2 + 12, 44, (d, y) =>
                    {
                        double a = Abs(d), v = y - T;
                        var side = a > t.Edge(y) - 2.6 - Max(0, y - cy) * 0.05 && a < Dome(t, y, 3.6) - Max(0, y - cy - 8) * 0.12 && y < cy + 15.5 && v > 2;
                        if (a > Dome(t, y, 3.6) && !side || v > 11.4 + a * 0.03 && !side) return double.NaN;
                        // a band of light across smooth hair
                        var band = Abs(v - 3.4 - a * a * 0.018) < 1.5 && a < 13 ? 0.3 : 0;
                        return Shine(d, band + (Abs((d + 30) % 2.4 - 1.2) < 0.25 ? -0.16 : 0) - (v > 10.6 && !side ? 0.3 : 0));
                    });
                    break;
                case "slick":
                {
                    // half of the face is in the dark
                    for (var y = (int)(T * 2); y < (cy + t.H + 1) * 2; y++)
                        for (var x = (int)((Hx - W - 4) * 2); x < (Hx + W + 4) * 2; x++)
                        {
                            var tone = "abcde".IndexOf(p.Grid[y][x]);
                            if (tone > 0 && x / 2.0 + 0.25 - Hx > 1.2 + Sin(y * 0.17) * 0.6) p.Raw(x, y, "abcde"[tone - 1]);
                        }
                    // black hair is combed straight back and shines, the hairline comes to a point
                    t.Hair(-W - 2, T - 3, W * 2 + 4, 27, (d, y) =>
                    {
                        double a = Abs(d), v = y - T, line = 8 - Min(a, 6.5) * 0.42 + Pow(Max(0, a - 6.5), 1.5) * 0.7, back = d * (1 + Max(0, 6 - v) * 0.05);
                        var temple = a > t.Edge(y) - 1.5 * Clamp((cy + 1.5 - y) / 5, 0.3, 1) && a < t.Edge(y) + 0.5 && y < cy + 1.5 && v > 5;
                        if (a > (W + 0.7) * Pow(Max(0, 1 - Pow(Max(0, cy - y) / (t.H + 1.8), 3)), 1 / 2.4) && !temple || v > line && !temple) return double.NaN;
                        if (temple && v > line) return d < 0 ? 0.3 : 0.05;
                        // a band of light runs across the wet strands
                        var strand = Abs((back + 40) % 2.6 - 1.3) < 0.4;
                        var gloss = Abs(v - 1.6 - Pow((d + 3) / 9, 2) * 1.6) < 1.5 && d < 6;
                        return strand ? 0.05 : gloss ? d < 1 ? 0.95 : 0.6 : d < -6 ? 0.55 : d < 5 ? 0.35 : 0.1;
                    });
                    // the collar is up
                    double tip = cy + t.H * 0.46;
                    t.Area(-26, tip, 52, y0 + 9 - tip, (d, y) =>
                    {
                        double a = Abs(d), q = (y - tip) / (y0 + 9 - tip), outer = W + 2.4 + q * 5.5 - Pow(1 - q, 5) * 2, inner = (W - 1.2) * (1 - Pow(q, 1.25) * 0.86);
                        if (a > outer || a < inner || y < tip + (outer - a) * 0.7) return '\0';
                        var edge = a < inner + 0.7 || y < tip + (outer - a) * 0.7 + 0.7;
                        if (d < 0) return edge ? 'i' : a > outer - 0.7 ? 'f' : Abs(a - inner - 3.4) < 0.4 && q > 0.2 && q < 0.7 ? 'i' : 'h';
                        return edge ? 'h' : a > outer - 0.7 ? 'f' : 'g';
                    });
                    break;
                }
                case "parted":
                    t.Hair(-W - 3, T - 6, W * 2 + 6, 26, (d, y) =>
                    {
                        double a = Abs(d), v = y - T, crown = (d < -6 ? -1.6 : -3.8 + Pow((d - 2) / 12, 2) * 1.8) + Max(0, a - 10) * 0.5, line = d < -6 ? 6.4 + (-6 - d) * 0.7 : 4.6 + Pow((d - 1) / 9, 2) * 3.4;
                        var temple = a > t.Edge(y) - 1.8 && a < t.Edge(y) + 1 && v < 17;
                        if (a > W + 1.4 || v < crown || v > line && !temple) return double.NaN;
                        if (Abs(d + 6 + v * 0.12) < 0.45 && v < 6) return 0;
                        return Shine(d, Sin((d < -6 ? -1 : 1) * d * 0.62 + v * 1.1 + Sin(d * 0.3)) > 0.8 ? -0.22 : 0.1);
                    });
                    break;
                case "curls":
                    t.Hair(-W - 7, T - 5, W * 2 + 14, 58, (d, y) =>
                    {
                        double a = Abs(d), v = y - T, part = 5.2 + Pow((d + 5) / 6.5, 2) * 1.5 + Sin(d * 1.1) * 0.7;
                        var side = v > 6 && a > t.Edge(Min(y, cy + 8)) - 2 + Sin(y * 0.75) * 1.1 && a < W + 6.6 + Sin(y * 0.62 + 1) * 1.3 && y < y0 + 11 + Sin(d) * 1.6;
                        if (v > part && !side || v <= part && Skull(d, y, 4.4) > 1) return double.NaN;
                        if (Abs(d + 5) < 0.5 && v < part - 0.6) return 0.04;
                        // every lock is twisted on its own
                        double n = Floor((d + 60) / 4.6), u = (d + 60) / 4.6 - n - 0.5, twist = Sin(y * (0.62 + n % 3 * 0.09) + n * 2.3) * 0.34;
                        return Shine(d, Abs(u) > 0.42 ? -0.3 : Abs(u - twist) < 0.13 ? 0.26 : Abs(u + twist) < 0.1 ? -0.24 : 0.04);
                    });
                    break;
                case "long":
                    t.Hair(-W - 6, T - 4, W * 2 + 12, 62, (d, y) =>
                    {
                        double a = Abs(d), v = y - T, part = 4 + Pow(a / 4.4, 2) * 2;
                        var side = v > 8 && a > t.Edge(Min(y, cy + 9)) - 1.4 && a < W + 3.6 + Max(0, y - cy) * 0.09 && y < y0 + 12 + Sin(d * 1.6);
                        if (v > part && !side || v <= part && Skull(d, y, 2.4) > 1) return double.NaN;
                        return a < 0.4 && v < 5 ? 0.04 : Shine(d, Sin(d * 1.8 + Sin(y * 0.1) * 1.5) > 0.6 ? -0.24 : 0.12);
                    });
                    // a woven band around the forehead
                    t.Area(-W - 4, T + 4, W * 2 + 8, 9, (d, y) =>
                    {
                        double a = Abs(d), v = y - T - 7.6 - a * a * 0.008;
                        return a > W + 2.2 * Sqrt(Max(0, 1 - Pow(v / 6, 2))) - 0.6 || Abs(v) > 1.9 ? '\0' : Abs(v) > 1.4 ? 'n' : Abs((d + 40) % 3.6 - 1.8) < Abs(v) + 0.4 ? 'p' : 'o';
                    });
                    break;
                case "pilot":
                    t.Hair(-W - 5, T - 6, W * 2 + 10, 50, (d, y) =>
                    {
                        double a = Abs(d), v = y - T, open = Hypot(d / (W - 0.8), (y - cy - 2) / (t.H - 5));
                        if (Skull(d, y, 3) > 1 && !(a < W + 2.6 && y > cy - 2 && y < cy + 9) || open < 1 && v > 6 || y > cy + 9 + (W - a) * 0.4) return double.NaN;
                        return a < 0.4 || Abs(a - 9.5 + v * 0.12) < 0.3 && v < 10 ? 0.05 : open < 1.07 && v > 5 ? 0.06 : Shine(d, 0.08);
                    });
                    // the strap is not fastened
                    p.Line(Hx - W - 0.6, cy + 9, Hx - W + 1.5, y0 + 4, 1.4, 'k');
                    p.Line(Hx + W + 0.6, cy + 9, Hx + W - 0.5, y0 + 5, 1.4, 'j');
                    p.Rect(Hx - W + 0.6, y0 + 3.5, 2, 2, 'p');
                    t.Area(-W - 3.4, T - 2, W * 2 + 6.8, 11, (d, y) =>
                    {
                        double a = Abs(d), v = y - T - 3.2, k = Pow(Abs((a - 6.6) / 5.8), 2.6) + Pow(Abs(v / 4), 2.6);
                        if (k > 1) return Abs(v) < 1.1 && a < W + 2.4 ? a < 1.2 ? 'n' : 'j' : '\0';
                        return k > 0.62 ? v < -1 ? 'p' : d < 0 ? 'o' : 'n' : Abs((d < 0 ? d + 6.6 : d - 6.6) + v + 1.6) < 0.7 ? 'w' : v < 0 ? 't' : 'x';
                    });
                    break;
                case "beanie":
                    t.Area(-W - 2, T + 4, W * 2 + 4, 14, (d, y) => { double a = Abs(d), e = t.Edge(y); return a > e - 1.8 && a < e + 0.8 ? 'x' : '\0'; });
                    t.Hair(-W - 5, T - 10, W * 2 + 10, 20, (d, y) =>
                    {
                        double a = Abs(d), v = y - T, k = Hypot(d / (W + 1.2), (v - 4) / 11.4);
                        if (v > 1.6)
                        {
                            // the turned-up edge
                            double low = 9.4 - a * a * 0.004;
                            return a > W + 1.8 - Abs(v - 5.4) * 0.12 || v > low ? double.NaN : v < 2.3 || v > low - 0.6 ? 0.04 : Shine(d, Abs((d + 40) % 2.6 - 1.3) < 0.4 ? -0.3 : 0.12);
                        }
                        return k > 1 ? double.NaN : Shine(d, Abs((d * (1 + (1.6 - v) * 0.03) + 40) % 2.6 - 1.3) < 0.35 ? -0.22 : 0.06);
                    });
                    break;
            }

            if (f.Body == "garden")
            {
                // seedlings in cut milk cartons
                double floor = 78, top = y0 + 3.4;
                foreach (var (x, h, turn) in new (double, double, int)[] { (-23.5, 18, -1), (-16, 13, 1), (-8.5, 7.5, -1) })
                {
                    t.Area(x - 5, top - h, 10, h, (d, y) =>
                    {
                        double u = d - x - Sin((y - top) * 0.22) * turn, v = top - y;
                        for (var i = 0; i < 4; i++)
                        {
                            // pairs of leaves grow smaller towards the tip
                            double at = h * (0.36 + i * 0.2), side = (i % 2 == 0 ? 1 : -1) * turn, size = 3 - i * 0.45, p1 = u * side - size * 0.9, q1 = v - at - Abs(u) * 0.35;
                            double k = Hypot(p1 / size, q1 / (size * 0.52));
                            if (k < 1) return Abs(q1) < 0.3 ? 'n' : q1 > 0 && d < x + 2 ? 'p' : 'o';
                        }
                        return Abs(u) < 0.5 && v < h * 0.95 ? 'n' : '\0';
                    });
                    t.Area(x - 3.4, top - 0.6, 6.8, floor - top + 1, (d, y) =>
                    {
                        double u = d - x, v = y - top;
                        if (v < 0.5) return Abs(u) < 2.9 ? 'a' : 'y';
                        return Abs(u) > 3.2 ? '\0' : v > 3 && v < 5.6 ? u < 1.6 ? 's' : 'r' : u < -1 ? 'w' : u < 1.6 ? 'y' : 'z';
                    });
                }
            }

            if (f.Body == "skate")
            {
                // a skateboard sticks out from behind the counter, almost as wide as the head, its underside faces us
                const double half = 11;
                double tx = 27, ty = y0 - 15, len = Hypot(4, 26), ux = -4 / len, uy = 26 / len;
                t.Area(8, ty - 5, 36, 78 - ty + 5, (d, y) =>
                {
                    double s = (d - tx) * ux + (y - ty) * uy, u = (d - tx) * uy - (y - ty) * ux, w = s < 9 ? half * Pow(Max(0, 1 - Pow((9 - s) / 9, 2.3)), 0.46) : half;
                    if (s < 0 || Abs(u) > w) return '\0';
                    double a = Abs(u), v = s - 11;
                    // wheels, the axle, the plate with four bolts
                    if (a > 5.8 && a < 9.8 && Abs(v) < 2.6 && !(Abs(v) > 2 && (a < 6.4 || a > 9.2))) return v < -1.6 ? 'p' : v > 1.5 || a > 9.3 ? 'n' : 'o';
                    if (a < 6 && Abs(v) < 0.9) return v < -0.3 ? 'y' : 'z';
                    if (a < 3 && Abs(v) < 3.4) return a > 1.8 && a < 2.5 && Abs(v) > 2 && Abs(v) < 2.8 ? 'x' : a < 1.6 && Abs(v) < 2 ? v < 0 ? 'w' : 'y' : 'z';
                    if (a > w - 0.6) return u < 0 ? 'l' : 'j';
                    // two stripes along the deck
                    if (a > 3.6 && a < 5.2 && s > 2.6) return u < 0 ? 'o' : 'n';
                    return u < -6 ? 'w' : u > 5.4 ? 'z' : 'y';
                });
            }

            if (f.Body == "polo")
            {
                // a table tennis bat sticks out from behind the counter, handle down
                double bx = 26, by = y0;
                t.Area(12, by - 13, 28, 78 - by + 13, (d, y) =>
                {
                    // leans to the right
                    double u = (d - bx) * 0.8 + (y - by) * 0.6, v = (y - by) * 0.8 - (d - bx) * 0.6, a = Abs(u), k = Hypot(u / 11, v / 11.6);
                    if (v > 8.2)
                    {
                        // the wooden neck and the handle
                        double w = v < 13 ? Max(2.8, 8.2 - (v - 8.2) * 1.9) : 2.8;
                        return a > w || k > 1 && a > 2.8 ? '\0' : u < -0.8 ? 'e' : u < 1 ? 'd' : 'c';
                    }
                    if (k > 1) return '\0';
                    if (k > 0.94) return u < 0 ? 'd' : 'c';
                    if (v > 7.6) return 'x';
                    return u + v * 0.5 > 5.4 ? 'n' : 'o';
                });
            }

            if (f.Phones)
            {
                t.Area(-W - 7, T - 10, W * 2 + 14, 32, (d, y) =>
                {
                    double k = Hypot(d / (W + 3.4), (y - cy + 1) / (t.H + 6.4));
                    return y < cy - 3 && k < 1.02 && k > 0.94 ? d < 0 ? 'p' : 'n' : '\0';
                });
                foreach (var s in new[] { -1, 1 })
                    t.Area(s * (W + 2) - 4, cy - 7, 8, 14, (d, y) =>
                    {
                        double k = Hypot((d - s * (W + 1.8)) / 3.4, (y - cy) / 5.6);
                        return k > 1 ? '\0' : k > 0.8 ? 'x' : k < 0.4 ? s < 0 ? 'p' : 'o' : s < 0 ? 'o' : 'n';
                    });
            }
            if (f.Hat == "slick")
            {
                // small round dark glasses that sit on the nose
                foreach (var s in new[] { -1, 1 })
                {
                    double cx = s * f.Gap;
                    t.Area(cx - 6, t.Eyes - 6, 12, 12, (d, y) =>
                    {
                        double u = d - cx, v = y + 0.25 - t.Eyes, r = Hypot(u / 3.9, v / 3.4);
                        if (r > 1) return '\0';
                        if (r > 0.84) return u + v < -2 ? 'm' : u + v < 2 ? 'l' : 'k';
                        return Abs(u + v + 2.2) < 0.45 && u < 0.6 && v < 0.6 ? 'l' : 'x';
                    });
                }
                t.Area(-3, t.Eyes - 2, 6, 2, (d, y) => Abs(d) < f.Gap - 3.6 && Abs(y + 0.25 - t.Eyes + 1 - d * d * 0.12) < 0.4 ? 'l' : '\0');
            }
            if (f.Specs != '\0')
            {
                foreach (var s in new[] { -1, 1 })
                {
                    double cx = s * f.Gap;
                    t.Area(cx - 6.5, t.Eyes - 6, 13, 12, (d, y) =>
                    {
                        double u = d - cx, v = y + 0.25 - t.Eyes - 0.3, k = f.Specs == 'o' ? Hypot(u / 5.2, v / 4.7) : Pow(Abs(u / 5.4), 4) + Pow(Abs(v / 4.1), 4);
                        return k <= 1 && k > (f.Specs == 'o' ? 0.86 : 0.6) ? f.Specs == 'o' ? 'p' : 'x' : k <= 0.55 && Abs(u + v + 3.6) < 0.45 ? 'q' : '\0';
                    });
                }
                var c = f.Specs == 'o' ? 'p' : 'x';
                p.Rect(Hx - 1.6, t.Eyes - 0.8, 3.2, 0.7, c);
                p.Line(Hx - f.Gap - 5, t.Eyes - 0.6, Hx - W, t.Eyes - 1.4, 0.6, c);
                p.Line(Hx + f.Gap + 5, t.Eyes - 0.6, Hx + W, t.Eyes - 1.4, 0.6, c);
            }
        }
    }
}
