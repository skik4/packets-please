using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;
using static PacketsPlease.Scene.Draw;

namespace PacketsPlease.Scene
{
    /// <summary>Everything that is redrawn while it moves: passers-by, the passport and the papers on the desk.</summary>
    static partial class Art
    {
        public static Land LandOf(int who) => Land[Home[who]];

        // ---------- street ----------

        // x, y are the feet in dots; four phases of a step, the standing leg stays in place, phase -1 means standing
        static void Walker(Layer p, int x, int y, Man m, int dir, int phase, Pose pose = Pose.None, int t = 0)
        {
            void Box(int a, int b, int w, int h, char c)
            {
                for (var j = 0; j < h; j++)
                    for (var i = 0; i < w; i++) p.Raw(a + i, b + j, c);
            }

            // out of boredom: t is the frame of the pose, five frames a second
            var odd = t % 2 != 0;
            if (phase >= 0) pose = Pose.None;
            int left = pose == Pose.Stamp && t % 4 == 0 ? 2 : 0, rightLeg = pose == Pose.Stamp && t % 4 == 2 ? 2 : 0;
            var right = dir > 0;
            var still = phase < 0;
            var top = y - (!still && phase % 2 != 0 ? 1 : 0);
            for (var j = 0; j < 3; j++) Box(x + 1 + j, y - 1 + j, 14 - j * 3, 1, '9');

            void Leg(int off, int lift)
            {
                for (var j = 0; j < 6; j++) Box((int)Draw.Round(x + off * dir * j / 5.0) - 1, y - 6 + j - (j > 3 ? lift : 0), 2, 1, '8');
                Box(x + off * dir - (right ? 1 : 2), y - 1 - lift, 3, 1, '8');
            }

            if (still)
            {
                Box(x - 2, y - 6, 5, 1, '8');
                Box(x - 2, y - 5, 2, 5 - left, '8');
                Box(x + 1, y - 5, 2, 5 - rightLeg, '8');
                p.Raw(x + (right ? 3 : -3), y - 1 - (pose == Pose.Tap && odd ? 1 : right ? rightLeg : left), '8');
                p.Raw(x, y - 1 - (right ? left : rightLeg), '8');
            }
            else
            {
                Leg(new[] { 3, 0, -3, 0 }[phase], phase == 3 ? 2 : 0);
                Leg(new[] { -3, 0, 3, 0 }[phase], phase == 1 ? 2 : 0);
            }

            // the legs stay where they are, the body leans, the head turns, bends down or cranes forward
            int lean = pose == Pose.Sway || pose == Pose.Peek ? dir : 0, crane = pose == Pose.Peek ? dir * 2 : lean, nod = pose == Pose.Watch && t > 0 ? 1 : 0;
            var facing = pose == Pose.Look && t > 0 ? !right : right;
            // teenagers are shorter: the body, not the legs
            var rows = m.H.Concat(Body[m.B].Where((r, i) => i < 5 || i >= 5 + m.Short)).ToArray();
            top += m.Short;
            for (var j = rows.Length - 1; j >= 0; j--)
                for (var i = 0; i < 11; i++)
                {
                    var head = j < m.H.Length;
                    var c = rows[j][(head ? facing : right) ? i : 10 - i];
                    if (c != '.') p.Raw(x - 5 + i + (head ? crane : lean), top - 23 + j + (head ? nod : 0), c == 'C' ? m.C : c == 'D' ? 'v' : c);
                }
            if (pose == Pose.Watch && t > 0)
            {
                Box(x + (right ? 0 : -2), top - 13, 3, 2, 'v');
                Box(x + (right ? 3 : -3), top - 14, 1, 2, 's');
                if (t % 4 == 2) p.Raw(x + 2 * dir, top - 14, 'l');
            }
            if (pose == Pose.Salute && t > 0)
            {
                p.Raw(x + 3 * dir, top - 20, 's');
                p.Raw(x + 4 * dir, top - 19, m.C);
                p.Raw(x + 4 * dir, top - 18, m.C);
                p.Raw(x + 3 * dir, top - 17, m.C);
            }

            var fuss = pose == Pose.Bag;
            if (m.Bag == 1)
            {
                // the suitcase is put on the ground
                var low = fuss ? Math.Min(4, t) : 0;
                Box(x + (right ? 3 : -7), top - 8 + low, 5, 4, 'u');
                Box(x + (right ? 4 : -6), top - 9 + low, 3, 1, 'u');
            }
            if (m.Bag == 2)
            {
                var high = fuss && t % 6 == 1 ? 1 : 0;
                Box(x + (right ? -6 : 2), top - 13 - high, 4, 6, 'm');
                Box(x + (right ? -5 : 3), top - 14 - high, 2, 1, 'v');
            }
            if (m.Bag == 3)
            {
                var high = fuss && odd && t < 8 ? 2 : 0;
                for (var j = 0; j < 11; j++) p.Raw(x + 5 * dir, y - 11 + j - high, 'u');
                Box(x + 4 * dir - (right ? 0 : 1), y - 12 - high, 2, 1, 'u');
            }
            if (m.Bag == 5)
            {
                // a skateboard under the arm
                Box(x + (right ? 3 : -6), top - 14, 4, 11, 'T');
                Box(x + (right ? 4 : -5), top - 15, 2, 13, 'T');
                foreach (var j in new[] { -12, -6 }) Box(x + (right ? 3 : -6), top + j, 4, 1, 'O');
            }
            if (m.Bag == 6)
            {
                // a string bag with bottles
                var high = fuss && odd ? 1 : 0;
                p.Raw(x + 5 * dir, top - 10 - high, 'w');
                Box(x + (right ? 4 : -6), top - 8 - high, 1, 5, 'n');
                Box(x + (right ? 6 : -4), top - 8 - high, 1, 5, 'n');
                Box(x + (right ? 3 : -7), top - 6 - high, 5, 3, 'n');
                p.Raw(x + 5 * dir, top - 5 - high, 'w');
            }
            if (m.Bag == 7)
            {
                // a box of seedlings
                Box(x + (right ? 3 : -8), top - 12, 6, 3, 'u');
                foreach (var j in new[] { 0, 2, 4 }) Box(x + (right ? 3 : -8) + j + 1, top - 15 + j % 4 / 2, 1, 3, 'n');
                Box(x + (right ? 3 : -8), top - 15, 2, 1, 'n');
                Box(x + (right ? 7 : -4), top - 16, 2, 1, 'n');
            }
            if (m.Bag == 8)
            {
                // a table tennis bat
                Box(x + (right ? 4 : -7), top - 13, 4, 4, 'h');
                Box(x + (right ? 5 : -6), top - 14, 2, 6, 'h');
                Box(x + (right ? 5 : -6), top - 8, 2, 2, 'Q');
            }
            if (m.Bag == 4)
            {
                Box(x - 4, top - 11, 8, 1, '8');
                p.Raw(x + dir, top - 11, 'i');
                Box(x + (right ? 0 : -2), top - 15, 1, 1, 'i');
                Box(x + (right ? 3 : -4), top - 9, 2, 3, 'l');
            }
        }

