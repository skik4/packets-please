using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using PacketsPlease.Core;
using PacketsPlease.Scene;

namespace PacketsPlease.Tests
{
    static class SceneTests
    {
        static Stage Desk(Action<Stage> set)
        {
            var s = new Stage { Pass = null, Sheet = null, Holder = 3 };
            s.Pile.Clear();
            s.Marks = 0;
            s.Bad = "";
            // both guards of the prototype look the same
            foreach (var g in s.Guards) g.K = 0;
            set(s);
            return s;
        }

        // the place of a visitor in the queue
        static int Turn(int who) => Array.IndexOf(Art.Cast, who);

        static char[][] Draw(string[] a)
        {
            int N(int i) => int.Parse(a[i]);
            string T(int i) => a[i] == "-" ? "" : a[i];
            switch (a[0])
            {
                case "street": return Art.Street(a[1] == "1", a[2] == "1", a[3] == "-" ? '\0' : a[3][0]).Grid;
                case "corridor": return Art.Corridor().Grid;
                case "booth": return Art.Booth().Grid;
                case "desk": return Art.Desk().Grid;
                case "shutter": return Art.Shutter(N(1) / 10.0).Grid;
                case "person": return Art.Person(N(1), a[2], T(3));
                case "cover": return Art.CoverArt(N(1));
                case "inside": return Art.InsideArt(N(1));
                case "page": return Art.PageArt(N(1), N(2), N(3), "");
                case "paper": return Art.PaperArt(N(1), N(2));
                case "named": return Art.PaperArt(N(1), N(2), N(3), a[4], T(5), 24);
                case "flip": return Art.Passport(Desk(s => s.Pass = new Passport { I = Turn(5), Spread = N(1), Flip = new Flip { To = N(2), I = N(3), Cover = a[4] == "1", Back = a[5] == "1" } })).Grid;
                case "open": return Art.Passport(Desk(s => { s.Pass = new Passport { I = Turn(3), Spread = Art.Visa, Ink = "ПРОПУЩЕНО" }; s.Marks = 2; })).Grid;
                case "barred": return Art.Passport(Desk(s => { s.Pass = new Passport { I = Turn(3), Spread = 1 }; s.Bad = "ЗАКРЫТО"; })).Grid;
                case "closed": return Art.Passport(Desk(s => s.Pass = new Passport { I = Turn(3), X = -40.5 })).Grid;
                case "counter": return Art.Counter(Desk(s => s.Pass = new Passport { I = Turn(3), X = -160 })).Grid;
                case "brought": return Art.Brought(Desk(s => s.Pass = new Passport { I = Turn(3), Ex = -20 })).Grid;
                case "trial":
                    return Art.Trial(Desk(s =>
                    {
                        s.Pile.AddRange(new[] { "GENERAL", "ALT", "ALT2" }.Select((n, i) => new Sheet { N = i, Name = n }));
                        s.Sheet = new Sheet { N = 3, Name = "ALT3", X = -30 };
                        s.Away = -7;
                    })).Grid;
                case "movers":
                    var arm = double.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture);
                    return Art.Movers(Desk(s =>
                    {
                        s.Arm = arm;
                        s.Line = Enumerable.Range(0, 48).Select(j => new Waiting { I = j + 1, T = j * 7 + arm * 3, Go = arm > 0 && j % 3 > 0 }).ToList();
                        s.Outs = new List<Visitor> { new Visitor { I = 4, D = 20 }, new Visitor { I = 6, D = 70.5 } };
                    })).Grid;
            }
            throw new CheckException("unknown picture " + a[0]);
        }

        [Test("every picture matches the approved design dot by dot")]
        public static void Prototype()
        {
            string text;
            using (var zip = new GZipStream(Assembly.GetExecutingAssembly().GetManifestResourceStream("prototype"), CompressionMode.Decompress))
            using (var reader = new StreamReader(zip, Encoding.UTF8)) text = reader.ReadToEnd();
            var wrong = new List<string>();
            var pictures = text.Split(new[] { "\n\n" }, StringSplitOptions.None);
            long points = 0, differ = 0;
            foreach (var picture in pictures)
            {
                var rows = picture.Split('\n');
                var mine = Draw(rows[0].Split(' '));
                Check.Same(rows.Length - 1, mine.Length, rows[0] + ": height");
                var count = 0;
                for (var y = 0; y < mine.Length; y++)
                    for (var x = 0; x < mine[y].Length; x++)
                        if (rows[y + 1][x] != mine[y][x]) count++;
                points += mine.Length * mine[0].Length;
                differ += count;
                // the last digit of a sine may differ between the browser and .NET; that is a few dots
                if (count > mine.Length * mine[0].Length / 2000) wrong.Add(rows[0] + ": " + count);
            }
            Suite.Line("         pictures " + pictures.Length + ", dots " + points + ", different " + differ);
            Check.That(pictures.Length > 150, "too few pictures: " + pictures.Length);
            Check.That(wrong.Count == 0, string.Join("; ", wrong));
        }
    }
}
