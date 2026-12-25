using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using PacketsPlease.Core;
using PacketsPlease.UI;

namespace PacketsPlease.Tests
{
    /// <summary>Traces on the screen and lists: the window must always look as if it had just been drawn as a whole.</summary>
    [Alone]
    static class TraceTests
    {
        const int Caret = 60; // the blinking cursor in the domains field

        [Test("sheets open and close in every way: no traces are left")]
        public static void Sheets() => LiveTests.Live(async r =>
        {
            var question = new MainWindow.Question { Title = "Вопрос", Text = "Текст", Yes = "Да", No = "Нет", Third = "Ссылка" };
            var ways = new List<(string, Func<Task>)>
            {
                ("the close button of settings", async () => { await r.Click("settings"); await r.Click("back"); }),
                ("settings with the same button", async () => { await r.Click("settings"); await r.Click("settings"); }),
                ("settings with Esc", async () => { await r.Click("settings"); await r.Key(Keys.Escape); }),
                ("the close button of domains", async () => { await r.Click("domains"); await r.Click("back"); }),
                ("saving domains", async () => { await r.Click("domains"); await r.Click("save"); }),
                ("settings, then domains", async () => { await r.Click("settings"); await r.Click("domains"); }),
                ("domains, then settings", async () => { await r.Click("domains"); await r.Click("settings"); await Task.Delay(20); r.SamePicture("settings after domains"); r.Window.Turn(Page.Main); }),
                ("answering no", async () => { await r.Click("settings"); r.Window.Ask(question); await Task.Delay(20); r.SamePicture("a question over settings"); await r.Click("no"); }),
                ("answering yes", async () => { r.Window.Ask(question); await r.Click("yes"); })
            };
            foreach (var (name, way) in ways)
            {
                await way();
                r.SamePicture(name, r.Window.DomainsBox.Visible ? Caret : 0);
                r.Window.Turn(Page.Main);
                await Task.Delay(20);
                r.SamePicture(name + ", then the desk");
            }
        });

        [Test("minimised, the state changed, restored: a fresh picture in the window")]
        public static void Minimized() => LiveTests.Live(async r =>
        {
            await r.Click("settings");
            await r.Click("minimize");
            await LiveTests.Rig.Wait(() => r.Window.WindowState == FormWindowState.Minimized, "the window to minimise");
            r.Window.Turn(Page.Main);
            await r.Control.TurnOn();
            await r.On();
            r.Window.WindowState = FormWindowState.Normal;
            await Task.Delay(400);
            r.SamePicture("restored");
        });

        [Test("a repeated click on the field closes the list, a third one opens it, the next field switches over")]
        public static void Toggle() => LiveTests.Live(async r =>
        {
            async Task<bool> Press(string id)
            {
                await r.Click(id);
                await Task.Delay(120);
                return r.Window.Opened != null && !r.Window.Opened.IsDisposed && r.Window.Opened.Visible;
            }
            async Task Three(string id)
            {
                Check.That(await Press(id), id + ": the first click did not open the list");
                Check.That(!await Press(id), id + ": the second click did not close the list");
                Check.That(await Press(id), id + ": the third click did not open the list");
            }
            await Three("strategy");
            Check.That(!await Press("strategy"), "strategy: the fourth click did not close the list");
            await r.Click("settings");
            await Three("game");
            var game = r.Window.Opened;
            Check.That(await Press("youtube") && r.Window.Opened != game, "the next field did not open at the first click");
            Check.That(!await Press("youtube"), "the next field did not close");
            // closed by a key or a choice: the next press must open it
            Check.That(await Press("game"), "did not open after the next field");
            r.Window.Opened.Close(ToolStripDropDownCloseReason.Keyboard);
            Check.That(await Press("game"), "did not open after Esc");
            r.Window.Opened.Items[1].PerformClick();
            r.Window.Opened.Close(ToolStripDropDownCloseReason.ItemClicked);
            Check.That(await Press("game"), "did not open after a choice");
            // a press elsewhere, then on the field
            r.Post(0x201, 1, new Point(300, 180));
            r.Post(0x202, 0, new Point(300, 180));
            await Task.Delay(60);
            Check.That(!r.Window.Opened.Visible, "a click elsewhere did not close the list");
            Check.That(await Press("game"), "did not open after a click elsewhere");
            // the sheet is closed: no list stays over the empty desk
            r.Window.Turn(Page.Main);
            await Task.Delay(60);
            Check.That(!r.Window.Opened.Visible, "the list stayed without its sheet");
            await Press("strategy");
            r.Window.Hide();
            await Task.Delay(60);
            Check.That(!r.Window.Opened.Visible, "the list stayed without its window");
        });