        public static Layer Movers(Stage s)
        {
            var p = new Layer(340, 54);
            var folk = new List<(int x, int y, Man man, int dir, int phase, Pose pose, int t)>();
            void Add(double x, double y, Man man, int dir, int phase, Pose pose = Pose.None, int t = 0, int low = 0) => folk.Add(((int)Draw.Round(x * 2), (int)Draw.Round(y * 2) + low, man, dir, phase, pose, t));
            foreach (var q in s.Line)
            {
                if (q.T > 330) continue;
                var (x, y, dir) = QueueAt(q.T);
                Add(x, y, Men[Who(q.I)], dir, q.Go ? Pace(-q.T + 900, Who(q.I)) : -1, q.Pose, q.Since, q.I * 7 % 3);
            }
            foreach (var q in s.Outs)
            {
                var (x, y) = RoadAt(q.D, Goal(q.I));
                Add(x, y, Men[Who(q.I)], 1, Pace(q.D, 0));
            }
            foreach (var q in s.Gone)
            {
                var (x, y) = AwayAt(q);
                Add(x, y, Men[Who(q.I)], -1, Pace(q.D, 0));
            }
            foreach (var g in s.Guards) Add(g.X, g.Y, Guards[g.K], g.Dir, g.Go ? Pace(g.D, 0) : -1, g.Pose, g.Since);
            foreach (var f in folk.OrderBy(f => f.y)) Walker(p, f.x, f.y, f.man, f.dir, f.phase, f.pose, f.t);

            // whoever has entered the booth is hidden by its wall
            for (var y = 52; y < 108; y++)
                for (var x = 246; x < 326; x++) p.Raw(x, y, '.');

            // the barrier: a post by the wall, the arm goes up
            double a = s.Arm * PI / 2, end = 19 + 30 * Cos(a) - 17 * Sin(a), ground = 30 * Cos(a);
            if (ground > 2) p.Area(184, 21, 2, ground, (x, y, i, j) => p.Grid[j][i] == '.' ? '9' : '\0');
            p.Rect(178, 48, 6, 4, '7');
            p.Rect(178, 48, 6, 0.5, '4');
            p.Rect(180, 48.5, 2, 1, '8');
            p.Rect(178, 51.5, 7, 0.5, '9');
            for (var i = 0; i <= 60; i++)
            {
                var y = 19 + (end - 19) * i / 60;
                var stripe = Floor(i / 60.0 * 7.99) % 2 != 0;
                p.Rect(179.5, y, 3, 0.75, stripe ? 'i' : 'h');
                p.Rect(182, y, 0.75, 0.75, stripe ? '4' : 'k');
            }
            p.Rect(177, 14, 8, 8, '7');
            p.Rect(177, 14, 8, 2.5, '4');
            p.Rect(177, 14, 8, 0.5, '5');
            p.Rect(177, 21.5, 8, 0.5, '8');
            p.Rect(180, 18, 2, 2, 'h');
            p.Rect(180, 18, 1, 0.5, 'i');
            return p;
        }

