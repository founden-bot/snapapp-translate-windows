using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SnapAppWindows
{
    /// <summary>
    /// The translation over the picture: each text in the place, the size and the colours of the one it translates. Clicks go
    /// through it to what is under it, it never takes the keyboard, and Windows leaves it out of pictures of the screen, so
    /// the next reading sees what is under it.
    /// </summary>
    internal sealed class Overlay : Form
    {
        internal sealed class Piece { public Rectangle Box; public float Size; public string Text; public Color Back, Ink; public bool Middle; }
        private static readonly Color nothing = Color.FromArgb(1, 2, 3); // what this window does not draw is not there
        private readonly string family; private readonly bool leftward;
        private List<Piece> pieces = new List<Piece>();
        /// <summary>Whether pictures of the screen leave it out. Windows 10 before version 2004 cannot; then it steps aside for each one.</summary>
        public bool Unseen { get; private set; }

        /// <summary>How much of the translation a rectangle of the screen would stand over.</summary>
        public long Under(Rectangle there) => pieces.Sum(p => { var both = Rectangle.Intersect(there, new Rectangle(p.Box.X + Left, p.Box.Y + Top, p.Box.Width, p.Box.Height)); return (long)both.Width * both.Height; });

        public Overlay(Rectangle at, string to)
        {
            family = Family(to); leftward = to == "ar"; Text = App.Name;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; AutoScaleMode = AutoScaleMode.None; StartPosition = FormStartPosition.Manual; Bounds = at;
            DoubleBuffered = true; BackColor = nothing; TransparencyKey = nothing;
        }

        private static string Family(string to) { switch (to) { case "ja": return "Yu Gothic UI"; case "zh-Hans": return "Microsoft YaHei UI"; case "zh-Hant": return "Microsoft JhengHei UI"; case "ko": return "Malgun Gothic"; case "th": return "Leelawadee UI"; default: return "Segoe UI"; } }

        protected override bool ShowWithoutActivation => true;
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x80000 | 0x20 | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST; return p; } }
        protected override void WndProc(ref Message m) { if (m.Msg == 0x02E0) return; if (m.Msg == 0x84) { m.Result = (IntPtr)(-1); return; } base.WndProc(ref m); }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Unseen = App.Setting("SHOW") == null && Environment.OSVersion.Version.Build >= 19041 && Native.SetWindowDisplayAffinity(Handle, Native.WDA_EXCLUDEFROMCAPTURE); }

        public void Put(List<Engine.Block> blocks)
        {
            var now = Lay(blocks, ClientSize, family, leftward);
            if (now.Count == pieces.Count && now.Zip(pieces, (a, b) => a.Text == b.Text && a.Box == b.Box && a.Back == b.Back).All(same => same)) return;
            pieces = now; Invalidate();
        }

        private const TextFormatFlags Plain = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
        /// <summary>
        /// Where each translation goes. It gets the room of the text it translates; where it is longer, a single row runs on to
        /// the right as far as nothing else stands there, then its letters get smaller, and at last it takes more rows.
        /// </summary>
        internal static List<Piece> Lay(List<Engine.Block> blocks, Size all, string family, bool leftward = false)
        {
            var out_ = new List<Piece>();
            foreach (var b in blocks)
            {
                int pad = Math.Max(2, (int)(b.Tall * 0.1)); var box = Rectangle.Intersect(Rectangle.Inflate(b.At, pad, Math.Max(1, pad / 2)), new Rectangle(Point.Empty, all));
                if (box.Width < 4 || box.Height < 4) continue;
                int right = all.Width;
                foreach (var o in blocks) if (o != b && o.At.X >= b.At.Right - 2 && o.At.Y < box.Bottom && o.At.Bottom > box.Y) right = Math.Min(right, o.At.X - 4);
                float size = (float)Math.Max(10, b.Tall * 0.72), least = Math.Max(10, size * 0.62f); Rectangle at = box; bool fits = false;
                for (; ; size = Math.Max(least, size * 0.93f))
                {
                    using (var font = new Font(family, size, GraphicsUnit.Pixel))
                    {
                        var need = TextRenderer.MeasureText(b.Said, font, new Size(box.Width - 2 * pad, int.MaxValue), Plain | TextFormatFlags.WordBreak);
                        if (need.Height <= box.Height + 2 && need.Width <= box.Width - 2 * pad + 1) { at = box; fits = true; }
                        else if (b.Rows == 1 && !b.Upright)
                        {
                            var row = TextRenderer.MeasureText(b.Said, font, Size.Empty, Plain | TextFormatFlags.SingleLine);
                            if (row.Width + 2 * pad <= right - box.X && row.Height <= box.Height + pad * 3) { at = new Rectangle(box.X, box.Y, row.Width + 2 * pad + 2, Math.Max(box.Height, row.Height)); fits = true; }
                        }
                        if (!fits && size <= least)
                        {
                            int wide = b.Upright ? box.Width : Math.Max(box.Width, Math.Min(right - box.X, (int)(box.Width * 1.5)));
                            need = TextRenderer.MeasureText(b.Said, font, new Size(wide - 2 * pad, int.MaxValue), Plain | TextFormatFlags.WordBreak);
                            int high = Math.Max(box.Height, need.Height + pad); at = new Rectangle(box.X, Math.Max(0, Math.Min(box.Y, all.Height - high)), Math.Max(wide, need.Width + 2 * pad), high); fits = true;
                        }
                    }
                    if (fits) break;
                }
                out_.Add(new Piece { Box = at, Size = size, Text = b.Said, Back = Not(b.Back), Ink = Not(b.Ink), Middle = b.Upright });
            }
            return out_;
        }
        private static Color Not(Color c) => c.ToArgb() == nothing.ToArgb() ? Color.FromArgb(3, 3, 3) : c;

        protected override void OnPaint(PaintEventArgs e) => Paint(e.Graphics, pieces, family, leftward);

        private static void Paint(Graphics pen, List<Piece> pieces, string family, bool leftward)
        {
            pen.Clear(nothing); pen.SmoothingMode = SmoothingMode.None;
            foreach (var p in pieces) Look.Fill(pen, p.Box, Math.Min(5, p.Box.Height / 5f), p.Back); // all of them first: a patch never lies on the words next to it
            foreach (var p in pieces)
            {
                int pad = Math.Max(2, (int)(p.Size * 0.14));
                using (var font = new Font(family, p.Size, GraphicsUnit.Pixel))
                {
                    var how = Plain | TextFormatFlags.WordBreak | (p.Middle ? TextFormatFlags.HorizontalCenter : leftward ? TextFormatFlags.Right | TextFormatFlags.RightToLeft : TextFormatFlags.Left);
                    var inner = Rectangle.Inflate(p.Box, -pad, 0); int high = TextRenderer.MeasureText(pen, p.Text, font, new Size(inner.Width, int.MaxValue), how).Height;
                    TextRenderer.DrawText(pen, p.Text, font, new Rectangle(inner.X, inner.Y + Math.Max(0, (inner.Height - high) / 2), inner.Width + pad, high + 2), p.Ink, p.Back, how);
                }
            }
        }

        /// <summary>The same translation as a picture that is clear wherever there is no text, for a program that lays it over its own.</summary>
        internal static byte[] Png(List<Engine.Block> blocks, Size all, string to) => Clear(all, pen => Paint(pen, Lay(blocks, all, Family(to), to == "ar"), Family(to), to == "ar"));

        /// <summary>One sentence of the app's own as such a picture, at the head of the game: RetroArch shows no message a service sends, only its picture.</summary>
        internal static byte[] Note(string words, Size all, Rectangle at) => Clear(all, pen =>
        {
            pen.Clear(nothing); pen.SmoothingMode = SmoothingMode.None; float size = Math.Max(11, at.Height * 0.042f); int pad = (int)(size * 0.8);
            using (var font = new Font("Segoe UI", size, GraphicsUnit.Pixel))
            {
                var how = Plain | TextFormatFlags.WordBreak | TextFormatFlags.HorizontalCenter; var need = TextRenderer.MeasureText(pen, words, font, new Size((int)(at.Width * 0.9) - 2 * pad, int.MaxValue), how);
                var box = new Rectangle(at.X + (at.Width - need.Width) / 2 - pad, at.Y + (int)size, need.Width + 2 * pad, need.Height + pad); Color back = Color.FromArgb(18, 24, 38);
                Look.Fill(pen, box, size * 0.5f, back); TextRenderer.DrawText(pen, words, font, Rectangle.Inflate(box, -pad, -pad / 2), Color.White, back, how);
            }
        });

        private static byte[] Clear(Size all, Action<Graphics> paint)
        {
            using (var picture = new Bitmap(all.Width, all.Height, PixelFormat.Format32bppRgb))
            {
                using (var pen = Graphics.FromImage(picture)) paint(pen);
                var bits = picture.LockBits(new Rectangle(Point.Empty, all), ImageLockMode.ReadWrite, PixelFormat.Format32bppRgb); var points = new int[all.Width * all.Height];
                Marshal.Copy(bits.Scan0, points, 0, points.Length); int clear = nothing.ToArgb() & 0xFFFFFF;
                for (int i = 0; i < points.Length; i++) { int c = points[i] & 0xFFFFFF; points[i] = c == clear ? 0 : c | unchecked((int)0xFF000000); }
                picture.UnlockBits(bits);
                using (var seen = new Bitmap(all.Width, all.Height, PixelFormat.Format32bppArgb)) using (var file = new MemoryStream())
                {
                    bits = seen.LockBits(new Rectangle(Point.Empty, all), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb); Marshal.Copy(points, 0, bits.Scan0, points.Length); seen.UnlockBits(bits);
                    seen.Save(file, ImageFormat.Png); return file.ToArray();
                }
            }
        }
    }
}
