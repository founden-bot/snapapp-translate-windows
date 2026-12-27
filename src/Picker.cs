using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace SnapAppWindows
{
    /// <summary>The screen held still, on every screen at once, to pick the part that is translated: drag over it, or click a window.</summary>
    internal sealed class Picker : Form
    {
        /// <summary>The part of the screen, or nothing when someone thought better of it.</summary>
        public event Action<Rectangle> Chosen;

        private readonly Canvas still, dim, shown; private readonly Rectangle desk = Desk.All; private readonly List<Rectangle> windows = Desk.Windows(); private readonly Spoken spoken;
        private Rectangle picked, over; private Point down; private bool dragging, moved, ended;
        private double scale = 1; private Font letters;

        public Picker()
        {
            still = new Canvas(desk.Width, desk.Height); still.Take(desk.Location); dim = still.Dimmed(); shown = new Canvas(desk.Width, desk.Height);
            Text = Words.Get("appShort"); spoken = new Spoken(this, () => Words.Get("pickHint"), () => Enumerable.Empty<Spoken.Part>());
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; AutoScaleMode = AutoScaleMode.None; StartPosition = FormStartPosition.Manual; Bounds = desk; Cursor = Cursors.Cross; KeyPreview = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true); SetStyle(ControlStyles.OptimizedDoubleBuffer, false);
            Fit(); over = Under(Inside(Cursor.Position)); Draw(new Rectangle(Point.Empty, desk.Size));
        }

        /// <summary>That part as it was when the picking began.</summary>
        public Canvas Part(Rectangle part) { var some = new Canvas(part.Width, part.Height); Native.BitBlt(some.Dc, 0, 0, part.Width, part.Height, still.Dc, part.X - desk.X, part.Y - desk.Y, Native.SRCCOPY); return some; }

        private Point Inside(Point screen) => new Point(screen.X - desk.X, screen.Y - desk.Y);
        private int S(double points) => (int)Math.Round(points * scale);
        private void Fit() { Desk.ScreenAt(Cursor.Position, out var now); if (letters != null && now == scale) return; scale = now; letters?.Dispose(); letters = Look.Letters(scale, 13); }

        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST; return p; } }
        protected override void WndProc(ref Message m) { if (m.Msg == 0x02E0 || spoken?.Answer(ref m) == true) return; base.WndProc(ref m); }
        protected override void OnShown(EventArgs e) { base.OnShown(e); Bounds = desk; Activate(); Native.SetForegroundWindow(Handle); spoken.Changed(); }
        // Another program that comes in front ends it; a held screen nobody can leave is worse than none.
        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); if (Visible) End(Rectangle.Empty); }
        private void End(Rectangle part) { if (ended) return; ended = true; if (!part.IsEmpty) part.Offset(desk.Location); Chosen?.Invoke(part); }

        private Rectangle Under(Point p)
        {
            var at = new Point(p.X + desk.X, p.Y + desk.Y); var screen = Desk.ScreenAt(at, out _); var r = windows.FirstOrDefault(w => w.Contains(at));
            r = r.IsEmpty ? screen : Rectangle.Intersect(r, desk); r.Offset(-desk.X, -desk.Y); return r;
        }

        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Right) End(Rectangle.Empty); else if (e.Button == MouseButtons.Left) { down = e.Location; dragging = true; moved = false; } }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            var old = Covered();
            if (dragging)
            {
                if (!moved && Math.Abs(e.X - down.X) < 4 && Math.Abs(e.Y - down.Y) < 4) return;
                moved = true; over = Rectangle.Empty; picked = Rectangle.Intersect(Rectangle.FromLTRB(Math.Min(down.X, e.X), Math.Min(down.Y, e.Y), Math.Max(down.X, e.X), Math.Max(down.Y, e.Y)), new Rectangle(Point.Empty, desk.Size));
                Redraw(old); return;
            }
            var now = Under(e.Location); if (now != over) { over = now; Fit(); Redraw(old); }
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || !dragging) return;
            dragging = false; if (!moved) picked = Under(e.Location);
            if (picked.Width < 16 || picked.Height < 10) { var old = Covered(); picked = Rectangle.Empty; over = Under(e.Location); Redraw(old); return; }
            End(picked);
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            if (key == Keys.Escape) { End(Rectangle.Empty); return true; }
            if (key == Keys.Enter) { End(over.IsEmpty ? picked : over); return true; }
            return base.ProcessCmdKey(ref msg, key);
        }

        private Rectangle Covered() { var all = over.IsEmpty ? picked : over; if (!all.IsEmpty) all = Rectangle.Inflate(all, S(6), S(6)); return Rectangle.Union(all, Hint()); }
        private void Redraw(Rectangle old) { var both = Rectangle.Intersect(Rectangle.Union(old, Covered()), new Rectangle(Point.Empty, desk.Size)); if (both.IsEmpty) return; Draw(both); Invalidate(both); Update(); }
        private void Draw(Rectangle part)
        {
            shown.From(dim, part); var light = over.IsEmpty ? picked : over; if (!light.IsEmpty) shown.From(still, light);
            using (var pen = Graphics.FromHdc(shown.Dc))
            {
                pen.SetClip(part);
                if (!light.IsEmpty) using (var line = new Pen(Look.Blue, Math.Max(2, S(2)))) pen.DrawRectangle(line, light.X - 1, light.Y - 1, light.Width + 1, light.Height + 1);
                var hint = Hint(); if (hint.IsEmpty) return;
                pen.SmoothingMode = SmoothingMode.AntiAlias; Look.Fill(pen, hint, hint.Height / 2f, Color.FromArgb(236, Look.Ink)); TextRenderer.DrawText(pen, Words.Get("pickHint"), letters, hint, Color.White, Look.Middle);
            }
        }
        private Rectangle Hint()
        {
            if (dragging && moved) return Rectangle.Empty;
            var screen = Desk.ScreenAt(Cursor.Position, out _); screen.Offset(-desk.X, -desk.Y); int w = Look.Width(Words.Get("pickHint"), letters) + S(36), h = S(36);
            return new Rectangle(screen.X + (screen.Width - w) / 2, screen.Y + S(28), w, h);
        }
        protected override void OnPaint(PaintEventArgs e) { var dc = e.Graphics.GetHdc(); try { shown.Show(dc, e.ClipRectangle); } finally { e.Graphics.ReleaseHdc(dc); } }
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void Dispose(bool all) { if (all) { still.Dispose(); dim.Dispose(); shown.Dispose(); letters?.Dispose(); } base.Dispose(all); }

        /// <summary>Where a bar goes: under the part, else above it, else inside its foot; always whole on the screen.</summary>
        internal static Point Place(Rectangle part, Size bar, Rectangle screen, int gap)
        {
            int x = Math.Max(screen.Left + gap, Math.Min(screen.Right - bar.Width - gap, part.X + (part.Width - bar.Width) / 2)), y = part.Bottom + gap;
            if (y + bar.Height > screen.Bottom) y = part.Top - gap - bar.Height;
            if (y < screen.Top) y = Math.Min(part.Bottom, screen.Bottom) - bar.Height - gap;
            return new Point(x, y);
        }
    }
}
