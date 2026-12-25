using System;
using static System.Math;
using static PacketsPlease.Scene.Draw;

namespace PacketsPlease.Scene
{
    /// <summary>Passports, papers and the officer's desk.</summary>
    static partial class Art
    {
        /// <summary>a stamp impression: a frame and a word, worn and slightly tilted</summary>
        public static void StampInk(Layer p, string word, double cx, double cy, char c, double slope, char clear = '\0')
        {
            double w = word.Length * 5.5 - 0.5, hw = w / 2 + 3.5;
            int hh = 7;
            p.Area(cx - hw - 1, cy - hh - 3, hw * 2 + 2, hh * 2 + 6, (x, y, i, j) =>
            {
                double u = x - cx, v = y - cy + Draw.Round((Floor((u + w / 2 + 0.25) / 5.5) - (double)word.Length / 2) * 5.5 * slope * 2) / 2, a = Abs(u + 0.25), b = Abs(v + 0.25);
                if (a > hw || b > hh)
                {
                    return '\0';
                }
                bool worn = Abs(Sin(i * 12.9 + j * 78.2) * 437.5 % 1) < 0.06;
                char back = clear;
                if (worn)
                {
                    return back;
                }
                if (a > hw - 1 || b > hh - 1)
                {
                    return c;
                }
                if (a > hw - 2 && a <= hw - 1.5 || b > hh - 2 && b <= hh - 1.5)
                {
                    return c;
                }
                double g = u + w / 2, n = Floor(g / 5.5), q = Floor(g - n * 5.5), r = Floor(v + 3.5);
                return n >= 0 && n < word.Length && q >= 0 && q < 5 && r >= 0 && r < 7 && (Font[word[(int)n]][(int)r] >> ((int)(4 - q)) & 1) != 0 ? c : back;
            });
        }

        public static void Dashed(Layer p, double x, double y, double w, double h, char c) => p.Area(x, y, w, h, (u, v) => (u < x + 0.5 || u >= x + w - 0.5 || v < y + 0.5 || v >= y + h - 0.5) && (u + v) % 2 < 1 ? c
            : '\0');

