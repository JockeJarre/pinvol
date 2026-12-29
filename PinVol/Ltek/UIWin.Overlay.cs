using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using PinVol.Core;

namespace PinVol
{
    // PinVol (Ltek): how the on-screen volume display looks (text size, opacity, colors, how long it stays).
    // The values are PinVol.Core.OverlaySettings in PinVolExtras.ini; the Screen Overlay tab changes them and
    // shows the overlay with the change right away.
    public partial class UIWin
    {
        OverlaySettings overlay = new OverlaySettings();
        bool previewNight;                  // the overlay settings show the night color
        readonly Dictionary<int, SolidBrush> overlayBrushes = new Dictionary<int, SolidBrush>();

        NumericUpDown numOverlaySize, numOverlayOpacity, numOverlayKey, numOverlaySwitch;
        Button btnColorTable, btnColorSecondary, btnColorGlobal, btnColorNight, btnColorSsf, btnOverlayReset;
        Control[][] overlayRows;
        bool overlayUiLoading;

        // ---- what OSDWin draws with

        public int OverlayTextSizePt { get { return overlay.TextSize; } }
        public double OverlayOpacity { get { return overlay.Opacity; } }
        public bool OverlayNight { get { return volumeMode == VolumeMode.Night || previewNight; } }

        public Brush OverlayBrush(OSDWin.OSDType type)
        {
            int rgb;
            switch (type)
            {
                case OSDWin.OSDType.Local: rgb = overlay.ColorTable; break;
                case OSDWin.OSDType.Local2: rgb = overlay.ColorSecondary; break;
                case OSDWin.OSDType.SSFBG:
                case OSDWin.OSDType.SSFRS:
                case OSDWin.OSDType.SSFFS: rgb = overlay.ColorSsf; break;
                default: rgb = OverlayNight ? overlay.ColorNight : overlay.ColorGlobal; break;
            }
            SolidBrush b;
            if (!overlayBrushes.TryGetValue(rgb, out b))
                overlayBrushes[rgb] = b = new SolidBrush(Rgb(rgb));
            return b;
        }

        // the settings in PinVolExtras.ini are the current ones: the timers and an open overlay follow them
        void ApplyOverlaySettings()
        {
            overlay = OverlaySettings.From(extras);
            osdHotkeyTime = overlay.HotkeyMs;
            osdAppSwitchTime = overlay.SwitchMs;
            if (osdwin != null)
                osdwin.ApplyStyle();
        }

        // ---- the Screen Overlay tab

        void BuildOverlayStyleUi()
        {
            ApplyOverlaySettings();
            float f = Math.Max(1f, textScale);
            Func<int, int> S = v => (int)Math.Round(v * f);
            int y = tabSound.Controls.Cast<Control>().Max(c => c.Bottom) + S(14);
            int x0 = S(12);

            Func<string, int, int, Label> text = (t, x, yy) => new Label { Text = t, AutoSize = true, Location = new Point(x, yy) };
            Func<int, int, int, decimal, decimal, int, NumericUpDown> num = (x, yy, w, min, max, places) =>
                new NumericUpDown { Minimum = min, Maximum = max, DecimalPlaces = places, Width = w, Location = new Point(x, yy) };

            // row 1: text size, opacity
            var l1 = text("Overlay text size:", x0, y + S(3));
            numOverlaySize = num(S(120), y, S(52), 10, 72, 0);
            var l2 = text("pt", S(178), y + S(3));
            var l3 = text("Opacity:", S(220), y + S(3));
            numOverlayOpacity = num(S(280), y, S(52), 20, 100, 0);
            var l4 = text("%", S(338), y + S(3));
            numOverlayOpacity.Increment = 5;

            // row 2: how long it stays
            y += S(36);
            var l5 = text("Show for", x0, y + S(3));
            numOverlayKey = num(S(72), y, S(56), 0.5m, 15m, 1);
            numOverlayKey.Increment = 0.5m;
            var l6 = text("s after a key press", S(134), y + S(3));
            numOverlaySwitch = num(S(262), y, S(56), 0.5m, 15m, 1);
            numOverlaySwitch.Increment = 0.5m;
            var l7 = text("s after a table switch", S(324), y + S(3));

            // row 3: one color per kind of level
            y += S(36);
            var l8 = text("Colors:", x0, y + S(5));
            Func<string, int, Button> colorButton = (t, x) => new Button { Text = t, Width = S(100), Height = S(26), Location = new Point(x, y), UseVisualStyleBackColor = false, FlatStyle = FlatStyle.Standard };
            btnColorTable = colorButton("Table", S(66));
            btnColorSecondary = colorButton("Secondary", S(172));
            btnColorGlobal = colorButton("Global", S(278));
            btnColorNight = colorButton("Night", S(384));
            btnColorSsf = colorButton("SSF", S(490));

            // row 4
            y += S(38);
            btnOverlayReset = new Button { Text = "Reset overlay look", Width = S(150), Height = S(26), Location = new Point(x0, y) };
            var l9 = text("Changes show on the screen right away.", S(172), y + S(5));

            tabSound.Controls.AddRange(new Control[] { l1, numOverlaySize, l2, l3, numOverlayOpacity, l4, l5, numOverlayKey, l6, numOverlaySwitch, l7,
                l8, btnColorTable, btnColorSecondary, btnColorGlobal, btnColorNight, btnColorSsf, btnOverlayReset, l9 });
            overlayRows = new[]
            {
                new Control[] { l1, numOverlaySize, l2, l3, numOverlayOpacity, l4 },
                new Control[] { l5, numOverlayKey, l6, numOverlaySwitch, l7 },
                new Control[] { l8, btnColorTable, btnColorSecondary, btnColorGlobal, btnColorNight, btnColorSsf },
                new Control[] { btnOverlayReset, l9 },
            };

            var tips = new ToolTip();
            tips.SetToolTip(btnColorTable, "Color of the table volume (the default sound card)");
            tips.SetToolTip(btnColorSecondary, "Color of the table volume for the secondary sound cards");
            tips.SetToolTip(btnColorGlobal, "Color of the global volume");
            tips.SetToolTip(btnColorNight, "Color of the global volume in night mode");
            tips.SetToolTip(btnColorSsf, "Color of the SSF gain levels");

            numOverlaySize.ValueChanged += (s, e) => ChangeOverlay(o => o.TextSize = (int)numOverlaySize.Value, OSDWin.OSDType.Local, false);
            numOverlayOpacity.ValueChanged += (s, e) => ChangeOverlay(o => o.OpacityPercent = (int)numOverlayOpacity.Value, OSDWin.OSDType.Local, false);
            numOverlayKey.ValueChanged += (s, e) => ChangeOverlay(o => o.HotkeySeconds = (double)numOverlayKey.Value, OSDWin.OSDType.Global, false);
            numOverlaySwitch.ValueChanged += (s, e) => ChangeOverlay(o => o.SwitchSeconds = (double)numOverlaySwitch.Value, OSDWin.OSDType.Local, false);
            btnColorTable.Click += (s, e) => PickColor(o => o.ColorTable, (o, c) => o.ColorTable = c, OSDWin.OSDType.Local, false);
            btnColorSecondary.Click += (s, e) => PickColor(o => o.ColorSecondary, (o, c) => o.ColorSecondary = c, OSDWin.OSDType.Local2, false);
            btnColorGlobal.Click += (s, e) => PickColor(o => o.ColorGlobal, (o, c) => o.ColorGlobal = c, OSDWin.OSDType.Global, false);
            btnColorNight.Click += (s, e) => PickColor(o => o.ColorNight, (o, c) => o.ColorNight = c, OSDWin.OSDType.Global, true);
            btnColorSsf.Click += (s, e) => PickColor(o => o.ColorSsf, (o, c) => o.ColorSsf = c, OSDWin.OSDType.SSFBG, false);
            btnOverlayReset.Click += (s, e) =>
            {
                ChangeOverlay(o =>
                {
                    var d = new OverlaySettings();
                    o.TextSize = d.TextSize; o.OpacityPercent = d.OpacityPercent; o.HotkeySeconds = d.HotkeySeconds; o.SwitchSeconds = d.SwitchSeconds;
                    o.ColorTable = d.ColorTable; o.ColorSecondary = d.ColorSecondary; o.ColorGlobal = d.ColorGlobal; o.ColorNight = d.ColorNight; o.ColorSsf = d.ColorSsf;
                }, OSDWin.OSDType.Local, false);
                OverlayUiToControls();
            };
            OverlayUiToControls();
        }

