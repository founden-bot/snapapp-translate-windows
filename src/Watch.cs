using System;

namespace SnapAppWindows
{
    /// <summary>Whether a part of the screen has changed since it was last read.</summary>
    internal static class Watch
    {
        /// <summary>How much of the picture is another now, from 0 to 1: every third point of every third row, by eye rather than to the last bit.</summary>
        public static unsafe double Differs(Canvas a, Canvas b)
        {
            if (a.Width != b.Width || a.Height != b.Height) return 1;
            byte* p = (byte*)a.Bits, q = (byte*)b.Bits; long other = 0, all = 0;
            for (int y = 1; y < a.Height; y += 3)
            {
                long row = (long)y * a.Width * 4;
                for (int x = 1; x < a.Width; x += 3) { long i = row + x * 4; all++; if (Math.Abs(p[i] - q[i]) + Math.Abs(p[i + 1] - q[i + 1]) + Math.Abs(p[i + 2] - q[i + 2]) > 60) other++; }
            }
            return all == 0 ? 0 : (double)other / all;
        }
    }
}
