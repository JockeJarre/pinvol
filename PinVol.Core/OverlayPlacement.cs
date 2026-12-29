using System;
using System.Collections.Generic;

namespace PinVol.Core
{
    public struct IntRect
    {
        public int X, Y, Width, Height;
        public IntRect(int x, int y, int w, int h) { X = x; Y = y; Width = w; Height = h; }
        public int Right { get { return X + Width; } }
        public int Bottom { get { return Y + Height; } }
        public bool Intersects(IntRect o) { return X < o.Right && o.X < Right && Y < o.Bottom && o.Y < Bottom; }
    }

    // Where the on-screen volume display goes when it is moved to another screen
    public static class OverlayPlacement
    {
        // The overlay `r` (on the screen `from`, or on none: null) moved to the screen `to`: the same size (cut down
        // to the screen if it is bigger), at the same relative place (its center, as a fraction of the screen),
        // and inside the screen. With no screen to come from it goes to the right side, in the middle.
        public static IntRect MapToScreen(IntRect r, IntRect? from, IntRect to)
        {
            double fx = 0.9, fy = 0.5;
            if (from.HasValue && from.Value.Width > 0 && from.Value.Height > 0)
            {
                fx = (r.X + r.Width / 2.0 - from.Value.X) / from.Value.Width;
                fy = (r.Y + r.Height / 2.0 - from.Value.Y) / from.Value.Height;
            }
            int w = Math.Max(1, Math.Min(r.Width, to.Width));
            int h = Math.Max(1, Math.Min(r.Height, to.Height));
            int x = (int)Math.Round(to.X + fx * to.Width - w / 2.0);
            int y = (int)Math.Round(to.Y + fy * to.Height - h / 2.0);
            x = Math.Max(to.X, Math.Min(to.Right - w, x));
            y = Math.Max(to.Y, Math.Min(to.Bottom - h, y));
            return new IntRect(x, y, w, h);
        }

        public static bool OnAnyScreen(IntRect r, IEnumerable<IntRect> screens)
        {
            foreach (IntRect s in screens)
                if (r.Intersects(s))
                    return true;
            return false;
        }
    }
}
