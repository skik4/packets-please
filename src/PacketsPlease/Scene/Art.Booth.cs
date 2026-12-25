using System;
using static System.Math;
using static PacketsPlease.Scene.Draw;

namespace PacketsPlease.Scene
{
    /// <summary>The booth from the inside: the corridor behind the window, the shutter and the counter.</summary>
    static partial class Art
    {
        public static Layer Corridor()
        {
            return Memo("corridor", () =>
            {
                Layer p = new Layer(120, 78);
                int l = 31, r = 87, t = 13, b = 57;
                // the corridor behind the window goes into the distance
                p.Area(0, 0, 120, 78, (x, y) =>
                {
                    if (x >= l && x < r && y >= t && y < b)
                    {
                        return '2';
                    }
                    double k = Max((l - x) / l, (x - r) / (120 - r), (t - y) / t, (y - b) / (78 - b));
                    if ((t - y) / t == k)
                    {
                        return Abs(k * 4 % 1) < 0.05 ? '2' : '1';
                    }
                    if ((y - b) / (78 - b) == k)
                    {
                        return Abs(k * 4 % 1) < 0.05 ? '1' : '2';
                    }
                    bool seam = k * 5 % 1 < 0.035;
                    double h = (y - 35) / (22 + k * 43);
                    bool row = Abs((h + 1) * 4 % 1) < 0.02 / (0.4 + k);
                    return seam || row ? '1' : x < l ? (h > 0.35 ? '2' : '3') : '2';
                });
                for (double y = t + 5.5; y < b; y += 5.5)
                {
                    p.Rect(l, y, r - l, 0.5, '1');
                }
                for (int y = 0; y < 8; y++)
                {
                    for (double x = l + y % 2 * 4.5; x < r; x += 9)
                    {
                        p.Rect(x, t + y * 5.5, 0.5, 5.5, '1');
                    }
                }
                p.Line(0, 0, l, t, 0.5, '4');
                p.Line(120, 0, r, t, 0.5, '3');
                p.Line(0, 78, l, b, 0.5, '1');
                p.Line(120, 78, r, b, 0.5, '1');
                p.Rect(l, t, 0.5, b - t, '1');
                p.Rect(r, t, 0.5, b - t, '1');
                p.Rect(l, b, r - l, 0.5, '1');
                // a door at the far end and people waiting
                p.Rect(71, 25, 13, 32, '1');
                p.Rect(72, 26, 11, 31, '3');
                p.Rect(74, 29, 7, 8, '6');
                p.Rect(74, 29, 7, 0.5, '7');
                p.Rect(77.2, 29, 0.6, 8, '3');
                p.Rect(73.5, 42, 1.5, 2, '5');
                p.Area(60, 57, 36, 12, (x, y) => Abs(x - 77.5) < 4 + (y - 57) * 0.9 ? '3' : '\0');
                foreach (var (x, y, k) in new (double, double, double)[] { (39, 37, 0), (49, 39, 1) })
                {
                    p.Area(x - 8, y - 7, 16, 40, (u, v) =>
                    {
                        double d = u - x;
                        bool head = Hypot(d / 3, (v - y) / 3.6) < 1, hat = k == 0 && v > y - 3 && v < y - 2 && Abs(d) < 5 || k == 0 && v > y - 6 && v < y - 2 && Abs(d) < 3, body = v > y + 4 && Abs(d) < Min(7, 2.5 + (v - y - 4) * 1.6) && v < b + 6;
                        return head || hat || body ? (d < -Min(6, 1.6 + Max(0, v - y - 4) * 1.4) ? '4' : '1') : '\0';
                    });
                }
                // a lamp and its cone of light
                p.Area(0, 8, 78, 70, (x, y, i, j) =>
                {
                    double w = 5 + (y - 8) * 0.52, d = Abs(x - 26 - (y - 8) * 0.12);
                    return d < w && Bayer[j & 3][i & 3] < 5.2 - (y - 8) / 16 - d / w * 1.5 ? '5' : '\0';
                });
                p.Rect(25.5, 0, 0.5, 4, '1');
                p.Area(17, 3, 18, 6, (x, y) =>
                {
                    double d = Abs(x - 26);
                    return d < 2.5 + (y - 3) * 1.6 && y < 7.5 ? (x < 25 ? '5' : '4') : '\0';
                });
                p.Rect(20, 7.5, 12, 1, '7');
                p.Rect(22, 8.5, 8, 0.5, '6');
                // a height chart on the door post
                for (int i = 0; i < 20; i++)
                {
                    p.Rect(112 - (i % 5 != 0 ? 2.5 : 6), 9 + i * 3.3, i % 5 != 0 ? 2.5 : 6, 0.5, '5');
                }
                return p;
            });
        }

