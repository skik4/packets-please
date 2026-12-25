using System;
using System.Collections.Generic;
using System.Linq;
using PacketsPlease.Core;
using static PacketsPlease.Scene.Draw;

namespace PacketsPlease.Scene
{
    sealed class Visitor { public int I; public double X, D; }
    sealed class Waiting { public int I; public double T; public bool Go; }
    sealed class Flip { public int To, I; public bool Cover, Back; }
    sealed class Passport { public int I; public double X, Ex, To; public int Spread = Art.Closed; public Flip Flip; public string Ink = ""; }
    sealed class Sheet { public int N, Total = 24; public string Name = "", Ink = ""; public double X; public bool? Fits; }

    /// <summary>
    /// The living scene: a queue in the street, a visitor at the window, documents on the desk and two stamps.
    /// A script decides what to start, a tick moves everything towards its goal. The scene does not guess by a timer:
    /// pages turn while a real check is running, and the papers are put on the desk by a real search.
    /// </summary>
    sealed class Stage
    {
        public const double Drop = 66;
        const double Mid = 60, Left = -52, Right = 172, Far = -190, Gap = 7, Step = 0.5;
        static readonly string[] Thanks = { "Спасибо.", "Вот и славно.", "Бывайте.", "Благодарю вас.", "Спасибо!", "Премного обязан.", "Хорошей смены.", "Всего доброго." };

        /// <summary>What the script should wait for: a number of ticks or an event.</summary>
        struct Wait
        {
            public int Ticks;
            public Func<bool> For;
            public static implicit operator Wait(int ticks) => new Wait { Ticks = ticks };
            public static Wait Until(Func<bool> done) => new Wait { For = done };
        }

        // what is visible on the screen
        public Mode View { get; private set; }
        public Mode Target { get; private set; }
        public List<Waiting> Line;
        public List<Visitor> Outs;
        public Visitor Guest, Exit;
        public Passport Pass;
        public Sheet Sheet;
        public List<Sheet> Pile;
        public int Marks, Holder, Shake;
        public string Bad, Say, Eyes, Refusal = "Закрыто.";
        public bool Mine, Refusing;
        public double Away, Arm, Shutter, Green, Red;

        double awayTo, armTo, shutterTo, greenTo, redTo, greenSpeed, redSpeed;
        int look;
        long seed = 7;
        bool call;
        IEnumerator<Wait> script;
        Wait wait;
        Sheet laid;

        /// <summary>Animations are turned off in Windows: show only the final poses.</summary>
        public bool Calm;
        /// <summary>Nobody has looked at the window for a long time: the shift rests until it is touched.</summary>
        public bool Resting;
        public bool Moving { get; private set; }

        public Stage() => Jump(Mode.Off);

        // ---------- commands from the program ----------

        /// <summary>A ready pose without movement: at start and when the window is opened again.</summary>
        public void Jump(Mode mode)
        {
            bool on = mode == Mode.On, off = mode == Mode.Off, search = mode == Mode.Searching, problem = mode == Mode.Problem;
            var i = Pass?.I ?? (Guest?.I ?? 0);
            View = Target = mode;
            Guest = new Visitor { I = i, X = Mid };
            Exit = null;
            call = false;
            Line = Enumerable.Range(0, 48).Select(j => new Waiting { I = i + 1 + j, T = j * Gap }).ToList();
            Outs = on && !Calm ? new List<Visitor> { new Visitor { I = i - 1, D = 74 }, new Visitor { I = i - 2, D = 8 } } : new List<Visitor>();
            Pass = new Passport { I = i, Spread = off || search ? Art.Closed : mode == Mode.Checking ? 1 : Art.Visa, Ink = on ? "ПРОПУЩЕНО" : problem ? "ОТКАЗ" : "" };
            Holder = Art.Who(i);
            Sheet = null;
            Pile = new List<Sheet>();
            Marks = Shake = 0;
            Bad = Eyes = "";
            Say = problem ? Refusal : "";
            Mine = true;
            Refusing = false;
            Away = awayTo = Green = greenTo = Red = redTo = greenSpeed = redSpeed = 0;
            Shutter = shutterTo = off ? 1 : 0;
            Arm = armTo = on ? 1 : 0;
            look = 60;
            script = null;
            wait = 0;
            if (search && laid != null) Sheet = laid;
            if (!Calm && !off) Play(Work());
            Moving = script != null;
        }

