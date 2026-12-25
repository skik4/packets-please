using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using PacketsPlease.Core;
using PacketsPlease.Scene;

namespace PacketsPlease.UI
{
    // What is written in the window and where it can be clicked.
    sealed partial class MainWindow
    {
        const string Ask5 = "M1 0h3v1h-3zM0 1h1v1h-1zM4 1h1v2h-1zM2 3h2v1h-2zM2 4h1v1h-1zM2 6h1v1h-1z";
        const string Tick10 = "M8 0h2v2h-2zM7 2h2v2h-2zM5 4h2v2h-2zM0 4h2v2h-2zM1 6h2v2h-2zM4 6h2v2h-2zM2 8h3v2h-3z", Arrow = "M0 0h9v1h-9zM1 1h7v1h-7zM2 2h5v1h-5zM3 3h3v1h-3zM4 4h1v1h-1z",
            Cross = "M0 0h2v1h1v1h1v1h1v1h1v-1h1v-1h1v-1h1v-1h2v2h-1v1h-1v1h-1v1h-1v1h1v1h1v1h1v1h1v2h-2v-1h-1v-1h-1v-1h-1v-1h-1v1h-1v1h-1v1h-1v1h-2v-2h1v-1h1v-1h1v-1h1v-1h-1v-1h-1v-1h-1v-1h-1z";

        // ---------- words ----------

        string Head
        {
            get
            {
                switch (stage.View)
                {
                    case Mode.On: return "Проход открыт";
                    case Mode.Checking: return "Проверяем";
                    case Mode.Searching: return "Подбираем";
                    case Mode.Problem: return state.YouTube == SiteState.Open ? "Discord не пропускают" : state.Discord == SiteState.Open ? "YouTube не пропускают" : "Никого не пропускают";
                    default: return "Пункт закрыт";
                }
            }
        }

        string Sub
        {
            get
            {
                if (state.Download != null) return state.LoadingApp ? "Новая версия" : "Скачиваем ядро";
                if (stage.View == Mode.Off) return "Обход выключен";
                if (stage.View == Mode.Searching) return state.Total == 0 ? "Смотрим без обхода" : "Бумага " + state.Step + " из " + state.Total;
                return "Стратегия " + state.Strategy;
            }
        }

        string Sub2
        {
            get
            {
                if (state.Download != null) return (int)(state.Download * 100) + " %";
                if (stage.View == Mode.Searching) return state.Trying ?? "";
                if (state.Note != "") return state.Note;
                return (stage.View == Mode.On || stage.View == Mode.Problem) && state.CheckedAt != null ? "проверено в " + state.CheckedAt.Value.ToString("H:mm") : "";
            }
        }

        string Bubble => Main && stage.Shutter < 0.15 ? stage.Say : "";
        bool NextReady => state.Mode == Mode.On || state.Mode == Mode.Problem;
        bool Busy => stage.View == Mode.Checking || stage.View == Mode.Searching;

        string SiteText(SiteState site) => stage.View == Mode.Checking || site == SiteState.Waiting ? "ждём" : site == SiteState.Open ? "открыт" : "закрыт";
        static int SiteInk(string text) => text == "открыт" ? Inks.Open : text == "закрыт" ? Inks.Shut : Inks.Waiting;

        string RedWord => Busy && !stage.Refusing ? "ПРЕРВАТЬ" : "ОТКАЗАТЬ";

        // ---------- where to click ----------

        void Arrange()
        {
            var list = new List<Spot>();
            Spot Add(string id, string name, float x, float y, float w, float h, Action act, bool enabled = true)
            {
                var spot = new Spot { Id = id, Name = name, Area = new RectangleF(x, y, w, h), Act = act, Enabled = enabled };
                list.Add(spot);
                return spot;
            }

            if (Main)
            {
                Add("green", state.Mode == Mode.On ? "Обход включён" : "Пропустить: включить обход", DeskX + 4, DeskY + 2 + (float)stage.Green, 128, 68, shell.TurnOn, state.Mode == Mode.Off || state.Mode == Mode.Problem);
                Add("red", state.Mode == Mode.Checking || state.Mode == Mode.Searching ? "Прервать проверку" : "Отказать: выключить обход", DeskX + 134, DeskY + 2 + (float)stage.Red, 128, 68, () => control.TurnOff(), state.Mode != Mode.Off);
                if (stage.View != Mode.Searching)
                {
                    var select = Add("strategy", "Стратегия", 514, 380, 160, 36, ChooseStrategy, control.Core != null);
                    select.Role = AccessibleRole.ComboBox;
                    select.Value = state.Strategy;
                    Add("search", "Подобрать стратегию", 514, 424, 160, 38, () => control.Search());
                }
            }
            else Sheet(list, Add);

            if (telegram != null) Add("telegram", "Понятно", TelegramBox.Right - 96, TelegramBox.Bottom - 38, 86, 30, () => Tell(null));
            else if (state.Offer != null) Add("update", (state.OfferIsApp ? "Обновить программу до " : "Обновить ядро до ") + state.Offer.Version, TelegramBox.Right - 100, TelegramBox.Bottom - 40, 90, 32, () => control.TakeOffer());
            Add("next", "Попробовать другую", 4, DeskY + 250, 76, 86, () => { Turn(Page.Main); control.TryAnother(); }, NextReady);
            Add("domains", "Мои домены", 82, DeskY + 250, 76, 86, () => { if (control.Core == null) Tell("Ядро ещё не скачано. Сначала включите обход."); else Turn(page == Page.Domains ? Page.Main : Page.Domains); });
            Add("settings", "Настройки", 160, DeskY + 250, 76, 86, () => Turn(page == Page.Settings || page == Page.About ? Page.Main : Page.Settings));
            Add("minimize", "Свернуть", 600, 0, 38, 28, () => WindowState = FormWindowState.Minimized);
            Add("close", control.Settings.CloseToTray ? "Закрыть в трей" : "Закрыть программу", 638, 0, 42, 28, CloseButton);
            spots = list;
            if (focus != null && list.All(s => s.Id != focus) && focus != "text") focus = null;
            // the button disappeared or went dim right under the mouse
            if (hover != null && !list.Any(s => s.Id == hover && s.Enabled)) { hover = null; Cursor = Cursors.Default; }
        }

