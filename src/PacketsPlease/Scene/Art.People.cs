using System;
using static System.Math;
using static PacketsPlease.Scene.Draw;

namespace PacketsPlease.Scene
{
    /// <summary>People at the window: the volume of the face is computed from light coming from the upper left.</summary>
    static partial class Art
    {
        /// <summary>fur: short slanted strands with a broken rhythm</summary>
        public static double Fur(double x, double y)
        {
            double row = Floor(y / 1.5 + Sin(x * 0.31) * 0.9), cell = Floor((x + row * 1.37 + Sin(row * 4.1) * 2) / 2), n = Sin(row * 12.9898 + cell * 78.233) * 43758.5453;
            return (n - Floor(n)) * 2 - 1;
        }

        /// <summary>The visitor breathes and turns the head: the shoulders rise and the head moves by one dot, the seam is hidden by the collar.</summary>
        public static char[][] Alive(char[][] art, int who, int turn, bool inhale)
        {
            if (turn == 0 && !inhale) return art;
            var neck = (int)Draw.Round((58 + Folk[who].Dy * 0.8) * 2);
            var alive = new char[art.Length][];
            for (var y = 0; y < art.Length; y++)
            {
                if (y >= neck)
                {
                    alive[y] = art[inhale ? Min(y + 1, art.Length - 1) : y];
                    continue;
                }
                var row = alive[y] = new char[art[y].Length];
                for (var x = 0; x < row.Length; x++) row[x] = x - turn >= 0 && x - turn < row.Length ? art[y][x - turn] : '.';
            }
            return alive;
        }