        // ---------- papers ----------

        const string PhotoFrom = "abcdefghijklmnopqrstvwxyz", PhotoTo = "1234511231234234523245143";

        /// <summary>The photo: the same person who stands at the window, half the size.</summary>
        static void Photo(Layer p, int k, double x, double y, char back = '4')
        {
            var source = Person(k);
            const int w = 48, h = 56;
            p.Rect(x - 0.5, y - 0.5, w / 2 + 1, h / 2 + 1, '2');
            p.Rect(x, y, w / 2, h / 2, back);
            for (var j = 0; j < h; j++)
                for (var i = 0; i < w; i++)
                {
                    int sy = (int)Draw.Round(4 + j * 2.42), sx = (int)Draw.Round(42 + i * 2.42);
                    var c = sy < source.Length && sx < source[0].Length ? source[sy][sx] : '.';
                    if (c != '.') p.Raw(Draw.Round(x * 2) + i, Draw.Round(y * 2) + j, PhotoTo[PhotoFrom.IndexOf(c)]);
                }
        }

        // a picture with a shadow; the higher the paper is lifted, the farther its shadow
        static void Drop(Layer p, char[][] art, double x, double y, double up = 0)
        {
            double w = art[0].Length / 2.0, h = art.Length / 2.0;
            p.Area(x + 2 + up, y + 2 + up, w, h, (u, v) =>
            {
                int r = (int)Draw.Round((v - y - 2 - up) * 2), c = (int)Draw.Round((u - x - 2 - up) * 2);
                return r >= 0 && r < art.Length && c >= 0 && c < art[0].Length && art[r][c] != '.' ? 'z' : '\0';
            });
            p.Put(art, x, y);
        }

        static readonly int[][] Shift = { new[] { -3, 3 }, new[] { 2, -2 }, new[] { -1, 5 }, new[] { 3, 2 } };
        static (double x, double y) Place(int kind, int n) => (132 - Paper[kind].W + Shift[n % 4][0] * 0.5, 44 + (n % 4 == 1 ? 0 : Shift[n % 4][1] * 0.5));

        /// <summary>The paper that the visitor brought along with the passport.</summary>
        public static Layer Brought(Stage s)
        {
            var p = new Layer(135, 170);
            if (s.Pass == null) return p;
            int k = Who(s.Pass.I), kind = Brings[k];
            Drop(p, PaperArt(kind, k), Draw.Round(s.Pass.Ex) + (kind % 2 != 0 ? 6 : 4), 167 - Paper[kind].H);
            return p;
        }

        /// <summary>The visitor in dark glasses.</summary>
        public const int Cipher = 2;