        void Sheet(List<Spot> list, Func<string, string, float, float, float, float, Action, bool, Spot> add)
        {
            // nothing to press here: the note is shown while the mouse or the focus is on the mark
            void Help(string id, string about, float y) => add(id, "Что такое «" + about + "»", 482 + Letters.Width(about, 20) + 2, y, 24, 22, () => { }, true);

            if (page == Page.Settings)
            {
                var auto = add("autostart", "Запускать вместе с Windows", 407, 199, 26, 26, () => shell.SetAutostart(!shell.Autostart), true);
                auto.Role = AccessibleRole.CheckButton;
                auto.Checked = shell.Autostart;
                var fix = add("autofix", "Чинить автоматически", 407, 259, 26, 26, () => { control.Settings.AutoFix = !control.Settings.AutoFix; control.Settings.Save(); Redraw(); }, true);
                fix.Role = AccessibleRole.CheckButton;
                fix.Checked = control.Settings.AutoFix;
                var tray = add("totray", "Закрывать в трей", 407, 379, 26, 26, () => { control.Settings.CloseToTray = !control.Settings.CloseToTray; control.Settings.Save(); Redraw(); }, true);
                tray.Role = AccessibleRole.CheckButton;
                tray.Checked = control.Settings.CloseToTray;
                Help("gamehelp", "Обход для игр", 199);
                var game = add("game", "Обход для игр", 482, 223, 164, 34, ChooseGame, control.Core != null);
                game.Role = AccessibleRole.ComboBox;
                game.Value = GameName(control.Core?.Game ?? GameFilter.Off);
                Help("youtubehelp", "Режим YouTube", 267);
                var mode = add("youtube", "Режим YouTube", 482, 291, 164, 34, ChooseYoutube, control.Core != null);
                mode.Role = AccessibleRole.ComboBox;
                mode.Value = ModeName(control.Core?.YoutubeMode ?? "");
                add("check", state.Offer == null ? "Проверить обновления" : state.OfferIsApp ? "Обновить программу" : "Обновить ядро", 482, 378, 164, 32, CheckCore, !checking && state.Download == null);
                add("log", "Журнал", 262, 422, 66, 32, shell.OpenLog, true);
                add("about", "О программе", 352, 422, 100, 32, () => Turn(Page.About), true);
                add("uninstall", "Удалить программу", 508, 422, 146, 32, shell.Uninstall, true);
                add("back", "Закрыть", 624, 154, 32, 32, Back, true);
            }
            if (page == Page.About)
            {
                foreach (var link in Links)
                {
                    var spot = add(link.Id, link.Name + ", " + link.About, 262, link.Y, link.Id == "steam" ? 392 : Letters.Width(link.Name, 20) + 16, link.Id == "steam" ? 58 : 26, () => shell.Browse(link.Url), true);
                    spot.Role = AccessibleRole.Link;
                }
                add("back", "Назад к настройкам", 624, 154, 32, 32, Back, true);
            }
            if (page == Page.Domains)
            {
                add("save", "Сохранить", 505, 414, 121, 36, SaveDomains, true);
                add("back", "Закрыть", 604, 154, 32, 32, Back, true);
            }
            if (page == Page.Question)
            {
                var asked = question;
                void Answer(Action act) { Turn(Page.Main); act?.Invoke(); }
                var wide = Letters.Width(asked.Yes, 20) + 42;
                add("yes", asked.Yes, 626 - wide, 414, wide, 36, () => Answer(asked.OnYes), true);
                if (asked.Third != null) add("third", asked.Third, 282, 370, Letters.Width(asked.Third, 20) + 16, 32, () => asked.OnThird(), true);
                var no = Letters.Width(asked.No, 20) + 24;
                add("no", asked.No, 626 - wide - 8 - no, 414, no, 36, () => Answer(asked.OnNo), true);
            }
        }

        // ---------- about the program ----------

