using System;
using System.Collections.Generic;
using System.Linq;
using static PacketsPlease.Scene.Draw;

namespace PacketsPlease.Scene
{
    /// <summary>What someone who has nothing to do is doing.</summary>
    enum Pose { None, Look, Tap, Watch, Sway, Stamp, Peek, Bag, Salute }

    class Idler { public Pose Pose; public int Since; }
    sealed class Waiting : Idler { public int I; public double T; public bool Go, Tired; }
    /// <summary>Someone walking away from the booth: from their place in the queue or with a refusal.</summary>
    sealed class Leaver { public int I; public double X, Y, D; }
    sealed class Guard : Idler
    {
        public int K, Dir = -1;
        public double X, Y, D;
        public readonly Queue<(double x, double y)> Way = new Queue<(double x, double y)>();
        public bool Go => Way.Count > 0;
        public void Walk(params (double x, double y)[] way) { foreach (var p in way) Way.Enqueue(p); }
    }

    /// <summary>The street lives its own life: people in the queue are bored, some give up and leave, the guards relieve each other.</summary>
    sealed partial class Stage
    {
        /// <summary>Boredom is drawn five times a second, not twenty: this is enough for it and cheap.</summary>
        const int Pulse = 4;
        static readonly int[] Lasts = { 0, 8, 10, 9, 13, 12, 9, 18, 6 };
        static readonly Pose[] Bored = { Pose.Look, Pose.Look, Pose.Tap, Pose.Watch, Pose.Sway, Pose.Sway, Pose.Stamp, Pose.Peek, Pose.Bag, Pose.Bag }, OnDuty = { Pose.Look, Pose.Look, Pose.Sway, Pose.Stamp };
        static readonly (double x, double y)[] Posts = { (169, 30), (215, 30) };

        public List<Leaver> Gone = new List<Leaver>();
        public List<Guard> Guards = new List<Guard>();
        int pulse, tired, relief, post, faces;
        IEnumerator<Wait> change;
        Wait changeWait;

        int Next(int below)
        {
            seed = seed * 16807 % 2147483647;
            return (int)(seed % below);
        }

        bool StreetIsQuiet => change == null && Gone.Count == 0 && !Line.Any(q => q.Go || q.Pose != Pose.None) && !Guards.Any(g => g.Go || g.Pose != Pose.None);

        void OpenStreet()
        {
            Gone.Clear();
            Guards = Posts.Select((p, i) => new Guard { K = i, X = p.x, Y = p.y }).ToList();
            faces = Posts.Length - 1;
            change = null;
            changeWait = 0;
            tired = 60;
            relief = 200;
        }

        void Street()
        {
            foreach (var q in Gone) q.D += Step;
            Gone.RemoveAll(q => Art.AwayAt(q).x < -8);
            foreach (var g in Guards) March(g);
            Run(ref change, ref changeWait);
            if (++pulse % Pulse != 0) return;

            Waiting leaves = null;
            foreach (var q in Line)
            {
                if (q.Go) q.Tired = false;
                var done = Fidget(q, q.Go, q.T < 330 ? Bored : null, 45);
                if (done && q.Tired) leaves = q;
            }
            foreach (var g in Guards) Fidget(g, g.Go, change == null ? OnDuty : null, 40);
            if (leaves != null) Leave(leaves);
            if (Resting) return;
            if (--tired <= 0) tired = Tire() ? 75 + Next(150) : 10;
            if (--relief <= 0 && change == null)
            {
                relief = 300 + Next(300);
                post = (post + 1) % Posts.Length;
                change = Relieve(Guards[post], post == 0).GetEnumerator();
            }
        }

        // one step of boredom; true when a pose has just ended
        bool Fidget(Idler who, bool busy, Pose[] from, int rarely)
        {
            if (busy)
            {
                who.Pose = Pose.None;
                return false;
            }
            if (who.Pose != Pose.None)
            {
                if (++who.Since < Lasts[(int)who.Pose]) return false;
                who.Pose = Pose.None;
                return true;
            }
            if (from != null && !Resting && Next(rarely) == 0) Start(who, from[Next(from.Length)]);
            return false;
        }

        static void Start(Idler who, Pose pose)
        {
            who.Pose = pose;
            who.Since = 0;
        }

        // only the two far rows lose patience; those at the turns would have to push through the others
        bool Tire()
        {
            var far = Enumerable.Range(1, Line.Count - 2).Where(j =>
            {
                var q = Line[j];
                return !q.Go && q.Pose == Pose.None && (q.T > 120 && q.T < 200 || q.T > 224 && q.T < 320) && Art.Who(Line[j - 1].I) != Art.Who(Line[j + 1].I);
            }).ToList();
            if (far.Count == 0) return false;
            var one = Line[far[Next(far.Count)]];
            Start(one, Pose.Watch);
            return one.Tired = true;
        }

        // the place left empty is filled by those behind, and one more joins the end
        void Leave(Waiting one)
        {
            var (x, y, _) = Art.QueueAt(one.T);
            Gone.Add(new Leaver { I = one.I, X = x, Y = y });
            Line.Remove(one);
            Join();
        }

        void Join()
        {
            var end = Line[Line.Count - 1];
            Line.Add(new Waiting { I = end.I + 1, T = end.T + Gap, Go = true });
        }

        static void March(Guard g)
        {
            if (!g.Go) return;
            var (x, y) = g.Way.Peek();
            double dx = x - g.X, dy = y - g.Y, d = Math.Sqrt(dx * dx + dy * dy);
            if (Math.Abs(dx) > 0.5) g.Dir = Math.Sign(dx);
            g.D += Step;
            if (d <= Step)
            {
                (g.X, g.Y) = g.Way.Dequeue();
                return;
            }
            g.X += dx / d * Step;
            g.Y += dy / d * Step;
        }

        // the relief comes up, they salute each other, and only then the old guard leaves: the post is never empty
        IEnumerable<Wait> Relieve(Guard old, bool booth)
        {
            faces = (faces + 1) % Art.Guards.Length;
            var fresh = booth ? new Guard { K = faces, X = 158, Y = 48 } : new Guard { K = faces, X = 346, Y = 36 };
            Guards.Add(fresh);
            if (booth) fresh.Walk((170, 48), (173, 39));
            else fresh.Walk((223, 36));
            yield return Wait.Until(() => !fresh.Go);
            fresh.Dir = -1;
            old.Dir = 1;
            yield return 8;
            Start(fresh, Pose.Salute);
            yield return 6;
            Start(old, Pose.Salute);
            yield return Wait.Until(() => fresh.Pose == Pose.None && old.Pose == Pose.None);
            yield return 8;
            if (booth) old.Walk((166, 35), (166, 48), (158, 48));
            else old.Walk((225, 31), (346, 31));
            yield return 14;
            fresh.Walk(Posts[booth ? 0 : 1]);
            yield return Wait.Until(() => !fresh.Go);
            fresh.Dir = -1;
            Guards[booth ? 0 : 1] = fresh;
            Guards[2] = old;
            yield return Wait.Until(() => !old.Go);
            Guards.Remove(old);
        }
    }
}
