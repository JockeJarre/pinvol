using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace PinVol.Core
{
    // The on-screen volume display on one screen: whether it shows there, and where
    public sealed class OverlayPlace
    {
        public string Screen;           // the screen's device name without "\\.\", e.g. DISPLAY1
        public bool Enabled;
        public IntRect Rect;
        public int Rotation;

        public string Format()
        {
            return (Enabled ? "1," : "0,") + FormatRect(Rect, Rotation);
        }

        public static string FormatRect(IntRect r, int rotation)
        {
            return string.Join(",", new[] { r.X, r.Y, r.Width, r.Height, rotation }.Select(v => v.ToString(CultureInfo.InvariantCulture)));
        }

        public static OverlayPlace Parse(string screen, string value)
        {
            if (value == null)
                return null;
            string[] p = value.Split(',');
            int[] v = new int[6];
            if (p.Length != 6)
                return null;
            for (int i = 0; i < 6; i++)
                if (!int.TryParse(p[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v[i]))
                    return null;
            if (v[3] <= 0 || v[4] <= 0)
                return null;
            return new OverlayPlace { Screen = screen, Enabled = v[0] != 0, Rect = new IntRect(v[1], v[2], v[3], v[4]), Rotation = v[5] };
        }
    }

    public struct ScreenArea
    {
        public string Name;
        public IntRect Bounds;
        public bool Primary;
    }

    // The placements of all screens, kept in PinVolExtras.ini. mjr's OSDPos / OSDRotation (PinVolSettings.ini) stay
    // the placement of the first screen that is switched on, so PinVol 2.3 and VPin Studio keep a sensible value;
    // OverlayMain remembers what was last written there, so a change made by another program is noticed.
    public static class OverlayScreens
    {
        public const string Prefix = "OverlayScreen.";
        public const string Main = "OverlayMain";

        public static string ShortName(string deviceName)
        {
            return (deviceName ?? "").Replace("\\", "").TrimStart('.');
        }

        // One entry per present screen, in the given order. At least one is switched on.
        public static List<OverlayPlace> Resolve(IList<ScreenArea> screens, ExtrasFile x, IntRect osdPos, int osdRotation)
        {
            var list = new List<OverlayPlace>();
            if (screens.Count == 0)
                return list;
            int home = Home(screens, osdPos);
            bool onAScreen = screens.Any(s => osdPos.Intersects(s.Bounds));

            foreach (ScreenArea s in screens)
            {
                string value;
                OverlayPlace p = x.Settings.TryGetValue(Prefix + s.Name, out value) ? OverlayPlace.Parse(s.Name, value) : null;
                if (p == null)
                {
                    IntRect? from = onAScreen ? screens[home].Bounds : (IntRect?)null;
                    p = new OverlayPlace { Screen = s.Name, Rect = OverlayPlacement.MapToScreen(osdPos, from, s.Bounds), Rotation = osdRotation };
                }
                else if (!p.Rect.Intersects(s.Bounds))
                    p.Rect = OverlayPlacement.MapToScreen(p.Rect, null, s.Bounds);     // the screen moved or changed size
                list.Add(p);
            }

            string last;
            bool first = !x.Settings.TryGetValue(Main, out last);
            bool changedElsewhere = !first && last != OverlayPlace.FormatRect(osdPos, osdRotation);
            if (first || (changedElsewhere && onAScreen))
            {
                // the overlay was put somewhere by another program (or this is the first time): that is its place now
                OverlayPlace previous = list.FirstOrDefault(p => p.Enabled);
                OverlayPlace h = list[home];
                h.Rect = onAScreen ? osdPos : h.Rect;
                h.Rotation = osdRotation;
                if (previous != null && previous != h && !h.Enabled)
                    previous.Enabled = false;
                h.Enabled = true;
            }
            if (!list.Any(p => p.Enabled))
                list[home].Enabled = true;
            return list;
        }

        // Writes the placements (screens that aren't connected keep their lines) and returns the one that goes into
        // OSDPos / OSDRotation
        public static OverlayPlace Store(IList<OverlayPlace> list, ExtrasFile x)
        {
            foreach (OverlayPlace p in list)
                x.Settings[Prefix + p.Screen] = p.Format();
            OverlayPlace main = list.FirstOrDefault(p => p.Enabled);
            if (main != null)
                x.Settings[Main] = OverlayPlace.FormatRect(main.Rect, main.Rotation);
            return main;
        }

        // the screen the rectangle is mostly on; the primary one when it is on none
        static int Home(IList<ScreenArea> screens, IntRect r)
        {
            int best = -1;
            long area = 0;
            for (int i = 0; i < screens.Count; i++)
            {
                IntRect b = screens[i].Bounds;
                long w = Math.Min(r.Right, b.Right) - Math.Max(r.X, b.X), h = Math.Min(r.Bottom, b.Bottom) - Math.Max(r.Y, b.Y);
                if (w > 0 && h > 0 && w * h > area)
                {
                    area = w * h;
                    best = i;
                }
            }
            if (best >= 0)
                return best;
            for (int i = 0; i < screens.Count; i++)
                if (screens[i].Primary)
                    return i;
            return 0;
        }
    }
}