        sealed class Link { public string Id, Name, About, Url; public float Y; }
        static readonly Link[] Links =
        {
            new Link { Id = "zapret", Name = "zapret2", About = "ядро обхода, автор bol-van", Url = "https://github.com/bol-van/zapret2", Y = 306 },
            new Link { Id = "flowseal", Name = "zapret-discord-youtube", About = "сборка и стратегии, Flowseal", Url = Updater.Repository, Y = 332 },
            new Link { Id = "source", Name = "packets-please", About = "код этой программы", Url = "https://github.com/" + AppUpdater.Repository, Y = 358 },
            new Link { Id = "steam", Name = "Papers, Please", About = "страница игры в Steam", Url = "https://store.steampowered.com/app/239030/Papers_Please/", Y = 396 }
        };

        // a passport, drawn for this window like everything else
        static readonly string[] Booklet =
        {
            ".dddddddddddd.", "drrrrrrrrrrrrd", "drrrrrrrrrrrrd", "drrggggggggrrd", "drrrrrrrrrrrrd", "drrrrrggrrrrrd", "drrrrggggrrrrd", "drrrggrrggrrrd", "drrggrrrrggrrd",
            "drrggrrrrggrrd", "drrrggrrggrrrd", "drrrrggggrrrrd", "drrrrrggrrrrrd", "drrrrrrrrrrrrd", "drrrrggggrrrrd", "drrrrrrrrrrrrd", "dppppppppppppd", ".dddddddddddd."
        };

        void PaintAbout(Graphics g)
        {
            Title(g, "О программе", 270, true, 634);
            Box(g, Inks.PaperLine, 270, 186, 376, 1);
            Letters.Draw(g, Core.Installer.Title, 270, 194, 24, 28, Inks.Rgb(Inks.PaperText));
            var version = "версия " + Core.Installer.OwnVersion;
            Letters.Draw(g, version, 646 - Letters.Width(version, 18), 196, 18, 26, Inks.Rgb(Inks.PaperSoft));
            Lines(g, "Просто оболочка для обхода блокировок на основе Zapret. Сама подбирает стратегию для YouTube и Discord и меняет её, если та перестала работать.", 270, 224, 20, 22, 376, Inks.PaperText);
            Box(g, Inks.PaperLine, 270, 298, 376, 1);
            foreach (var link in Links)
            {
                var ink = hover == link.Id ? 0x4F6B3C : Inks.Open;
                if (link.Id == "steam")
                {
                    Box(g, Inks.PaperLine, 270, 390, 376, 1);
                    var hot = hover == link.Id ? 1 : 0;
                    for (var j = 0; j < Booklet.Length; j++)
                        for (var i = 0; i < Booklet[j].Length; i++)
                        {
                            var c = Booklet[j][i];
                            if (c != '.') Box(g, c == 'd' ? 0x3E1512 : c == 'r' ? (hot != 0 ? 0x9C3A2E : 0x7E2A22) : c == 'g' ? 0xD0A23E : 0xE9DFB8, 272 + i * 2, link.Y + 11 + j * 2, 2, 2);
                        }
                    Lines(g, "Вся сцена вдохновлена игрой", 314, link.Y + 8, 18, 20, 330, Inks.PaperSoft);
                    float x = 314 + Letters.Width("Вся сцена вдохновлена игрой ", 18);
                    Under(g, link.Name, x, link.Y + 8, 18, 20, ink);
                    Lines(g, "С игрой и её автором программа не связана", 314, link.Y + 28, 18, 20, 330, Inks.PaperSoft);
                    continue;
                }
                Under(g, link.Name, 270, link.Y, 20, 26, ink);
                Letters.Draw(g, link.About, 646 - Letters.Width(link.About, 18), link.Y, 18, 26, Inks.Rgb(Inks.PaperSoft));
            }
        }

        // a link: the text and a line under it
        static void Under(Graphics g, string text, float x, float y, float size, float line, int ink)
        {
            Letters.Draw(g, text, x, y, size, line, Inks.Rgb(ink));
            Box(g, ink, x, y + line / 2 + size / 2 - 1, Letters.Width(text, size), 1);
        }

        // ---------- notes about the settings ----------

        static readonly Dictionary<string, string> ModeNotes = new Dictionary<string, string>
        {
            ["ws-disorder"] = "запрос режется на части, и они уходят в обратном порядке.",
            ["ws-disorder2"] = "то же, но частей больше.",
            ["ws-fake"] = "как ws-disorder, а перед запросом идут ложные пакеты.",
            ["disabled"] = "видео идёт по общей стратегии."
        };

        /// <summary>A new core may bring modes the program knows nothing about.</summary>
        internal static bool Explained(string mode) => ModeNotes.ContainsKey(mode);

        /// <summary>The note that is on the sheet now, or null.</summary>
        string NoteId => page != Page.Settings ? null : IsNote(hover) ? hover : keyboard && IsNote(focus) ? focus : null;
        static bool IsNote(string id) => id == "gamehelp" || id == "youtubehelp";