        /// <summary>the photo: the same person who stands at the window, half the size</summary>
        public static char[][] PageArt(int id, int side, int k, string ink = "")
        {
            return Memo(string.Join(",", "page", id, side, k, ink), () =>
            {
                Layer p = new Layer(Pw, Ph);
                Func<double> rnd = Noise(101 + k * 53 + (id == Visa ? 9 : id) * 17 + side * 7);
                int l = Home[k], net = l % 3;
                Folk f = Folk[k];
                // paper with the security pattern of its country and a shadow by the spine
                p.Area(0, 0, Pw, Ph, (x, y) =>
                {
                    double e = side != 0 ? x : Pw - 0.5 - x;
                    if (e < 1)
                    {
                        return 's';
                    }
                    if (e < 3)
                    {
                        return 'r';
                    }
                    bool a = net == 0 ? Abs((y * 0.5 + Sin(x * 0.26 + side) * 2) % 4) < 0.24 : net == 1 ? (x + y) % 8 < 0.5 || (x - y + 160) % 8 < 0.5 : Abs(Hypot(x - 30, y - 52) % 6) < 0.5;
                    return a ? 'q' : 'p';
                });
                if (id == Visa && side == 0)
                {
                    p.Word("ВИЗА", 4, 3.5, 's', 0.5);
                    Dashed(p, 2.5, 8.5, 54, 19, 's');
                    if (!string.IsNullOrEmpty(ink))
                    {
                        StampInk(p, ink, 29, 18, ink == Stage.No ? 'R' : 'I', ink == Stage.No ? -0.05 : 0.04);
                    }
                    p.Word("ЦЕЛЬ", 4, 33, 's', 0.5);
                    p.Word((new[] { "ВИДЕО", "ГОЛОС" })[Goal(k)], 20, 33, 't', 0.5);
                    p.Rect(19, 37.5, 34, 0.5, 'r');
                    p.Word("СРОК", 4, 40, 's', 0.5);
                    p.Word("БЕЗ СРОКА", 20, 40, 't', 0.5);
                    p.Rect(19, 44.5, 34, 0.5, 'r');
                    string inks = "uvwy";
                    OldStamp(p, k % 4, 20, 62, inks[k % 4]);
                    OldStamp(p, (k + 2) % 4, 42, 72, inks[(k + 1) % 4]);
                    return p.Grid;
                }
                if (id == Visa)
                {
                    p.Word("ОТМЕТКИ", 5, 3.5, 's', 0.5);
                    Dashed(p, 3.5, 8.5, 54, 19, 's');
                    Photo(p, k, 5, 32);
                    if (k % 2 != 0)
                    {
                        p.Area(20, 49, 16, 16, (x, y) =>
                        {
                            double d = Hypot(x - 28, y - 57);
                            return d < 7.5 && d > 6.8 || d < 5.4 && d > 5 ? 'v' : '\0';
                        });
                    }
                    p.Word("РОД.", 33, 32, 's', 0.5);
                    p.Word(f.Year, 33, 37, 't', 0.5);
                    p.Word("ПОЛ", 33, 43, 's', 0.5);
                    p.Word(f.Lady ? "Ж" : "М", 45, 43, 't', 0.5);
                    p.Word("КУДА", 33, 50, 's', 0.5);
                    p.Word((new[] { "YOUTUBE", "DISCORD" })[Goal(k)], 33, 55, 't', 0.5);
                    p.Word(f.Name, 5, 64, 't', 0.5);
                    p.Rect(5, 69, 50, 0.5, 'r');
                    p.Rect(3, 72, 54, 11, 'q');
                    p.Word("P<" + Lat[k] + "<<<<<<<<<".Substring(Lat[k].Length - 6), 5, 73.5, 's', 0.5, 6);
                    p.Word(f.Year + "<" + (k * 7919 + 10243) + "<<<0", 5, 78, 's', 0.5, 6);
                    return p.Grid;
                }
                // pages to check: each has its own stamps, marks and stickers
                string c = "uvwy";
                int q = id * 2 + side;
                if (q == 0)
                {
                    p.Word(Land[l].N, 30 - Land[l].N.Length * 3, 9, 'r', 1);
                    Emblem(p, l, 30, 38, 13, 'q', 'r');
                    for (double y = 58; y < 80; y += 4.5)
                    {
                        p.Text(6, y, 34 + rnd() * 12, 's', rnd);
                    }
                }
                else if (q == 1)
                {
                    p.Rect(5, 5, 50, 5, 's');
                    p.Word("ДАННЫЕ", 6.5, 5.8, 'p', 0.5);
                    for (int i = 0; i < 7; i++)
                    {
                        int y = 14 + i * 8;
                        p.Text(5, y, 12 + rnd() * 6, 's', rnd);
                        if (i == 0)
                        {
                            p.Word(f.Name, 5, y + 3.5, 't', 0.5);
                        }
                        else
                        {
                            p.Text(5, y + 3.5, 24 + rnd() * 24, 't', rnd);
                        }
                        p.Rect(5, y + 7, 50, 0.5, 'r');
                    }
                    OldStamp(p, 0, 44, 72, 'y');
                }
                else if (q == 3 || q == 4)
                {
                    Sticker(p, 4, 7 + rnd() * 3, "vwyu"[(k + q) % 4], rnd, k);
                    OldStamp(p, (k + q) % 4, 21, 62, c[(k + q) % 4]);
                    OldStamp(p, (k + q + 1) % 4, 43, 72, c[(k + q + 2) % 4]);
                }
                else
                {
                    {
                        var i = 0;
                        foreach (var (x, y) in new (double, double)[] { (18, 19), (42, 34), (20, 52), (41, 70) })
                        {
                            if (rnd() < 0.85)
                            {
                                OldStamp(p, (k + q + i) % 4, x + rnd() * 4 - 2, y + rnd() * 4 - 2, c[(k + i * 3 + q) % 4]);
                            }
                            i++;
                        }
                    }
                }
                return p.Grid;
            });
        }

        /// <summary>old stamps in the passport: circle, frame, triangle, oval</summary>
        public static void OldStamp(Layer p, int kind, double cx, double cy, char c)
        {
            bool gone(double x, double y) => Sin(x * 1.7 + cy) * Sin(y * 1.3 + x * 0.4) > 0.84;
            if (kind == 0)
            {
                p.Area(cx - 11, cy - 11, 22, 22, (x, y) =>
                {
                    double d = Hypot(x - cx, y - cy);
                    if (gone(x, y))
                    {
                        return '\0';
                    }
                    return d < 11 && d > 9.8 || Abs(d - 7.5) < 0.3 ? c
                        : d < 7 && Abs(y - cy) < 1.8 ? (Floor(x * 1.2) % 3 != 0 ? c : '\0')
                        : d > 8 && d < 9.4 && Floor(Atan2(y - cy, x - cx) * 7) % 2 != 0 ? c
                        : '\0';
                });
            }
            if (kind == 1)
            {
                p.Area(cx - 15, cy - 7, 30, 14, (x, y) =>
                {
                    double e = Min(x - cx + 15, y - cy + 7, cx + 14.5 - x, cy + 6.5 - y);
                    if (gone(x, y))
                    {
                        return '\0';
                    }
                    return e < 1 || e > 1.8 && e < 2.2 ? c : Abs(y - cy + 1.6) < 1.7 && e > 3 ? (Floor((x - cx + 40) * 0.9) % 4 != 0 ? c : '\0') : Abs(y - cy - 3) < 0.5 && e > 3 ? c : '\0';
                });
            }
            if (kind == 2)
            {
                p.Area(cx - 12, cy - 10, 24, 20, (x, y) =>
                {
                    double v = y - cy + 10, hw = v * 0.62, a = Abs(x - cx);
                    if (gone(x, y) || a > hw || v > 19)
                    {
                        return '\0';
                    }
                    return a > hw - 1.1 || v > 17.9 ? c : a < hw - 2.4 && v > 11 && v < 13.4 ? (Floor(x * 1.3) % 3 != 0 ? c : '\0') : a < hw - 3 && v > 15 && v < 15.8 ? c : '\0';
                });
            }
            if (kind == 3)
            {
                p.Area(cx - 14, cy - 8, 28, 16, (x, y) =>
                {
                    double d = Hypot((x - cx) / 14, (y - cy) / 8);
                    if (gone(x, y) || d > 1)
                    {
                        return '\0';
                    }
                    return d > 0.9 || Abs(d - 0.76) < 0.03 ? c
                        : Abs(y - cy) < 1.9 && Abs(x - cx) < 9.5 ? (Floor((x + 40) * 0.8) % 4 != 0 ? c : '\0')
                        : Abs(Abs(y - cy) - 3.4) < 0.3 && Abs(x - cx) < 5 ? c
                        : '\0';
                });
            }
        }

