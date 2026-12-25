using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;

namespace PacketsPlease.UI
{
    /// <summary>Drop-down lists and the tray menu in the same colours as the window.</summary>
    static class Menus
    {
        public sealed class Row : ToolStripMenuItem
        {
            public bool Soft;
            public Row(string text, Action act, bool enabled = true) : base(text)
            {
                AutoSize = false;
                Enabled = enabled;
                AccessibleName = text;
                if (act != null) Click += (s, e) => act();
            }
        }

        /// <summary>A card with the state at the top of the tray menu.</summary>
        public sealed class Card : ToolStripItem
        {
            public readonly string Head, Note;
            public Card(string head, string note)
            {
                Head = head;
                Note = note;
                AutoSize = false;
                AccessibleName = head + ". " + note;
                AccessibleRole = AccessibleRole.StaticText;
            }
            public override bool CanSelect => false;
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                var s = ((Look)Owner.Renderer).Scale;
                g.ScaleTransform(s, s);
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                float w = Width / s, h = Height / s;
                g.FillRectangle(Inks.Brush(0x0F0C0A), 9, 9, w - 14, h - 15);
                g.FillRectangle(Inks.Brush(Inks.Paper), 7, 7, w - 14, h - 15);
                Letters.Draw(g, Head, 19, 13, 24, 26, Inks.Rgb(Inks.PaperText));
                Letters.Draw(g, Letters.Fit(Note, 20, w - 38), 19, 39, 20, 22, Inks.Rgb(Inks.PaperSoft));
            }
        }

        public sealed class Look : ToolStripRenderer
        {
            public readonly float Scale;
            public Look(float scale) => Scale = scale;

            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) => e.Graphics.Clear(Inks.Rgb(0x1E1612));
            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
            {
                using (var pen = new Pen(Inks.Rgb(0x6B523C))) e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
            }

            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
            {
                var row = (Row)e.Item;
                if (row.Checked) e.Graphics.FillRectangle(Inks.Brush(0x4F6B3C), new Rectangle(Point.Empty, row.Size));
                else if (row.Selected && row.Enabled) e.Graphics.FillRectangle(Inks.Brush(0x483629), new Rectangle(Point.Empty, row.Size));
                if (row.Checked && row.Selected)
                    using (var pen = new Pen(Inks.Rgb(Inks.Focus))) e.Graphics.DrawRectangle(pen, 0, 0, row.Width - 1, row.Height - 1);
            }

            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                var row = (Row)e.Item;
                var g = e.Graphics;
                var state = g.Save();
                g.ScaleTransform(Scale, Scale);
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                float w = row.Width / Scale, h = row.Height / Scale, left = row.Owner is ContextMenuStrip tray && tray.Tag == null ? 14 : 36;
                Letters.Draw(g, Letters.Fit(row.Text, 20, w - left - 12), left, 0, 20, h, Inks.Rgb(!row.Enabled ? 0x8B8069 : row.Checked || row.Selected ? Inks.Bright : row.Soft ? 0xB3AA90 : Inks.Light));
                if (row.Checked)
                    using (var pen = new Pen(Inks.Rgb(Inks.Bright), 2)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.DrawLines(pen, new[] { new PointF(13, h / 2), new PointF(16.5f, h / 2 + 3.5f), new PointF(23, h / 2 - 4) }); }
                g.Restore(state);
            }

            protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
            {
                var g = e.Graphics;
                var state = g.Save();
                g.ScaleTransform(Scale, Scale);
                float w = e.Item.Width / Scale, h = e.Item.Height / Scale;
                for (var i = 0; i < 6; i++) g.FillRectangle(Inks.Brush(Inks.Light), w - 18 + i, h / 2 - 5.5f + i, 1, 11 - i * 2);
                g.Restore(state);
            }

            protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) { }
            protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e) => e.Graphics.FillRectangle(Inks.Brush(0x483629), 12 * Scale, e.Item.Height / 2, e.Item.Width - 24 * Scale, Math.Max(1, (float)Math.Floor(Scale)));
        }

        /// <summary>Sets the size of the rows; the width comes from the longest one.</summary>
        public static void Measure(ToolStripDropDown menu, float scale, float least)
        {
            var text = menu.Items.OfType<Row>().Select(r => Letters.Width(r.Text, 20) + 62).DefaultIfEmpty(0).Max();
            var width = (int)(Math.Max(least, text) * scale);
            if (menu is ToolStripDropDownMenu list)
            {
                list.ShowImageMargin = false;
                list.ShowCheckMargin = false;
            }
            menu.Renderer = new Look(scale);
            menu.BackColor = Inks.Rgb(0x1E1612);
            menu.DropShadowEnabled = true;
            // the long list of strategies is denser, so that it fits on a low screen
            var row = menu.Items.Count > 18 ? 26 : 32;
            int height = menu.Padding.Vertical, edge = (int)(4 * scale), last = menu.Items.Count - 1;
            foreach (ToolStripItem item in menu.Items)
            {
                item.AutoSize = false;
                item.Margin = new Padding(1, item == menu.Items[0] ? edge : 0, 1, item == menu.Items[last] ? edge : 0);
                item.Padding = Padding.Empty;
                item.Size = new Size(width, (int)((item is Card ? 71 : item is ToolStripSeparator ? 11 : row) * scale));
                height += item.Height + item.Margin.Vertical;
                if (item is Row more && more.HasDropDownItems) Measure(more.DropDown, scale, 200);
            }
            // we set the size ourselves: Windows Forms adds room for icons, and there are none here
            menu.AutoSize = false;
            menu.Size = new Size(width + 2, height);
        }

        /// <summary>The list of options under a drop-down field.</summary>
        public static ContextMenuStrip Choose(IEnumerable<KeyValuePair<string, string>> options, string current, float scale, float width, Action<string> pick)
        {
            var menu = new ContextMenuStrip { Tag = "список" };
            foreach (var option in options)
                menu.Items.Add(new Row(option.Value, () => pick(option.Key)) { Checked = option.Key == current });
            Measure(menu, scale, width - 2 / scale);
            var checkedRow = menu.Items.OfType<Row>().FirstOrDefault(r => r.Checked);
            if (checkedRow != null) menu.Opened += (s, e) => checkedRow.Select();
            return menu;
        }
    }
}
