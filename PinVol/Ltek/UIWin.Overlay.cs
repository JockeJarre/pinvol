using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;
using PinVol.Core;

namespace PinVol
{
    // PinVol (Ltek): how the on-screen volume display looks (text size, opacity, colors, outline, how long it stays)
    // and where it is (which screen, position, size, rotation). The look is PinVol.Core.OverlaySettings in
    // PinVolExtras.ini; the place is mjr's OSDPos and OSDRotation in PinVolSettings.ini. The Screen Overlay tab
    // changes them and shows the overlay with the change right away.
    public partial class UIWin
    {
        OverlaySettings overlay = new OverlaySettings();
        bool previewNight;                  // the overlay settings show the night color
        readonly Dictionary<int, SolidBrush> overlayBrushes = new Dictionary<int, SolidBrush>();

        NumericUpDown numOverlaySize, numOverlayOpacity, numOverlayKey, numOverlaySwitch;
        Button btnColorTable, btnColorSecondary, btnColorGlobal, btnColorNight, btnColorSsf, btnOverlayReset;
        Button btnTestTable, btnTestSecondary, btnTestGlobal, btnTestNight, btnTestSsf, btnOutlineColor, btnPlacement;
        CheckBox ckOverlayOutline;
        NumericUpDown numOutlineWidth;
        NumericUpDown numOvX, numOvY, numOvW, numOvH;
        ComboBox cboOvRotation;
        Control[][] overlayRows;
        readonly List<Control> screenControls = new List<Control>();
        Control[][] screenRows = new Control[0][];
        bool overlayUiLoading;

        // ---- what OSDWin draws with and where it goes

        public int OverlayTextSizePt { get { return overlay.TextSize; } }
        public double OverlayOpacity { get { return overlay.Opacity; } }
        public bool OverlayNight { get { return volumeMode == VolumeMode.Night || previewNight; } }
        public bool OverlayOutlineOn { get { return overlay.Outline; } }
        public int OverlayOutlineWidth { get { return overlay.OutlineWidth; } }
        public Color OverlayOutlineColor { get { return Rgb(overlay.ColorOutline); } }

        // while a screen is being tested the overlay opens there; otherwise where the configuration says
        Rectangle overlayTempRect;
        bool overlayTempOn;
        public Rectangle OverlayRectNow { get { return overlayTempOn ? overlayTempRect : cfg.OSDPos; } }

        // the part of the bar an SSF gain (dB) fills: 0 dB nothing, the SSF slider dB limit everything
        public float SsfBarFraction(float db) { return OverlaySettings.GainFraction(db, (float)numSSFdBLimit.Value); }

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

        static IntRect ToInt(Rectangle r) { return new IntRect(r.X, r.Y, r.Width, r.Height); }
        static Rectangle ToRect(IntRect r) { return new Rectangle(r.X, r.Y, r.Width, r.Height); }

        // the overlay was on a screen that is gone (or was never on one): put it back on the main screen
        void KeepOverlayOnAScreen()
        {
            Rectangle r = cfg.OSDPos;
            if (OverlayPlacement.OnAnyScreen(ToInt(r), Screen.AllScreens.Select(s => ToInt(s.Bounds))))
                return;
            cfg.OSDPos = ToRect(OverlayPlacement.MapToScreen(ToInt(r), null, ToInt(Screen.PrimaryScreen.Bounds)));
            SetCfgDirty();
            Log.Info("The overlay was not on any screen: moved to the main screen");
        }

        // ---- the Screen Overlay tab

        static Bitmap playIcon;

