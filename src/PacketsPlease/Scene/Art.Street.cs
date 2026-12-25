using System;
using static System.Math;
using static PacketsPlease.Scene.Draw;

namespace PacketsPlease.Scene
{
    /// <summary>The street from above and the paths people walk along.</summary>
    static partial class Art
    {
        public static Layer Street(bool yt, bool dc, char lamp)
        {
            return Memo(string.Join(",", "street", yt, dc, lamp), () =>
            {
                Layer p = new Layer(340, 54);
                Func<double> rnd = Noise(11);
                p.Rect(0, 0, 340, 54, '1');
                p.Rect(172, 14, 168, 40, 'A');
                for (int y = 24; y < 54; y += 10)
                {
                    p.Rect(0, y, 340, 0.5, '3');
                }
                for (int k = -2; k < 24; k++)
                {
                    for (int r = 0; r < 5; r++)
                    {
                        p.Line(k * 17 + r % 2 * 8 + 3, 14 + r * 10, k * 17 + r % 2 * 8, 24 + r * 10, 0.5, '3');
                    }
                }
                for (int i = 0; i < 26; i++)
                {
                    double x = rnd() * 335, y = 18 + rnd() * 34;
                    double n = 4 + rnd() * 12;
                    for (int k = 0; k < n; k++)
                    {
                        p.Px(x, y, '9');
                        x += 0.5;
                        y += rnd() < 0.45 ? (rnd() < 0.7 ? 0.5 : -0.5) : 0;
                    }
                }
                for (int i = 0; i < 90; i++)
                {
                    double x = rnd() * 340, y = 18 + rnd() * 36;
                    p.Px(x, y, '2');
                    if (rnd() < 0.4)
                    {
                        p.Px(x + 0.5, y, '9');
                    }
                }
                // wall
                p.Rect(0, 0, 232, 5, '4');
                p.Rect(0, 0, 232, 0.5, '5');
                p.Rect(0, 4.5, 232, 0.5, '5');
                p.Rect(0, 5, 232, 10, '7');
                p.Rect(0, 5, 232, 1.5, '6');
                p.Rect(0, 13, 232, 2, '6');
                for (int x = 1; x < 232; x += 6)
                {
                    p.Line(x, 1.5, x + 3, 3.5, 0.5, '8');
                    p.Line(x + 3, 1.5, x, 3.5, 0.5, '8');
                    p.Rect(x + 3, 2.5, 3, 0.5, '8');
                }
                for (int x = 0; x < 232; x += 26)
                {
                    p.Rect(x, 5, 4, 10, 'B');
                    p.Rect(x, 5, 0.5, 10, '4');
                    p.Rect(x + 4, 5, 1, 10, '8');
                    p.Rect(x, 0, 4.5, 5, '2');
                    p.Rect(x, 0, 4.5, 0.5, '5');
                }
                foreach (var (x, c) in new (double, char)[] { (33, 'h'), (60, 'i'), (87, 'i'), (139, 'h'), (191, 'i') })
                {
                    p.Rect(x + 0.5, 7, 7, 6.5, '8');
                    p.Rect(x, 6.5, 7, 6.5, 'i');
                    if (c == 'h')
                    {
                        p.Rect(x + 1, 7.5, 5, 2.5, 'h');
                        p.Rect(x + 2, 8, 1.5, 1.5, 'i');
                    }
                    else
                    {
                        p.Rect(x + 1, 7.5, 5, 1, '6');
                    }
                    p.Rect(x + 1, 10.5, 5, 0.5, '6');
                    p.Rect(x + 1, 11.5, 3.5, 0.5, '6');
                }
                p.Ramp(0, 15, 236, 4, "91", (x, y) => y < 17.5 ? 0 : 0.6, 0);
                // buildings across the border: the sign and the windows are lit if the site opens
                {
                    var n = 0;
                    foreach (var (x, w, sign) in House)
                    {
                        bool on = (new[] { yt, dc })[n];
                        double c = x + w / 2;
                        p.Rect(x, 0, w, 20.5, 'e');
                        for (int y = 9; y < 20; y += 2)
                        {
                            for (double i = x + (y % 4 == 1 ? 0 : 2.5); i < x + w; i += 5)
                            {
                                p.Rect(i, y, 0.5, 2, 'g');
                            }
                        }
                        for (int y = 9; y < 20; y += 2)
                        {
                            p.Rect(x, y, w, 0.5, 'C');
                        }
                        p.Rect(x, 0, w, 1.5, 'f');
                        p.Rect(x, 1.5, w, 0.5, '8');
                        p.Rect(x + w - 2.5, 0, 2.5, 20.5, 'g');
                        p.Rect(x + 3, 2, w - 8.5, 5.5, '8');
                        p.Rect(x + 3.5, 2.5, w - 9.5, 4.5, on ? 'g' : '8');
                        p.Word(sign, c - sign.Length * 1.5 - 0.75, 3, on ? 'd' : 'f', 0.5);
                        if (on)
                        {
                            p.Rect(x + 4, 7.5, w - 10.5, 0.5, 'D');
                        }
                        p.Rect(x + 5, 0.5, 0.5, 1.5, '8');
                        p.Rect(x + w - 8, 0.5, 0.5, 1.5, '8');
                        {
                            var k = 0;
                            foreach (var (a, b) in new (double, double)[] { (x + 4, 12), (c + 7, w / 2 - 12) })
                            {
                                p.Rect(a - 0.5, 9.5, b + 1, 8, 'g');
                                p.Rect(a, 10, b, 7, on ? 'd' : '8');
                                if (on)
                                {
                                    p.Rect(a, 10, b, 0.5, 'i');
                                    p.Rect(a, 14.5, b, 2.5, 'D');
                                    if (k != 0)
                                    {
                                        p.Rect(a + 1.5, 13, 1.5, 4, 'c');
                                        p.Rect(a + 1.2, 11.5, 2, 1.5, 'c');
                                        p.Rect(a + b - 4, 14, 3, 3, 'b');
                                    }
                                    else
                                    {
                                        p.Rect(a + 2, 12.5, 4, 0.5, 'c');
                                        for (int i = 0; i < 4; i++)
                                        {
                                            p.Rect(a + 2 + i, 11 + i % 2 * 0.5, 0.6, 1.5 - i % 2 * 0.5, i % 2 != 0 ? 'h' : 'c');
                                        }
                                        p.Rect(a + 8, 13.5, 2.5, 3.5, 'b');
                                    }
                                }
                                else
                                {
                                    p.Rect(a + 1, 10.5, 2, 0.5, 'f');
                                    p.Rect(a + 1, 11, 0.5, 2, 'f');
                                }
                                p.Rect(a + b / 2, 10, 0.5, 7, 'g');
                                p.Rect(a - 1, 17.5, b + 2, 0.5, 'f');
                                k++;
                            }
                        }
                        p.Rect(c - 5, 7.5, 10, 13, 'g');
                        p.Rect(c - 4.5, 8, 9, 0.5, 'f');
                        p.Rect(c - 4, 8.5, 8, 12, on ? 'd' : '8');
                        if (on)
                        {
                            p.Rect(c - 4, 8.5, 8, 0.5, 'i');
                            p.Rect(c - 4, 17.5, 8, 3, 'D');
                            p.Rect(c - 4, 8.5, 1.5, 12, 'c');
                        }
                        else
                        {
                            p.Rect(c - 0.25, 8.5, 0.5, 12, 'f');
                            p.Rect(c - 2.5, 14, 1, 0.5, '4');
                            p.Rect(c + 1.5, 14, 1, 0.5, '4');
                            p.Rect(c - 3, 10, 2, 3, 'g');
                            p.Rect(c + 1, 10, 2, 3, 'g');
                        }
                        if (on)
                        {
                            p.Area(c - 12, 20.5, 24, 6, (u, v) => Abs(u - c) < 4.5 + (v - 20) * 0.9 ? 'D' : '\0');
                        }
                        p.Rect(x, 20.5, w, 0.5, '8');
                        p.Rect(x, 21, w, 1, '9');
                        p.Rect(c - 5.5, 20.5, 11, 1, '4');
                        n++;
                    }
                }
                // road markings by the barrier
                p.Area(164, 18, 14, 33, (u, v) => (u + v) % 7 < 3.5 ? '9' : '\0');
                p.Area(186, 18, 14, 33, (u, v) => (u + v) % 7 < 3.5 ? '9' : '\0');
                for (int x = 206; x < 340; x += 12)
                {
                    p.Rect(x, 30, 7, 0.75, '4');
                }
                p.Rect(200, 52, 140, 0.5, '2');
                for (int y = 17; y < 54; y += 2)
                {
                    p.Rect(8, y, 0.5, 1, '9');
                }
                for (int x = 20; x < 100; x += 2)
                {
                    p.Rect(x, 36.5, 1, 0.5, '9');
                    p.Rect(x + 14, 24.5, 1, 0.5, '9');
                }
                // cones, a bin
                foreach (var (x, y) in new (double, double)[] { (206, 24), (208, 53) })
                {
                    p.Rect(x - 2, y, 5, 1, '8');
                    for (int j = 0; j < 6; j++)
                    {
                        double w = 0.6 + j * 0.42;
                        p.Rect(x + 0.5 - w / 2, y - 6 + j, w, 1, j == 2 || j == 3 ? 'i' : 'h');
                    }
                }
                // truck
                {
                    Layer q = new Layer(48, 20);
                    q.Rect(2, 0, 24, 8, 'o');
                    q.Rect(2, 0, 24, 0.5, '5');
                    for (int x = 5; x < 26; x += 4)
                    {
                        q.Rect(x, 0.5, 0.5, 7.5, 'n');
                    }
                    q.Rect(2, 8, 24, 5.5, 'n');
                    q.Rect(2, 8, 24, 0.5, 'p');
                    q.Rect(4, 9.5, 20, 2.5, 'p');
                    q.Rect(26.5, 2, 9.5, 5, 'o');
                    q.Rect(26.5, 2, 9.5, 0.5, '5');
                    q.Rect(26.5, 7, 13, 6.5, 'n');
                    q.Rect(26.5, 7, 13, 0.5, 'o');
                    q.Rect(28, 3, 6.5, 3.5, '8');
                    q.Rect(28.5, 3.5, 5.5, 2.5, 'j');
                    q.Rect(28.5, 3.5, 2, 0.5, 'E');
                    q.Rect(39, 9, 1, 2, 'd');
                    q.Rect(31, 8, 0.5, 5, 'p');
                    foreach (int x in new[] { 4, 18, 33 })
                    {
                        q.Area(x, 10.5, 6, 6, (u, v) =>
                        {
                            double r = Hypot(u - x - 2.75, v - 13.25);
                            return r < 2.9 ? (r < 1.2 ? '4' : '8') : '\0';
                        });
                    }
                    p.Put(q.Grid, 295, 40);
                }
                // puddles
                foreach (var (x, y, a, b) in new (double, double, double, double)[] { (222, 47, 11, 2.6), (70, 28, 7, 1.8), (250, 44, 8, 2) })
                {
                    p.Area(x - a, y - b, a * 2, b * 2, (u, v) =>
                    {
                        double d = Pow((u - x) / a, 2) + Pow((v - y) / b, 2) + Sin(u * 0.9) * 0.12;
                        return d > 1 ? '\0' : d > 0.72 ? '3' : v < y - b * 0.2 && u < x ? 'E' : 'j';
                    });
                }
                // the booth: roof, wall, shadow
                p.Area(163, 31, 12, 23, (u, v) => u - 163 < 9 && v > 31 + (u - 163) * 0.5 ? '9' : '\0');
                p.Rect(123, 26, 40, 19, 'a');
                for (int x = 128; x < 163; x += 5)
                {
                    p.Rect(x, 26.5, 0.5, 18, 'c');
                    p.Rect(x + 0.5, 26.5, 0.5, 18, 'b');
                }
                p.Rect(123, 26, 40, 0.5, '5');
                p.Rect(123, 26, 0.5, 19, 'b');
                p.Rect(162.5, 26, 0.5, 19, 'c');
                p.Rect(123, 44, 40, 1, 'b');
                p.Rect(123, 45, 40, 9, 'c');
                p.Rect(123, 45, 40, 1.5, '8');
                p.Rect(128.5, 46.5, 16, 7.5, '8');
                p.Rect(129, 47, 15, 7, lamp != '\0' ? 'd' : 'g');
                p.Rect(136, 47, 0.5, 7, '8');
                if (lamp != '\0')
                {
                    p.Rect(139, 49, 2, 2, 'c');
                    p.Rect(138, 51, 4, 3, 'c');
                }
                p.Rect(149, 47, 8, 7, '8');
                p.Rect(149.5, 47.5, 7, 6.5, 'a');
                p.Rect(155, 50.5, 0.5, 1, 'd');
                p.Rect(150, 30, 7, 6, '7');
                p.Rect(150, 30, 7, 0.5, '4');
                p.Rect(150, 36, 7, 1.5, '8');
                for (double y = 31.5; y < 35.5; y += 1)
                {
                    p.Rect(151, y, 5, 0.5, '8');
                }
                p.Line(141, 39, 141, 31, 0.5, '8');
                p.Px(141, 31, 'h');
                if (lamp != '\0')
                {
                    p.Area(118, 22, 34, 26, (u, v, i, j) =>
                    {
                        double d = Hypot(u - 134.5, (v - 34) * 1.15);
                        return v < 45 && u > 123 && u < 162 && d < 5.5 && Bayer[j & 3][i & 3] < 12 - d * 1.9 ? lamp : '\0';
                    });
                }
                p.Rect(132, 36, 5, 1.5, '8');
                p.Rect(132, 32, 5, 4, lamp != '\0' ? lamp : '7');
                p.Rect(132.5, 32.5, 1, 2.5, 'i');
                p.Rect(132, 31.5, 5, 0.5, '8');
                return p;
            });
        }