        void OverlayUiToControls()
        {
            if (numOverlaySize == null)
                return;
            overlayUiLoading = true;
            try
            {
                numOverlaySize.Value = overlay.TextSize;
                numOverlayOpacity.Value = overlay.OpacityPercent;
                numOverlayKey.Value = (decimal)overlay.HotkeySeconds;
                numOverlaySwitch.Value = (decimal)overlay.SwitchSeconds;
                ShowColor(btnColorTable, overlay.ColorTable);
                ShowColor(btnColorSecondary, overlay.ColorSecondary);
                ShowColor(btnColorGlobal, overlay.ColorGlobal);
                ShowColor(btnColorNight, overlay.ColorNight);
                ShowColor(btnColorSsf, overlay.ColorSsf);
            }
            finally { overlayUiLoading = false; }
        }

        static void ShowColor(Button b, int rgb)
        {
            b.BackColor = Rgb(rgb);
            // text that reads on that color
            b.ForeColor = AccentPalette.Contrast(rgb, 0x000000) >= AccentPalette.Contrast(rgb, 0xFFFFFF) ? Color.Black : Color.White;
        }

        void PickColor(Func<OverlaySettings, int> get, Action<OverlaySettings, int> set, OSDWin.OSDType preview, bool night)
        {
            using (var dlg = new ColorDialog { FullOpen = true, AnyColor = true, Color = Rgb(get(overlay)) })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK)
                    return;
                int rgb = (dlg.Color.R << 16) | (dlg.Color.G << 8) | dlg.Color.B;
                ChangeOverlay(o => set(o, rgb), preview, night);
                OverlayUiToControls();
            }
        }

        void ChangeOverlay(Action<OverlaySettings> change, OSDWin.OSDType preview, bool night)
        {
            if (overlayUiLoading)
                return;
            change(overlay);
            overlay.Store(extras);
            MarkExtrasDirty();
            ApplyOverlaySettings();
            Log.Info("Overlay look changed: text " + overlay.TextSize + " pt, opacity " + overlay.OpacityPercent + " %, shown " + overlay.HotkeySeconds.ToString("0.0") + " s / " + overlay.SwitchSeconds.ToString("0.0") + " s");

            // show it with the change (in Customize mode the window is on screen already)
            if (osdwin != null && osdwin.InSetup())
            {
                osdwin.Invalidate();
                return;
            }
            ShowOSD(preview, 3000);
            previewNight = night;
            if (osdwin != null)
                osdwin.Invalidate();
        }
    }
}