        /// <summary>A new state of the bypass. The scene plays a check or a search to the end by itself and starts the rest at once.</summary>
        public void Set(Mode mode)
        {
            if (mode == Target) return;
            var before = Target;
            Target = mode;
            if (mode == Mode.Searching || mode == Mode.Checking) laid = null;
            if (Calm) { Jump(mode); return; }
            if (mode == Mode.Off) Play(Closing());
            else if (script == null || mode == Mode.Checking || before != Mode.Checking && before != Mode.Searching) Play(Work());
        }

        /// <summary>The search took the next strategy.</summary>
        public void Lay(string name, int number, int total)
        {
            laid = new Sheet { N = number - 1, Total = total, Name = name.ToUpperInvariant(), X = Calm ? 0 : Far };
            if (Calm && Target == Mode.Searching) Sheet = laid;
        }

        /// <summary>A new search has started: the paper from the last one is no longer needed.</summary>
        public void Forget() => laid = null;

        public void Judge(bool fits)
        {
            if (laid == null) return;
            laid.Fits = fits;
            if (Calm && !fits) laid.Ink = "ОТКАЗ";
        }

        void Play(IEnumerable<Wait> next)
        {
            script = next.GetEnumerator();
            wait = 0;
            Shake = Marks = 0;
            Refusing = call = false;
            Moving = true;
        }

        // ---------- tick ----------

        static void Press(ref double at, ref double speed, double to)
        {
            if (at < to)
            {
                speed += 12;
                at = Math.Min(to, at + speed);
            }
            else
            {
                speed = 0;
                at = Math.Max(to, at - 12);
            }
        }

        static void Near(ref double at, double to, double by)
        {
            at += Clamp(to - at, -by, by);
            if (Math.Abs(to - at) < 0.001) at = to;
        }

        static double Slide(double at, double to, double k, double min)
        {
            var d = to - at;
            return Math.Abs(d) <= min ? to : at + Math.Sign(d) * Math.Max(min, Math.Abs(d) * k);
        }

        /// <summary>One tick, 50 ms.</summary>
        public void Tick()
        {
            if (!Moving) return;
            if (wait.For != null ? wait.For() : --wait.Ticks <= 0)
            {
                wait = 0;
                if (script != null)
                {
                    if (script.MoveNext()) wait = script.Current;
                    else script = null;
                }
            }

            Press(ref Green, ref greenSpeed, greenTo);
            Press(ref Red, ref redSpeed, redTo);
            Near(ref Shutter, shutterTo, shutterTo > 0 ? 0.09 : 0.07);
            // the arm does not come down on someone walking under it
            if (armTo > Arm || !Outs.Any(q => { var x = Art.RoadAt(q.D, Art.Goal(q.I)).x; return x > 170 && x < 192; })) Near(ref Arm, armTo, 0.05);
            Away = Slide(Away, awayTo, 0.2, 4);
            if (Sheet != null) Sheet.X = Slide(Sheet.X, 0, 0.22, 3);
            if (Pass != null)
            {
                Pass.X = Slide(Pass.X, Pass.To, 0.2, 3);
                Pass.Ex = Slide(Pass.Ex, Pass.To, 0.16, 3);
            }

            MoveQueue();
            foreach (var q in Outs) q.D += Step;
            Outs.RemoveAll(q => q.D >= Art.RoadLen(Art.Goal(q.I)));
            if (Guest != null)
            {
                var m = Math.Min(Mid - Guest.X, Clamp((Mid - Guest.X) / 6, 1, 3));
                Guest.X += m;
                Guest.D = m > 0 ? Guest.D + m : 0;
            }
            if (Exit != null)
            {
                var m = Min(Right - Exit.X, 3, 0.8 + Exit.D * 0.08, 3);
                Exit.X += m;
                Exit.D += m;
                if (Exit.X == Right)
                {
                    Outs.Add(new Visitor { I = Exit.I });
                    Exit = null;
                }
            }
            if (Pass?.Flip != null && ++Pass.Flip.I >= Art.Turn.Length)
            {
                Pass.Spread = Pass.Flip.To;
                Pass.Flip = null;
            }
            Blink();

            if (script == null && Exit == null && Outs.Count == 0 && Shutter == shutterTo && Arm == armTo && Green == greenTo && Red == redTo && !Line.Any(q => q.Go))
            {
                Eyes = "";
                Moving = false;
            }
        }