        /// <summary>Paragraphs of a note: the name of an option, if any, and what it means.</summary>
        List<KeyValuePair<string, string>> Note(string id)
        {
            var note = new List<KeyValuePair<string, string>>();
            if (id == "gamehelp")
            {
                note.Add(Pair("", "Для сетевых игр, которым мешают блокировки. Если игры работают, не включайте."));
                note.Add(Pair(GameName(GameFilter.Off), "игры не затрагиваются."));
                note.Add(Pair(GameName(GameFilter.All), "всё сразу, если не знаете, что выбрать."));
                note.Add(Pair(GameName(GameFilter.Tcp), "чаще вход в игру и загрузки."));
                note.Add(Pair(GameName(GameFilter.Udp), "чаще сам игровой процесс."));
                if (control.Core?.GameListEmpty == true) note.Add(Pair("Сейчас не действует", "в ядре пустой список игровых адресов."));
            }
            else
            {
                note.Add(Pair("", "Обход для серверов, с которых идёт само видео. Меняйте, если сайт открывается, а видео не грузится."));
                foreach (var mode in control.Core?.YoutubeModes ?? ModeNotes.Keys.ToArray())
                    note.Add(Pair(ModeName(mode), ModeNotes.TryGetValue(mode, out var text) ? text : "новый режим ядра, описания пока нет."));
            }
            return note;
        }

        static string Plain(KeyValuePair<string, string> part) => part.Key == "" ? part.Value : part.Key + ": " + part.Value;
        internal string NoteText => NoteId == null ? null : string.Join("\n", Note(NoteId).Select(Plain));

        const float NoteWidth = 216, NoteLine = 18, NoteGap = 5;
        internal RectangleF NoteBox
        {
            get
            {
                var parts = Note(NoteId);
                var height = parts.Sum(p => Letters.Wrap(Plain(p), 18, NoteWidth - 20).Count) * NoteLine + (parts.Count - 1) * NoteGap + 18;
                // to the left of the field, so that the field itself stays in sight
                return new RectangleF(474 - NoteWidth, Math.Max(152, Math.Min(spots.First(s => s.Id == NoteId).Area.Y - 4, 456 - height)), NoteWidth, height);
            }
        }

        void PaintNote(Graphics g)
        {
            var box = NoteBox;
            Box(g, 0x4F4A3A, box.X + 3, box.Y + 3, box.Width, box.Height);
            Box(g, Inks.PaperText, box.X, box.Y, box.Width, box.Height);
            Box(g, 0xE2D9B4, box.X + 1, box.Y + 1, box.Width - 2, box.Height - 2);
            var y = box.Y + 9;
            foreach (var part in Note(NoteId))
            {
                var start = y;
                y = Lines(g, Plain(part), box.X + 10, y, 18, NoteLine, NoteWidth - 20, part.Key == "" ? Inks.PaperText : Inks.PaperSoft);
                // the name of the option stands out: the same letters once more, in the colour of a stamp
                if (part.Key != "") Letters.Draw(g, part.Key + ":", box.X + 10, start, 18, NoteLine, Inks.Rgb(Inks.Shut));
                y += NoteGap;
            }
        }

        void Sign(Graphics g, string id)
        {
            var a = spots.First(s => s.Id == id).Area;
            float x = a.X + 4, y = a.Y + 4;
            var on = NoteId == id;
            Box(g, Inks.PaperSoft, x + 1, y, 13, 15);
            Box(g, Inks.PaperSoft, x, y + 1, 15, 13);
            if (!on) Box(g, Inks.Field, x + 1, y + 1, 13, 13);
            Shape(g, Ask5, x + 5, y + 4, on ? Inks.Bright : Inks.PaperText);
        }

        // ---------- lists ----------

        internal ContextMenuStrip Opened;
        string closedList;
        int closedBy;
        void Open(string id, IEnumerable<KeyValuePair<string, string>> options, string current, Action<string> pick)
        {
            var spot = spots.First(s => s.Id == id);
            var menu = Menus.Choose(options, current, scale, spot.Area.Width, pick);
            Opened?.Dispose();
            Opened = menu;
            menu.Closed += (s, e) =>
            {
                if (e.CloseReason != ToolStripDropDownCloseReason.AppClicked) return;
                closedList = id;
                closedBy = GetMessageTime();
            };
            menu.Show(Place(RectangleToScreen(Device(spot.Area)), menu.Size, System.Windows.Forms.Screen.FromControl(this).WorkingArea));
        }

        /// <summary>A place for the list: below the field, above it or beside it, but never over it, or a click on the field would land in the list.</summary>
        internal static Point Place(Rectangle field, Size list, Rectangle screen)
        {
            var x = Math.Max(screen.Left, Math.Min(field.Left, screen.Right - list.Width));
            if (field.Bottom + list.Height <= screen.Bottom) return new Point(x, field.Bottom);
            if (field.Top - list.Height >= screen.Top) return new Point(x, field.Top - list.Height);
            var y = Math.Max(screen.Top, Math.Min(field.Top, screen.Bottom - list.Height));
            return new Point(field.Left - list.Width >= screen.Left ? field.Left - list.Width : field.Right, y);
        }

        static KeyValuePair<string, string> Pair(string key, string value) => new KeyValuePair<string, string>(key, value);

        void ChooseStrategy() => Open("strategy", control.Core.Strategies.Select(s => Pair(s.Name, s.Name + (s.NotRecommended ? " (не советуют)" : ""))), state.Strategy, name =>
        {
            if (state.Mode == Mode.Off) control.Prefer(name);
            else control.Pick(name);
        });

        static string GameName(GameFilter value) => value == GameFilter.All ? "TCP и UDP" : value == GameFilter.Tcp ? "Только TCP" : value == GameFilter.Udp ? "Только UDP" : "Выключен";
        static string ModeName(string value) => value == "disabled" ? "Выключен" : value;