        /// <summary>a visa sticker: a coloured band, a pattern and a small photo</summary>
        public static void Sticker(Layer p, double x, double y, char c, Func<double> rnd, int k)
        {
            p.Rect(x + 0.5, y + 0.5, 52, 32, 's');
            p.Rect(x, y, 52, 32, '5');
            p.Rect(x, y, 52, 6, c);
            p.Word("ТРАНЗИТ", x + 2, y + 1.3, '5', 0.5);
            p.Word("N " + (407 + k * 61), x + 34, y + 1.3, '5', 0.5);
            p.Area(x + 1, y + 7, 50, 24, (u, v) => Abs((v * 0.8 + Sin(u * 0.4) * 2 + 40) % 3) < 0.35 ? 'q' : '\0');
            p.Rect(x + 2, y + 8.5, 12, 14, '3');
            p.Area(x + 2, y + 8.5, 12, 14, (u, v) =>
            {
                double d = u - x - 8, h = v - y - 14;
                return Hypot(d / 2.8, h / 3.4) < 1 ? '5' : h > 3.5 && Abs(d) < Min(5.5, 1.5 + (h - 3.5) * 2) ? '1' : '\0';
            });
            for (int i = 0; i < 4; i++)
            {
                p.Text(x + 17, y + 9 + i * 3.8, 18 + rnd() * 14, i % 2 != 0 ? 's' : 't', rnd);
            }
            p.Rect(x + 2, y + 25, 48, 5, 'q');
            p.Text(x + 3, y + 26, 45, 't', rnd);
        }

        /// <summary>country emblems: star, waves, mountains, lighthouse, sun, leaf</summary>
        public static void Emblem(Layer p, int l, double cx, double cy, double r, char a, char b)
        {
            p.Area(cx - r - 1, cy - r - 1, r * 2 + 2, r * 2 + 2, (x, y) =>
            {
                double u = (x + 0.25 - cx) / r, v = (y + 0.25 - cy) / r, d = Hypot(u, v), t = Atan2(v, u);
                char hi = u + v < 0 ? b : a;
                if (d > 1)
                {
                    return '\0';
                }
                if (d > 0.92 || Abs(d - 0.83) < 0.022)
                {
                    return hi;
                }
                if (d > 0.78)
                {
                    return '\0';
                }
                if (l == 0)
                {
                    double q = Abs(Sin(t * 4)), s = 0.74 - q * (Abs(Sin(t * 2)) > 0.7 ? 0.62 : 0.5);
                    return d < s ? hi : '\0';
                }
                if (l == 1)
                {
                    if (v < -0.05 && Hypot(u, v + 0.1) < 0.3)
                    {
                        return b;
                    }
                    if (v < 0.02)
                    {
                        double s = Floor((t + 3.2) * 4) % 2;
                        return Hypot(u, v + 0.1) > 0.4 && Hypot(u, v + 0.1) < 0.58 && s != 0 ? a : '\0';
                    }
                    return (v * 9 + Sin(u * 9) * 0.8 + 20) % 2 < 0.9 ? hi : '\0';
                }
                if (l == 2)
                {
                    double m1 = -0.42 + Abs(u + 0.16) * 1.25, m2 = -0.12 + Abs(u - 0.36) * 1.2, g = Min(m1, m2);
                    if (v > 0.44)
                    {
                        return v < 0.52 ? hi : '\0';
                    }
                    if (v < g)
                    {
                        return Hypot(u - 0.36, v + 0.44) < 0.13 ? b : '\0';
                    }
                    if (v < g + 0.16 + Sin(u * 22) * 0.04)
                    {
                        return b;
                    }
                    return u + 0.16 > 0 && m1 <= m2 || u > 0.36 ? a : v > g + 0.3 ? '\0' : a;
                }
                if (l == 3)
                {
                    double tower = 0.13 + (v + 0.4) * 0.1;
                    if (v > -0.36 && v < 0.42 && Abs(u) < tower)
                    {
                        return Floor((v + 0.4) * 6) % 2 != 0 ? b : a;
                    }
                    if (v <= -0.36 && v > -0.58 && Abs(u) < 0.12)
                    {
                        return b;
                    }
                    if (v < -0.3 && v > -0.62 && Abs(u) > 0.18 && Abs(v + 0.47) < Abs(u) * 0.22)
                    {
                        return a;
                    }
                    return v > 0.46 && (v * 9 + Sin(u * 9) * 0.7 + 20) % 2 < 0.9 ? hi : '\0';
                }
                if (l == 4)
                {
                    if (d < 0.32)
                    {
                        return hi;
                    }
                    double s = Abs((t / PI * 8 % 1 + 1) % 1 - 0.5);
                    return d > 0.4 && s < 0.34 * (1 - (d - 0.4) / 0.36) ? hi : '\0';
                }
                double w = 0.42 * Sqrt(Max(0, 1 - Pow((v + 0.06) / 0.58, 2))) * (v < 0 ? 0.8 + v * 0.35 : 1);
                if (Abs(u) < 0.04 && v > -0.5 && v < 0.74)
                {
                    return v > 0.5 ? b : '\0';
                }
                if (Abs(u) < w)
                {
                    return Abs((v - Abs(u) * -0.8 + 2) % 0.24) < 0.05 ? '\0' : u < 0 ? b : a;
                }
                return '\0';
            });
        }