        // each one starts moving when the one in front has stepped away
        void MoveQueue()
        {
            for (var j = 0; j < Line.Count; j++)
            {
                var q = Line[j];
                double to = j > 0 ? Line[j - 1].T + Gap : call ? -12 : 0, lag = q.Go || j == 0 ? 0 : 1.2 + q.I * 5 % 3 * 0.4;
                if (q.T - to > lag) q.Go = true;
                if (!q.Go) continue;
                q.T = Math.Max(to, q.T - Step);
                if (q.T <= to + 0.01 && !(j > 0 && Line[j - 1].Go)) q.Go = false;
            }
            if (Line[0].T > -12 || Guest != null || Exit != null && Exit.X <= 118) return;
            var first = Line[0];
            Line.RemoveAt(0);
            var end = Line[Line.Count - 1];
            call = false;
            Guest = new Visitor { I = first.I, X = Left };
            Line.Add(new Waiting { I = end.I + 1, T = end.T + Gap, Go = true });
        }

        void Blink()
        {
            if (--look > 0) return;
            seed = seed * 16807 % 2147483647;
            Eyes = Eyes != "" ? "" : new[] { "shut", "shut", "left", "right", "down" }[seed % 5];
            look = Eyes == "shut" ? 3 : Eyes != "" ? 16 : 30 + (int)(seed % 50);
        }

        // ---------- scripts ----------

        IEnumerable<Wait> Work()
        {
            while (true)
                switch (Target)
                {
                    case Mode.Checking: foreach (var w in Checking()) yield return w; break;
                    case Mode.Searching: foreach (var w in Searching()) yield return w; break;
                    case Mode.On: foreach (var w in View == Mode.On ? NextVisitor() : Accept()) yield return w; break;
                    case Mode.Problem:
                        if (View != Mode.Problem) foreach (var w in Refuse()) yield return w;
                        yield return Wait.Until(() => Target != Mode.Problem);
                        break;
                    default: yield break;
                }
        }

        IEnumerable<Wait> TurnTo(int to)
        {
            var p = Pass;
            if (p.Flip != null) yield return Wait.Until(() => p.Flip == null);
            if (p.Spread == to) yield break;
            Marks = 0;
            p.Flip = new Flip { To = to, Cover = p.Spread == Art.Closed || to == Art.Closed, Back = to == Art.Closed };
            yield return Wait.Until(() => p.Flip == null);
        }

        IEnumerable<Wait> Read(int n, int gap = 5)
        {
            for (var i = 1; i <= n; i++)
            {
                yield return gap;
                Marks = i;
            }
            yield return gap + 3;
        }