        void ChooseGame() => Open("game", new[] { GameFilter.Off, GameFilter.All, GameFilter.Tcp, GameFilter.Udp }.Select(v => Pair(v.ToString(), GameName(v))), control.Core.Game.ToString(), v =>
        {
            control.Core.Game = (GameFilter)Enum.Parse(typeof(GameFilter), v);
            control.Restart();
            Redraw();
        });

        void ChooseYoutube() => Open("youtube", control.Core.YoutubeModes.Select(v => Pair(v, ModeName(v))), control.Core.YoutubeMode, v =>
        {
            control.Core.YoutubeMode = v;
            control.Restart();
            Redraw();
        });

        async void CheckCore()
        {
            if (state.Offer != null)
            {
                Turn(Page.Main);
                _ = control.TakeOffer();
                return;
            }
            checking = true;
            Redraw();
            lookup = control.LookForUpdate();
            var ok = await lookup;
            checking = false;
            if (!ok) Tell("GitHub не отвечает. Проверим ещё раз позже.");
            Redraw();
        }

        void SaveDomains()
        {
            var lines = domains.Lines.Select(l => l.Trim()).Where(l => l.Length > 0 && l[0] != '#').ToList();
            var bad = lines.FirstOrDefault(l => CoreFolder.NormalizeDomain(l) == null);
            if (bad != null)
            {
                domainsError = "Не похоже на адрес сайта: " + bad;
                Redraw();
                return;
            }
            var now = lines.Select(CoreFolder.NormalizeDomain).Distinct().ToArray();
            var changed = !now.SequenceEqual(control.Core.Domains);
            if (changed) control.Core.Domains = now;
            Turn(Page.Main);
            if (changed) control.Restart();
        }

        // ---------- drawing ----------

        void PaintTitle(Graphics g)
        {
            Letters.Draw(g, Core.Installer.Title, 12, 0, 20, 28, Inks.Rgb(Inks.Dim));
            if (hover == "minimize") Box(g, 0x33312C, 600, 0, 38, 28);
            if (hover == "close") Box(g, 0x823227, 638, 0, 42, 28);
            Box(g, Inks.Dim, 614, 17, 10, 1);
            using (var pen = new Pen(Inks.Rgb(hover == "close" ? Inks.Bright : Inks.Dim)))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.DrawLine(pen, 654.5f, 9.5f, 663.5f, 18.5f);
                g.DrawLine(pen, 663.5f, 9.5f, 654.5f, 18.5f);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
            }
        }

        List<string> TelegramLines => telegram != null ? Letters.Wrap(telegram, 20, 192) : new List<string> { state.OfferIsApp ? "Вышла" : "Вышло", (state.OfferIsApp ? "версия " : "ядро ") + state.Offer?.Version };
        RectangleF TelegramBox
        {
            get
            {
                // the message grows upwards so as not to cover the buttons on the panel
                var height = telegram != null ? 31 + TelegramLines.Count * 19 + 44 : 75;
                return new RectangleF(14, Math.Min(298, 384 - height), 212, height);
            }
        }

        void PaintBooth(Graphics g)
        {
            if (Bubble != "") PaintBubble(g);
            if (telegram != null || state.Offer != null)
            {
                var b = TelegramBox;
                Box(g, 0x14110F, b.X + 3, b.Y + 3, b.Width, b.Height);
                Box(g, 0xD9CFA8, b.X, b.Y, b.Width, b.Height);
                Letters.Draw(g, "ТЕЛЕГРАММА", b.X + 10, b.Y + 4, 16, 20, Inks.Rgb(Inks.PaperText), 3);
                Box(g, 0x857B58, b.X + 10, b.Y + 24, b.Width - 20, 1);
                var y = b.Y + 31;
                foreach (var line in TelegramLines)
                {
                    Letters.Draw(g, line, b.X + 10, y, 20, 18, Inks.Rgb(Inks.PaperText));
                    y += telegram != null ? 19 : 18;
                }
                var button = spots.FirstOrDefault(s => s.Id == "telegram" || s.Id == "update");
                if (button != null) Button(g, button, telegram != null ? "Понятно" : "Обновить", Inks.Open, Inks.Bright);
            }
            Caption(g, "next", 4, "Попробовать", "другую", NextReady);
            Caption(g, "domains", 82, "Мои", "домены", true);
            Caption(g, "settings", 160, "Настройки", null, true);
        }

        void Caption(Graphics g, string id, float x, string first, string second, bool ready)
        {
            var ink = Inks.Rgb(!ready ? Inks.Faint : hover == id ? 0xFFFFFF : Inks.Light);
            Letters.Centered(g, first, new RectangleF(x, 436, 76, 15), 16, 15, ink);
            if (second != null) Letters.Centered(g, second, new RectangleF(x, 451, 76, 15), 16, 15, ink);
        }