        // a small "play" triangle for the test buttons
        static Bitmap PlayIcon(int size)
        {
            if (playIcon != null && playIcon.Width == size)
                return playIcon;
            var bmp = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bmp))
            using (var br = new SolidBrush(Color.FromArgb(0x2E, 0x7D, 0x32)))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                float m = size * 0.2f;
                g.FillPolygon(br, new[] { new PointF(m + size * 0.05f, m), new PointF(size - m, size / 2f), new PointF(m + size * 0.05f, size - m) });
            }
            return playIcon = bmp;
        }

        void BuildOverlayStyleUi()
        {
            ApplyOverlaySettings();
            KeepOverlayOnAScreen();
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

            // row 3: one color per kind of level, each with a small test button (the play icon) next to it
            y += S(36);
            var l8 = text("Colors:", x0, y + S(5));
            Func<string, int, Button> colorButton = (t, x) => new Button { Text = t, Width = S(70), Height = S(26), Location = new Point(x, y), UseVisualStyleBackColor = false, FlatStyle = FlatStyle.Standard };
            Func<int, Button> testButton = x => new Button { Width = S(28), Height = S(26), Location = new Point(x, y), Image = PlayIcon(S(16)), ImageAlign = ContentAlignment.MiddleCenter };
            int pitch = S(104);
            btnColorTable = colorButton("Table", S(66));
            btnTestTable = testButton(S(66) + S(72));
            btnColorSecondary = colorButton("Secondary", S(66) + pitch);
            btnTestSecondary = testButton(S(66) + pitch + S(72));
            btnColorGlobal = colorButton("Global", S(66) + 2 * pitch);
            btnTestGlobal = testButton(S(66) + 2 * pitch + S(72));
            btnColorNight = colorButton("Night", S(66) + 3 * pitch);
            btnTestNight = testButton(S(66) + 3 * pitch + S(72));
            btnColorSsf = colorButton("SSF", S(66) + 4 * pitch);
            btnTestSsf = testButton(S(66) + 4 * pitch + S(72));

            // row 4: outline around the text and the bars
            y += S(38);
            ckOverlayOutline = new CheckBox { Text = "Outline text and bars", AutoSize = true, Location = new Point(x0, y + S(3)) };
            var l11 = text("Width:", S(190), y + S(5));
            numOutlineWidth = num(S(240), y + S(2), S(48), 1, 6, 0);
            var l12 = text("px", S(294), y + S(5));
            btnOutlineColor = new Button { Text = "Outline color", Width = S(110), Height = S(26), Location = new Point(S(330), y), UseVisualStyleBackColor = false, FlatStyle = FlatStyle.Standard };

            // row 5: where it is, as numbers (the same ones Placement sets with the mouse)
            y += S(38);
            var lp1 = text("Position X:", x0, y + S(3));
            numOvX = num(S(80), y, S(66), -32000, 32000, 0);
            var lp2 = text("Y:", S(156), y + S(3));
            numOvY = num(S(176), y, S(66), -32000, 32000, 0);
            var lp3 = text("Width:", S(252), y + S(3));
            numOvW = num(S(298), y, S(66), 20, 10000, 0);
            var lp4 = text("Height:", S(374), y + S(3));
            numOvH = num(S(424), y, S(66), 20, 10000, 0);
            var lp5 = text("Rotation:", S(500), y + S(3));
            cboOvRotation = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(54), Location = new Point(S(556), y) };
            cboOvRotation.Items.AddRange(new object[] { "0", "90", "180", "270" });

            // row 6
            y += S(38);
            btnOverlayReset = new Button { Text = "Reset overlay look", Width = S(150), Height = S(26), Location = new Point(x0, y) };
            var l9 = text("Changes show on the screen right away.", S(172), y + S(5));

            // "Customize" is now a real button, "Placement" (position, size and rotation of the overlay with the mouse)
            btnPlacement = new Button { Text = "Placement", Width = S(100), Height = S(26) };
            btnPlacement.Location = new Point(btnSetUpOSD.Left, ckOSDOnHotkeys.Top + (ckOSDOnHotkeys.Height - btnPlacement.Height) / 2);
            btnSetUpOSD.Visible = false;
            pictureBox3.Left = btnPlacement.Right + S(14);
            btnPlacement.Click += (s, e) => btnSetUpOSD_LinkClicked(s, null);
            new ToolTip().SetToolTip(btnPlacement, "Set where the overlay is, how big, and which way it runs, with the mouse");
            tabSound.Controls.Add(btnPlacement);

            tabSound.Controls.AddRange(new Control[] { l1, numOverlaySize, l2, l3, numOverlayOpacity, l4, l5, numOverlayKey, l6, numOverlaySwitch, l7,
                l8, btnColorTable, btnTestTable, btnColorSecondary, btnTestSecondary, btnColorGlobal, btnTestGlobal, btnColorNight, btnTestNight, btnColorSsf, btnTestSsf,
                ckOverlayOutline, l11, numOutlineWidth, l12, btnOutlineColor,
                lp1, numOvX, lp2, numOvY, lp3, numOvW, lp4, numOvH, lp5, cboOvRotation,
                btnOverlayReset, l9 });
            overlayRows = new[]
            {
                new Control[] { l1, numOverlaySize, l2, l3, numOverlayOpacity, l4 },
                new Control[] { l5, numOverlayKey, l6, numOverlaySwitch, l7 },
                new Control[] { l8, btnColorTable, btnTestTable, btnColorSecondary, btnTestSecondary, btnColorGlobal, btnTestGlobal, btnColorNight, btnTestNight, btnColorSsf, btnTestSsf },
                new Control[] { ckOverlayOutline, l11, numOutlineWidth, l12, btnOutlineColor },
                new Control[] { lp1, numOvX, lp2, numOvY, lp3, numOvW, lp4, numOvH, lp5, cboOvRotation },
                new Control[] { btnOverlayReset, l9 },
            };

            var tips = new ToolTip();
            tips.SetToolTip(btnColorTable, "Color of the table volume (the default sound card). Click to change.");
            tips.SetToolTip(btnColorSecondary, "Color of the table volume for the secondary sound cards. Click to change.");
            tips.SetToolTip(btnColorGlobal, "Color of the global volume. Click to change.");
            tips.SetToolTip(btnColorNight, "Color of the global volume in night mode. Click to change.");
            tips.SetToolTip(btnColorSsf, "Color of the SSF gain levels. Click to change.");
            tips.SetToolTip(btnTestTable, "Show the overlay as it looks for the table volume");
            tips.SetToolTip(btnTestSecondary, "Show the overlay as it looks for the secondary table volume");
            tips.SetToolTip(btnTestGlobal, "Show the overlay as it looks for the global volume");
            tips.SetToolTip(btnTestNight, "Show the overlay as it looks for the global volume in night mode");
            tips.SetToolTip(btnTestSsf, "Show the overlay as it looks for an SSF gain");

            numOverlaySize.ValueChanged += (s, e) => ChangeOverlay(o => o.TextSize = (int)numOverlaySize.Value, OSDWin.OSDType.Local, false);
            numOverlayOpacity.ValueChanged += (s, e) => ChangeOverlay(o => o.OpacityPercent = (int)numOverlayOpacity.Value, OSDWin.OSDType.Local, false);
            numOverlayKey.ValueChanged += (s, e) => ChangeOverlay(o => o.HotkeySeconds = (double)numOverlayKey.Value, OSDWin.OSDType.Global, false);
            numOverlaySwitch.ValueChanged += (s, e) => ChangeOverlay(o => o.SwitchSeconds = (double)numOverlaySwitch.Value, OSDWin.OSDType.Local, false);
            btnColorTable.Click += (s, e) => PickColor(o => o.ColorTable, (o, c) => o.ColorTable = c, OSDWin.OSDType.Local, false);
            btnColorSecondary.Click += (s, e) => PickColor(o => o.ColorSecondary, (o, c) => o.ColorSecondary = c, OSDWin.OSDType.Local2, false);
            btnColorGlobal.Click += (s, e) => PickColor(o => o.ColorGlobal, (o, c) => o.ColorGlobal = c, OSDWin.OSDType.Global, false);
            btnColorNight.Click += (s, e) => PickColor(o => o.ColorNight, (o, c) => o.ColorNight = c, OSDWin.OSDType.Global, true);
            btnColorSsf.Click += (s, e) => PickColor(o => o.ColorSsf, (o, c) => o.ColorSsf = c, OSDWin.OSDType.SSFBG, false);
            btnTestTable.Click += (s, e) => TestOverlay(OSDWin.OSDType.Local, false);
            btnTestSecondary.Click += (s, e) => TestOverlay(OSDWin.OSDType.Local2, false);
            btnTestGlobal.Click += (s, e) => TestOverlay(OSDWin.OSDType.Global, false);
            btnTestNight.Click += (s, e) => TestOverlay(OSDWin.OSDType.Global, true);
            btnTestSsf.Click += (s, e) => TestOverlay(OSDWin.OSDType.SSFBG, false);
            ckOverlayOutline.CheckedChanged += (s, e) => ChangeOverlay(o => o.Outline = ckOverlayOutline.Checked, OSDWin.OSDType.Local, false);
            numOutlineWidth.ValueChanged += (s, e) => ChangeOverlay(o => o.OutlineWidth = (int)numOutlineWidth.Value, OSDWin.OSDType.Local, false);
            btnOutlineColor.Click += (s, e) => PickColor(o => o.ColorOutline, (o, c) => o.ColorOutline = c, OSDWin.OSDType.Local, false);
            btnOverlayReset.Click += (s, e) =>
            {
                ChangeOverlay(o =>
                {
                    var d = new OverlaySettings();
                    o.TextSize = d.TextSize; o.OpacityPercent = d.OpacityPercent; o.HotkeySeconds = d.HotkeySeconds; o.SwitchSeconds = d.SwitchSeconds;
                    o.ColorTable = d.ColorTable; o.ColorSecondary = d.ColorSecondary; o.ColorGlobal = d.ColorGlobal; o.ColorNight = d.ColorNight; o.ColorSsf = d.ColorSsf;
                    o.Outline = d.Outline; o.OutlineWidth = d.OutlineWidth; o.ColorOutline = d.ColorOutline;
                }, OSDWin.OSDType.Local, false);
                OverlayUiToControls();
            };

            // position, size, rotation as numbers
            EventHandler place = (s, e) => PlacementFromControls();
            numOvX.ValueChanged += place;
            numOvY.ValueChanged += place;
            numOvW.ValueChanged += place;
            numOvH.ValueChanged += place;
            cboOvRotation.SelectedIndexChanged += place;

            BuildScreenRows();
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            OverlayUiToControls();
        }

        void StopOverlay()
        {
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        }

        void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            try
            {
                if (IsHandleCreated && !IsDisposed)
                    BeginInvoke((MethodInvoker)(() => { KeepOverlayOnAScreen(); BuildScreenRows(); FitTabArea(); OverlayPlacementToControls(); }));
            }
            catch { }
        }

        // ---- screens: one row each, with a button that picks it and a test button that shows the overlay on it

        void BuildScreenRows()
        {
            foreach (Control c in screenControls)
            {
                tabSound.Controls.Remove(c);
                c.Dispose();
            }
            screenControls.Clear();

            float f = Math.Max(1f, textScale);
            Func<int, int> S = v => (int)Math.Round(v * f);
            int y = overlayRows.SelectMany(r => r).Max(c => c.Bottom) + S(14);
            var rows = new List<Control[]>();
            Screen[] screens = Screen.AllScreens;
            Screen here = ScreenOfOverlay();
            var tips = new ToolTip();

            for (int i = 0; i < screens.Length; i++)
            {
                Screen sc = screens[i];
                Rectangle b = sc.Bounds;
                var pick = new RadioButton
                {
                    AutoSize = true,
                    Text = (screens.Length > 1 ? "Show on screen " + (i + 1) : "Show on this screen") + (sc.Primary ? " (main)" : "") + ":  " + b.Width + " x " + b.Height + " at " + b.X + ", " + b.Y,
                    Location = new Point(S(12), y + S(4)),
                    Checked = sc.DeviceName == here.DeviceName
                };
                var test = new Button { Width = S(28), Height = S(26), Location = new Point(S(430), y), Image = PlayIcon(S(16)), ImageAlign = ContentAlignment.MiddleCenter };
                Screen target = sc;
                pick.CheckedChanged += (s, e) => { if (pick.Checked && !overlayUiLoading) MoveOverlayToScreen(target); };
                test.Click += (s, e) => TestOnScreen(target);
                tips.SetToolTip(test, "Show the overlay on this screen for a moment (without moving it)");
                tabSound.Controls.Add(pick);
                tabSound.Controls.Add(test);
                screenControls.Add(pick);
                screenControls.Add(test);
                rows.Add(new Control[] { pick, test });
                y += S(36);
            }
            screenRows = rows.ToArray();
            tabSound.Invalidate();
        }

        Screen ScreenOfOverlay()
        {
            return Screen.FromRectangle(cfg.OSDPos);
        }

        // move the overlay to the same relative place on another screen
        void MoveOverlayToScreen(Screen target)
        {
            Screen here = ScreenOfOverlay();
            Rectangle now = cfg.OSDPos;
            IntRect moved = OverlayPlacement.MapToScreen(ToInt(now), ToInt(here.Bounds), ToInt(target.Bounds));
            cfg.OSDPos = ToRect(moved);
            SetCfgDirty();
            Log.Info("Overlay moved to the screen at " + target.Bounds.X + ", " + target.Bounds.Y + ": " + cfg.OSDPos.X + ", " + cfg.OSDPos.Y + ", " + cfg.OSDPos.Width + " x " + cfg.OSDPos.Height);
            if (osdwin != null)
                osdwin.ApplyPlacement(cfg.OSDPos);
            OverlayPlacementToControls();
            PreviewOverlay(OSDWin.OSDType.Local, false, 3000);
        }

        // show the overlay on a screen for a moment, where it would go (the same relative place), without moving it
        void TestOnScreen(Screen target)
        {
            if (osdwin != null && osdwin.InSetup())
            {
                MessageBox.Show("Close Placement first (press Done on the overlay).", "PinVol");
                return;
            }
            Screen here = ScreenOfOverlay();
            overlayTempRect = ToRect(OverlayPlacement.MapToScreen(ToInt(cfg.OSDPos), ToInt(here.Bounds), ToInt(target.Bounds)));
            overlayTempOn = true;
            if (osdwin != null)
            {
                osdwin.Close();         // it is made again, at the test place
                osdwin = null;
            }
            ShowOSD(OSDWin.OSDType.Local, 3000);
            var off = new Timer { Interval = 1500 };      // the window has its place by then
            off.Tick += (s, e) => { off.Stop(); off.Dispose(); overlayTempOn = false; };
            off.Start();
        }

        // ---- position, size and rotation as numbers

        public void OverlayPlacementToControls()
        {
            if (numOvX == null)
                return;
            bool was = overlayUiLoading;
            overlayUiLoading = true;
            try
            {
                Rectangle r = cfg.OSDPos;
                SetNum(numOvX, r.X);
                SetNum(numOvY, r.Y);
                SetNum(numOvW, r.Width);
                SetNum(numOvH, r.Height);
                int idx = cboOvRotation.Items.IndexOf(cfg.OSDRotation.ToString());
                if (idx >= 0)
                    cboOvRotation.SelectedIndex = idx;
                // the screen it is on
                Screen here = ScreenOfOverlay();
                foreach (RadioButton rb in screenControls.OfType<RadioButton>())
                    rb.Checked = false;
                Screen[] all = Screen.AllScreens;
                int n = Array.FindIndex(all, s => s.DeviceName == here.DeviceName);
                var radios = screenControls.OfType<RadioButton>().ToList();
                if (n >= 0 && n < radios.Count)
                    radios[n].Checked = true;
            }
            finally { overlayUiLoading = was; }
        }

        static void SetNum(NumericUpDown n, int v)
        {
            n.Value = Math.Max(n.Minimum, Math.Min(n.Maximum, v));
        }

        void PlacementFromControls()
        {
            if (overlayUiLoading)
                return;
            var r = new Rectangle((int)numOvX.Value, (int)numOvY.Value, (int)numOvW.Value, (int)numOvH.Value);
            int rot;
            if (!int.TryParse(Convert.ToString(cboOvRotation.SelectedItem), out rot))
                rot = cfg.OSDRotation;
            cfg.OSDPos = r;
            cfg.OSDRotation = rot;
            SetCfgDirty();
            if (osdwin != null)
                osdwin.ApplyPlacement(r);
            OverlayPlacementToControls();           // which screen it is on now
            PreviewOverlay(OSDWin.OSDType.Local, false, 3000);
        }

        // ---- the look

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
                ShowColor(btnOutlineColor, overlay.ColorOutline);
                ckOverlayOutline.Checked = overlay.Outline;
                numOutlineWidth.Value = overlay.OutlineWidth;
            }
            finally { overlayUiLoading = false; }
            OverlayPlacementToControls();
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
            PreviewOverlay(preview, night, 3000);
        }

        // show the overlay (in Placement mode the window is on screen already)
        void PreviewOverlay(OSDWin.OSDType type, bool night, int ms)
        {
            if (osdwin != null && osdwin.InSetup())
            {
                osdType = type;
                previewNight = night;
                osdwin.Invalidate();
                return;
            }
            ShowOSD(type, ms);
            previewNight = night;
            if (osdwin != null)
                osdwin.Invalidate();
        }

        void TestOverlay(OSDWin.OSDType type, bool night)
        {
            PreviewOverlay(type, night, Math.Max(3000, overlay.HotkeyMs));
        }
    }
}
