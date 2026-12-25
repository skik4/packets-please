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
    /// <summary>Следы на экране и списки: окно всегда должно выглядеть так, будто его только что нарисовали целиком.</summary>
    [Alone]
    static class TraceTests
    {
        const int Caret = 60; // мигающий курсор в поле доменов

        [Test("листы открываются и закрываются всеми способами: следов не остаётся")]
        public static void Sheets() => LiveTests.Live(async r =>
        {
            var question = new MainWindow.Question { Title = "Вопрос", Text = "Текст", Yes = "Да", No = "Нет", Third = "Ссылка" };
            var ways = new List<(string, Func<Task>)>
            {
                ("крестик настроек", async () => { await r.Click("settings"); await r.Click("back"); }),
                ("настройки той же кнопкой", async () => { await r.Click("settings"); await r.Click("settings"); }),
                ("настройки, Esc", async () => { await r.Click("settings"); await r.Key(Keys.Escape); }),
                ("крестик доменов", async () => { await r.Click("domains"); await r.Click("back"); }),
                ("сохранение доменов", async () => { await r.Click("domains"); await r.Click("save"); }),
                ("настройки, потом домены", async () => { await r.Click("settings"); await r.Click("domains"); }),
                ("домены, потом настройки", async () => { await r.Click("domains"); await r.Click("settings"); await Task.Delay(20); r.SamePicture("настройки после доменов"); r.Window.Turn(Page.Main); }),
                ("отказ на вопрос", async () => { await r.Click("settings"); r.Window.Ask(question); await Task.Delay(20); r.SamePicture("вопрос поверх настроек"); await r.Click("no"); }),
                ("согласие", async () => { r.Window.Ask(question); await r.Click("yes"); })
            };
            foreach (var (name, way) in ways)
            {
                await way();
                r.SamePicture(name, r.Window.DomainsBox.Visible ? Caret : 0);
                r.Window.Turn(Page.Main);
                await Task.Delay(20);
                r.SamePicture(name + ", потом стол");
            }
        });

        [Test("свернули, состояние сменилось, развернули: в окне свежая картинка")]
        public static void Minimized() => LiveTests.Live(async r =>
        {
            await r.Click("settings");
            await r.Click("minimize");
            await LiveTests.Rig.Wait(() => r.Window.WindowState == FormWindowState.Minimized, "сворачивания");
            r.Window.Turn(Page.Main);
            await r.Control.TurnOn();
            await r.On();
            r.Window.WindowState = FormWindowState.Normal;
            await Task.Delay(400);
            r.SamePicture("развернули");
        });

        [Test("повторное нажатие на поле закрывает список, третье открывает, соседнее поле переключает")]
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
                Check.That(await Press(id), id + ": первое нажатие не открыло список");
                Check.That(!await Press(id), id + ": второе нажатие не закрыло список");
                Check.That(await Press(id), id + ": третье нажатие не открыло список");
            }
            await Three("strategy");
            Check.That(!await Press("strategy"), "strategy: четвёртое нажатие не закрыло список");
            await r.Click("settings");
            await Three("game");
            var game = r.Window.Opened;
            Check.That(await Press("youtube") && r.Window.Opened != game, "соседнее поле не открылось с первого нажатия");
            Check.That(!await Press("youtube"), "соседнее поле не закрылось");
            // закрыли клавишей или выбором: следующее нажатие должно открывать
            Check.That(await Press("game"), "не открылся после соседнего");
            r.Window.Opened.Close(ToolStripDropDownCloseReason.Keyboard);
            Check.That(await Press("game"), "не открылся после Esc");
            r.Window.Opened.Items[1].PerformClick();
            r.Window.Opened.Close(ToolStripDropDownCloseReason.ItemClicked);
            Check.That(await Press("game"), "не открылся после выбора");
            // нажали мимо, потом на поле
            r.Post(0x201, 1, new Point(300, 180));
            r.Post(0x202, 0, new Point(300, 180));
            await Task.Delay(60);
            Check.That(!r.Window.Opened.Visible, "нажатие мимо не закрыло список");
            Check.That(await Press("game"), "не открылся после нажатия мимо");
            // лист закрыли: список над пустым столом не остаётся
            r.Window.Turn(Page.Main);
            await Task.Delay(60);
            Check.That(!r.Window.Opened.Visible, "список остался без листа");
            await Press("strategy");
            r.Window.Hide();
            await Task.Delay(60);
            Check.That(!r.Window.Opened.Visible, "список остался без окна");
        });

        [Test("удаление копии из другой папки: убирает своё и не трогает установленную программу")]
        public static void Uninstall()
        {
            Check.That(!new Installer(Temp.Folder()).OwnsSystem, "копия считает себя установленной");
            Check.That(Installer.Default.OwnsSystem, "установленная копия себя не узнала");
            var link = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), Installer.Title + ".lnk");
            var was = System.IO.File.Exists(link);
            string root = null;
            LiveTests.Live(async r =>
            {
                root = r.Root;
                await r.Click("settings");
                await r.Click("autostart");
                await Task.Delay(100);
                r.SamePicture("автозапуск");
                await r.Click("uninstall");
                await r.Click("yes");
                await LiveTests.Rig.Wait(() => r.Window.IsDisposed, "выхода после удаления");
            });
            Check.That(!System.IO.Directory.Exists(System.IO.Path.Combine(root, "data")) && !System.IO.Directory.Exists(System.IO.Path.Combine(root, "core")), "свои файлы остались");
            Check.Same(was, System.IO.File.Exists(link), "ярлык установленной программы");
        }

        [Test("список не закрывает своё поле и не вылезает за экран")]
        public static void Placing()
        {
            var screen = new Rectangle(0, 0, 1366, 728);
            foreach (var list in new[] { new Size(162, 136), new Size(230, 632), new Size(230, 720) })
                for (var x = 0; x <= 1206; x += 67)
                    for (var y = 0; y <= 692; y += 23)
                    {
                        var field = new Rectangle(x, y, 160, 36);
                        var place = new Rectangle(MainWindow.Place(field, list, screen), list);
                        Check.That(!place.IntersectsWith(field), "список " + list + " закрыл поле " + field);
                        Check.That(screen.Contains(place), "список " + place + " не поместился, поле " + field);
                    }
        }

        [Test("похожие состояния не путаются: ALT1 на шаге 15 и ALT11 на шаге 5")]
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
            // не нажимаем то, что меняет систему или открывает другие программы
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
                        did = "нажали " + id;
                        await r.Click(id);
                        r.Window.Opened?.Close();
                        break;
                    case 3: did = "навели " + id; r.Post(0x200, 0, r.Window.Middle(id)); break;
                    case 4: did = "держим " + id; r.Post(0x200, 0, r.Window.Middle(id)); r.Post(0x201, 1, r.Window.Middle(id)); break;
                    case 5: did = "отпустили мимо"; r.Post(0x202, 0, new Point(300, 5)); break;
                    case 6: did = "Tab"; await r.Key(Keys.Tab); break;
                    case 7:
                        var s = new Snapshot
                        {
                            Mode = modes[random.Next(5)], Strategy = random.Next(6) == 0 ? null : "ALT" + random.Next(12), Trying = "ALT3", Step = random.Next(1, 24), Total = random.Next(3) * 12,
                            YouTube = sites[random.Next(3)], Discord = sites[random.Next(3)], CheckedAt = DateTime.Today.AddMinutes(random.Next(1000)), Note = random.Next(4) == 0 ? "нет интернета" : "",
                            Update = random.Next(3) == 0 ? new Release { Version = "2.0." + random.Next(9) } : null, NewApp = random.Next(4) == 0 ? new Release { Version = "0.2." + random.Next(9) } : null, LoadingApp = random.Next(2) == 0, Download = random.Next(5) == 0 ? random.NextDouble() : (double?)null
                        };
                        did = "состояние " + s.Mode + ", обновление " + s.Offer?.Version + ", загрузка " + s.Download;
                        r.Window.Apply(s);
                        break;
                    case 8:
                        var text = random.Next(3) == 0 ? null : string.Join(" ", Enumerable.Repeat("слово", random.Next(1, 16)));
                        did = "сообщение " + text;
                        r.Window.Tell(text);
                        break;
                    default:
                        var kind = random.Next(3);
                        did = "лист " + kind;
                        if (kind == 0) r.Window.Ask(new MainWindow.Question { Title = "Вопрос", Text = "Текст " + random.Next(100), Yes = random.Next(2) == 0 ? "Да" : "Остановить", Danger = random.Next(2) == 0, Third = random.Next(2) == 0 ? "Ссылка" : null });
                        else r.Window.Turn(kind == 1 ? Page.Settings : Page.Main);
                        break;
                }
                past.Add(did);
                await Task.Delay(random.Next(3) * 25);
                r.SamePicture("шаг " + steps + ", " + r.Window.Page + ", до этого: " + string.Join("; ", past.Skip(past.Count - 4)), r.Window.DomainsBox.Visible ? Caret : 0);
            }
            Suite.Line("         случайных действий: " + steps);
        });

        [Test("случайные действия, набор 1: после каждого окно совпадает с нарисованным заново")]
        public static void Chaos1() => Chaos(1);
        [Test("случайные действия, набор 2")]
        public static void Chaos2() => Chaos(2);
        [Test("случайные действия, набор 3, масштаб 125 процентов")]
        public static void Chaos3() => Chaos(3, 1.25f);
    }
}