        /// <summary>x, y are the feet in pixels; four phases of a step, the standing leg stays in place</summary>
        public static int Who(int i) => Cast[(i % 16 + 16) % 16];

        public static int Goal(int i) => (new[] { 0, 1, 0, 1, 1, 0, 1, 0 })[Who(i)];

        /// <summary>a winding queue: t is the distance to the booth door</summary>
        public static (double x, double y, int dir) QueueAt(double t) => t <= 102 ? (116 - t, 46, 1)
            : t <= 114 ? (14, 148 - t, 1)
            : t <= 204 ? (t - 100, 34, -1)
            : t <= 216 ? (104, 238 - t, -1)
            : (320 - t, 22, 1);

        /// <summary>the path from the booth under the barrier to the door of the right building</summary>
        public static (double x, double y) RoadAt(double d, int h)
        {
            int a = 36;
            double x = House[h].x + House[h].w / 2, n = Hypot(x - 196, 25);
            return d < a ? (160 + d, 46) : (196 + (x - 196) * Min(1, (d - a) / n), 46 - 25 * Min(1, (d - a) / n));
        }

        /// <summary>the way home: between the rows or in front of the queue, out of the picture on the left</summary>
        public static (double x, double y) AwayAt(Leaver q)
        {
            double lane = q.Y > 40 ? 52.5 : 28, t = Min(1, q.D / 8.5);
            return (q.X - 6 * t - Max(0, q.D - 8.5), q.Y + (lane - q.Y) * t);
        }

        public static double RoadLen(int h) => 36 + Hypot(House[h].x + House[h].w / 2 - 196, 25);

        public static int Pace(double d, int k) => (int)Floor((d * 2 + k * 5) / 3) & 3;
    }
}