        void PaintBubble(Graphics g)
        {
            var width = (float)Math.Ceiling(Letters.Width(Bubble, 18)) + 18;
            float x = stage.Mine ? 228 - width : 12, y = stage.Mine ? 254 : 260;
            Box(g, 0x14110F, x - 1, y - 1, width + 2, 27);
            Box(g, Inks.Field, x, y, width, 25);
            if (stage.Mine) Shape(g, "M4 0h8v2h-2v2h-2v2h-2v-2h-1v-2h-1z", 190, y + 25, Inks.Field);
            else Shape(g, "M4 6h8v-2h-2v-2h-2v-2h-2v2h-1v2h-1z", x + 40, y - 6, Inks.Field);
            Letters.Draw(g, Bubble, x + 9, y, 18, 23, Inks.Rgb(0x1F1E1B));
        }

        void PaintStamps(Graphics g)
        {
            // the buttons say what will be done, the stamps they leave say what has been done
            void Word(float x, double press, string word, int ink) => Letters.Centered(g, word, new RectangleF(x, DeskY + 23 + (float)press, 128, 36), 24, 36, Inks.Rgb(ink), 0.5f);
            Word(DeskX + 4, stage.Green, "ПРОПУСТИТЬ", Canvas.GreenLook(stage).Text);
            Word(DeskX + 134, stage.Red, RedWord, Canvas.RedLook(stage).Text);
        }

        void PaintJournal(Graphics g)
        {
            const float x = 532, w = 134;
            float y = 180;
            foreach (var line in Letters.Wrap(Head, 24, w))
            {
                Letters.Draw(g, line, x, y, 24, 22, Inks.Rgb(Inks.PaperText));
                y += 22;
            }
            Letters.Draw(g, Letters.Fit(Sub, 19, w), x, y, 19, 22, Inks.Rgb(Inks.PaperSoft));
            Letters.Draw(g, Letters.Fit(Sub2, 19, w), x, y + 22, 19, 22, Inks.Rgb(Inks.PaperSoft));
            SiteLine(g, "YouTube", SiteText(state.YouTube), 268);
            SiteLine(g, "Discord", SiteText(state.Discord), 290);
        }

        static void SiteLine(Graphics g, string name, string text, float y)
        {
            float from = 532 + Letters.Width(name, 20) + 6, to = 660 - Letters.Width(text, 20) - 6;
            Letters.Draw(g, name, 532, y, 20, 22, Inks.Rgb(Inks.PaperText));
            for (var x = (float)Math.Ceiling(from); x < to; x += 2) Box(g, 0x6B6552, x, y + 15, 1, 1);
            Letters.Draw(g, text, to + 6, y, 20, 22, Inks.Rgb(SiteInk(text)));
        }

        void PaintControls(Graphics g)
        {
            if (stage.View == Mode.Searching)
            {
                var total = Math.Max(state.Total, 1);
                for (var i = 0; i < state.Total; i++) Box(g, i + 1 < state.Step ? 0x8A8570 : i + 1 == state.Step ? 0xD0A23E : 0x4A463D, 514 + i % 8 * 20, 366 + i / 8 * 13, 16, 9);
                var y = 366 + (total + 7) / 8 * 13 + 5;
                foreach (var line in Letters.Wrap("Сайты могут ненадолго пропадать", 18, 160))
                {
                    Letters.Draw(g, line, 514, y, 18, 19, Inks.Rgb(0xC9C1A2));
                    y += 19;
                }
                return;
            }
            Letters.Draw(g, "Стратегия", 514, 358, 18, 20, Inks.Rgb(0xB9B08F));
            Box(g, hover == "strategy" ? 0x7C7768 : 0x57534A, 514, 380, 160, 36);
            Box(g, 0x0E0D0B, 515, 381, 158, 34);
            Letters.Draw(g, Letters.Fit(state.Strategy ?? "нет ядра", 20, 122), 525, 380, 20, 36, Inks.Rgb(state.Strategy == null ? Inks.Faint : Inks.Light));
            Shape(g, Arrow, 655, 396, Inks.Dim);
            var hot = stage.View == Mode.Problem;
            Raised(g, spots.First(s => s.Id == "search"), "Подобрать стратегию", hot ? 0x7D5A20 : 0x5F6055, hot ? 0xA98240 : 0x83846F, hot ? 0x563C12 : 0x42433A, 0x0F0E0C, 0xF7F0DA);
        }

        // a raised button: a light edge on top, a dark one at the bottom
        void Raised(Graphics g, Spot s, string text, int body, int high, int low, int edge, int ink)
        {
            var a = s.Area;
            var pressedNow = pressed == s.Id;
            Box(g, edge, a.X, a.Y, a.Width, a.Height);
            Box(g, hover == s.Id ? high : body, a.X + 1, a.Y + 1, a.Width - 2, a.Height - 2);
            if (!pressedNow)
            {
                Box(g, high, a.X + 1, a.Y + 1, a.Width - 2, 1);
                Box(g, low, a.X + 1, a.Bottom - 4, a.Width - 2, 3);
            }
            Letters.Centered(g, text, new RectangleF(a.X, a.Y + (pressedNow ? 1 : 0), a.Width, a.Height - 2), 20, 22, Inks.Rgb(s.Enabled ? ink : 0xB9B49B));
        }

        void Button(Graphics g, Spot s, string text, int body, int ink)
        {
            Box(g, 0x1C1B19, s.Area.X, s.Area.Y, s.Area.Width, s.Area.Height);
            Box(g, hover == s.Id ? 0x4F6B3C : body, s.Area.X + 1, s.Area.Y + 1, s.Area.Width - 2, s.Area.Height - 2);
            Letters.Centered(g, text, s.Area, 20, 22, Inks.Rgb(ink));
        }