        public static char[][] Person(int who, string mood = "flat", string eyes = "")
        {
            return Memo("person" + who + mood + eyes, () =>
            {
                Folk f = Folk[who];
                Layer p = new Layer(100, 78);
                double W = f.W, H = f.H, cy = Hy + f.Dy;
                bool lady = f.Lady, old = f.Old;
                string hat = f.Hat;
                double half(double v) => v <= -1 || v >= 1 ? 0 : v < 0 ? W * Sqrt(1 - Pow(-v, f.Crown)) : W * (1 - f.Jaw * Pow(v, 1.7)) * Sqrt(1 - Pow(v, f.Chin));
                double edge(double y) => half((y - cy) / H);
                double bump(double u, double v, double a, double b, double c, double d) => Exp(-Pow((u - a) / c, 2) - Pow((v - b) / d, 2));
                double nh = f.Nose[0], nw = f.Nose[1], ny = f.Nose[2], bent = f.Nose[3];
                double z(double x, double y)
                {
                    double v = y / H, hw = half(v);
                    if (hw == 0 || Abs(x) > hw)
                    {
                        return 0;
                    }
                    double u = x / W, a = Abs(u), n = (v + 0.16) / (ny + 0.14);
                    double r = W * 0.88 * Sqrt(1 - Pow(Abs(x) / (hw + 0.6), 2.2)) * (1 - 0.17 * v * v);
                    r += nh * Clamp(n, 0, 1) * (n > 0.9 ? Clamp((1.12 - n) / 0.22, 0, 1) : 1) * Exp(-Pow((u - bent * 0.05 * Sin(n * 3)) / (0.08 + nw * Clamp(n, 0, 1) * 0.75), 2));
                    return r - 3.2 * bump(a, v, 0.44, -0.09, 0.2, 0.1) + (lady ? 0.7
                        : 1.5) * bump(a, v, 0.4, -0.26, 0.32, 0.07) + f.Cheek * 0.7 * bump(a, v, 0.62, 0.12, 0.34, 0.24) - f.Hollow * 0.5 * bump(a, v, 0.74, 0.5, 0.2, 0.24) + f.Fat * bump(a, v, 0.52, 0.4, 0.28, 0.2) + 1.5 * bump(a, v, 0, 0.56, 0.38, 0.15) - 1.3 * bump(a, v, 0, 0.75, 0.26, 0.05) + 2 * bump(a, v, 0, 0.88, 0.26, 0.09);
                }
                double y0 = 58 + f.Dy * 0.8;
                double shoulder(double y)
                {
                    double t = (y - y0) / 9;
                    return t < 0 ? 0 : t < 1 ? 10 + (f.Sh - 10) * (1 - Pow(1 - t, 1.9)) : f.Sh + (y - y0 - 9) * 0.35;
                }
                double wave(double x, double y, double n) => Sin(x * n + Sin(y * 0.16) * 1.6);
                // hair and scarf behind the head
                if (hat == "beret")
                {
                    p.Ramp(26, 12, 48, 52, "jklm", (x, y) =>
                    {
                        double d = x - Hx, v = y - cy, a = Abs(d), hw = v < 0 ? 18 * Sqrt(Max(0, 1 - v * v / 460)) : 18 + Sin(v * 0.13) * 2.2 - (v > 15 ? (v - 15) * 0.9 : 0);
                        return a > hw || v > 21 ? double.NaN : 0.5 - (d + 10) / 60 + (wave(d, y, 1) > 0.7 ? 0.24 : 0);
                    });
                }
                if (hat == "scarf")
                {
                    p.Ramp(24, 6, 54, 62, "jklm", (x, y) =>
                    {
                        double v = (y - cy) / 26, d = x - Hx, hw = Abs(v) >= 1 ? 0 : 20.6 * Sqrt(1 - Pow(Abs(v), 2.8));
                        return Abs(d) >= hw - 0.2 ? double.NaN : 0.82 - (d + 14) / 36 - Max(0, v) * 0.2 - (Abs(Abs(d) - 17.4 + v * v * 6) < 0.5 ? 0.25 : 0);
                    });
                }
                if (hat == "bun")
                {
                    p.Ramp(Hx - 9, 2, 18, 14, "jklm", (x, y) =>
                    {
                        double d = x - Hx, k = Hypot(d / 7.6, (y - 9) / 6.4);
                        return k > 1 ? double.NaN : 0.85 - (d + 7) / 18 - (y - 5) / 26 + (Sin(d * 1.1 + (y - 9) * 0.9) > 0.7 ? -0.25 : 0);
                    });
                }
                if (hat == "ushanka")
                {
                    p.Ramp(Hx - 24, cy - 14, 48, 34, "jklm", (x, y) =>
                    {
                        double d = x - Hx, a = Abs(d), v = y - cy, hw = 20.5 - Max(0, v) * 0.18 + Sin(v * 1.7) * 0.7;
                        return a > hw || v > 17 + Sin(d * 1.3) * 0.9 ? double.NaN : (d < 0 ? 0.62 : 0.3) + Fur(d, v) * 0.3;
                    });
                }
                // neck
                double nk = lady ? 6.6 : f.Fat != 0 ? 11 : 8.4;
                p.Ramp(Hx - nk, cy + H * 0.6, nk * 2, 26, "abcde", (x, y) =>
                {
                    double d = x - Hx, cast = cy + H + 2.6 - Pow(d + 2, 2) * 0.05;
                    if (y < cast)
                    {
                        return 0.12;
                    }
                    return d > nk * 0.35 ? 0.12 : d > -nk * 0.2 ? 0.32 : d > -nk + 1.6 ? 0.55 : 0.4;
                });
                if (!lady && f.Fat == 0)
                {
                    p.Line(Hx + 1, cy + H + 4, Hx + 0.5, y0 + 4, 0.5, 'a');
                }
                // shoulders: fabric, sleeve seam, folds
                p.Ramp(Hx - 49, y0 - 1, 98, 80 - y0, "fghi", (x, y) =>
                {
                    double d = x - Hx, hw = shoulder(y), t = y - y0;
                    if (Abs(d) > hw || hw == 0)
                    {
                        return double.NaN;
                    }
                    double rim = hw - Abs(d), seam = f.Sh - 9 - (t - 9) * 0.12;
                    if (d < 0 && (Abs(d) > shoulder(y - 1.4) || rim < 0.8))
                    {
                        return 0.95;
                    }
                    if (Abs(Abs(d) - seam) < 0.35 && t > 7)
                    {
                        return 0.05;
                    }
                    if (d > 0 && rim < 4 + t * 0.15)
                    {
                        return 0.05;
                    }
                    double k = (d * 0.9 + t * (d < 0 ? 1.1 : -0.8) + 60) % 26, fold = t > 10 && Abs(k - 5) < 1.5 - Abs(t - 15) * 0.14 && Abs(d) > 13 ? -0.24 : 0;
                    return (d < -seam ? 0.68 : d < -4 ? 0.6 : d < seam * 0.6 ? 0.4 : 0.28) + fold;
                });
                void lapel(double deep, double wide, Func<double, double, double, double, char> shirt) => p.Area(Hx - 24, y0 - 1, 48, 22, (x, y) =>
                {
                    double d = x - Hx, v = y - y0 - 0.5, w = nk + 0.6 - v * deep, a = Abs(d);
                    if (v < 0)
                    {
                        return f.Body != "fur" && f.Body != "blouse" && a < nk + 2 && v > -1.5 && a > nk - 1 ? (d < 0 ? 'w' : 'y') : '\0';
                    }
                    if (a < w)
                    {
                        return shirt(d, v, w, a);
                    }
                    double lap = w + wide - Abs(v - 5) * 0.6;
                    if (a < lap)
                    {
                        return a > lap - 0.6 || a < w + 0.5 ? 'f' : d < 0 ? 'i' : 'g';
                    }
                    return '\0';
                });
                char plain(double d, double v, double w, double a) => v < 4.5 && Abs(a - w + 2.6 + v * 0.45) < 0.4 ? 'z' : d > w - 2.6 ? 'z' : d > 1 ? 'y' : 'w';
                if (f.Body == "suit")
                {
                    lapel(0.5, 7, (d, v, w, a) =>
                    {
                        double tie = v < 3 ? 2.3 - v * 0.2 : 1.4 + (v - 3) * 0.12;
                        if (a < tie)
                        {
                            return d > tie - 1 ? 'n' : v < 3 && d < 0 ? 'p' : Abs((v + d) % 4) < 0.7 ? 'p' : 'o';
                        }
                        return plain(d, v, w, a);
                    });
                }
                if (f.Body == "bow")
                {
                    lapel(0.34, 5.5, (d, v, w, a) => a < w - 1.6 && v > 6.5 && v > 6.5 + (3 - a) * 0.9 ? (Abs(d) < 0.35 ? 'n' : d < 0 ? 'p' : 'o')
                        : a < 0.4 && v % 3 < 0.7 ? 'z'
                        : plain(d, v, w, a));
                    p.Area(Hx - 7, y0 - 0.5, 14, 6, (x, y) =>
                    {
                        double d = x - Hx, v = y - y0 - 2.4, a = Abs(d);
                        return a < 1.2 && Abs(v) < 1.3 ? 'p' : a < 6 && Abs(v) < 0.8 + a * 0.32 ? (v > 0.6 || d > 3.6 ? 'n' : d < 0 ? 'p' : 'o') : '\0';
                    });
                }
                if (f.Body == "work")
                {
                    p.Area(Hx - 15, y0 - 3, 30, 25, (x, y) =>
                    {
                        double d = x - Hx, v = y - y0, a = Abs(d), w = v < 3.4 ? nk + 1.4 : nk + 0.4 - (v - 3.4) * 0.42;
                        if (a < w)
                        {
                            return v < 3.4 ? (v < -2 && a > nk ? '\0' : Floor(d + 40) % 3 == 0 ? 'n' : d < -3 ? 'p' : d < 5 ? 'o' : 'n') : v < 4 ? 'n' : d > w - 3 ? 'n' : d < -w + 3 ? 'p' : 'o';
                        }
                        double lap = w + 6.5 - Max(0, v - 6) * 0.9;
                        return v > 2 && a < lap ? (a > lap - 0.6 || a < w + 0.5 ? 'f' : d < 0 ? 'i' : 'h') : '\0';
                    });
                    p.Rect(Hx - 26, y0 + 13, 9, 0.5, 'f');
                    p.Rect(Hx - 26, y0 + 13.5, 9, 3, 'h');
                    p.Rect(Hx - 22, y0 + 14.5, 1, 1, 'i');
                }
                if (f.Body == "shawl")
                {
                    p.Area(Hx - 48, y0 - 1, 96, 22, (x, y) =>
                    {
                        double d = x - Hx, v = y - y0, a = Abs(d), low = 7 + a * 0.4;
                        if (a > shoulder(y) || v < 0)
                        {
                            return '\0';
                        }
                        if (a < nk + 1 - v * 0.7)
                        {
                            return 'b';
                        }
                        if (v > low + 1.6)
                        {
                            return '\0';
                        }
                        if (v > low)
                        {
                            return Floor(d * 0.9 + 60) % 2 != 0 ? 'o' : '\0';
                        }
                        if (Abs((d * 0.7 + v * 1.4 + 80) % 9 - 4.5) < 0.5 || Abs((d * 0.7 - v * 1.4 + 80) % 9 - 4.5) < 0.5)
                        {
                            return d < 12 ? 'n' : 'g';
                        }
                        return d < -8 ? 'p' : d < 12 ? 'o' : 'n';
                    });
                }
                if (f.Body == "fur" || f.Body == "rich")
                {
                    lapel(0.55, 1, (d, v, w, a) => f.Body == "rich" ? (a < 2.6 - v * 0.1 && v < 14 ? (a < 0.8 && v > 2 && v < 4 ? 'p' : d > 0.8 ? 'n' : 'o') : plain(d, v, w, a))
                        : v < 1.6 ? 'b'
                        : a < 1 && v > 3 && v < 5 ? 'p'
                        : d > w - 3 ? 'n'
                        : 'o');
                    p.Area(Hx - 26, y0 - 2, 52, 24, (x, y) =>
                    {
                        double d = x - Hx, v = y - y0, a = Abs(d), inner = nk - 0.6 - Max(0, v) * 0.42 + Sin(v * 2.1) * 0.5, outer = nk + 9.5 - Max(0, v - 5) * 0.32 + Sin(v * 1.7 + d) * 0.7 - Max(0, 1.5 - v) * 2.4;
                        if (a < inner || a > outer || v < -1.5)
                        {
                            return '\0';
                        }
                        double h = Fur(d, v);
                        double n = (d < 0 ? 2.4 : 1.2) + h * 1.2 - (a > outer - 1 ? 1.2 : 0);
                        return "jklm"[(int)Clamp(Draw.Round(n), 0, 3)];
                    });
                }
                if (f.Body == "rich")
                {
                    p.Area(Hx - 2, y0 + 15, 14, 5, (x, y) =>
                    {
                        double d = x - Hx, v = y - y0 - 15;
                        return Abs(v - 1 - Sin(d * 0.28) * 2.2) < 0.45 && Floor(d * 2) % 2 == 0 ? 'p' : '\0';
                    });
                }
                if (f.Body == "quilt")
                {
                    p.Area(Hx - 48, y0 + 5, 96, 20, (x, y) =>
                    {
                        double d = x - Hx, v = y - y0, a = Abs(d);
                        if (a > shoulder(y) - 1)
                        {
                            return '\0';
                        }
                        double s = (v + a * 0.05) % 5;
                        return s < 0.5 ? 'f' : s < 1.1 && d < 6 ? 'i' : '\0';
                    });
                    p.Rect(Hx - 0.5, y0 + 6, 1, 18, 'f');
                    foreach (int v in new[] { 9, 15 })
                    {
                        p.Rect(Hx + 1.6, y0 + v, 2, 2, 'f');
                        p.Rect(Hx + 1.6, y0 + v, 1.5, 1.5, 'i');
                    }
                    p.Area(Hx - 16, y0 - 5, 32, 13, (x, y) =>
                    {
                        double d = x - Hx, v = y - y0 - 1, w = 13.5 - Pow(v / 6, 2) * 2.5;
                        if (Abs(d) > w || Abs(v - Abs(d) * -0.06) > 4.6)
                        {
                            return '\0';
                        }
                        double s = Sin(v * 1.15 + d * 0.14 + 0.6);
                        return s > 0.82 ? 'n' : d < -6 ? 'p' : d < 5 ? 'o' : 'n';
                    });
                    p.Area(Hx + 2, y0 + 4, 8, 16, (x, y) =>
                    {
                        double d = x - Hx - 5.5, v = y - y0 - 4;
                        return Abs(d) > 3.2 || v > 13 && Floor(x * 1) % 2 != 0 ? '\0' : Floor(v / 2.2) % 3 == 2 ? 'n' : d < -1 ? 'p' : 'o';
                    });
                }
                if (f.Body == "blouse")
                {
                    lapel(0.42, 4, (d, v, w, a) => v < 1 ? 'y' : Abs(Abs(d) % 2.4 - 1.2) < 0.3 ? 'y' : d > w - 2.5 ? 'z' : 'w');
                    p.Area(Hx - nk - 0.6, y0 - 5, nk * 2 + 1.2, 6, (x, y) =>
                    {
                        double d = x - Hx, v = y - y0;
                        return Floor(d + 40) % 2 != 0 && v < -4 ? '\0' : v > 0 ? 'z' : d < 0 ? 'w' : 'y';
                    });
                    p.Area(Hx - 2.5, y0 - 1.5, 5, 5, (x, y) =>
                    {
                        double k = Hypot(x - Hx, (y - y0 - 0.8) * 0.9);
                        return k < 2.2 ? (k > 1.5 ? 'p' : x < Hx ? 'p' : 'n') : '\0';
                    });
                }
                if (f.Double)
                {
                    p.Ramp(Hx - 14, cy + H - 5, 28, 9, "abcde", (x, y) =>
                    {
                        double d = x - Hx, v = y - cy - H + 5;
                        return Abs(d) > 13.4 * Sqrt(Max(0, 1 - Pow((v - 1) / 7, 2))) || v < 0 ? double.NaN : v > 6.2 ? 0.1 : v > 4.8 ? 0.35 : d < -3 ? 0.62 : d < 5 ? 0.42 : 0.12;
                    });
                }
                // ears
                if (!lady && hat != "ushanka")
                {
                    foreach (var (s, c, e, r) in new (double, char, char, char)[] { (-1, 'd', 'b', 'c'), (1, 'b', 'a', 'a') })
                    {
                        p.Area(Hx + s * (W + 0.4) - 3, cy - 6, 6, 12, (x, y) =>
                        {
                            double k = Hypot((x - Hx - s * (W + 0.2)) / 2.6, (y - cy + 0.4) / (old ? 5.8 : 5));
                            return k > 1 || Abs(x - Hx) < edge(y) - 0.5 ? '\0' : k > 0.76 ? r : k < 0.42 ? e : c;
                        });
                    }
                }
                // face: the slope of the surface towards the light, five even tones
                double brim = hat switch { "fedora" => 0.42, "cap" => 0.36, "scarf" => 0.2, "beret" => 0.2, "bowler" => 0.4, "ushanka" => 0.3, "bun" => 0.1, "beard" => 0, _ => 0 }, brimY = hat switch { "fedora" => -0.36, "bowler" => -0.4, "cap" => -0.38, "ushanka" => -0.36, "scarf" => -0.5, "beret" => -0.42, "bun" => -0.62, "beard" => -9, _ => 0 };
                p.Ramp(Hx - W - 1, cy - H, W * 2 + 2, H * 2 + 0.5, "abcde", (i, y1) =>
                {
                    double x = i - Hx + 0.25, y = y1 - cy, v = y / H, u = x / W;
                    if (Abs(x) > half(v))
                    {
                        return double.NaN;
                    }
                    double dx = z(x + 0.7, y) - z(x - 0.7, y), dy = z(x, y + 0.7) - z(x, y - 0.7), n = Sqrt(dx * dx * 0.51 + dy * dy * 0.51 + 1);
                    double t = Max(0, (dx * 0.36 + dy * 0.34 + 0.7) / n);
                    if (u > nw * 0.55 && u < nw * 0.55 + 0.02 + Clamp(v + 0.08, 0, 0.5) * 0.62 && v > 0 && v < ny + 0.1)
                    {
                        t -= 0.2;
                    }
                    if (v < brimY + Abs(u) * 0.05)
                    {
                        t -= brim;
                    }
                    if (f.Stubble != 0 && v > 0.36 + 0.3 * Pow(Abs(u) - 0.55, 2) - (Abs(u) > 0.8 ? 0.4 : 0) && !(Abs(u) < 0.3 && v > 0.55 && v < 0.68))
                    {
                        t -= f.Stubble;
                    }
                    return t * 0.98 + 0.02;
                });
                // wrinkles
                char ink(double x) => x < 0 ? 'c' : x < W * 0.55 ? 'b' : 'a';
                double ey = cy - 2.2, my = cy + H * f.Mouth[1];
                if (f.Fold)
                {
                    foreach (int s in new[] { -1, 1 })
                    {
                        for (double q = 0; q <= 1; q += 0.06)
                        {
                            double x = s * (W * nw * 1.15 + 1 + q * 3.4 + Sin(q * 2.6) * 0.8), y = cy + H * ny - 0.6 + q * (H * 0.27);
                            p.Rect(Hx + x, y, 0.5, 0.7, s < 0 ? 'c' : 'a');
                        }
                    }
                }
                if (old)
                {
                    {
                        var i = 0;
                        foreach (var (v, w) in new (double, double)[] { (-0.5, 8), (-0.42, 9) })
                        {
                            if (v * H + cy > (hat == "scarf" ? 24.5 : 14))
                            {
                                for (double x = -w; x < w - 2; x += 0.5)
                                {
                                    if (Sin(x * 0.6 + i * 2) > -0.75)
                                    {
                                        p.Rect(Hx + x, cy + v * H + Sin(x * 0.35 + i) * 0.5, 0.5, 0.5, ink(x));
                                    }
                                }
                            }
                            i++;
                        }
                    }
                    foreach (int s in new[] { -1, 1 })
                    {
                        foreach (int i in new[] { 0, 1 })
                        {
                            p.Line(Hx + s * (f.Gap + f.Eye[0] + 1.2), ey + i * 1.4, Hx + s * (f.Gap + f.Eye[0] + 2.8), ey - 0.8 + i * 2.6, 0.5, s < 0 ? 'c' : 'a');
                        }
                    }
                }
                // eyes
                double ew = f.Eye[0], eo = f.Eye[1], el = f.Eye[2], tilt = f.Eye[3], gaze = eyes switch { "left" => -0.9, "right" => 0.9, "down" => 0, _ => 0 };
                bool shut = eyes == "shut", low = eyes == "down";
                foreach (int s in new[] { -1, 1 })
                {
                    double ex = Hx + s * f.Gap;
                    bool lit = s < 0;
                    p.Area(ex - ew - 2, ey - 6, ew * 2 + 4, 13, (x0, y1) =>
                    {
                        double a = (x0 + 0.25 - ex) / ew, A = Abs(a), d = y1 + 0.25 - ey + s * a * tilt, c = Sqrt(Max(0, 1 - A * A)), up = shut ? -el * 0.5 * c
                            : -eo * (low ? 0.4 : 1) * c, dn = el * c;
                        if (A > 1.2)
                        {
                            return '\0';
                        }
                        if (A < 0.98 && d > -eo * c - 2.1 && d <= -eo * c - 1.6)
                        {
                            return lit ? 'b' : 'a';
                        }
                        if (A < 1 && d > -eo * c - 1.6 && d < up - 0.6)
                        {
                            return lit ? 'd' : 'c';
                        }
                        if (A < 1.14 && d >= up - (lady ? 0.9 : 0.7) && d < up + 0.15)
                        {
                            return 'x';
                        }
                        if (lady && s * a > 1 && d > -1.6 && d < -0.4)
                        {
                            return 'x';
                        }
                        if (A < 1 && d > dn && d <= dn + 0.5)
                        {
                            return lit ? 'c' : 'b';
                        }
                        if (f.Bag != 0 && A < 0.9 && d > dn + 0.8 + c * f.Bag && d < dn + 1.35 + c * f.Bag)
                        {
                            return lit ? 'c' : 'a';
                        }
                        if (shut || A >= 1 || d > dn)
                        {
                            return '\0';
                        }
                        if (d < up)
                        {
                            return '\0';
                        }
                        double ix = x0 + 0.25 - ex - gaze, r = Hypot(ix, d + 0.2 - (low ? 0.7 : 0));
                        if (r < 1.5)
                        {
                            return ix > -1 && ix < -0.3 && d < 0 && d > -0.8 ? 'q' : r < 0.8 ? 'x' : 't';
                        }
                        return d < up + 0.7 ? 'c' : lit ? 'q' : 'v';
                    });
                    double bt = f.Brow[0], ba = f.Brow[1], bs = f.Brow[2], bh = f.Brow[3];
                    char key = f.BrowKey != '\0' ? f.BrowKey : hat == "beret" || hat == "bun" ? 'k' : 'a';
                    double len = ew * 2 + 1.8;
                    for (double q = 0; q <= 1; q += 0.03)
                    {
                        double t = Max(0.5, bt * (q < 0.12 ? 0.6 : 1 - Pow(q, 2) * 0.62)), x = ex - s * (ew + 0.6) + s * q * len, y = ey - bh - Sin(q * 2.5) * ba - (q - 0.5) * bs * 2 + (mood == "bad" ? (lady ? q - 0.5 : 0.5 - q) * 2.4
                            : 0);
                        p.Rect(x - 0.4, y - t / 2, 0.8, t, key);
                    }
                }
                // nose: nostrils and wings
                {
                    double w = W * nw * 1.05, b = cy + H * ny;
                    p.Area(Hx - w - 2, b - 3, w * 2 + 4, 5, (x, y) =>
                    {
                        double d = x + 0.25 - Hx - bent * 0.4, v = y + 0.25 - b;
                        if (Hypot((Abs(d) - w * 0.55) / (w * 0.3), (v - 0.2) / 0.55) < 1)
                        {
                            return 'x';
                        }
                        if (Abs(Hypot((Abs(d) - w * 0.62) / (w * 0.5), (v + 0.7) / 1.5) - 1) < 0.16 && Abs(d) > w * 0.8)
                        {
                            return d < 0 ? 'c' : 'a';
                        }
                        return Abs(d) < w * 0.3 && v > 0.2 && v < 0.8 ? 'b' : '\0';
                    });
                }
                // mouth
                double mw = f.Mouth[0], bend = mood == "good" ? -1.2 : mood == "bad" ? 1.3 : f.Lady ? -0.1 : 0.3;
                p.Area(Hx - mw - 1.5, my - 3, mw * 2 + 3, 8, (x, y) =>
                {
                    double a = (x + 0.25 - Hx - 0.2) / mw, A = Abs(a), c = 1 - a * a, d = y + 0.25 - my - bend * a * a;
                    if (A > 1.16)
                    {
                        return '\0';
                    }
                    if (Abs(d) < 0.3 + (A < 0.4 ? 0.12 : 0) && A < 1.05)
                    {
                        return 'x';
                    }
                    if (A > 0.98)
                    {
                        return Abs(d - (bend < 0 ? -0.5 : 0.5)) < 0.5 ? (a < 0 ? 'b' : 'a') : '\0';
                    }
                    double up = (lady ? 1.25 : 0.75) * c - Max(0, 0.4 - A * 3) * 0.5, dn = (lady ? 1.7 : 1.35) * c;
                    if (d < 0 && d > -up - 0.2)
                    {
                        return 'r';
                    }
                    if (d > 0 && d < dn + 0.2)
                    {
                        return lady ? (d < 0.95 && a < 0 && a > -0.5 ? 's' : 'r') : a < 0.2 ? 's' : 'r';
                    }
                    return d > dn + 0.7 && d < dn + 1.3 && A < 0.55 ? (a < 0 ? 'c' : 'b') : '\0';
                });
                // headwear and hair in front
                void side(double from, double to, double wide, char l, char r) => p.Area(Hx - W - 2, cy + from, W * 2 + 4, to - from, (x, y) =>
                {
                    double d = x - Hx, a = Abs(d), e = edge(y);
                    return a > e - wide * Clamp((cy + to - y) / 4, 0.3, 1) && a < e + 0.4 ? (d < 0 ? l : r) : '\0';
                });
                double T = cy - H;
                if (hat == "fedora")
                {
                    side(-12, 0, 2.6, 'k', 'j');
                    p.Ramp(Hx - 18, T - 11, 37, 18, "jklm", (x, y) =>
                    {
                        double d = x - Hx, v = y - T + 11, hw = 12 + v * 0.2, top = 1 + Pow(Abs(d) / 12.5, 6) * 2 + Max(0, 1.8 - Abs(d + 1) * 0.5);
                        return Abs(d) > hw || v < top ? double.NaN : Abs(d + 1 + v * 0.1) < 0.8 && v < 10 ? 0.1 : d < -9 ? 0.6 : d < -4 ? 0.9 : d < 5 ? 0.6 : d < 10 ? 0.35 : 0.1;
                    });
                    p.Area(Hx - 16, T + 2, 32, 5, (x, y) =>
                    {
                        double d = x - Hx;
                        return Abs(d) > 14.8 ? '\0' : d < -6 ? 'o' : 'n';
                    });
                    p.Ramp(Hx - 28, T + 3, 57, 11, "jklm", (x, y) =>
                    {
                        double d = (x - Hx) / 26.5, mid = T + 8.6 - d * d * 3.4, t = 2.3 * Sqrt(Max(0, 1 - d * d)) + 0.2;
                        if (Abs(d) > 1 || Abs(y - mid) > t)
                        {
                            return double.NaN;
                        }
                        double e = (y - mid) / t;
                        return e > 0.5 ? 0.05 : e < -0.55 ? 0.95 - Max(0, d) * 0.5 : d < 0.1 ? 0.62 : 0.32;
                    });
                }
                if (hat == "bowler")
                {
                    side(-12, 1, 2.4, 'k', 'j');
                    p.Ramp(Hx - 20, T - 10, 41, 20, "jklm", (x, y) =>
                    {
                        double d = (x - Hx) / 17.4, v = (y - T - 6) / 15;
                        return d * d + v * v > 1 || y > T + 6 ? double.NaN : d < -0.62 ? 0.6 : d < -0.3 && v < -0.2 ? 0.95 : d < 0.15 ? 0.6 : d < 0.6 ? 0.35 : 0.1;
                    });
                    p.Area(Hx - 18, T + 3, 36, 4, (x, y) =>
                    {
                        double d = x - Hx;
                        return Abs(d) > 17.2 ? '\0' : d < -8 ? 'k' : 'j';
                    });
                    p.Ramp(Hx - 25, T + 4, 50, 8, "jklm", (x, y) =>
                    {
                        double d = (x - Hx) / 23.5, mid = T + 8 - Pow(Abs(d), 3) * 3.4, t = 1.7 * Sqrt(Max(0, 1 - d * d)) + 0.5;
                        if (Abs(d) > 1 || Abs(y - mid) > t)
                        {
                            return double.NaN;
                        }
                        double e = (y - mid) / t;
                        return e > 0.4 ? 0.05 : e < -0.4 ? 0.95 - Max(0, d) * 0.6 : d < 0.1 ? 0.62 : 0.32;
                    });
                    p.Ramp(Hx - 13, my - 6, 26, 7, "jkl", (x, y) =>
                    {
                        double d = x - Hx, a = Abs(d), mid = my - 2.6 + (a < 7 ? a * 0.22 : 1.54 - (a - 7) * 0.75), t = a < 1 ? 0.8 : a < 8 ? 1.9 - Abs(a - 4) * 0.12 : 1.5 - (a - 8) * 0.28;
                        return a > 12 || Abs(y - mid) > t ? double.NaN : y < mid - t * 0.35 && d < 4 ? 0.95 : d < 0 ? 0.55 : 0.2;
                    });
                }
                if (hat == "cap")
                {
                    side(-12, -1, 2.8, 'k', 'j');
                    p.Ramp(Hx - 25, T - 9, 50, 17, "jklm", (x, y) =>
                    {
                        double d = (x - Hx + 1) / 22.8, e = (y - T - 3) / 11;
                        if (d * d + e * e >= 1 && !(y > T + 2 && y < T + 6 && Abs(d) < 0.95) || y > T + 6)
                        {
                            return double.NaN;
                        }
                        bool seam = Abs(d * 0.95 - (y - T + 8) * 0.018 * Sign(d)) % 0.42 < 0.025;
                        return seam ? 0.1 : d < -0.62 ? 0.62 : d < -0.05 && e < -0.05 ? 0.9 : d < 0.36 ? 0.6 : d < 0.72 ? 0.32 : 0.08;
                    });
                    p.Ramp(Hx - 20, T + 5, 40, 7, "jklm", (x, y) =>
                    {
                        double d = (x - Hx) / 19.4, low = T + 5.4 + 5.4 * Sqrt(Max(0, 1 - d * d));
                        return y > low || Abs(d) > 1 ? double.NaN : y < T + 5.8 ? 0.05 : y > low - 0.7 ? 0.8 : y > low - 1.8 ? 0.05 : d < 0 ? 0.55 : 0.3;
                    });
                    p.Rect(Hx - 2, T - 8.5, 3, 1.5, 'l');
                }
                if (hat == "scarf")
                {
                    double rim(double d) => T + 6.4 + d * d / 30;
                    bool inside(double x, double y)
                    {
                        double d = x - Hx, v = (y - cy) / 26;
                        return Abs(d) < 20.6 * Sqrt(Max(0, 1 - Pow(Abs(v), 2.8))) - 1 && y < rim(d) - 1;
                    }
                    p.Ramp(Hx - 21, T - 7, 42, 26, "jklm", (x, y) =>
                    {
                        double d = x - Hx, v = (y - cy) / 26;
                        if (Abs(d) >= 20.6 * Sqrt(Max(0, 1 - Pow(Abs(v), 2.8))) - 0.2 || y > rim(d))
                        {
                            return double.NaN;
                        }
                        if (y > rim(d) - 0.6)
                        {
                            return 0.05;
                        }
                        double w = Sin(d * 0.24 + y * 0.8) > 0.9 ? -0.24 : 0;
                        return (d < -6 ? 0.9 : d < 4 ? 0.7 : d < 12 ? 0.45 : 0.15) + w;
                    });
                    for (int i = -7; i <= 7; i++)
                    {
                        for (int j = 0; j < 7; j++)
                        {
                            double x = Hx + i * 3.6 + j % 2 * 1.8, y = T - 3.5 + j * 3 + i * i * 0.05;
                            if (inside(x, y) && x < Hx + 13)
                            {
                                p.Rect(x, y, 1, 0.5, 'p');
                                p.Rect(x, y + 0.5, 0.5, 0.5, 'p');
                            }
                        }
                    }
                    p.Area(Hx - 12, y0 - 5, 24, 25, (x, y) =>
                    {
                        double d = x - Hx, v = y - y0, k = Hypot(d / 4.4, v / 3.4);
                        if (k < 1)
                        {
                            return k > 0.84 ? 'j' : d < -1 ? 'm' : d < 2 ? 'l' : 'k';
                        }
                        if (v > 1 && v < 13)
                        {
                            double a = d + 1.6 + v * 0.42, b = d - 1.6 - v * 0.42;
                            if (Abs(a) < 2 + v * 0.12)
                            {
                                return a > 1.2 ? 'j' : a < -1 ? 'm' : 'l';
                            }
                            if (Abs(b) < 2 + v * 0.12)
                            {
                                return b > 1 ? 'j' : 'k';
                            }
                        }
                        return '\0';
                    });
                }
                if (hat == "beret")
                {
                    p.Area(Hx - W - 3, T, W * 2 + 6, 40, (x, y) =>
                    {
                        double d = x - Hx, v = y - T, part = 8.4 - Pow((d + 6) / 9, 2) * 1.1 + Max(0, d + 4) * 0.52;
                        bool strand = Abs(d) > edge(y) - (d < 0 ? 2.6 : 3) + (v - 12) * 0.12 && Abs(d) < edge(y) + 1.4 && v < 34;
                        return v < Max(3, part) && Abs(d) < edge(y) + 1.4 || strand ? (wave(d, y, 1.5) > 0.62 ? (d < 2 ? 'm' : 'l') : d < 2 ? 'l' : 'k') : '\0';
                    });
                    p.Area(Hx - 22, T - 8, 44, 17, (x, y) =>
                    {
                        double d = x - Hx + 2, v = y - T - 1 + d * 0.16, e = Hypot(d / 19.5, v / (v < 0 ? 7.6 : 5));
                        if (e >= 1)
                        {
                            return '\0';
                        }
                        if (v > 3.4)
                        {
                            return 'n';
                        }
                        return Hypot((d + 7) / 9, (v + 3) / 3) < 1 ? 'p' : d < 8 && v < 2 ? 'o' : 'n';
                    });
                    p.Rect(Hx - 2.5, T - 8.5, 1.5, 2, 'n');
                }
                if (hat == "ushanka")
                {
                    p.Area(Hx - W - 1, cy - 10, W * 2 + 2, 28, (x, y) =>
                    {
                        double d = x - Hx, a = Abs(d), e = edge(y), n = 2.6 + Sin(y * 1.9) * 0.6;
                        return a > e - n && a < e + 1 ? (Sin(y * 2.3 + d) > 0 ? (d < 0 ? 'l' : 'k') : d < 0 ? 'm' : 'j') : '\0';
                    });
                    p.Ramp(Hx - 19, T - 9, 38, 14, "fghi", (x, y) =>
                    {
                        double d = (x - Hx) / 17.6, v = (y - T - 4) / 12;
                        return d * d + v * v >= 1 ? double.NaN : Abs(d) < 0.03 ? 0.05 : d < -0.5 ? 0.6 : d < -0.1 ? 0.9 : d < 0.45 ? 0.5 : 0.15;
                    });
                    p.Ramp(Hx - 22, T - 3, 44, 15, "jklm", (x, y) =>
                    {
                        double d = x - Hx, a = Abs(d), top = T - 1.6 + a * a / 130 + Sin(d * 1.8) * 0.5, low = T + 8.4 + a * a / 95 + Sin(d * 2.2) * 0.6;
                        if (a > 20 + Sin(y * 2) * 0.6 || y < top || y > low)
                        {
                            return double.NaN;
                        }
                        return (d < -8 ? 0.72 : d < 4 ? 0.6 : 0.34) + Fur(d, y) * 0.3 - (y > low - 1 ? 0.3 : 0);
                    });
                }
                if (hat == "bun")
                {
                    p.Area(Hx - W - 2, T - 1, W * 2 + 4, 26, (x, y) =>
                    {
                        double d = x - Hx, a = Abs(d), v = y - T, rim = 5.4 + Pow(a / 5, 2) * 1.5, e = v < 0 ? 0 : edge(y) + 1;
                        bool cap = Hypot(d / (W + 1.2), (y - cy) / (H + 1)) < 1;
                        if (!cap || v > rim || v > 24)
                        {
                            return '\0';
                        }
                        if (a < 0.4)
                        {
                            return 'j';
                        }
                        double s = Sin(a * 1.2 + v * 0.35);
                        return s > 0.7 ? (d < 0 ? 'l' : 'j') : d < -3 ? 'm' : d < 6 ? 'l' : 'k';
                    });
                    foreach (int s in new[] { -1, 1 })
                    {
                        double cx = Hx + s * f.Gap;
                        p.Area(cx - 6, ey - 5, 12, 10, (x, y) =>
                        {
                            double d = (x + 0.25 - cx) * s, v = y + 0.25 - ey - 0.2 + d * 0.16, k = Pow(Abs(d / 5), 2.6) + Pow(Abs(v / 3.3), 2.6);
                            return k <= 1 && k > 0.66 ? (v < 0 ? 'x' : 'o') : k <= 0.66 && Abs(d * s + v + 2.6) < 0.4 ? 'q' : '\0';
                        });
                    }
                    p.Rect(Hx - 1.2, ey - 0.8, 2.4, 0.7, 'x');
                    foreach (int s in new[] { -1, 1 })
                    {
                        double x = Hx + s * (W - 0.8);
                        p.Rect(x, cy + 5, 1, 1.5, 'p');
                        p.Rect(x, cy + 6.5, 1, 1, 'o');
                    }
                }
                if (hat == "beard")
                {
                    p.Area(Hx - W - 2, cy - 14, W * 2 + 4, 20, (x, y) =>
                    {
                        double d = x - Hx, a = Abs(d), e = edge(y);
                        return a > e - 2.2 + (y - cy + 8) * 0.06 && a < e + 1.4 + Sin(y * 1.4) * 0.5 ? (Sin(y * 2.4 + d) > 0.4 ? (d < 0 ? 'l' : 'j') : d < 0 ? 'm' : 'k') : '\0';
                    });
                    p.Ramp(Hx - 18, cy + 3, 36, 30, "jklm", (x, y) =>
                    {
                        double d = x - Hx + 0.25, a = Abs(d), v = (y - cy) / H, hw = v < 0.86 ? half(v) + 0.7
                            : 10.4 - Pow(Max(0, v - 0.86) * 4.6, 2) * 1.8, low = cy + 13.6 - Pow(a / 14.8, 2) * 10.5;
                        bool tash = y > my - 4.4 + a * 0.24 && y < my - 0.7 + a * 0.12 && a < 8.6;
                        if (a > hw || y < low && !tash)
                        {
                            return double.NaN;
                        }
                        if (Hypot(d / 4.4, (y - my - 0.4) / 1.4) < 1)
                        {
                            return double.NaN;
                        }
                        return (d < -6 ? 0.82 : d < 3 ? 0.68 : d < 9 ? 0.42 : 0.18) + (Sin(d * 1.3 + Sin(y * 0.35) * 2) > 0.62 ? -0.24 : 0) - (y > cy + H + 2 ? 0.12 : 0) + (tash ? 0.1 : 0);
                    });
                    foreach (int s in new[] { -1, 1 })
                    {
                        double cx = Hx + s * f.Gap;
                        p.Area(cx - 6.5, ey - 6, 13, 12, (x, y) =>
                        {
                            double k = Hypot((x + 0.25 - cx) / 5.2, (y + 0.25 - ey - 0.3) / 4.7);
                            return k <= 1 && k > 0.86 ? 'p' : k <= 0.8 && Abs(x - cx + (y - ey) + 3.8) < 0.45 ? 'q' : '\0';
                        });
                    }
                    p.Rect(Hx - 1.6, ey - 0.8, 3.2, 0.7, 'p');
                    p.Line(Hx - f.Gap - 5, ey - 0.6, Hx - W, ey - 1.4, 0.6, 'o');
                    p.Line(Hx + f.Gap + 5, ey - 0.6, Hx + W, ey - 1.4, 0.6, 'n');
                }
                return p.Grid;
            });
        }
    }
}
