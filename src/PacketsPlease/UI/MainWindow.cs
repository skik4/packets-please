using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using PacketsPlease.Core;
using PacketsPlease.Scene;

namespace PacketsPlease.UI
{
    /// <summary>What the window asks the program itself to do.</summary>
    interface IShell
    {
        Controller Control { get; }
        bool Autostart { get; }
        void SetAutostart(bool on);
        void TurnOn();
        void Uninstall();
        void OpenLog();
        void Browse(string url);
        void Leave();
    }

    enum Page { Main, Settings, About, Domains, Question }

    /// <summary>
    /// The booth window. Canvas draws the scene; the texts, paper sheets and buttons on top of it are here.
    /// All coordinates are written for the 100 percent scale.
    /// </summary>
    sealed partial class MainWindow : Form
    {
        const int DeskX = 240, DeskY = 136;

        /// <summary>A place that can be pressed with the mouse or a key.</summary>
        sealed class Spot
        {
            public string Id, Name, Value;
            public RectangleF Area;
            public AccessibleRole Role = AccessibleRole.PushButton;
            public bool Enabled = true;
            public bool? Checked;
            public Action Act;
        }

        /// <summary>A sheet with a question.</summary>
        public sealed class Question
        {
            public string Title, Text, Yes, No = "Отмена", Third;
            public Action OnYes, OnNo, OnThird;
            public bool Danger;
        }

        readonly IShell shell;
        readonly Controller control;
        readonly Stage stage = new Stage();
        readonly Canvas canvas = new Canvas();
        readonly Timer clock = new Timer { Interval = 50 }, minute = new Timer();
        readonly TextBox domains = new TextBox { Multiline = true, BorderStyle = BorderStyle.None, Visible = false, AcceptsReturn = true, AccessibleName = "Мои домены, по одному в строке", BackColor = Inks.Rgb(Inks.Paper), ForeColor = Inks.Rgb(Inks.PaperText), WordWrap = false };
        readonly Dictionary<string, string> drawn = new Dictionary<string, string>();

        Frame frame;
        float scale = 1;
        List<Spot> spots = new List<Spot>();
        string hover, focus, domainsError;
        bool keyboard, checking;
        Page page;
        Question question;
        string telegram;
        Snapshot state;
        DateTime left = DateTime.MinValue;
        Task<bool> lookup;

        /// <summary>Tests: the scene is alive although the window is not on the screen.</summary>
        internal bool Rehearsal;
        internal bool Quiet;
        internal Func<DateTime> Time { set => canvas.Time = value; }
        protected override bool ShowWithoutActivation => Quiet;

        public Page Page => page;
        public Stage Stage => stage;