        public static Layer Shutter(double k)
        {
            Layer p = new Layer(120, 78);
            double yb = 4 + Draw.Round(148 * k) / 2;
            if (yb <= 4)
            {
                return p;
            }
            bool hole(double x, double d) => d > 37.5 && d < 50.5 && x > 30 && x < 90;
            p.Area(5, 4, 110, yb - 4, (x, y) =>
            {
                double d = yb - y, r = 8 - d % 8;
                if (hole(x, d))
                {
                    return '\0';
                }
                if (d < 5)
                {
                    return d < 0.6 ? '1' : d > 4.4 ? '5' : '3';
                }
                double t = r < 0.6 ? 1 : r < 1.2 ? 5 : r < 3.6 ? 4 : r < 6 ? 3 : 2;
                if (x > 78 + y * 0.35 && t > 1)
                {
                    t -= 1;
                }
                double rust = Sin(x * 0.7 + d * 2.1) * Sin(x * 0.23 - d * 0.9);
                if (rust > 0.93 && t > 1)
                {
                    return 'r';
                }
                return (char)('0' + (int)Max(1, t));
            });
            void at(double x, double d, double w, double h, char c)
            {
                double y = Max(4, yb - d), e = yb - d + h;
                if (e > y)
                {
                    p.Rect(x, y, w, e - y, c);
                }
            }
            at(29, 52, 62, 1.5, '4');
            at(29, 52, 62, 0.5, '5');
            at(30, 50.5, 60, 0.5, '1');
            at(29, 37.5, 62, 1.5, '3');
            at(29, 36, 62, 0.5, '1');
            at(29, 52, 1.5, 15, '4');
            at(89.5, 52, 1.5, 15, '2');
            foreach (var (x, d) in new (double, double)[] { (25.5, 53), (92.5, 53), (25.5, 37), (92.5, 37) })
            {
                at(x, d, 2, 2, '5');
                at(x + 1, d - 1, 1, 1, '1');
            }
            at(34.5, 30, 53, 18, '1');
            at(33, 31.5, 53, 17.5, 'O');
            at(33, 15, 53, 1, 'b');
            at(34, 30.5, 51, 0.5, 'N');
            at(34, 16, 51, 0.5, 'N');
            at(34, 30.5, 0.5, 15, 'N');
            at(84.5, 30.5, 0.5, 15, 'N');
            at(58.5, 34.5, 2.5, 2.5, '1');
            at(58.5, 34.5, 2, 2, '5');
            if (yb - 27 > 4)
            {
                p.Word("ПЕРЕРЫВ", 39, yb - 26.5, 'U');
            }
            p.Rect(5, 4, 1.5, yb - 4, '1');
            p.Rect(6.5, 4, 0.5, yb - 4, '4');
            p.Rect(113.5, 4, 1.5, yb - 4, '1');
            at(53, 3.5, 14, 2, '1');
            at(53, 3.5, 14, 0.5, '5');
            return p;
        }