        // ---------- sheets ----------

        void PaintSheet(Graphics g)
        {
            // a sheet over the empty desk
            if (page == Page.Settings || page == Page.About)
            {
                Box(g, 0x0B0908, 258, 152, 414, 320);
                Box(g, 0x4F4A3A, 251, 145, 414, 320);
                Box(g, Inks.Paper, 254, 148, 408, 314);
                if (page == Page.About) PaintAbout(g);
                else PaintSettings(g);
            }
            else
            {
                Box(g, 0x0B0908, 280, 154, 368, 314);
                Box(g, Inks.PaperLine, 273, 147, 370, 316);
                Box(g, Inks.Paper, 274, 148, 368, 314);
                if (page == Page.Domains) PaintDomains(g);
                else PaintQuestion(g);
            }
        }

        void Title(Graphics g, string text, float x, bool cross, float crossX = 0)
        {
            Letters.Draw(g, text, x, 154, 26, 32, Inks.Rgb(Inks.PaperText));
            if (cross) Shape(g, Cross, crossX, 164, hover == "back" ? Inks.Shut : Inks.PaperText);
        }

        void PaintSettings(Graphics g)
        {
            Title(g, "Настройки", 270, true, 634);
            Box(g, Inks.PaperLine, 270, 186, 376, 1);
            Box(g, Inks.PaperLine, 457, 199, 1, 212);
            Box(g, Inks.PaperLine, 262, 417, 392, 1);

            Lines(g, "Запускать вместе с Windows", 270, 199, 20, 22, 128, Inks.PaperText);
            Mark(g, 407, 199, shell.Autostart, "autostart");
            var y = Lines(g, "Чинить автоматически", 270, 259, 20, 22, 128, Inks.PaperText);
            Lines(g, "Если всё закрылось, сразу искать новую стратегию", 270, y + 2, 18, 19, 128, Inks.PaperSoft);
            Mark(g, 407, 259, control.Settings.AutoFix, "autofix");
            Lines(g, "Закрывать в трей", 270, 381, 20, 22, 128, Inks.PaperText);
            Mark(g, 407, 379, control.Settings.CloseToTray, "totray");

            Letters.Draw(g, "Обход для игр", 482, 199, 20, 22, Inks.Rgb(Inks.PaperText));
            Sign(g, "gamehelp");
            Pick(g, "game");
            Letters.Draw(g, "Режим YouTube", 482, 267, 20, 22, Inks.Rgb(Inks.PaperText));
            Sign(g, "youtubehelp");
            Pick(g, "youtube");
            var version = control.Core?.Version;
            var when = control.Settings.CoreChecked;
            Letters.Draw(g, version == null ? "Ядра пока нет" : "Ядро " + version, 482, 335, 20, 19, Inks.Rgb(Inks.PaperText));
            Letters.Draw(g, Letters.Fit(checking ? "спрашиваем GitHub" : state.Offer != null ? (state.OfferIsApp ? "вышла программа " : "вышло ") + state.Offer.Version : when == null ? "ещё не проверялось" : "проверено " + (when.Value.Date == DateTime.Today ? "в " + when.Value.ToString("H:mm") : when.Value.ToString("d.MM")), 18, 164), 482, 354, 18, 19, Inks.Rgb(Inks.PaperSoft));
            Raised(g, spots.First(s => s.Id == "check"), checking ? "Проверяем" : state.Offer != null ? "Обновить" : "Проверить", 0x5F6055, 0x90917D, 0x42433A, 0x0F0E0C, 0xF7F0DA);

            Letters.Draw(g, "Журнал", 270, 422, 20, 32, Inks.Rgb(hover == "log" ? 0 : Inks.PaperSoft));
            Letters.Centered(g, "О программе", spots.First(s => s.Id == "about").Area, 20, 32, Inks.Rgb(hover == "about" ? 0 : Inks.PaperSoft));
            Letters.Draw(g, "Удалить программу", 646 - Letters.Width("Удалить программу", 20), 422, 20, 32, Inks.Rgb(hover == "uninstall" ? 0xB0392B : Inks.Shut));
            if (NoteId != null) PaintNote(g);
        }

        static float Lines(Graphics g, string text, float x, float y, float size, float line, float width, int ink)
        {
            foreach (var part in Letters.Wrap(text, size, width))
            {
                Letters.Draw(g, part, x, y, size, line, Inks.Rgb(ink));
                y += line;
            }
            return y;
        }

        void Mark(Graphics g, float x, float y, bool on, string id)
        {
            Box(g, Inks.PaperText, x, y, 26, 26);
            Box(g, hover == id ? 0xF0ECD9 : Inks.Field, x + 1, y + 1, 24, 24);
            Box(g, 0xB5AE92, x + 1, y + 1, 24, 1);
            Box(g, 0xB5AE92, x + 1, y + 1, 1, 24);
            if (!on) return;
            var state = g.Save();
            g.TranslateTransform(x + 3, y + 3);
            g.ScaleTransform(2, 2);
            Shape(g, Tick10, 0, 0, Inks.Open);
            g.Restore(state);
        }

