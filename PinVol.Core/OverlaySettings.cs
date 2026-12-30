using System;
using System.Globalization;

namespace PinVol.Core
{
    // How the on-screen volume display looks and how long it stays, kept in PinVolExtras.ini. The defaults are what
    // mjr's PinVol has always shown (24 pt text, lime / violet / sky blue / blue / white, 2 s and 4 s).
    public sealed class OverlaySettings
    {
        public const int DefaultTextSize = 24;
        public const double DefaultHotkeySeconds = 2.0;
        public const double DefaultSwitchSeconds = 4.0;
        public const int DefaultColorTable = 0x00FF00;        // Lime
        public const int DefaultColorSecondary = 0xEE82EE;    // Violet
        public const int DefaultColorGlobal = 0x00BFFF;       // DeepSkyBlue
        public const int DefaultColorNight = 0x0000FF;        // Blue
        public const int DefaultColorSsf = 0xFFFFFF;          // White

        public int TextSize = DefaultTextSize;                // points
        public int OpacityPercent = 100;
        public double HotkeySeconds = DefaultHotkeySeconds;   // shown after a volume key
        public double SwitchSeconds = DefaultSwitchSeconds;   // shown after a table / program switch
        public int ColorTable = DefaultColorTable;            // 0xRRGGBB
        public int ColorSecondary = DefaultColorSecondary;
        public int ColorGlobal = DefaultColorGlobal;
        public int ColorNight = DefaultColorNight;
        public int ColorSsf = DefaultColorSsf;
        public bool Outline = true;                           // an outline around the text and the bars (readable on any background)
        public int OutlineWidth = 2;                          // pixels
        public int ColorOutline = 0x000000;
        public bool Shadow;                                   // a 1 pixel shadow behind the text, when there is no outline
        public bool Plate;                                    // a backing plate behind the whole overlay
        public int ColorPlate = 0x000000;
        public int PlateOpacityPercent = 60;

        // setting names
        public const string NTextSize = "OverlayTextSize";
        public const string NOpacity = "OverlayOpacity";
        public const string NHotkeySeconds = "OverlayHotkeySeconds";
        public const string NSwitchSeconds = "OverlaySwitchSeconds";
        public const string NColorTable = "OverlayColorTable";
        public const string NColorSecondary = "OverlayColorSecondary";
        public const string NColorGlobal = "OverlayColorGlobal";
        public const string NColorNight = "OverlayColorNight";
        public const string NColorSsf = "OverlayColorSsf";
        public const string NOutline = "OverlayOutline";
        public const string NOutlineWidth = "OverlayOutlineWidth";
        public const string NColorOutline = "OverlayColorOutline";
        public const string NShadow = "OverlayShadow";
        public const string NPlate = "OverlayPlate";
        public const string NColorPlate = "OverlayColorPlate";
        public const string NPlateOpacity = "OverlayPlateOpacity";

        // The overlay window is see-through where it has this color. It is the outline's (or black) with the lowest
        // blue bit flipped: the soft edge of the letters blends into a color next to the outline's, so no light halo
        // shows around them, and nothing that is drawn can have exactly this color.
        public static int ColorKeyFor(int rgb) { return (rgb & 0xFFFFFF) ^ 0x000001; }

        // How much of the overlay's bar a gain fills: 0 dB is empty and the limit (the SSF slider dB limit, e.g. 16) is
        // full, so 8 dB with a limit of 16 fills half of the bars. A gain below 0 dB fills none.
        public static float GainFraction(float db, float limit)
        {
            if (limit <= 0f || db <= 0f)
                return 0f;
            return Math.Min(1f, db / limit);
        }

        public int HotkeyMs { get { return (int)Math.Round(HotkeySeconds * 1000); } }
        public int SwitchMs { get { return (int)Math.Round(SwitchSeconds * 1000); } }
        public double Opacity { get { return OpacityPercent / 100.0; } }
        public double PlateOpacity { get { return PlateOpacityPercent / 100.0; } }