        // someone stands at the window, and it is their passport on the desk
        IEnumerable<Wait> MeetVisitor()
        {
            if (Guest == null)
            {
                call = true;
                yield return Wait.Until(() => Guest != null);
            }
            yield return Wait.Until(() => Guest.X > Mid - 14);
            if (Pass != null && Pass.I != Guest.I)
            {
                Pass.To = Far;
                yield return Wait.Until(() => Pass.X == Far && Pass.Ex == Far);
                Pass = null;
            }
            if (Pass == null)
            {
                Pass = new Passport { I = Guest.I, X = Far, Ex = Far, To = Far };
                yield return 8;
            }
            Pass.To = 0;
            Holder = Art.Who(Guest.I);
            yield return Wait.Until(() => Guest.X == Mid && Pass.X == 0 && Pass.Ex == 0 && Pass.Flip == null);
        }

        IEnumerable<Wait> Sweep()
        {
            if (Sheet == null && Pile.Count == 0) yield break;
            awayTo = -200;
            yield return Wait.Until(() => Away == -200);
            Sheet = null;
            Pile.Clear();
            Away = awayTo = 0;
        }

        // the common start of a check and a search: the post opens, the visitor is in place
        IEnumerable<Wait> Open(Mode view)
        {
            View = view;
            Bad = Say = "";
            shutterTo = armTo = redTo = greenTo = 0;
            if (Pass != null) Pass.Ink = "";
            foreach (var w in Sweep()) yield return w;
            foreach (var w in MeetVisitor()) yield return w;
            Pass.Ink = "";
            yield return Wait.Until(() => Shutter == 0);
            Mine = true;
        }

        IEnumerable<Wait> Checking()
        {
            foreach (var w in Open(Mode.Checking)) yield return w;
            Say = "Посмотрим.";
            for (var page = 0; Target == Mode.Checking; page = (page + 1) % 3)
            {
                if (Pass.Spread == page) continue;
                foreach (var w in TurnTo(page)) yield return w;
                foreach (var w in Read(3)) yield return w;
                Say = "";
            }
        }

        IEnumerable<Wait> Searching()
        {
            foreach (var w in Open(Mode.Searching)) yield return w;
            foreach (var w in TurnTo(Art.Closed)) yield return w;
            Say = "Нужна ещё бумага.";
            yield return 12;
            while (true)
            {
                var shown = Sheet;
                yield return Wait.Until(() => laid != null && laid != shown || Target != Mode.Searching);
                if (laid == null || laid == shown) yield break;

                if (Sheet != null) Pile.Add(Sheet);
                if (Pile.Count > 3) Pile.RemoveAt(0);
                var sheet = Sheet = laid;
                yield return Wait.Until(() => sheet.X == 0);
                Say = "";
                yield return 7;
                yield return Wait.Until(() => sheet.Fits != null || laid != sheet || Target != Mode.Searching);
                if (sheet.Fits == true)
                {
                    // the paper stays on the desk until the program decides what to do next
                    Say = "Эта подходит.";
                    yield return Wait.Until(() => laid != sheet || Target != Mode.Searching);
                    if (Target != Mode.Searching) yield break;
                    continue;
                }

                Refusing = true;
                redTo = Drop;
                yield return Wait.Until(() => Red == Drop);
                Shake = 2;
                sheet.Ink = "ОТКАЗ";
                Say = "Не подходит.";
                yield return 1;
                Shake = 0;
                yield return 5;
                redTo = 0;
                yield return Wait.Until(() => Red == 0);
                Refusing = false;
                yield return 4;
            }
        }

        IEnumerable<Wait> Stamp(string ink, Mode view)
        {
            greenTo = Drop;
            yield return Wait.Until(() => Green == Drop);
            Shake = 2;
            Pass.Ink = ink;
            View = view;
            armTo = 1;
            Say = "Проходите.";
            Mine = true;
            yield return 1;
            Shake = 0;
            yield return 5;
            greenTo = 0;
            yield return Wait.Until(() => Green == 0);
        }