        /// <summary>He leaves a red pill in the tray under the window. It lies there until he takes his papers back.</summary>
        public static Layer Pill(Stage s) => s.Pass == null || Who(s.Pass.I) != Cipher ? null : Memo("pill", () =>
        {
            const double x = 81, y = 98.6, half = 1.6, r = 1.3;
            var p = new Layer(120, 116);
            double Far(double u, double v) { var at = Clamp(u * 0.9 - v * 0.42, -half, half); return Hypot(u - at * 0.9, v + at * 0.42); }
            p.Area(x - 5, y - 4, 11, 9, (u, v) =>
            {
                double a = u + 0.25 - x, b = v + 0.25 - y, side = a * 0.42 + b * 0.9;
                if (Far(a, b) > r) return Far(a - 0.7, b - 0.9) <= r ? '1' : '\0';
                return side > 0.6 ? 'r' : side < -0.1 && side > -0.8 && Abs(a) < half ? 'T' : 'R';
            });
            return p;
        });

        /// <summary>Extra papers during a search: each has the number and the name of a strategy.</summary>
        public static Layer Trial(Stage s)
        {
            var p = new Layer(135, 170);
            foreach (var q in s.Pile.Skip(Math.Max(0, s.Pile.Count - 3)))
            {
                var kind = q.N % 8;
                var (x, y) = Place(kind, q.N);
                Drop(p, PaperArt(kind, s.Holder, q.N + 1, q.Name, "ОТКАЗ", q.Total), x + Draw.Round(s.Away), y);
            }
            if (s.Sheet != null)
            {
                var q = s.Sheet;
                var kind = q.N % 8;
                var (x, y) = Place(kind, q.N);
                Drop(p, PaperArt(kind, s.Holder, q.N + 1, q.Name, q.Ink, q.Total), x + Draw.Round(q.X + s.Away), y, q.X != 0 ? 2 : 0);
            }
            return p;
        }

        // ---------- passport ----------

        public static readonly double[] Turn = { 0.3, 0.7, 1.1, 1.42, 1.75, 2.15, 2.6, 3 };

        static char Darker(char c, string from, string to)
        {
            var at = from.IndexOf(c);
            return at < 0 ? '\0' : to[at];
        }

        public static Layer Passport(Stage s)
        {
            var p = new Layer(135, 170);
            var q = s.Pass;
            if (q == null) return p;
            var k = Who(q.I);
            var f = q.Flip;
            double turn = f == null ? 0 : f.Back ? PI - Turn[f.I] : Turn[f.I];
            double half = f != null && f.Cover ? (f.Back ? (f.I + 1) / 8.0 : 1 - (f.I + 1) / 8.0) : q.Spread == Closed ? 1 : 0;
            double left = Sp + Draw.Round(q.X - 30 * half);
            var open = q.Spread != Closed && !(f != null && f.Cover);
            char[][] Page(int id, int side) => PageArt(id, side, k, id == Visa && side == 0 ? q.Ink : "");

            if (q.Spread != Closed || f != null)
            {
                double x = open ? left - Pw - 2 : left, w = open ? Pw * 2 + 4 : Pw + 2;
                p.Rect(x + 2, Py, w, Ph + 4, 'z');
                p.Rect(x, Py - 2, w, Ph + 4, 'b');
                p.Rect(x, Py - 2, w, 0.5, 'd');
                p.Rect(x, Py + Ph + 1.5, w, 0.5, 'a');
                for (var i = 3; i > 0; i--)
                {
                    p.Rect(left, Py + i / 2.0, Pw + i / 3.0, Ph, i % 2 != 0 ? 'r' : 'q');
                    if (open) p.Rect(left - Pw - i / 3.0, Py + i / 2.0, Pw, Ph, i % 2 != 0 ? 'r' : 'q');
                }
                var right = f == null ? q.Spread : f.To != Closed ? f.To : q.Spread;
                p.Put(Page(right, 1), left, Py);
                if (open) p.Put(Page(q.Spread, 0), left - Pw, Py);
                for (var i = 0; i < s.Marks; i++)
                {
                    double mx = i % 2 != 0 ? left + 47 : left - 14, my = Py + 34 + i * 14;
                    p.Line(mx, my, mx + 2, my + 2.5, 1, 'R');
                    p.Line(mx + 2, my + 2.5, mx + 6.5, my - 3, 1, 'R');
                }
            }
            else
            {
                p.Rect(left + 2, Py, Pw + 2, Ph + 5, 'z');
                p.Rect(left + 2, Py, Pw + 1, Ph + 3.5, 'r');
                for (var i = 0; i < 4; i++)
                {
                    p.Rect(left + 2, Py + Ph + 2 + i * 0.5, Pw + 1, 0.5, i % 2 != 0 ? 'q' : 's');
                    p.Rect(left + Pw + 1.5 + i * 0.5, Py + 1, 0.5, Ph + 2, i % 2 != 0 ? 'q' : 's');
                }
                p.Put(CoverArt(k), left, Py - 2);
            }

            // the refusal stays on its page while the cover closes over it
            if (s.Bad.Length > 0 && f != null && f.Back) StampInk(p, s.Bad, left + 30, Py + 18, 'R', -0.05, 'p');
            if (f != null) TurnPage(p, f, turn, left, f.Cover ? CoverArt(k) : Page(q.Spread, 1), f.Cover ? InsideArt(k) : Page(f.To, 0));
            if (s.Bad.Length > 0 && open && f == null) StampInk(p, s.Bad, left + 30, Py + 18, 'R', -0.05, 'p');
            return p;
        }

