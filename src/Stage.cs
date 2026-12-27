using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace SnapAppWindows
{
    /// <summary>
    /// Where the game stands in RetroArch's window. RetroArch up to 1.22 lays an answer over its whole window, the black bars
    /// next to the game included, and does not say where the game is; so the app looks, and draws the answer for the window.
    /// From April 28, 2026 on it lays an answer over the game alone (libretro/RetroArch, pull request 18986).
    /// </summary>
    internal static class Stage
    {
        private delegate bool Each(IntPtr hwnd, IntPtr extra);
        [DllImport("user32.dll")] private static extern bool EnumWindows(Each each, IntPtr extra);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hwnd, out Native.RECT value);
        [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr hwnd, ref Point at);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint process);
        [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, uint process);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "QueryFullProcessImageNameW")] private static extern bool NameOf(IntPtr process, uint how, StringBuilder name, ref uint length);

        private static readonly DateTime fits = new DateTime(2026, 4, 28);
        private static Size window, frame; private static Rectangle found; private static IntPtr whose; private static bool old, sure;

        /// <summary>The size of the picture to answer with and where in it the game is; empty when no RetroArch window is there to ask.</summary>
        /// <param name="look">Whether this is a new press, so that nothing of an earlier answer lies over the game.</param>
        /// <param name="moved">The window has just become another one, or another size: nothing is to be laid over it until it has settled.</param>
        public static bool Find(Canvas game, bool look, out Size all, out Rectangle at, out bool moved)
        {
            all = Size.Empty; at = Rectangle.Empty; moved = false; IntPtr hwnd = IntPtr.Zero;
            EnumWindows((one, _) => { if (IsWindowVisible(one) && !IsIconic(one) && Native.ClassOf(one) == "RetroArch") { hwnd = one; return false; } return true; }, IntPtr.Zero);
            if (hwnd == IntPtr.Zero || !GetClientRect(hwnd, out var r) || r.Width < 100 || r.Height < 80) return false;
            var size = new Size(r.Width, r.Height); var games = new Size(game.Width, game.Height);
            moved = !look && whose != IntPtr.Zero && (hwnd != whose || size != window); if (moved || games != frame) sure = false;
            if (hwnd != whose) { whose = hwnd; old = Built(hwnd) < fits; }
            if (!moved && (look || !sure))
            {
                var corner = Point.Empty; ClientToScreen(hwnd, ref corner); Rectangle here;
                using (var seen = new Canvas(size.Width, size.Height)) { seen.Take(corner); here = Match(Inside(game), games, Inside(seen), size); }
                sure = !look && Math.Abs(here.X - found.X) < 4 && Math.Abs(here.Y - found.Y) < 4 && Math.Abs(here.Right - found.Right) < 4 && Math.Abs(here.Bottom - found.Bottom) < 4; // two looks that agree
                if (!sure) found = here;
            }
            window = size; frame = games; if (moved) return true;
            double less = Math.Min(1, 1920.0 / size.Width); Rectangle Less(Rectangle q) => new Rectangle((int)Math.Round(q.X * less), (int)Math.Round(q.Y * less), (int)Math.Round(q.Width * less), (int)Math.Round(q.Height * less));
            at = Less(found); all = Less(new Rectangle(Point.Empty, size)).Size;
            if (!old) { all = at.Size; at.Location = Point.Empty; }
            return true;
        }

        /// <summary>
        /// The part of a picture that is not black: what is left without black bars, or a game's own dark edges. The thin green line
        /// that RetroArch draws around its window while an answer shows is no part of the game.
        /// </summary>
        internal static unsafe Rectangle Inside(Canvas of)
        {
            int w = of.Width, h = of.Height; var columns = new int[w]; var rows = new int[h]; byte* p = (byte*)of.Bits;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++, p += 4) if ((p[0] > 28 || p[1] > 28 || p[2] > 28) && !(p[1] > 215 && p[0] < 40 && p[2] < 40 && (x < 6 || y < 6 || x >= w - 6 || y >= h - 6))) { columns[x]++; rows[y]++; }
            int First(int[] all, int least) { for (int i = 0; i < all.Length; i++) if (all[i] > least) return i; return -1; }
            int Last(int[] all, int least) { for (int i = all.Length - 1; i >= 0; i--) if (all[i] > least) return i; return -1; }
            int x0 = First(columns, h / 100), x1 = Last(columns, h / 100), y0 = First(rows, w / 100), y1 = Last(rows, w / 100);
            return x0 < 0 || y0 < 0 ? Rectangle.Empty : Rectangle.FromLTRB(x0, y0, x1 + 1, y1 + 1);
        }

        /// <summary>
        /// The game's own not-black part and the window's are the same thing at two sizes; that says where the whole of the game
        /// is. When it cannot be so (a message over the bars, a scene all in the dark), it is as high as the window and 4 : 3, as
        /// the games of old consoles are.
        /// </summary>
        internal static Rectangle Match(Rectangle game, Size games, Rectangle seen, Size all)
        {
            if (game.Width * 4 > games.Width && game.Height * 4 > games.Height && !seen.IsEmpty)
            {
                double x = (double)seen.Width / game.Width, y = (double)seen.Height / game.Height;
                var at = new Rectangle((int)Math.Round(seen.X - game.X * x), (int)Math.Round(seen.Y - game.Y * y), (int)Math.Round(games.Width * x), (int)Math.Round(games.Height * y));
                double shape = x / y; int right = all.Width - at.Right, foot = all.Height - at.Bottom, few = Math.Max(4, all.Width / 60);
                if (shape > 0.6 && shape < 1.7 && at.X >= -few && at.Y >= -few && right >= -few && foot >= -few && Math.Abs(at.X - right) <= few && Math.Abs(at.Y - foot) <= few) return at;
            }
            int wide = Math.Min(all.Width, all.Height * 4 / 3), high = Math.Min(all.Height, all.Width * 3 / 4); return new Rectangle((all.Width - wide) / 2, (all.Height - high) / 2, wide, high);
        }

        private const string made = "Built: ";
        /// <summary>The day in the words RetroArch writes into its own log: "Built: Nov 20 2025".</summary>
        internal static DateTime? Day(byte[] bytes, int length)
        {
            for (int at = 0; (at = Array.IndexOf(bytes, (byte)made[0], at, length - at)) >= 0 && at + made.Length + 11 <= length; at++)
                if (Encoding.ASCII.GetString(bytes, at, made.Length) == made && DateTime.TryParseExact(Encoding.ASCII.GetString(bytes, at + made.Length, 11).Replace("  ", " "), "MMM d yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)) return day;
            return null;
        }

        /// <summary>When this RetroArch was made, as its own file says.</summary>
        private static DateTime Built(IntPtr hwnd)
        {
            try
            {
                GetWindowThreadProcessId(hwnd, out uint id); var process = OpenProcess(0x1000, false, id); if (process == IntPtr.Zero) return DateTime.MinValue;
                var name = new StringBuilder(1024); uint length = 1024; bool named = NameOf(process, 0, name, ref length); CloseHandle(process); if (!named) return DateTime.MinValue;
                using (var file = new FileStream(name.ToString(), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    var part = new byte[1 << 20]; int have = 0, read;
                    while ((read = file.Read(part, have, part.Length - have)) > 0)
                    {
                        have += read; var day = Day(part, have); if (day != null) { Log.Write("RetroArch made " + day.Value.ToString("yyyy-MM-dd")); return day.Value; }
                        int keep = Math.Min(have, made.Length + 11); Buffer.BlockCopy(part, have - keep, part, 0, keep); have = keep;
                    }
                }
                Log.Write("RetroArch made on a day it does not say"); return DateTime.MinValue;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return DateTime.MinValue; }
        }
    }
}
