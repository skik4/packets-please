using System;
using System.Linq;
using PacketsPlease.Core;

namespace PacketsPlease.Scene
{
    /// <summary>
    /// Assembles the 680×476 frame of the window from layers. A layer is recomputed only when something it depends on has changed.
    /// </summary>
    sealed class Canvas
    {
        public const int Width = 680, Height = 476;
        const int Bar = 28, BoothTop = 136, DeskLeft = 240;

        public readonly int[] Pixels = new int[Width * Height];

        /// <summary>A layer that remembers the state it was drawn for.</summary>
        sealed class Held
        {
            string key;
            Layer layer;
            public Layer Get(string now, Func<Layer> make)
            {
                if (layer == null || key != now)
                {
                    layer = make();
                    key = now;
                }
                return layer;
            }
        }

        readonly Held movers = new Held(), leaving = new Held(), guest = new Held(), shutter = new Held(), counter = new Held(), brought = new Held(), passport = new Held(), trial = new Held(), clock = new Held();

        /// <summary>What the clock on the counter goes by.</summary>
        public Func<DateTime> Time = () => DateTime.Now;

        /// <param name="desk">Draw the papers and stamps: the settings and domains sheets cover them.</param>
        public void Compose(Stage s, bool youtube, bool discord, bool desk)
        {
            Fill(0, 0, Width, Bar, 0x1B1A18);
            Street(s, youtube, discord);
            Booth(s);

            Blit(Art.Desk(), Palette.Desk, DeskLeft, BoothTop, Width, Height);
            if (!desk) return;
            const int papersRight = DeskLeft + 270;
            var top = BoothTop + s.Shake;
            Blit(brought.Get(s.Pass == null ? "" : s.Pass.I + " " + s.Pass.Ex, () => Art.Brought(s)), Palette.Papers, DeskLeft, top, papersRight, Height);
            var q = s.Pass;
            if (q != null) Blit(passport.Get(q.I + " " + q.X + " " + q.Spread + " " + (q.Flip == null ? "" : q.Flip.I + "/" + q.Flip.To + q.Flip.Cover + q.Flip.Back) + q.Ink + s.Marks + s.Bad, () => Art.Passport(s)), Palette.PassportOf(Art.Who(q.I)), DeskLeft, top, papersRight, Height);
            Blit(trial.Get(s.Pile.Count + " " + (s.Pile.Count > 0 ? s.Pile[s.Pile.Count - 1].N : 0) + (s.Sheet == null ? "" : s.Sheet.N + s.Sheet.Name + s.Sheet.X + s.Sheet.Ink) + s.Away + " " + s.Holder, () => Art.Trial(s)), Palette.Papers, DeskLeft, top, papersRight, Height);

            StampButton(DeskLeft + 4, s.Green, GreenLook(s));
            StampButton(DeskLeft + 134, s.Red, RedLook(s));
        }

        void Street(Stage s, bool youtube, bool discord)
        {
            var lamp = s.View == Mode.On ? 'k' : s.View == Mode.Problem ? 'm' : s.View == Mode.Off ? '\0' : 'l';
            Blit(Art.Street(youtube, discord, lamp), Palette.Street, 0, Bar, Width, BoothTop);
            Blit(movers.Get(s.Arm + "|" + string.Join(",", s.Line.Select(e => Draw.Round(e.T * 2) + (e.Go ? "g" : "s") + e.I % 48 + (e.Pose == Pose.None ? "" : "p" + (int)e.Pose + "." + e.Since))) + "|" + string.Join(",", s.Outs.Select(e => e.I + ":" + Draw.Round(e.D * 2))) + "|" + string.Join(",", s.Gone.Select(e => e.I + ":" + Draw.Round(e.D * 2)))
                + "|" + string.Join(",", s.Guards.Select(e => e.K + ":" + Draw.Round(e.X * 2) + ":" + Draw.Round(e.Y * 2) + ":" + e.Dir + e.Go + (int)e.Pose + "." + e.Since)), () => Art.Movers(s)), Palette.Movers, 0, Bar, Width, BoothTop);
            if (s.View == Mode.Off) Shade(0, Bar, Width, 108, 0x0D1014, 107);
            Fill(0, BoothTop - 2, Width, 2, 0x0A0908);
        }