        // a page or the cover turns around the spine
        static void TurnPage(Layer p, Flip f, double turn, double left, char[][] front, char[][] rear)
        {
            double c = Cos(turn), sn = Sin(turn);
            int width = front[0].Length, height = front.Length;
            double top = (f.Cover ? Py - 2 : Py) * 2, spine = left * 2;
            var span = Math.Max(3, (int)Draw.Round(Abs(c) * width));

            var shade = 3 + 9 * sn;
            p.Area(c > 0 ? left + span / 2.0 : left - span / 2.0 - shade, top / 2 + 1, shade, height / 2.0 - 1, (u, v, i, j) => Darker(p.Grid[j][i], "pqrst5cdb", "rrst1rbba"));

            for (var i = 0; i < span; i++)
            {
                var u = (int)Clamp(Floor((double)i / span * width), 0, width - 1);
                double lift = sn * (u * 0.16 + Sin((double)u / width * PI) * 7), x = c > 0 ? spine + i : spine - 1 - i;
                var dark = c > 0 ? sn > 0.6 && u > width * 0.25 : sn > 0.8;
                for (var v = 0; v < height; v++)
                {
                    var t = c > 0 ? front[v][u] : rear[v][width - 1 - u];
                    if (t == '.') continue;
                    var darker = dark ? Darker(t, "pqcdG", "rrbcg") : '\0';
                    p.Raw(x, Draw.Round(top + v - lift), darker != '\0' ? darker : t);
                }
                p.Raw(x, Draw.Round(top - 1 - lift), f.Cover ? 'd' : 'q');
            }
        }

        /// <summary>The same passport on the counter while it is handed through the window.</summary>
        public static Layer Counter(Stage s)
        {
            var p = new Layer(120, 116);
            var q = s.Pass;
            if (q == null || q.X > -128) return p;
            double left = 56 + Math.Max(0, q.X + 190) * 1.1, y = 89;
            p.Area(left - 8, y + 1, 34, 15, (u, v) =>
            {
                var e = (y + 14 - v) * 0.22;
                return v < y + 13 && u > left - 5 + e && u < left + 18 - e * 0.4 ? 'a' : '\0';
            });
            p.Area(left - 6, y, 22, 12, (u, v) =>
            {
                var e = (y + 11 - v) * 0.22;
                return u < left - 5 + e || u > left + 14 - e * 0.4 || v > y + 11 ? '\0' : v > y + 10.4 ? 's' : 'p';
            });
            p.Area(left, y - 1, 20, 12, (u, v) =>
            {
                var e = (y + 10 - v) * 0.22;
                if (u < left + e || u > left + 17 - e * 0.4 || v > y + 10) return '\0';
                if (v > y + 9) return 'r';
                if (v < y - 0.5) return 'd';
                if (u < left + e + 1.5) return 'b';
                return Hypot((u - left - 9.5) / 3.4, (v - y - 3.6) / 2.4) < 1 ? 'G' : Abs(v - y - 7.4) < 0.4 && Abs(u - left - 9.5) < 4.5 ? 'g' : 'c';
            });
            return p;
        }
    }
}