        public static char[][] CoverArt(int k)
        {
            return Memo("cover" + k, () =>
            {
                int w = Pw + 2, h = Ph + 4, l = Home[k];
                Land c = Land[l];
                Layer p = new Layer(w, h);
                p.Area(0, 0, w, h, (x, y) =>
                {
                    int e = 3;
                    double a = Max(0, x - (w - e - 0.5)), b = Max(0, e - y, y - (h - e - 0.5));
                    if (a != 0 && b != 0 && Hypot(a, b) > e)
                    {
                        return '\0';
                    }
                    if (y < 0.5)
                    {
                        return 'd';
                    }
                    if (x < 4)
                    {
                        return x > 3 ? 'a' : 'b';
                    }
                    if (x < 4.6)
                    {
                        return 'd';
                    }
                    if (y > h - 1 || x > w - 1)
                    {
                        return 'a';
                    }
                    double g = Sin(x * 2.3 + Sin(y * 1.1) * 2) * Sin(y * 2.7 + x * 0.3);
                    return g > 0.93 ? 'b' : x + y * 0.7 < 52 && g < -0.93 ? 'd' : 'c';
                });
                void box(double i, char q)
                {
                    p.Rect(8 + i, 5 + i, w - 13 - i * 2, 0.5, q);
                    p.Rect(8 + i, h - 6 - i, w - 13 - i * 2, 0.5, q);
                    p.Rect(8 + i, 5 + i, 0.5, h - 11 - i * 2, q);
                    p.Rect(w - 5.5 - i, 5 + i, 0.5, h - 10.5 - i * 2, q);
                }
                double mid = (double)(w + 3) / 2;
                void title(string t, double y, double q)
                {
                    double x = mid - t.Length * 3 * q + 0.5 * q;
                    p.Word(t, x + 0.5, y + 0.5, 'a', q);
                    p.Word(t, x, y, 'G', q);
                }
                if (l % 3 == 2)
                {
                    box(0, 'g');
                    box(1.5, 'g');
                }
                else if (l % 3 == 1)
                {
                    foreach (var (x, y, a, b) in new (double, double, double, double)[] { (8, 5, 1, 1), (w - 5.5, 5, -1, 1), (8, h - 6, 1, -1), (w - 5.5, h - 6, -1, -1) })
                    {
                        for (double i = 0; i < 9; i += 0.5)
                        {
                            p.Rect(x + a * i, y, 0.5, 0.5, 'g');
                            p.Rect(x, y + b * i, 0.5, 0.5, 'g');
                            if (i < 5)
                            {
                                p.Rect(x + a * (i + 2), y + b * 2, 0.5, 0.5, 'g');
                                p.Rect(x + a * 2, y + b * (i + 2), 0.5, 0.5, 'g');
                            }
                        }
                    }
                }
                else
                {
                    p.Rect(4.6, 24, w - 5.6, 0.5, 'g');
                    p.Rect(4.6, 25.5, w - 5.6, 0.5, 'g');
                    p.Rect(4.6, 68, w - 5.6, 0.5, 'g');
                    p.Rect(4.6, 69.5, w - 5.6, 0.5, 'g');
                }
                if (l % 3 == 0)
                {
                    title(c.N, 11, 1);
                    Emblem(p, l, mid, 47, 17, 'g', 'G');
                    title("ПАСПОРТ", 75, 0.5);
                }
                else if (l % 3 == 1)
                {
                    Emblem(p, l, mid, 31, 17, 'g', 'G');
                    title(c.N, 56, 1);
                    title("ПАСПОРТ", 69, 0.5);
                }
                else
                {
                    title("ПАСПОРТ", 13, 0.5);
                    Emblem(p, l, mid, 40, 17, 'g', 'G');
                    title(c.N, 65, 1);
                    p.Rect(mid - 10, 76, 20, 0.5, 'g');
                }
                // wear and a folded corner
                if (k % 3 == 0)
                {
                    for (int i = 0; i < 7; i++)
                    {
                        p.Rect(w - 6 + i * 0.5, h - 1.5 - i * 0.5, 0.5, 0.5, 'd');
                    }
                }
                if (k % 3 == 1)
                {
                    for (int i = 0; i < 16; i++)
                    {
                        p.Rect(14 + i, 80 + Sin(i * 0.8) * 0.8, 0.5, 0.5, 'd');
                    }
                }
                return p.Grid;
            });
        }