        void Pick(Graphics g, string id)
        {
            var spot = spots.First(s => s.Id == id);
            var a = spot.Area;
            Box(g, Inks.PaperText, a.X, a.Y, a.Width, a.Height);
            Box(g, hover == id ? 0xF0ECD9 : Inks.Field, a.X + 1, a.Y + 1, a.Width - 2, a.Height - 2);
            Letters.Draw(g, Letters.Fit(spot.Value, 20, a.Width - 40), a.X + 11, a.Y, 20, a.Height, Inks.Rgb(spot.Enabled ? Inks.PaperText : Inks.PaperLine));
            Shape(g, Arrow, a.Right - 21, a.Y + 15, 0x524D3E);
        }

        void PaintDomains(Graphics g)
        {
            Title(g, "Мои домены", 290, true, 614);
            Letters.Draw(g, Letters.Fit(domainsError ?? "Эти сайты тоже пропускать, по одному в строке", 18, 336), 290, 186, 18, 22, Inks.Rgb(domainsError != null ? Inks.Shut : Inks.PaperSoft));
            Box(g, Inks.PaperLine, 290, 211, 336, 1);
            Box(g, Inks.PaperLine, 290, 406, 336, 1);
            Raised(g, spots.First(s => s.Id == "save"), "Сохранить", 0x4F6B3C, 0x7C9160, 0x364A28, 0x1C1B19, Inks.Bright);
        }

        void PaintQuestion(Graphics g)
        {
            var y = 158f;
            foreach (var line in Letters.Wrap(question.Title, 26, 336))
            {
                Letters.Draw(g, line, 290, y, 26, 28, Inks.Rgb(Inks.PaperText));
                y += 28;
            }
            Box(g, Inks.PaperLine, 290, y + 5, 336, 1);
            Lines(g, question.Text, 290, y + 16, 20, 23, 336, Inks.PaperText);
            var third = spots.FirstOrDefault(s => s.Id == "third");
            if (third != null)
            {
                Letters.Draw(g, question.Third, 290, third.Area.Y, 20, 32, Inks.Rgb(Inks.Open));
                Box(g, Inks.Open, 290, third.Area.Y + 26, third.Area.Width - 16, 1);
            }
            var yes = spots.First(s => s.Id == "yes");
            if (question.Danger) Raised(g, yes, question.Yes, 0x823227, 0xB0594A, 0x5A1F18, 0x1C1B19, 0xF7EBDA);
            else Raised(g, yes, question.Yes, 0x4F6B3C, 0x7C9160, 0x364A28, 0x1C1B19, Inks.Bright);
            var no = spots.First(s => s.Id == "no");
            Letters.Centered(g, question.No, no.Area, 20, 22, Inks.Rgb(hover == "no" ? 0 : Inks.PaperSoft));
        }

        // ---------- for screen readers ----------

        protected override AccessibleObject CreateAccessibilityInstance() => new Reader(this);

        sealed class Reader : ControlAccessibleObject
        {
            readonly MainWindow window;
            public Reader(MainWindow window) : base(window) => this.window = window;
            public override string Name => Core.Installer.Title;
            public override int GetChildCount() => window.spots.Count + 1 + (window.domains.Visible ? 1 : 0);
            public override AccessibleObject GetChild(int index)
            {
                if (index == 0) return new Item(window, this, null);
                if (index <= window.spots.Count) return new Item(window, this, window.spots[index - 1]);
                return window.domains.Visible ? window.domains.AccessibilityObject : null;
            }
            public override AccessibleObject HitTest(int x, int y)
            {
                var spot = window.At(window.PointToClient(new Point(x, y)));
                return spot == null ? (AccessibleObject)this : new Item(window, this, spot);
            }
        }

        // the first item is the journal, the rest are buttons
        sealed class Item : AccessibleObject
        {
            readonly MainWindow window;
            readonly AccessibleObject parent;
            readonly Spot spot;
            public Item(MainWindow window, AccessibleObject parent, Spot spot) { this.window = window; this.parent = parent; this.spot = spot; }
            public override AccessibleObject Parent => parent;
            public override string Name => spot != null ? spot.Name : string.Join(". ", new[] { window.Head, window.Sub, window.Sub2, "YouTube " + window.SiteText(window.state.YouTube), "Discord " + window.SiteText(window.state.Discord), window.telegram ?? "", window.question?.Text ?? "" }.Where(t => t.Length > 0));
            public override AccessibleRole Role => spot?.Role ?? AccessibleRole.StaticText;
            public override string Value { get => spot != null && IsNote(spot.Id) ? string.Join(" ", window.Note(spot.Id).Select(Plain)) : spot?.Value; set { } }
            public override string DefaultAction => spot == null ? null : "Нажать";
            public override AccessibleStates State => spot == null ? AccessibleStates.ReadOnly : (spot.Enabled ? AccessibleStates.Focusable : AccessibleStates.Unavailable) | (spot.Checked == true ? AccessibleStates.Checked : 0) | (window.focus == spot.Id ? AccessibleStates.Focused : 0);
            public override Rectangle Bounds => window.RectangleToScreen(window.Device(spot?.Area ?? JournalZone));
            public override void DoDefaultAction() { if (spot != null && spot.Enabled) window.BeginInvoke(spot.Act); }
        }
    }
}