        // before the stamp: the shutter is up, the levers are released, only the passport of whoever is at the window is on the desk
        IEnumerable<Wait> Ready()
        {
            shutterTo = redTo = greenTo = 0;
            foreach (var w in Sweep()) yield return w;
            foreach (var w in MeetVisitor()) yield return w;
            yield return Wait.Until(() => Shutter == 0 && Red == 0 && Green == 0);
            Bad = Say = Pass.Ink = "";
            foreach (var w in TurnTo(Art.Visa)) yield return w;
        }

        // the check passed: visa, stamp, barrier up
        IEnumerable<Wait> Accept()
        {
            if (Sheet != null && Sheet.Ink == "")
            {
                Say = "Эта подходит.";
                yield return 14;
            }
            foreach (var w in Ready()) yield return w;
            foreach (var w in Read(2, 4)) yield return w;
            Marks = 0;
            foreach (var w in Stamp("ПРОПУЩЕНО", Mode.On)) yield return w;
        }

        // not everything opened: visa refused, barrier down
        IEnumerable<Wait> Refuse()
        {
            foreach (var w in Ready()) yield return w;
            Refusing = true;
            redTo = Drop;
            yield return Wait.Until(() => Red == Drop);
            Shake = 2;
            Pass.Ink = "ОТКАЗ";
            View = Mode.Problem;
            armTo = 0;
            Say = Refusal;
            Mine = true;
            yield return 1;
            Shake = 0;
            yield return 5;
            redTo = 0;
            yield return Wait.Until(() => Red == 0);
            Refusing = false;
        }

        // the shift: one has passed, call the next
        IEnumerable<Wait> NextVisitor()
        {
            yield return 56;
            Say = "";
            if (Resting) yield return Wait.Until(() => !Resting);
            foreach (var w in TurnTo(Art.Closed)) yield return w;
            Pass.To = Far;
            yield return Wait.Until(() => Pass.X == Far && Pass.Ex == Far);
            yield return 3;
            Pass = null;
            if (Guest != null)
            {
                Say = Thanks[Art.Who(Guest.I)];
                Mine = false;
                yield return 12;
                Exit = new Visitor { I = Guest.I, X = Mid };
                Guest = null;
            }
            call = true;
            yield return 12;
            Say = "Следующий!";
            Mine = true;
            yield return 24;
            Say = "";
            foreach (var w in MeetVisitor()) yield return w;
            yield return 6;
            foreach (var w in TurnTo(Art.Visa)) yield return w;
            foreach (var w in Read(2, 9)) yield return w;
            Marks = 0;
            foreach (var w in Stamp("ПРОПУЩЕНО", Mode.On)) yield return w;
        }

        IEnumerable<Wait> Closing()
        {
            bool busy = View != Mode.On && View != Mode.Problem;
            var p = Pass;
            Say = "";
            greenTo = 0;
            redTo = Drop;
            yield return Wait.Until(() => Red == Drop);
            Shake = 2;
            if (Sheet != null && Sheet.X == 0) Sheet.Ink = "ПРЕРВАНО";
            else if (Sheet == null && p != null && p.X == 0 && p.Spread != Art.Closed && p.Flip == null) Bad = busy ? "ПРЕРВАНО" : "ЗАКРЫТО";
            View = Mode.Off;
            armTo = 0;
            yield return 1;
            Shake = 0;
            yield return 6;
            redTo = 0;
            yield return 12;
            shutterTo = 1;
            yield return 4;
            foreach (var w in Sweep()) yield return w;
            Bad = "";
            if (Pass != null && Pass.To == 0)
            {
                foreach (var w in TurnTo(Art.Closed)) yield return w;
                Pass.Ink = "";
            }
            foreach (var w in MeetVisitor()) yield return w;
        }

        // ---------- what a visitor looks like ----------

        public string Mood => View == Mode.Problem || Sheet != null && Sheet.Ink == "ОТКАЗ" ? "bad" : View == Mode.On && Pass != null && Pass.Ink != "" ? "good" : "flat";
    }
}
