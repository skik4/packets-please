using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using PacketsPlease.UI;

namespace PacketsPlease.Tests
{
    /// <summary>
    /// A real mouse: the cursor moves by itself for a couple of seconds and the window comes to the front.
    /// Only on request, with only=MouseTests: better not to press anything on the computer during that time.
    /// </summary>
    [Alone, Asked]
    static class MouseTests
    {
        sealed class Spy : IMessageFilter
        {
            public readonly List<string> Seen = new List<string>();
            public void Say(string what) => Seen.Add(Environment.TickCount % 100000 + " [" + GetMessageTime() % 100000 + "] " + what);
            public bool PreFilterMessage(ref Message m)
            {
                if (m.Msg == 0x201 || m.Msg == 0x202 || m.Msg == 0x203) Say("message 0x" + m.Msg.ToString("X") + " to window " + m.HWnd);
                return false;
            }
        }

        static async Task Press(MainWindow window, string id)
        {
            var at = window.PointToScreen(window.Middle(id));
            SetCursorPos(at.X, at.Y);
            await Task.Delay(60);
            Check.That(WindowFromPoint(at) == window.Handle, "another window is under the cursor, not pressing");
            mouse_event(2, 0, 0, 0, IntPtr.Zero);
            await Task.Delay(70);
            mouse_event(4, 0, 0, 0, IntPtr.Zero);
            await Task.Delay(260);
        }

        [Test("real clicks on the field: open, close, open, close, starting with the very first one")]
        public static void Toggle() => LiveTests.Live(async r =>
        {
            var spy = new Spy();
            GetCursorPos(out var was);
            Application.AddMessageFilter(spy);
            r.Window.MouseDown += (s, e) => spy.Say("the click reached the window");
            try
            {
                r.Window.Quiet = false;
                r.Window.TopMost = true;
                r.Window.Location = new Point(300, 200);
                r.Window.Activate();
                await Task.Delay(300);
                var shown = new List<bool>();
                ContextMenuStrip known = null;
                foreach (var id in new[] { "strategy", "strategy", "strategy", "strategy", "settings", "game", "game", "game", "game", "youtube", "youtube", "back" })
                {
                    spy.Say("--- " + id);
                    await Press(r.Window, id);
                    var menu = r.Window.Opened;
                    if (menu != known)
                    {
                        known = menu;
                        spy.Say("a new list");
                        menu.Closed += (s, e) => spy.Say("the list closed: " + e.CloseReason);
                    }
                    if (id != "settings" && id != "back") shown.Add(menu.Visible);
                }
                Check.Same("YnYnYnYnYn", string.Concat(shown.Select(s => s ? "Y" : "n")), "whether the list is open after each click:");
            }
            finally { foreach (var line in spy.Seen) Suite.Line("         " + line); Application.RemoveMessageFilter(spy); SetCursorPos(was.X, was.Y); }
        });

        [DllImport("user32.dll")] static extern int GetMessageTime();
        [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out Point at);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point at);
        [DllImport("user32.dll")] static extern void mouse_event(int what, int x, int y, int data, IntPtr extra);
    }
}