        public static Layer Booth()
        {
            return Memo("booth", () =>
            {
                Layer p = new Layer(120, 170);
                void bolt(double x, double y)
                {
                    p.Rect(x, y, 1.5, 1.5, '1');
                    p.Rect(x, y, 1, 1, '5');
                }
                // a frame with thickness
                p.Rect(0, 0, 120, 4, '3');
                p.Rect(0, 0, 5, 78, '3');
                p.Rect(115, 0, 5, 78, '2');
                p.Rect(0, 0, 120, 0.5, '5');
                p.Rect(0, 0, 0.5, 78, '5');
                p.Rect(1.5, 1.5, 117, 0.5, '2');
                p.Rect(1.5, 1.5, 0.5, 76, '2');
                p.Rect(4, 3, 112, 1, '1');
                p.Rect(4, 3, 1, 75, '1');
                p.Rect(115, 3, 0.5, 75, '4');
                p.Rect(119.5, 0, 0.5, 78, '1');
                foreach (int y in new[] { 6, 34, 64 })
                {
                    bolt(2, y);
                    bolt(117, y);
                }
                // a sloping counter
                p.Area(0, 78, 120, 36, (x, y) =>
                {
                    double e = 7 - (y - 78) / 6;
                    if (x < e || x >= 120 - e)
                    {
                        return '1';
                    }
                    double k = Hypot((x - 34) / 74, (y - 90) / 34);
                    return y < 81 ? 'a' : y < 83 ? 'b' : k < 0.62 ? 'd' : k < 1.02 ? 'c' : 'b';
                });
                p.Rect(0, 75.5, 120, 0.5, 'e');
                p.Rect(0, 76, 120, 2.5, 'c');
                p.Rect(0, 78.5, 120, 1, 'a');
                for (int i = 0; i < 7; i++)
                {
                    double y = 80 + i * 4.8, w = 7 - (y - 78) / 6;
                    p.Rect(0, y, w, 3, 'c');
                    p.Rect(0, y, w, 0.5, 'e');
                    p.Rect(120 - w, y, w, 3, 'b');
                    p.Rect(120 - w, y, w, 0.5, 'd');
                }
                foreach (var (x, y, n, k) in new (double, double, double, double)[] { (20, 86, 9, 0.6), (88, 86, 8, 0.4), (70, 107, 12, 0.3), (47, 108, 7, 0.8), (104, 87, 5, -0.5) })
                {
                    p.Line(x, y, x + n, y + n * k * 0.3, 0.5, 'b');
                }
                p.Area(43, 86, 44, 17, (x, y) =>
                {
                    double e = (103 - y) * 0.12;
                    if (x < 43 + e || x > 87 - e)
                    {
                        return '\0';
                    }
                    if (y < 87 || x < 44 + e)
                    {
                        return 'a';
                    }
                    if (y > 102 || x > 86 - e)
                    {
                        return 'e';
                    }
                    return y < 91 ? '1' : y < 96 ? 'a' : 'b';
                });
                p.Rect(0, 113, 120, 0.5, 'e');
                p.Rect(0, 113.5, 120, 3.5, 'b');
                p.Rect(0, 117, 120, 2, 'a');
                p.Rect(0, 119, 120, 3, '1');
                // telephone
                p.Area(8, 101, 36, 7, (x, y) => x > 9 + (y - 101) * 0.4 && x < 42 - (y - 101) * 0.6 ? 'a' : '\0');
                p.Area(9, 89, 28, 15, (x, y) =>
                {
                    double e = (103 - y) * 0.36, d = x - 23;
                    if (Abs(d) > 13.5 - e)
                    {
                        return '\0';
                    }
                    return y > 102.5 ? 'u' : d < -11.5 + e ? 'w' : d > 8.5 - e ? 'u' : y < 90.5 ? 'w' : 'v';
                });
                p.Area(6, 82, 34, 10, (x, y) =>
                {
                    double d = Abs(x - 23), mid = 85 + Pow(d / 15, 4) * 2.4, t = d > 9.5 ? 3.4 : 1.7;
                    if (d > 15.5 || Abs(y - mid - (d > 9.5 ? 0.9 : 0)) > t * Sqrt(Max(0.1, 1 - Pow(Max(0, d - 12) / 3.6, 2))))
                    {
                        return '\0';
                    }
                    return y < mid - t * 0.35 ? 'x' : y < mid + 0.3 ? 'w' : 'u';
                });
                p.Area(16, 89.5, 14, 13, (x, y) =>
                {
                    double dx = x - 22.8, dy = (y - 96) * 1.08, r = Hypot(dx, dy);
                    if (r > 6)
                    {
                        return '\0';
                    }
                    if (r > 5.4)
                    {
                        return 'u';
                    }
                    if (r < 1.9)
                    {
                        return r < 1.2 ? 'x' : 'u';
                    }
                    double a = Atan2(dy, dx);
                    if (Abs(r - 3.8) < 0.8 && Cos(a * 10) > 0.35 && !(a > 0.2 && a < 1.1))
                    {
                        return 'u';
                    }
                    return dx + dy < 0 ? 'x' : 'w';
                });
                // mug
                p.Area(97, 103, 21, 4, (x, y) => Hypot((x - 106) / 9, (y - 104.5) / 2.2) < 1 ? 'a' : '\0');
                p.Area(107, 93, 6, 9, (x, y) =>
                {
                    double r = Hypot((x - 107.5) / 4.6, (y - 97) / 4);
                    return r < 1 && r > 0.62 ? 'n' : '\0';
                });
                p.Area(96, 90, 12.5, 15, (x, y) =>
                {
                    double low = 103 + Sqrt(Max(0, 1 - Pow((x - 102.2) / 6.2, 2))) * 1.6;
                    return y > low ? '\0' : y > 97 && y < 99.5 ? (x > 105 ? 's' : 'r') : x < 97.5 ? 'n' : x < 101 ? 'o' : x < 105.5 ? 'n' : 'm';
                });
                p.Area(95.5, 88, 13.5, 5, (x, y) =>
                {
                    double r = Hypot((x - 102.2) / 6.3, (y - 90.4) / 1.9);
                    return r > 1 ? '\0' : r > 0.8 ? 'o' : y < 90 ? '1' : '4';
                });
                // the lower panel with niches
                p.Rect(0, 122, 120, 48, '3');
                p.Rect(0, 122, 120, 0.5, '5');
                p.Rect(0, 169, 120, 1, '1');
                foreach (int x in new[] { 2, 41, 80 })
                {
                    p.Rect(x, 125, 38, 43, '2');
                    p.Rect(x, 125, 38, 0.5, '1');
                    p.Rect(x, 125, 0.5, 43, '1');
                    p.Rect(x, 125.5, 38, 2.5, '1');
                    p.Rect(x, 167.5, 38, 0.5, '5');
                    p.Rect(x + 37.5, 125, 0.5, 43, '5');
                }
                foreach (var (x, y) in new (double, double)[] { (1, 123), (39, 123), (78, 123), (117.5, 123), (1, 167), (117.5, 167) })
                {
                    p.Px(x, y, '5');
                }
                // speaker
                p.Rect(9.5, 148, 25, 1, '1');
                p.Area(9, 128, 24, 20, (x, y) =>
                {
                    double a = Max(0, 11 - x, x - 31), b = Max(0, 130 - y, y - 146);
                    if (Hypot(a, b) > 2)
                    {
                        return '\0';
                    }
                    return y < 129 || x < 10 ? 'x' : x > 31.5 || y > 146.5 ? 'u' : 'w';
                });
                p.Rect(11.5, 130.5, 19, 13.5, 'v');
                for (double y = 131; y < 143.5; y += 1.5)
                {
                    for (double x = 12.25; x < 30; x += 1.5)
                    {
                        p.Rect(x, y, 1, 1, 'u');
                    }
                }
                p.Rect(12, 145, 4, 1, 'u');
                p.Rect(28, 145, 2, 1, 'r');
                foreach (var (x, y) in new (double, double)[] { (6.5, 134), (33.5, 134) })
                {
                    p.Rect(x, y, 2, 5, 'x');
                    p.Rect(x + 1.5, y, 0.5, 5, 'u');
                }
                // folder
                p.Rect(50, 149, 24, 1, '1');
                p.Area(49, 127, 25, 22, (x, y) => y > 129 || x < 59 - (129 - y) * -0.5 && x > 50 ? 'k' : '\0');
                p.Rect(52, 128.5, 19, 16, 'n');
                p.Rect(53, 127.5, 19, 16, 'o');
                for (double y = 129; y < 133; y += 1.5)
                {
                    p.Rect(54.5, y, 13, 0.5, 'm');
                }
                p.Area(48.5, 133, 26, 16, (x, y) => x - 48.5 < (y - 149) * -0.06 ? '\0' : y < 133.5 ? 'l' : x < 49.5 + (149 - y) * 0.06 ? 'l' : x > 73 ? 'k' : 'j');
                p.Rect(55, 138, 13, 5.5, 'o');
                p.Rect(56.5, 139.5, 10, 0.5, 'm');
                p.Rect(56.5, 141.5, 7, 0.5, 'm');
                // notebook
                p.Rect(91, 149, 22, 1, '1');
                p.Rect(110, 128, 2.5, 21, 'n');
                for (int y = 129; y < 149; y += 1)
                {
                    p.Rect(110, y, 2.5, 0.5, 'm');
                }
                p.Area(90, 127, 21, 22, (x, y) => y < 127.5 || x < 90.5 ? 's' : x > 110 || y > 148 ? 'q' : 'r');
                p.Rect(96, 131, 11, 7, 'o');
                p.Rect(97.5, 133, 8, 0.5, 'm');
                p.Rect(97.5, 135, 5.5, 0.5, 'm');
                p.Rect(106, 141, 3, 5, 'q');
                for (double y = 128.5; y < 148; y += 2.2)
                {
                    p.Rect(91.5, y, 1, 1, 'u');
                    p.Line(88.8, y + 0.2, 91.8, y + 0.2, 0.5, 'x');
                }
                return p;
            });
        }
    }
}