        public static OverlaySettings From(ExtrasFile x)
        {
            return new OverlaySettings
            {
                TextSize = x.GetInt(NTextSize, DefaultTextSize, 10, 72),
                OpacityPercent = x.GetInt(NOpacity, 100, 20, 100),
                HotkeySeconds = GetSeconds(x, NHotkeySeconds, DefaultHotkeySeconds),
                SwitchSeconds = GetSeconds(x, NSwitchSeconds, DefaultSwitchSeconds),
                ColorTable = GetColor(x, NColorTable, DefaultColorTable),
                ColorSecondary = GetColor(x, NColorSecondary, DefaultColorSecondary),
                ColorGlobal = GetColor(x, NColorGlobal, DefaultColorGlobal),
                ColorNight = GetColor(x, NColorNight, DefaultColorNight),
                ColorSsf = GetColor(x, NColorSsf, DefaultColorSsf),
                Outline = x.GetBool(NOutline, true),
                OutlineWidth = x.GetInt(NOutlineWidth, 2, 1, 6),
                ColorOutline = GetColor(x, NColorOutline, 0x000000),
                Shadow = x.GetBool(NShadow, false),
                Plate = x.GetBool(NPlate, false),
                ColorPlate = GetColor(x, NColorPlate, 0x000000),
                PlateOpacityPercent = x.GetInt(NPlateOpacity, 60, 10, 100)
            };
        }

        // Writes only what differs from the defaults, so an untouched file stays as it was
        public void Store(ExtrasFile x)
        {
            SetOrRemove(x, NTextSize, TextSize != DefaultTextSize, TextSize.ToString(CultureInfo.InvariantCulture));
            SetOrRemove(x, NOpacity, OpacityPercent != 100, OpacityPercent.ToString(CultureInfo.InvariantCulture));
            SetOrRemove(x, NHotkeySeconds, Math.Abs(HotkeySeconds - DefaultHotkeySeconds) > 0.001, HotkeySeconds.ToString("0.0", CultureInfo.InvariantCulture));
            SetOrRemove(x, NSwitchSeconds, Math.Abs(SwitchSeconds - DefaultSwitchSeconds) > 0.001, SwitchSeconds.ToString("0.0", CultureInfo.InvariantCulture));
            SetOrRemove(x, NColorTable, ColorTable != DefaultColorTable, FormatColor(ColorTable));
            SetOrRemove(x, NColorSecondary, ColorSecondary != DefaultColorSecondary, FormatColor(ColorSecondary));
            SetOrRemove(x, NColorGlobal, ColorGlobal != DefaultColorGlobal, FormatColor(ColorGlobal));
            SetOrRemove(x, NColorNight, ColorNight != DefaultColorNight, FormatColor(ColorNight));
            SetOrRemove(x, NColorSsf, ColorSsf != DefaultColorSsf, FormatColor(ColorSsf));
            SetOrRemove(x, NOutline, !Outline, "False");
            SetOrRemove(x, NOutlineWidth, OutlineWidth != 2, OutlineWidth.ToString(CultureInfo.InvariantCulture));
            SetOrRemove(x, NColorOutline, ColorOutline != 0x000000, FormatColor(ColorOutline));
            SetOrRemove(x, NShadow, Shadow, "True");
            SetOrRemove(x, NPlate, Plate, "True");
            SetOrRemove(x, NColorPlate, ColorPlate != 0x000000, FormatColor(ColorPlate));
            SetOrRemove(x, NPlateOpacity, PlateOpacityPercent != 60, PlateOpacityPercent.ToString(CultureInfo.InvariantCulture));
        }

        public static string FormatColor(int rgb)
        {
            return "#" + (rgb & 0xFFFFFF).ToString("X6", CultureInfo.InvariantCulture);
        }

        public static bool TryParseColor(string s, out int rgb)
        {
            rgb = 0;
            if (s == null)
                return false;
            string t = s.Trim().TrimStart('#');
            return t.Length == 6 && int.TryParse(t, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out rgb);
        }

        static int GetColor(ExtrasFile x, string name, int def)
        {
            string s;
            int rgb;
            return x.Settings.TryGetValue(name, out s) && TryParseColor(s, out rgb) ? rgb : def;
        }

        static double GetSeconds(ExtrasFile x, string name, double def)
        {
            string s;
            double v;
            if (x.Settings.TryGetValue(name, out s) && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                return Math.Max(0.5, Math.Min(15.0, v));
            return def;
        }

        static void SetOrRemove(ExtrasFile x, string name, bool set, string value)
        {
            if (set)
                x.Settings[name] = value;
            else
                x.Settings.Remove(name);
        }
    }
}