        [Test("removing a copy from another folder: cleans up its own and leaves the installed program alone")]
        public static void Uninstall()
        {
            Check.That(!new Installer(Temp.Folder()).OwnsSystem, "the copy thinks it is installed");
            Check.That(Installer.Default.OwnsSystem, "the installed copy did not recognise itself");
            var link = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), Installer.Title + ".lnk");
            var was = System.IO.File.Exists(link);
            string root = null;
            LiveTests.Live(async r =>
            {
                root = r.Root;
                await r.Click("settings");
                await r.Click("autostart");
                await Task.Delay(100);
                r.SamePicture("autostart");
                await r.Click("uninstall");
                await r.Click("yes");
                await LiveTests.Rig.Wait(() => r.Window.IsDisposed, "the exit after removal");
            });
            Check.That(!System.IO.Directory.Exists(System.IO.Path.Combine(root, "data")) && !System.IO.Directory.Exists(System.IO.Path.Combine(root, "core")), "its own files are still there");
            Check.Same(was, System.IO.File.Exists(link), "the shortcut of the installed program");
        }

        [Test("a list does not cover its own field and stays on the screen")]
        public static void Placing()
        {
            var screen = new Rectangle(0, 0, 1366, 728);
            foreach (var list in new[] { new Size(162, 136), new Size(230, 632), new Size(230, 720) })
                for (var x = 0; x <= 1206; x += 67)
                    for (var y = 0; y <= 692; y += 23)
                    {
                        var field = new Rectangle(x, y, 160, 36);
                        var place = new Rectangle(MainWindow.Place(field, list, screen), list);
                        Check.That(!place.IntersectsWith(field), "the list " + list + " covered the field " + field);
                        Check.That(screen.Contains(place), "the list " + place + " did not fit, field " + field);
                    }
        }

        [Test("similar states are not mixed up: ALT1 at step 15 and ALT11 at step 5")]
        public static void Alike() => LiveTests.Live(async r =>
        {
            foreach (var (name, step) in new[] { ("ALT1", 15), ("ALT11", 5), ("ALT1", 15) })
            {
                r.Window.Apply(new Snapshot { Mode = Mode.Off, Strategy = name, Step = step });
                await Task.Delay(30);
                r.SamePicture(name);
            }
        });

        static void Chaos(int seed, float scale = 1) => LiveTests.Live(async r =>
        {
            if (scale != 1) r.Window.Rescale(scale);
            var random = new Random(seed);
            // do not press what changes the system or opens other programs
            var never = new HashSet<string> { "autostart", "log", "third", "update", "close", "minimize", "check", "uninstall" };
            var modes = new[] { Mode.Off, Mode.On, Mode.Problem, Mode.Checking, Mode.Searching };
            var sites = new[] { SiteState.Closed, SiteState.Open, SiteState.Waiting };
            var past = new List<string>();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var steps = 0;
            r.Window.Turn(Page.Main);
            for (; clock.Elapsed.TotalSeconds < 9; steps++)
            {
                var buttons = r.Window.Buttons.Where(b => !never.Contains(b)).ToArray();
                var id = buttons[random.Next(buttons.Length)];
                string did;
                switch (random.Next(10))
                {
                    case 0: case 1: case 2:
                        did = "pressed " + id;
                        await r.Click(id);
                        r.Window.Opened?.Close();
                        break;
                    case 3: did = "pointed at " + id; r.Post(0x200, 0, r.Window.Middle(id)); break;
                    case 4: did = "holding " + id; r.Post(0x200, 0, r.Window.Middle(id)); r.Post(0x201, 1, r.Window.Middle(id)); break;
                    case 5: did = "released elsewhere"; r.Post(0x202, 0, new Point(300, 5)); break;
                    case 6: did = "Tab"; await r.Key(Keys.Tab); break;
                    case 7:
                        var s = new Snapshot
                        {
                            Mode = modes[random.Next(5)], Strategy = random.Next(6) == 0 ? null : "ALT" + random.Next(12), Trying = "ALT3", Step = random.Next(1, 24), Total = random.Next(3) * 12,
                            YouTube = sites[random.Next(3)], Discord = sites[random.Next(3)], CheckedAt = DateTime.Today.AddMinutes(random.Next(1000)), Note = random.Next(4) == 0 ? "нет интернета" : "",
                            Update = random.Next(3) == 0 ? new Release { Version = "2.0." + random.Next(9) } : null, NewApp = random.Next(4) == 0 ? new Release { Version = "0.2." + random.Next(9) } : null, LoadingApp = random.Next(2) == 0, Download = random.Next(5) == 0 ? random.NextDouble() : (double?)null
                        };
                        did = "state " + s.Mode + ", update " + s.Offer?.Version + ", download " + s.Download;
                        r.Window.Apply(s);
                        break;
                    case 8:
                        var text = random.Next(3) == 0 ? null : string.Join(" ", Enumerable.Repeat("слово", random.Next(1, 16)));
                        did = "message " + text;
                        r.Window.Tell(text);
                        break;
                    default:
                        var kind = random.Next(3);
                        did = "sheet " + kind;
                        if (kind == 0) r.Window.Ask(new MainWindow.Question { Title = "Вопрос", Text = "Текст " + random.Next(100), Yes = random.Next(2) == 0 ? "Да" : "Остановить", Danger = random.Next(2) == 0, Third = random.Next(2) == 0 ? "Ссылка" : null });
                        else r.Window.Turn(kind == 1 ? Page.Settings : Page.Main);
                        break;
                }
                past.Add(did);
                await Task.Delay(random.Next(3) * 25);
                r.SamePicture("step " + steps + ", " + r.Window.Page + ", before: " + string.Join("; ", past.Skip(past.Count - 4)), r.Window.DomainsBox.Visible ? Caret : 0);
            }
            Suite.Line("         random actions: " + steps);
        });

        [Test("random actions, set 1: after each one the window matches a fresh drawing")]
        public static void Chaos1() => Chaos(1);
        [Test("random actions, set 2")]
        public static void Chaos2() => Chaos(2);
        [Test("random actions, set 3, scale 125 percent")]
        public static void Chaos3() => Chaos(3, 1.25f);
    }
}