        public static char[][] InsideArt(int k) => Memo("inside" + k, () =>
        {
            Layer p = new Layer(Pw + 2, Ph + 4);
            p.Rect(0, 0, Pw + 2, Ph + 4, 'b');
            p.Put(PageArt(0, 0, k), 2, 2);
            return p.Grid;
        });

        /// <summary>no and name are the number and the name of a strategy during a search; without them it is an ordinary paper of visitor k</summary>
        public static char[][] PaperArt(int kind, int k, int no = 0, string name = null, string ink = null, int total = 0)
        {
            return Memo(string.Join(",", "paper", kind, k, no, name, ink, total), () =>
            {
                Paper d = Paper[kind];
                double w = d.W, h = d.H;
                string t = d.T;
                char a = d.C[0], b = d.C[1], c = d.C[2];
                Layer p = new Layer(w, h);
                Func<double> rnd = Noise(77 + kind * 13 + k);
                Folk f = Folk[k];
                double R = w - 33.5;
                double edge(double x, double y) => Min(x, y, w - 0.5 - x, h - 0.5 - y);
                Func<double, double, bool> cut = kind switch
                {
                    0 => (x, y) => (x < 5 || x >= w - 5) && Hypot(x < 5 ? x - 2.25 : x - w + 2.75, y % 6 - 3) < 1.1,
                    1 => (x, y) => Hypot(x - 84, y) < 3 || Hypot(x - 84, y - h) < 3 || (x < 1 || x >= w - 1) && y % 4 < 1.6,
                    2 => (x, y) => y > h - 1.5 + Sin(x * 0.7) * 0.8 + Sin(x * 2.3) * 0.7,
                    3 => (x, y) => x + y < 5 || Hypot(x - w / 2, y - 5) < 1.6 && y < 6,
                    4 => (x, y) => w - x + y < 9,
                    5 => (x, y) => false,
                    6 => (x, y) => y < 1.5 && x % 3 < 1.4,
                    _ => (x, y) => false
                };
                Func<double, double, char> print = kind switch
                {
                    0 => (x, y) => x > 5 && x < w - 5.5 && y % 8 < 4 ? '\0' : '\0',
                    1 => (x, y) => (x + y) % 6 < 0.5 ? b : '\0',
                    2 => (x, y) => '\0',
                    3 => (x, y) => y > 30 && (x - y + 200) % 9 < 0.5 ? b : '\0',
                    4 => (x, y) => '\0',
                    5 => (x, y) => '\0',
                    6 => (x, y) => '\0',
                    _ => (x, y) =>
                    {
                        double e = edge(x, y);
                        return e > 2 && e < 8 ? (Abs(Sin(x * 0.5) * 2 + Sin(y * 0.5) * 2 + e - 5) < 0.5 ? b : '\0')
                            : e >= 9 && Abs((Hypot(x - w / 2, y - h / 2) + Sin(Atan2(y - h / 2, x - w / 2) * 12) * 1.5) % 7) < 0.5 ? b
                            : '\0';
                    }
                };
                p.Area(0, 0, w, h, (x, y) => cut(x, y) ? '\0' : print(x, y) != '\0' ? print(x, y) : a);
                void lines(double x, double y, double n, double m, char q, double gap = 4.5)
                {
                    for (int i = 0; i < n; i++)
                    {
                        p.Text(x, y + i * gap, m * (0.6 + rnd() * 0.4), q, rnd);
                    }
                }
                // the place for the number and the name of the strategy; an ordinary paper has its owner's name there
                void owner(double x, double y, char q = '1')
                {
                    if (!string.IsNullOrEmpty(name))
                    {
                        p.Word("N " + no + " ИЗ " + total, x, y, c, 0.5);
                        p.Word(name, x, y + 6, q, name.Length > 8 ? 0.5 : 1);
                    }
                    else
                    {
                        p.Word(f.Name, x, y + 1, q, 0.5);
                        p.Word((new[] { "В YOUTUBE", "В DISCORD" })[Goal(k)], x, y + 7, c, 0.5);
                    }
                }
                if (kind == 0)
                {
                    for (int i = 0; i < h; i += 8)
                    {
                        p.Rect(6.5, i, w - 13, 4, b);
                    }
                    p.Area(6.5, 0, w - 13, h, (x, y) => y % 8 < 4 && (x + y) % 1 < 0.5 ? a : '\0');
                    p.Word(t, 9, 6, c, 1);
                    p.Rect(9, 15, 50, 0.5, c);
                    owner(9, 22);
                    lines(9, 42, 7, 60, c);
                    p.Area(84, 62, 24, 24, (x, y) =>
                    {
                        double q = Hypot(x - 96, y - 74), g = Atan2(y - 74, x - 96);
                        return q < 10 + Sin(g * 16) * 0.7 && (q > 8.4 || q < 6.4 && (Floor(g * 5 + 20) % 2 != 0 || q < 2)) ? 'J' : '\0';
                    });
                }
                if (kind == 1)
                {
                    p.Rect(3, 3, 78, 0.5, c);
                    p.Rect(3, h - 3.5, 78, 0.5, c);
                    for (int y = 4; y < h - 4; y += 2)
                    {
                        p.Rect(84, y, 0.5, 1, c);
                    }
                    p.Word(t, 6, 6.5, c, 1);
                    p.Word("ВАГОН " + (k + 3), 44, 6.5, c, 0.5);
                    p.Word("МЕСТО " + (k * 7 + 12), 44, 11, c, 0.5);
                    p.Rect(6, 16.5, 74, 0.5, c);
                    owner(6, 20);
                    lines(6, 38, 3, 70, c);
                    for (int x = 6; x < 60; x += 1)
                    {
                        if (rnd() < 0.6)
                        {
                            p.Rect(x, h - 9, 0.5 + (rnd() < 0.4 ? 0.5 : 0), 4.5, '1');
                        }
                    }
                    if (name == null)
                    {
                        p.Word(t, 88, 7, c, 0.5);
                        p.Word("N " + (4071 + k * 13), 88, 13, '1', 0.5);
                    }
                    lines(88, 40, 3, 30, c);
                    foreach (var (x, y) in new (double, double)[] { (92, 33), (99, 35) })
                    {
                        p.Area(x - 2, y - 2, 4, 4, (u, v) => Hypot(u - x, v - y) < 1.6 ? 'z' : '\0');
                    }
                }
                if (kind == 2)
                {
                    p.Word(t, 7, 5.5, 'R', 1);
                    p.Rect(7, 14.5, 60, 0.5, 'R');
                    p.Rect(7, 15.5, 60, 0.5, 'R');
                    owner(7, 20);
                    {
                        var i = 0;
                        foreach (var (y, n) in new (double, double)[] { (38, 74), (47, 96), (56, 88), (65, 64) })
                        {
                            p.Rect(6.5 + i % 2, y + 0.5, n, 7, b);
                            p.Rect(6 + i % 2, y, n, 7, 'S');
                            p.Word((new[] { "ДОЕХАЛ ТЧК", "ВСЕ ОТКРЫТО ТЧК", "ЖДУ ОТВЕТА ТЧК", "ЦЕЛУЮ" })[i], 8 + i % 2, y + 1.8, '1', 0.5, 7);
                            i++;
                        }
                    }
                    p.Text(7, 76.5, 60, b, rnd);
                }
                if (kind == 3)
                {
                    p.Rect(0, 0, w, 0.5, c);
                    p.Word(t, 8, 10, c, 1);
                    p.Rect(8, 19, 42, 1, 'R');
                    owner(8, 26);
                    Photo(p, k, 9, 46);
                    lines(39, 46, 7, 56, c);
                    p.Rect(8, 80, w - 16, 0.5, c);
                    lines(9, 84, 3, 80, c);
                    p.Area(26, 62, 18, 18, (x, y) =>
                    {
                        double q = Hypot(x - 35, y - 71);
                        return q < 8.5 && q > 7.3 || Abs(q - 5) < 0.3 || q < 4 && Abs(y - 71) < 1 ? 'J' : '\0';
                    });
                    p.Word("ДЕЙСТВИТЕЛЕН", 9, 99, 'R', 0.5);
                }
                if (kind == 4)
                {
                    p.Word(t, 5, 4, c, 0.5);
                    for (int j = 0; j < 9; j++)
                    {
                        for (int i = 0; i < 40; i++)
                        {
                            double x = 5 + i * 2.9, y = 32 + j * 3.6;
                            if (y < h - 3)
                            {
                                if (rnd() < 0.24)
                                {
                                    p.Rect(x, y, 1.5, 2.5, 'z');
                                }
                                else if (i % 2 == 0)
                                {
                                    p.Rect(x + 0.5, y + 0.5, 0.5, 1.5, b);
                                }
                            }
                        }
                    }
                    owner(5, 11);
                    p.Rect(0, 29.5, w, 0.5, b);
                }
                if (kind == 5)
                {
                    p.Area(0, 0, w, h, (x, y) => edge(x, y) < 3 ? (new[] { 'R', 'S', 'J', 'S' })[(int)(Floor((x + y) / 5) % 4)] : '\0');
                    p.Word(t, 7, 6.5, c, 0.5);
                    owner(7, 13);
                    lines(48, 50, 4, 58, c);
                    p.Rect(48, 68, 34, 0.5, c);
                    {
                        var i = 0;
                        foreach (var (x, y, q) in new (double, double, char)[] { (8, 42, 'G'), (23, 42, 'R') })
                        {
                            p.Area(x - 1, y - 1, 14, 18, (u, v) => (u < x || u >= x + 12 || v < y || v >= y + 16) && (u + v) % 2 < 1 ? '\0' : 'S');
                            p.Rect(x + 0.5, y + 0.5, 11, 15, q);
                            if (i != 0)
                            {
                                p.Area(x + 1, y + 1, 10, 12, (u, v) => v > y + 3 + Abs(u - x - 6) ? 'S' : '\0');
                            }
                            else
                            {
                                p.Area(x + 1, y + 1, 10, 12, (u, v) => Hypot(u - x - 6, v - y - 6) < 3.4 ? 'S' : '\0');
                            }
                            p.Word(i != 0 ? "10" : "5", x + 1.5, y + 11.5, 'S', 0.5);
                            i++;
                        }
                    }
                    p.Area(22, 34, 26, 26, (x, y) =>
                    {
                        double q = Hypot(x - 36, y - 45);
                        return Abs(q - 10.5) < 0.5 || Abs(q - 7) < 0.3 ? '1' : '\0';
                    });
                    for (int i = 0; i < 4; i++)
                    {
                        for (double x = 47; x < 67; x += 0.5)
                        {
                            p.Px(x, 39 + i * 2.5 + Sin(x * 0.7) * 0.8, '1');
                        }
                    }
                }
                if (kind == 6)
                {
                    p.Word(t, 6, 5, c, 1);
                    p.Word("N " + (812 + k * 9), 6, 14, '1', 0.5);
                    owner(6, 22);
                    p.Rect(6, 44, w - 12, 0.5, c);
                    for (int i = 0; i <= 7; i++)
                    {
                        p.Rect(6, 44 + i * 7, w - 12, 0.5, c);
                    }
                    foreach (double x in new double[] { 6, 16, 58, 76, w - 6.5 })
                    {
                        p.Rect(x, 44, 0.5, 49, c);
                    }
                    p.Rect(6.5, 44.5, w - 13, 6.5, b);
                    for (int i = 0; i < 7; i++)
                    {
                        if (i != 0)
                        {
                            p.Word(Str(i), 9, 46 + i * 7, c, 0.5);
                        }
                        p.Text(18, 46 + i * 7, 20 + rnd() * 18, i != 0 ? '1' : c, rnd);
                        if (i != 0)
                        {
                            p.Word(Str(Floor(rnd() * 90 + 10)), 62, 46 + i * 7, '1', 0.5);
                            p.Word(Str(Floor(rnd() * 900 + 100)), 81, 46 + i * 7, '1', 0.5);
                        }
                    }
                    p.Line(12, 104, 34, 100, 0.6, 'J');
                    p.Line(20, 101, 26, 107, 0.6, 'J');
                    p.Line(26, 107, 40, 101, 0.6, 'J');
                    p.Rect(8, 108, 36, 0.5, c);
                }
                if (kind == 7)
                {
                    p.Rect(9, 9, w - 18, 0.5, c);
                    p.Rect(9, h - 9.5, w - 18, 0.5, c);
                    p.Rect(9, 9, 0.5, h - 18, c);
                    p.Rect(w - 9.5, 9, 0.5, h - 18, c);
                    p.Word(t, 14, 14, c, 1);
                    owner(14, 26);
                    lines(14, 48, 6, 62, c);
                    Emblem(p, 4, 98, 58, 10, 'k', 'k');
                    p.Line(94, 66, 90, 82, 3, 'R');
                    p.Line(102, 66, 106, 82, 3, 'R');
                    Emblem(p, 4, 98, 58, 10, 'k', 'k');
                    p.Area(92, 52, 12, 12, (x, y) => Hypot(x - 98, y - 58) < 5 ? 'k' : '\0');
                }
                if (!string.IsNullOrEmpty(name))
                {
                    Dashed(p, R - 21, 7, 50, 20, c);
                    if (!string.IsNullOrEmpty(ink))
                    {
                        StampInk(p, ink, R, 17, 'R', -0.05, a);
                    }
                }
                // folds
                if (kind == 2 || kind == 0)
                {
                    p.Area(0, Floor(h / 2), w, 0.5, (x, y, i, j) => p.Grid[j][i] == a ? b : '\0');
                }
                return p.Grid;
            });
        }