        public MainWindow(IShell shell)
        {
            this.shell = shell;
            control = shell.Control;
            state = control.State;
            Text = Core.Installer.Title;
            // the taskbar and Alt+Tab take the icon from the window; without it Windows shows a blank one
            using (var icon = typeof(MainWindow).Assembly.GetManifestResourceStream("app.ico")) Icon = new Icon(icon, SystemInformation.IconSize);
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            BackColor = Inks.Rgb(0x15120F);
            KeyPreview = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Opaque, true);
            Controls.Add(domains);
            domains.HandleCreated += (s, e) => FieldFont();
            domains.MouseWheel += (s, e) => SendMessage(domains.Handle, 0xB6, IntPtr.Zero, (IntPtr)(-Math.Sign(e.Delta) * 2));
            clock.Tick += (s, e) => Beat();
            minute.Tick += (s, e) => Strike();
            var screen = System.Windows.Forms.Screen.PrimaryScreen.WorkingArea;
            Rescale(DpiOf(IntPtr.Zero));
            Location = new Point(screen.Left + (screen.Width - Width) / 2, screen.Top + (screen.Height - Height) / 2);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var p = base.CreateParams;
                p.Style |= 0x20000 | 0x80000; // minimising by a click on the taskbar, and the system menu
                p.ClassStyle |= 0x20000; // shadow
                p.ClassStyle &= ~8; // no double clicks: an open list does not notice them and stays open
                return p;
            }
        }

        // ---------- scale ----------

        static float DpiOf(IntPtr window) => (window == IntPtr.Zero ? GetDpiForSystem() : GetDpiForWindow(window)) / 96f;

        public void Rescale(float to)
        {
            scale = to;
            frame?.Dispose();
            frame = new Frame(Canvas.Width, Canvas.Height, scale);
            ClientSize = new Size(frame.Width, frame.Height);
            FieldFont();
            domains.Bounds = Device(new RectangleF(DeskX + 50, 214, 336, 190));
            drawn.Clear();
            Redraw();
            Invalidate();
        }

        IntPtr fieldFont;
        void FieldFont()
        {
            if (!domains.IsHandleCreated) return;
            var old = fieldFont;
            fieldFont = Letters.ForField((int)Math.Round(20 * scale));
            SendMessage(domains.Handle, 0x30, fieldFont, (IntPtr)1);
            if (old != IntPtr.Zero) DeleteObject(old);
        }

        Rectangle Device(RectangleF r) => Rectangle.FromLTRB((int)Math.Floor(r.Left * scale), (int)Math.Floor(r.Top * scale), (int)Math.Ceiling(r.Right * scale), (int)Math.Ceiling(r.Bottom * scale));

        // ---------- state ----------

        /// <summary>A new snapshot from the program. Called only on the window thread.</summary>
        public void Apply(Snapshot now)
        {
            state = now;
            stage.Refusal = now.YouTube != SiteState.Open && now.Discord != SiteState.Open ? "Всё закрыто." : now.YouTube != SiteState.Open ? "YouTube закрыт." : "Discord закрыт.";
            if (now.Mode == Mode.Searching && now.Total == 0) stage.Forget();
            if (Visible || Rehearsal) stage.Set(now.Mode);
            Wake();
        }

        public void PaperLaid(string name, int number, int total) { stage.Lay(name, number, total); Wake(); }
        public void PaperJudged(bool fits) { stage.Judge(fits); Wake(); }

        /// <summary>A short message in the booth. An empty string removes it.</summary>
        public void Tell(string text)
        {
            telegram = text;
            Wake();
        }

        public void Ask(Question what)
        {
            question = what;
            Turn(Page.Question);
        }

        public void Turn(Page to)
        {
            if (to != Page.Question) question = null;
            page = to;
            Opened?.Close();
            focus = null;
            domainsError = null;
            if (to == Page.Domains) domains.Text = string.Join("\r\n", control.Core?.Domains ?? new string[0]);
            domains.Visible = to == Page.Domains;
            if (domains.Visible) { domains.Focus(); domains.Select(domains.TextLength, 0); }
            else Focus();
            Wake();
        }

        void Wake()
        {
            Redraw();
            if (Visible && WindowState != FormWindowState.Minimized && stage.Moving && !clock.Enabled) clock.Start();
            if (Visible && WindowState != FormWindowState.Minimized && !minute.Enabled) Wind();
        }

        // the clock on the counter goes on while the scene stands still: one repaint at the start of every minute
        void Wind()
        {
            var now = DateTime.Now;
            minute.Interval = 60050 - now.Second * 1000 - now.Millisecond;
            minute.Start();
        }

        internal void Strike()
        {
            if (!clock.Enabled) Redraw();
            Wind();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible) Resume();
            else { clock.Stop(); minute.Stop(); Opened?.Close(); }
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (WindowState == FormWindowState.Minimized) { clock.Stop(); minute.Stop(); }
            else if (Visible && !clock.Enabled) Resume();
        }

        // the scene stood still while the window was hidden: show the current state at once
        void Resume()
        {
            if (stage.Target != control.State.Mode || !stage.Moving)
            {
                state = control.State;
                stage.Calm = !Animations();
                stage.Jump(state.Mode);
            }
            left = DateTime.UtcNow;
            Wake();
        }

        static bool Animations() => !SystemParametersInfo(0x1042, 0, out var on, 0) || on;

        /// <summary>One tick of the animation.</summary>
        internal void Beat()
        {
            // the window is in the background: everyone stands still until someone looks at it
            stage.Resting = !Rehearsal && ActiveForm != this && !Bounds.Contains(Cursor.Position) && DateTime.UtcNow - left > TimeSpan.FromSeconds(30);
            if (!stage.Resting && ActiveForm == this) left = DateTime.UtcNow;
            stage.Tick();
            if (!stage.Moving) clock.Stop();
            Redraw();
        }

        protected override void OnActivated(EventArgs e) { base.OnActivated(e); Touch(); }

        // someone has come back to the window: the scene goes on
        void Touch()
        {
            left = DateTime.UtcNow;
            stage.Resting = false;
            Wake();
        }

        // ---------- repainting ----------

        static readonly RectangleF TitleZone = new RectangleF(0, 0, 680, 28), BoothZone = new RectangleF(0, 136, 240, 340), StampZone = new RectangleF(240, 136, 270, 144),
            JournalZone = new RectangleF(524, 172, 148, 150), ControlZone = new RectangleF(508, 350, 172, 126), SheetZone = new RectangleF(240, 136, 440, 340);

        bool Main => page == Page.Main;
        Page laid;
        Question asked;

        void Redraw()
        {
            if (frame == null) return;
            bool settled = stage.View != Mode.Checking && stage.View != Mode.Searching;
            canvas.Compose(stage, settled && state.YouTube == SiteState.Open, settled && state.Discord == SiteState.Open, Main);
            var changed = frame.Take(canvas.Pixels);
            if (!changed.IsEmpty) Invalidate(changed);
            Arrange();

            // a sheet is wider than the parts of the desk under it, so the whole window is repainted when it changes
            if (laid != page || asked != question)
            {
                laid = page;
                asked = question;
                Invalidate();
            }
            var ring = (keyboard ? focus : "") + "|" + hover + "|" + pressed;
            // the parts are separated, otherwise "ALT1" with step 15 cannot be told from "ALT11" with step 5
            string Look(params object[] parts) => string.Join("|", parts);
            Zone("title", TitleZone, ring);
            Zone("booth", BoothZone, Look(ring, Bubble, stage.Mine, telegram, state.Offer?.Version, state.OfferIsApp, NextReady));
            Zone("stamps", StampZone, Look(ring, page, stage.Green, stage.Red, stage.View, stage.Refusing));
            Zone("journal", JournalZone, Look(page, Head, Sub, Sub2, SiteText(state.YouTube), SiteText(state.Discord)));
            Zone("controls", ControlZone, Look(ring, page, stage.View, state.Strategy, state.Step, state.Total));
            if (!Main) Zone("sheet", SheetZone, Look(ring, shell.Autostart, control.Settings.AutoFix, control.Settings.CloseToTray, domainsError, control.Core?.Version, checking, control.Settings.CoreChecked, DateTime.Today, state.Update?.Version, state.NewApp?.Version, state.Offer == null, state.Download == null, control.Core?.Game, control.Core?.YoutubeMode));
        }

        void Zone(string name, RectangleF area, string look)
        {
            if (drawn.TryGetValue(name, out var was) && was == look) return;
            drawn[name] = look;
            Invalidate(Device(area));
            if (name == "journal" && IsHandleCreated) AccessibilityNotifyClients(AccessibleEvents.NameChange, 0);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
            g.DrawImage(frame.Picture, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel);
            g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceOver;
            Overlay(g, e.ClipRectangle);
        }

        /// <summary>Draws the window into a picture: for tests and screenshots.</summary>
        public Bitmap Picture()
        {
            var picture = new Bitmap(frame.Width, frame.Height);
            using (var g = Graphics.FromImage(picture))
            {
                g.DrawImageUnscaled(frame.Picture, 0, 0);
                Overlay(g, new Rectangle(0, 0, frame.Width, frame.Height));
            }
            if (domains.Visible) domains.DrawToBitmap(picture, domains.Bounds);
            return picture;
        }

        void Overlay(Graphics g, Rectangle clip)
        {
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            g.ScaleTransform(scale, scale);
            bool Dirty(RectangleF zone) => Device(zone).IntersectsWith(clip);
            if (Dirty(TitleZone)) PaintTitle(g);
            if (Dirty(BoothZone)) PaintBooth(g);
            if (Main && Dirty(StampZone)) PaintStamps(g);
            if (Main && Dirty(JournalZone)) PaintJournal(g);
            if (Main && Dirty(ControlZone)) PaintControls(g);
            if (!Main && Dirty(SheetZone)) PaintSheet(g);
            var spot = keyboard ? spots.FirstOrDefault(s => s.Id == focus) : null;
            if (spot != null) using (var pen = new Pen(Inks.Rgb(Inks.Focus), 2)) g.DrawRectangle(pen, spot.Area.X + 1, spot.Area.Y + 1, spot.Area.Width - 2, spot.Area.Height - 2);
        }

        static void Box(Graphics g, int color, float x, float y, float w, float h) => g.FillRectangle(Inks.Brush(color), x, y, w, h);

        // a shape made of whole dots, as in the prototype
        static void Shape(Graphics g, string path, float x, float y, int color)
        {
            var pixels = new int[24 * 24];
            Shapes.Fill(pixels, 24, 24, path, 0, 0, color);
            for (var j = 0; j < 24; j++)
                for (var i = 0; i < 24; i++)
                    if (pixels[j * 24 + i] != 0) Box(g, color, x + i, y + j, 1, 1);
        }

        // ---------- mouse ----------

        internal Point Middle(string id)
        {
            var a = spots.First(s => s.Id == id).Area;
            return new Point((int)((a.X + a.Width / 2) * scale), (int)((a.Y + a.Height / 2) * scale));
        }
        internal string[] Buttons => spots.Where(s => s.Enabled).Select(s => s.Id).ToArray();
        internal string Focus1 => focus;
        internal TextBox DomainsBox => domains;
        internal string Telegram => telegram;
        internal string[] Words => new[] { Head, Sub, Sub2, SiteText(state.YouTube), SiteText(state.Discord), domainsError };

        Spot At(Point p) => spots.LastOrDefault(s => s.Area.Contains(p.X / scale, p.Y / scale));

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var spot = At(e.Location);
            var active = spot != null && spot.Enabled;
            Cursor = !active ? Cursors.Default : IsNote(spot.Id) ? Cursors.Help : Cursors.Hand;
            var now = active ? spot.Id : null;
            if (now == hover) return;
            hover = now;
            Redraw();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hover == null) return;
            hover = null;
            Redraw();
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Touch(); }

        string pressed;
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            keyboard = false;
            pressed = e.Button == MouseButtons.Left ? At(e.Location)?.Id : null;
            // the same press has already closed the list under the field: do not open it again
            if (pressed != null && pressed == closedList && closedBy == GetMessageTime()) pressed = null;
            closedList = null;
            Redraw();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            var spot = At(e.Location);
            var same = spot != null && spot.Id == pressed;
            pressed = null;
            Redraw();
            if (!same || !spot.Enabled) return;
            focus = spot.Id;
            spot.Act();
        }

        // ---------- keyboard ----------

        protected override bool ProcessCmdKey(ref Message message, Keys keys)
        {
            switch (keys)
            {
                case Keys.Tab:
                case Keys.Shift | Keys.Tab:
                    NextSpot(keys == Keys.Tab ? 1 : -1);
                    return true;
                case Keys.Escape:
                    // Esc never exits the program: an accidental press must not turn the bypass off
                    if (!Main) Back(); else if (control.Settings.CloseToTray) Hide();
                    return true;
                case Keys.Enter:
                case Keys.Space:
                    if (domains.Focused) break;
                    var spot = spots.FirstOrDefault(s => s.Id == focus);
                    if (spot != null && spot.Enabled) spot.Act();
                    return true;
                case Keys.Control | Keys.Enter:
                    if (page == Page.Domains) SaveDomains();
                    return true;
            }
            return base.ProcessCmdKey(ref message, keys);
        }

        void NextSpot(int by)
        {
            var order = spots.Where(s => s.Enabled && s.Role != AccessibleRole.StaticText).ToList();
            if (page == Page.Domains) order.Insert(0, new Spot { Id = "text" });
            if (order.Count == 0) return;
            var at = domains.Focused ? 0 : order.FindIndex(s => s.Id == focus);
            focus = order[((at < 0 ? (by > 0 ? 0 : order.Count - 1) : at + by) + order.Count) % order.Count].Id;
            keyboard = true;
            if (focus == "text") domains.Focus();
            else if (domains.Focused) ActiveControl = null;
            Redraw();
            var index = spots.FindIndex(s => s.Id == focus);
            if (index >= 0) AccessibilityNotifyClients(AccessibleEvents.Focus, index + 1);
        }

        void Back()
        {
            var asked = question;
            Turn(page == Page.About ? Page.Settings : Page.Main);
            asked?.OnNo?.Invoke();
        }

        // ---------- a window without a border ----------

        protected override void WndProc(ref Message m)
        {
            const int hitTest = 0x84, dpiChanged = 0x2E0, command = 0x112, maximize = 0xF030;
            // the scene has one size: neither a double click on the title nor the keys maximise the window
            if (m.Msg == command && ((int)(long)m.WParam & 0xFFF0) == maximize) return;
            if (m.Msg == dpiChanged)
            {
                var to = (Rect)Marshal.PtrToStructure(m.LParam, typeof(Rect));
                Location = new Point(to.Left, to.Top);
                Rescale(((int)m.WParam & 0xFFFF) / 96f);
                return;
            }
            base.WndProc(ref m);
            if (m.Msg != hitTest || (int)m.Result != 1) return;
            var p = PointToClient(new Point(unchecked((short)(long)m.LParam), unchecked((short)((long)m.LParam >> 16))));
            if (p.Y < TitleZone.Height * scale && At(p) == null) m.Result = (IntPtr)2;
        }

        // the close button and Alt+F4 hide the window to the tray; a request to close from Task Manager ends the whole program;
        // do not hold up a Windows shutdown
        void CloseButton()
        {
            if (control.Settings.CloseToTray) Hide(); else shell.Leave();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                CloseButton();
            }
            else if (e.CloseReason != CloseReason.WindowsShutDown)
            {
                e.Cancel = true;
                shell.Leave();
            }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                clock.Dispose();
                minute.Dispose();
                Opened?.Dispose();
                frame?.Dispose();
                frame = null;
                if (fieldFont != IntPtr.Zero) DeleteObject(fieldFont);
            }
            base.Dispose(disposing);
        }

#pragma warning disable 649 // filled in by Windows itself
        struct Rect { public int Left, Top, Right, Bottom; }
#pragma warning restore 649
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr window);
        [DllImport("user32.dll")] static extern uint GetDpiForSystem();
        [DllImport("user32.dll")] static extern int GetMessageTime();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr window, int message, IntPtr w, IntPtr l);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr item);
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(int action, int size, [MarshalAs(UnmanagedType.Bool)] out bool value, int flags);
    }
}