        void Booth(Stage s)
        {
            const int right = DeskLeft;
            Blit(Art.Corridor(), Palette.Corridor, 0, BoothTop, right, Height);
            if (s.Exit != null) Person(leaving, s.Exit, s.Exit.Back ? "bad" : "good", s.Exit.Back ? "left" : "right");
            if (s.Guest != null) Person(guest, s.Guest, s.Mood, s.Marks > 0 ? "down" : s.Eyes, s.Marks > 0 ? 0 : s.Turn, s.Inhale);
            if (s.Shutter > 0) Blit(shutter.Get(s.Shutter.ToString("R"), () => Art.Shutter(s.Shutter)), Palette.Shutter, 0, BoothTop, right, Height);
            Blit(Art.Booth(), Palette.Booth, 0, BoothTop, right, Height);
            var now = Time();
            Blit(clock.Get(now.ToString("MMddHHmm") + now.DayOfWeek, () => Art.Clock(now)), Palette.Booth, 0, BoothTop, right, Height);
            Blit(Art.OnCounter(), Palette.Booth, 0, BoothTop, right, Height);
            var pill = Art.Pill(s);
            if (pill != null) Blit(pill, Palette.Booth, 0, BoothTop, right, Height);
            if (s.Pass != null && s.Pass.X < -128) Blit(counter.Get(s.Pass.I + " " + s.Pass.X, () => Art.Counter(s)), Palette.PassportOf(Art.Who(s.Pass.I)), 0, BoothTop, right, Height);
        }

        void Person(Held held, Visitor v, string mood, string eyes, int turn = 0, bool inhale = false)
        {
            var who = Art.Who(v.I);
            // shoulders sway a little while walking
            double x = Draw.Round(v.X * 2) / 2, bob = v.D > 0 && Math.Floor(v.D / 8) % 2 != 0 ? 0.5 : 0;
            Blit(held.Get(who + " " + x + " " + bob + mood + eyes + turn + inhale, () =>
            {
                var layer = new Layer(120, 78);
                layer.Put(Art.Alive(Art.Person(who, mood, eyes), who, turn, inhale), x - Art.Hx, bob);
                return layer;
            }), Palette.Person(who), 0, BoothTop, DeskLeft, Height);
        }

        // ---------- stamp buttons ----------

        public struct Look { public int Body, High, Low, Text; }
        static readonly Look GreenOn = new Look { Body = 0x4F6B3C, High = 0x7C9160, Low = 0x364A28, Text = 0xF4EFD8 };
        static readonly Look RedOn = new Look { Body = 0x823227, High = 0xB0594A, Low = 0x5A1F18, Text = 0xF7EBDA };
        static readonly Look Idle = new Look { Body = 0x3F3C35, High = 0x565248, Low = 0x2C2A25, Text = 0xA39E88 };
        public static Look GreenLook(Stage s) => s.View == Mode.Searching && s.Green == 0 ? Idle : GreenOn;
        public static Look RedLook(Stage s) => s.View == Mode.Off && s.Red == 0 ? Idle : RedOn;

        void StampButton(int left, double press, Look look)
        {
            if (press > 6) Shade(left + 6, BoothTop + 78, 116, 66, 0x080706, 89);
            var top = BoothTop + 2 + (int)press;
            void P(string path, int color) => Shapes.Fill(Pixels, Width, Height, path, left, top, color);
            P("M46 1h36v1h3v2h1v8h-1v2h-3v1h-36v-1h-3v-2h-1v-8h1v-2h3z", 0x1A120B);
            P("M46 2h36v2h2v7h-2v2h-36v-2h-2v-7h2z", 0x7A5430);
            P("M48 3h26v2h-26zM46 5h3v3h-3z", 0xB98A55);
            P("M46 10h36v3h-36zM79 4h3v6h-3z", 0x4C321B);
            P("M54 15h20v6h-20z", 0x1A1A17);
            P("M55 15h18v5h-18z", 0x6E6F65);
            P("M57 15h5v5h-5z", 0xB3B4A8);
            P("M69 15h4v5h-4z", 0x42433C);
            P("M3 20h122v1h2v41h-2v1h-122v-1h-2v-41h2z", 0x121110);
            P("M4 21h120v1h1v39h-1v1h-120v-1h-1v-39h1z", look.Body);
            P("M4 21h120v1h-120zM3 22h1v38h-1z", look.High);
            P("M4 57h120v5h-120zM122 22h3v38h-3z", look.Low);
            P("M7 25h2v2h-2zM118 25h2v2h-2zM7 52h2v2h-2zM118 52h2v2h-2z", look.Low);
            P("M7 25h1v1h-1zM118 25h1v1h-1zM7 52h1v1h-1zM118 52h1v1h-1z", look.High);
            P("M8 63h112v5h-112z", 0x0B0A09);
            P("M8 64h112v1h-112z", look.Low);
        }

