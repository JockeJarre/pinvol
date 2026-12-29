using System;

namespace PinVol.Core
{
    // The colors PinVol (Ltek) derives from Windows' accent color: tab pages, group cards, tab headers.
    // Pure arithmetic on 0xRRGGBB values, so it is tested without Windows. Text colors are darkened until they
    // can be read (contrast of at least 4.5 : 1) on the surface they sit on.
    public sealed class AccentPalette
    {
        public const int Default = 0x2B7BC4;           // used when Windows' accent color can't be read

        public int Accent;          // the accent itself: bars and borders
        public int AccentText;      // accent made dark enough for text on white and on PageBack
        public int PageBack;        // tab page background: a light tint of the accent
        public int CardBack;        // group card background
        public int CardBorder;     // thin line around a card
        public int TabIdleBack;     // tab header that isn't selected
        public int TabIdleText;
        public int TabSelBack;      // the selected tab header (matches the card)
        public int SelText = 0xFFFFFF;  // text on a button filled with AccentText (the selected tab)

        public static AccentPalette From(int accentRgb, bool dark)
        {
            if (!dark)
                return From(accentRgb);
            int a = accentRgb & 0xFFFFFF;
            var p = new AccentPalette();
            p.Accent = a;
            p.CardBack = 0x2B2B2B;
            p.PageBack = 0x202020;
            p.CardBorder = Mix(0x454545, a, 0.25);
            p.TabIdleBack = 0x2B2B2B;
            p.TabIdleText = 0xF0F0F0;
            p.TabSelBack = 0x2B2B2B;
            p.AccentText = Lighten(a, p.CardBack);
            p.SelText = 0x101010;
            return p;
        }

        // the color lightened (toward white) until it reads on `back`
        public static int Lighten(int color, int back)
        {
            int c = color & 0xFFFFFF;
            for (int i = 0; i < 40; i++)
            {
                if (Contrast(c, back) >= 4.5 && Contrast(c, 0x101010) >= 4.5)
                    return c;
                c = Mix(c, 0xFFFFFF, 0.08);
            }
            return c;
        }

        public static AccentPalette From(int accentRgb)
        {
            int a = accentRgb & 0xFFFFFF;
            var p = new AccentPalette();
            p.Accent = a;
            p.CardBack = 0xFFFFFF;
            p.PageBack = Mix(0xFFFFFF, a, 0.12);
            p.CardBorder = Mix(0xFFFFFF, a, 0.40);
            p.TabIdleBack = Mix(0xDCDCDC, a, 0.22);
            p.TabIdleText = 0x202020;
            p.TabSelBack = 0xFFFFFF;
            p.AccentText = Readable(a, p.PageBack);
            return p;
        }

        // b mixed into a: t = 0 gives a, t = 1 gives b
        public static int Mix(int a, int b, double t)
        {
            int r = (int)Math.Round(R(a) + (R(b) - R(a)) * t);
            int g = (int)Math.Round(G(a) + (G(b) - G(a)) * t);
            int bl = (int)Math.Round(B(a) + (B(b) - B(a)) * t);
            return (r << 16) | (g << 8) | bl;
        }

        // the color darkened (toward black) until it reads on both white and `back`
        public static int Readable(int color, int back)
        {
            int c = color & 0xFFFFFF;
            for (int i = 0; i < 40; i++)
            {
                if (Contrast(c, 0xFFFFFF) >= 4.5 && Contrast(c, back) >= 4.5)
                    return c;
                c = Mix(c, 0x000000, 0.08);
            }
            return c;
        }

        public static double Contrast(int a, int b)
        {
            double la = Luminance(a), lb = Luminance(b);
            double hi = Math.Max(la, lb), lo = Math.Min(la, lb);
            return (hi + 0.05) / (lo + 0.05);
        }

        public static double Luminance(int rgb)
        {
            return 0.2126 * Lin(R(rgb)) + 0.7152 * Lin(G(rgb)) + 0.0722 * Lin(B(rgb));
        }

        static double Lin(int v)
        {
            double s = v / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }

        // Windows keeps the accent color as 0xAABBGGRR (DWM "AccentColor") or 0xAARRGGBB (DWM "ColorizationColor")
        public static int FromAbgr(uint abgr)
        {
            return (int)(((abgr & 0xFF) << 16) | (abgr & 0xFF00) | ((abgr >> 16) & 0xFF));
        }

        public static int FromArgb(uint argb)
        {
            return (int)(argb & 0xFFFFFF);
        }

        static int R(int c) { return (c >> 16) & 0xFF; }
        static int G(int c) { return (c >> 8) & 0xFF; }
        static int B(int c) { return c & 0xFF; }
    }
}