        public static Layer Desk()
        {
            return Memo("desk", () =>
            {
                Layer p = new Layer(220, 170);
                Func<double> rnd = Noise(5);
                void bolt(double x, double y)
                {
                    p.Rect(x, y, 1.5, 1.5, '0');
                    p.Rect(x, y, 1, 1, '7');
                }
                p.Ramp(0, 0, 220, 170, "123", (x, y) => 0.92 - Hypot((x - 66) / 110, (y - 92) / 108) * 0.8, 0.9);
                for (double y = 1; y < 170; y += 2.5)
                {
                    for (double x = 1; x < 134; x += 2.5)
                    {
                        p.Px(x, y, Hypot((x - 66) / 110, (y - 92) / 108) < 0.8 ? '4' : '3');
                    }
                }
                p.Rect(0, 0, 1, 170, '0');
                // tray
                p.Rect(1, 0, 132, 36, '0');
                p.Rect(3, 1, 128, 2, '1');
                p.Rect(0, 0, 2, 38, '6');
                p.Rect(0, 0, 0.5, 38, '7');
                p.Rect(131.5, 0, 2, 38, '5');
                p.Rect(133, 0, 0.5, 38, '0');
                p.Rect(0, 34, 133.5, 4, '6');
                p.Rect(0, 34, 133.5, 0.5, '7');
                p.Rect(0, 37.5, 133.5, 0.5, '0');
                p.Dith(0, 38, 134, 5, '0', (x, y) => 16 - (y - 38) * 3);
                p.Rect(2, 5, 129.5, 3.5, '5');
                p.Rect(2, 5, 129.5, 0.5, '7');
                p.Rect(2, 8, 129.5, 0.5, '0');
                foreach (double x in new double[] { 3, 65.5, 128.5 })
                {
                    bolt(x, 35.3);
                }
                // the right wall with a clipboard
                p.Rect(134, 0, 86, 170, '1');
                p.Rect(134, 0, 0.5, 170, '5');
                p.Rect(134.5, 0, 1, 170, '0');
                for (int y = 0; y < 170; y += 14)
                {
                    p.Rect(136, y, 84, 0.5, '0');
                }
                for (int y = 0; y < 170; y += 14)
                {
                    p.Rect(136, y + 0.5, 84, 0.5, '2');
                }
                p.Area(137, 6, 82, 103, (x, y) => (x < 138 || x >= 218) && (y < 7 || y >= 108) ? '\0' : '0');
                p.Rect(136, 5, 81, 101, 'b');
                p.Rect(136, 5, 81, 0.5, 'c');
                p.Rect(136, 5, 0.5, 101, 'c');
                p.Rect(136, 105, 81, 1, 'a');
                p.Rect(216, 5, 1, 101, 'a');
                for (int y = 8; y < 105; y += 5)
                {
                    p.Line(137, y, 216, y + Sin(y) * 1.4, 0.5, 'a');
                }
                p.Rect(141, 13, 73, 90, 'a');
                p.Rect(139.5, 11.5, 73, 90, 's');
                p.Rect(139.5, 11, 73, 90, 'p');
                for (int y = 33; y < 101; y += 11)
                {
                    p.Rect(140, y, 72, 0.5, 'q');
                }
                p.Word("ЖУРНАЛ СМЕНЫ", 146, 16, 's', 0.5);
                p.Rect(164, 3, 26, 2, '0');
                p.Rect(162, 5.5, 30, 6, '0');
                p.Rect(161.5, 4, 30, 6.5, '6');
                p.Rect(161.5, 4, 30, 0.5, '8');
                p.Rect(161.5, 9.5, 30, 1, '5');
                p.Rect(169, 1.5, 15, 3, '7');
                p.Rect(169, 1.5, 15, 0.5, '8');
                p.Rect(174, 2.5, 5, 1, '0');
                foreach (int x in new[] { 164, 188 })
                {
                    bolt(x, 6.5);
                }
                return p;
            });
        }
    }
}