        // ---------- dots ----------

        void Blit(Layer layer, int[] colors, int left, int top, int right, int bottom)
        {
            int w = Math.Min(layer.Width, right - left), h = Math.Min(layer.Height, bottom - top);
            for (var y = 0; y < h; y++)
            {
                var row = layer.Grid[y];
                var at = (top + y) * Width + left;
                for (var x = 0; x < w; x++)
                {
                    var c = row[x];
                    if (c != '.') Pixels[at + x] = colors[c];
                }
            }
        }

        void Fill(int x, int y, int w, int h, int color)
        {
            color |= unchecked((int)0xFF000000);
            for (var j = y; j < y + h; j++)
                for (var i = x; i < x + w; i++) Pixels[j * Width + i] = color;
        }

        // a translucent fill, strength from 0 to 255
        void Shade(int x, int y, int w, int h, int color, int alpha)
        {
            int r = (color >> 16 & 255) * alpha, g = (color >> 8 & 255) * alpha, b = (color & 255) * alpha, keep = 255 - alpha;
            for (var j = y; j < y + h; j++)
                for (var i = x; i < x + w; i++)
                {
                    var p = Pixels[j * Width + i];
                    Pixels[j * Width + i] = unchecked((int)0xFF000000) | ((p >> 16 & 255) * keep + r + 127) / 255 << 16 | ((p >> 8 & 255) * keep + g + 127) / 255 << 8 | ((p & 255) * keep + b + 127) / 255;
                }
        }
    }

    /// <summary>Shapes made of whole dots, written as an SVG path: only M, h, v and z.</summary>
    static class Shapes
    {
        public static void Fill(int[] pixels, int width, int height, string path, int left, int top, int color)
        {
            color |= unchecked((int)0xFF000000);
            foreach (var run in Draw.Memo("shape " + path, () => Runs(path)))
            {
                var y = top + run[0];
                if (y < 0 || y >= height) continue;
                for (var x = Math.Max(0, left + run[1]); x < Math.Min(width, left + run[2]); x++) pixels[y * width + x] = color;
            }
        }

        // rows of the shape: y, start and end
        static int[][] Runs(string path)
        {
            var edges = new System.Collections.Generic.List<int[]>();
            int x = 0, y = 0, sx = 0, sy = 0;
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(path, @"([Mhvz])([-\d ]*)"))
            {
                var n = m.Groups[2].Value.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
                switch (m.Groups[1].Value)
                {
                    case "M": x = sx = n[0]; y = sy = n[1]; break;
                    case "h": x += n[0]; break;
                    default:
                        var to = n.Length > 0 ? y + n[0] : sy;
                        edges.Add(new[] { x, Math.Min(y, to), Math.Max(y, to) });
                        y = to;
                        if (n.Length == 0) x = sx;
                        break;
                }
            }
            var runs = new System.Collections.Generic.List<int[]>();
            for (var row = edges.Min(e => e[1]); row < edges.Max(e => e[2]); row++)
            {
                var cross = edges.Where(e => e[1] <= row && row < e[2]).Select(e => e[0]).OrderBy(v => v).ToArray();
                for (var i = 0; i + 1 < cross.Length; i += 2) runs.Add(new[] { row, cross[i], cross[i + 1] });
            }
            return runs.ToArray();
        }
    }
}
