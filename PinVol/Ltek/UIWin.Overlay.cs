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
        Button btnTestTable, btnTestSecondary, btnTestGlobal, btnTestNight, btnTestSsf, btnOutlineColor;
        CheckBox ckOverlayOutline, ckOverlayShadow, ckOverlayPlate;
        NumericUpDown numOutlineWidth, numPlateOpacity;
        Button btnPlateColor;
        List<OverlayPlace> places = new List<OverlayPlace>();     // one per connected screen
        readonly List<ScreenRow> screenUi = new List<ScreenRow>();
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
        public bool OverlayShadowOn { get { return overlay.Shadow; } }
        public bool OverlayPlateOn { get { return overlay.Plate; } }
        public Color OverlayPlateColor { get { return Rgb(overlay.ColorPlate); } }
        public double OverlayPlateOpacity { get { return overlay.PlateOpacity; } }
        // the window is see-through in this color (next to the outline's, see OverlaySettings.ColorKeyFor)
        public Color OverlayKeyColor { get { return Rgb(OverlaySettings.ColorKeyFor(overlay.Outline ? overlay.ColorOutline : 0x000000)); } }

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
            if (screenUi.Count > 0)
                ResolvePlaces();        // read again after "reload"
            osdHotkeyTime = overlay.HotkeyMs;
            osdAppSwitchTime = overlay.SwitchMs;
            if (osdwin != null)
                osdwin.ApplyStyle();
        }

        static IntRect ToInt(Rectangle r) { return new IntRect(r.X, r.Y, r.Width, r.Height); }
        static Rectangle ToRect(IntRect r) { return new Rectangle(r.X, r.Y, r.Width, r.Height); }

        // ---- the places, one per screen

        static List<ScreenArea> Areas()
        {
            return Screen.AllScreens.Select(s => new ScreenArea { Name = OverlayScreens.ShortName(s.DeviceName), Bounds = ToInt(s.Bounds), Primary = s.Primary }).ToList();
        }

        // work out the places of the connected screens (from PinVolExtras.ini and mjr's OSDPos) and save them
        void ResolvePlaces()
        {
            places = OverlayScreens.Resolve(Areas(), extras, ToInt(cfg.OSDPos), cfg.OSDRotation);
            SavePlaces();
        }

        void SavePlaces()
        {
            var before = new Dictionary<string, string>(extras.Settings, StringComparer.OrdinalIgnoreCase);
            OverlayPlace main = OverlayScreens.Store(places, extras);
            if (extras.Settings.Count != before.Count || extras.Settings.Any(p => !before.ContainsKey(p.Key) || before[p.Key] != p.Value))
                MarkExtrasDirty();
            if (main != null && (cfg.OSDPos != ToRect(main.Rect) || cfg.OSDRotation != main.Rotation))
            {
                cfg.OSDPos = ToRect(main.Rect);
                cfg.OSDRotation = main.Rotation;
                SetCfgDirty();
            }
        }

        public OverlayPlace PlaceFor(string screen)
        {
            return places.FirstOrDefault(p => p.Screen == screen)
                ?? new OverlayPlace { Screen = screen, Rect = ToInt(cfg.OSDPos), Rotation = cfg.OSDRotation };
        }

        public Rectangle PlaceRect(string screen) { return ToRect(PlaceFor(screen).Rect); }

        // from the overlay window in Placement mode
        public void SetPlaceRect(string screen, Rectangle r)
        {
            OverlayPlace p = places.FirstOrDefault(x => x.Screen == screen);
            if (p == null || r.Width <= 0 || r.Height <= 0)
                return;
            p.Rect = ToInt(r);
            SavePlaces();
            PlacesToControls();
        }

        public void SetPlaceRotation(string screen, int rotation)
        {
            OverlayPlace p = places.FirstOrDefault(x => x.Screen == screen);
            if (p == null)
                return;
            p.Rotation = rotation;
            SavePlaces();
            PlacesToControls();
        }

        // ---- the overlay windows: one for each screen that is switched on (or one screen, for Placement and tests)

        sealed class OverlaySet
        {
            readonly List<OSDWin> windows = new List<OSDWin>();
            readonly bool single;
            bool closing;
            public readonly string OnlyScreen;
            public event Action Closed;             // a window was closed from outside (not by Close below)

            public OverlaySet(UIWin main, string onlyScreen = null)
            {
                single = onlyScreen != null;
                OnlyScreen = onlyScreen;
                foreach (string name in single ? new[] { onlyScreen } : main.places.Where(p => p.Enabled).Select(p => p.Screen).ToArray())
                    windows.Add(new OSDWin(main) { ScreenName = name });
            }

            public void Open()
            {
                foreach (OSDWin w in windows)
                {
                    w.Opacity = 0;
                    w.Visible = false;
                    w.FormClosed += (s, e) =>
                    {
                        Action h = Closed;
                        if (!closing && h != null)
                        {
                            windows.Clear();
                            h();
                        }
                    };
                    w.Show();
                }
            }

            public void ShowOnTop()
            {
                foreach (OSDWin w in windows)
                {
                    ShowWindow(w.Handle, SW_SHOW_NO_ACTIVATE);
                    SetWindowPos(w.Handle, HWND_TOPMOST, -1, -1, -1, -1, SWP_NOMOVE | SWP_NOSIZE | SWP_NOOWNERZORDER | SWP_NOACTIVATE);
                }
            }

            public bool InSetup() { return windows.Any(w => w.InSetup()); }
            public bool Stale { get { return single && !InSetup(); } }
            public void Setup(bool on) { foreach (OSDWin w in windows) w.Setup(on); }
            public void Invalidate() { foreach (OSDWin w in windows) w.Invalidate(); }
            public void ApplyStyle() { foreach (OSDWin w in windows) w.ApplyStyle(); }
            public void Close()
            {
                closing = true;
                foreach (OSDWin w in windows.ToArray())
                    w.Close();
                windows.Clear();
            }

            public void ApplyPlacement(string screen, Rectangle r)
            {
                foreach (OSDWin w in windows.Where(w => w.ScreenName == screen))
                    w.ApplyPlacement(r);
            }

            public double Opacity
            {
                get { return windows.Count > 0 ? windows[0].Opacity : 0; }
                set { foreach (OSDWin w in windows) w.Opacity = value; }
            }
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
            ResolvePlaces();
            float f = Math.Max(1f, textScale);
            Func<int, int> S = v => (int)Math.Round(v * f);
            int y = tabSound.Controls.Cast<Control>().Max(c => c.Bottom) + S(14);
            int x0 = S(12);

            Func<string, int, int, Label> text = (t, x, yy) => new Label { Text = t, AutoSize = true, Location = new Point(x, yy) };
            Func<int, int, int, decimal, decimal, int, NumericUpDown> num = (x, yy, w, min, max, places) =>
                new NumericUpDown { Minimum = min, Maximum = max, DecimalPlaces = places, Width = w, Location = new Point(x, yy) };

            // Visibility's "show for" row comes first (the section sits above the others), then the style rows
            int yShow = y;
            y += S(36);

            // row 1: text size, opacity
            var l1 = text("Overlay text size:", x0, y + S(3));
            numOverlaySize = num(S(120), y, S(52), 10, 72, 0);
            var l2 = text("pt", S(178), y + S(3));
            var l3 = text("Opacity:", S(220), y + S(3));
            numOverlayOpacity = num(S(280), y, S(52), 20, 100, 0);
            var l4 = text("%", S(338), y + S(3));
            numOverlayOpacity.Increment = 5;

            // row 2: how long it stays
            var l5 = text("Show for", x0, yShow + S(3));
            numOverlayKey = num(S(72), yShow, S(56), 0.5m, 15m, 1);
            numOverlayKey.Increment = 0.5m;
            var l6 = text("s after a key press", S(134), yShow + S(3));
            numOverlaySwitch = num(S(262), yShow, S(56), 0.5m, 15m, 1);
            numOverlaySwitch.Increment = 0.5m;
            var l7 = text("s after a table switch", S(324), yShow + S(3));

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

            // row 5: shadow (only when there is no outline), backing plate with its color and opacity
            y += S(34);
            ckOverlayShadow = new CheckBox { Text = "Shadow behind the text (when the outline is off)", AutoSize = true, Location = new Point(x0, y + S(3)) };
            y += S(34);
            ckOverlayPlate = new CheckBox { Text = "Backing plate", AutoSize = true, Location = new Point(x0, y + S(3)) };
            btnPlateColor = new Button { Text = "Plate color", Width = S(110), Height = S(26), Location = new Point(S(150), y), UseVisualStyleBackColor = false, FlatStyle = FlatStyle.Standard };
            var l13 = text("Opacity:", S(280), y + S(5));
            numPlateOpacity = num(S(340), y + S(2), S(52), 10, 100, 0);
            numPlateOpacity.Increment = 5;
            var l14 = text("%", S(398), y + S(5));

            // row 6
            y += S(38);
            btnOverlayReset = new Button { Text = "Reset overlay look", Width = S(150), Height = S(26), Location = new Point(x0, y) };
            var l9 = text("Changes show on the screen right away.", S(172), y + S(5));

            // mjr's "Customize" link and sample picture go: each screen below has its own Placement button
            btnSetUpOSD.Visible = false;
            pictureBox3.Visible = false;

            tabSound.Controls.AddRange(new Control[] { l1, numOverlaySize, l2, l3, numOverlayOpacity, l4, l5, numOverlayKey, l6, numOverlaySwitch, l7,
                l8, btnColorTable, btnTestTable, btnColorSecondary, btnTestSecondary, btnColorGlobal, btnTestGlobal, btnColorNight, btnTestNight, btnColorSsf, btnTestSsf,
                ckOverlayOutline, l11, numOutlineWidth, l12, btnOutlineColor,
                ckOverlayShadow, ckOverlayPlate, btnPlateColor, l13, numPlateOpacity, l14,
                btnOverlayReset, l9 });
            overlayRows = new[]
            {
                new Control[] { l1, numOverlaySize, l2, l3, numOverlayOpacity, l4 },
                new Control[] { l5, numOverlayKey, l6, numOverlaySwitch, l7 },
                new Control[] { l8, btnColorTable, btnTestTable, btnColorSecondary, btnTestSecondary, btnColorGlobal, btnTestGlobal, btnColorNight, btnTestNight, btnColorSsf, btnTestSsf },
                new Control[] { ckOverlayOutline, l11, numOutlineWidth, l12, btnOutlineColor },
                new Control[] { ckOverlayShadow },
                new Control[] { ckOverlayPlate, btnPlateColor, l13, numPlateOpacity, l14 },
                new Control[] { btnOverlayReset, l9 },
            };

            // the three sections (each a chip that switches it on or off, and a box that holds its settings): when it shows, where, how it looks
            overlaySections.Clear();
            NewSection("Visibility", new Control[] { ckOSDOnHotkeys, ckOSDOnAppSwitch, l5, numOverlayKey, l6, numOverlaySwitch, l7 });
            NewSection("Locations", new Control[0]);
            NewSection("Style", new Control[] { l1, numOverlaySize, l2, l3, numOverlayOpacity, l4,
                l8, btnColorTable, btnTestTable, btnColorSecondary, btnTestSecondary, btnColorGlobal, btnTestGlobal, btnColorNight, btnTestNight, btnColorSsf, btnTestSsf,
                ckOverlayOutline, l11, numOutlineWidth, l12, btnOutlineColor, ckOverlayShadow, ckOverlayPlate, btnPlateColor, l13, numPlateOpacity, l14,
                btnOverlayReset, l9 });
            tabSound.Resize += (s, e) => SizeSectionBoxes();

            var tips = new ToolTip();
            tips.SetToolTip(btnColorTable, "Color of the table volume (the default sound card). Click to change.");
            tips.SetToolTip(btnColorSecondary, "Color of the table volume for the secondary sound cards. Click to change.");
            tips.SetToolTip(btnColorGlobal, "Color of the global volume. Click to change.");
            tips.SetToolTip(btnColorNight, "Color of the global volume in night mode. Click to change.");
            tips.SetToolTip(btnColorSsf, "Color of the SSF gain levels. Click to change.");
            tips.SetToolTip(ckOverlayOutline, "An edge around the letters and bars (black by default): readable on any background.");
            tips.SetToolTip(ckOverlayShadow, "A 1 pixel dark shadow behind the text. Not drawn while the outline is on.");
            tips.SetToolTip(ckOverlayPlate, "A colored, see-through plate behind the whole overlay area (the area you set with Placement).");
            tips.SetToolTip(btnPlateColor, "Color of the backing plate. Click to change.");
            tips.SetToolTip(numPlateOpacity, "How solid the plate is: 100 % hides what is behind it.");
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
            ckOverlayOutline.CheckedChanged += (s, e) =>
            {
                ckOverlayShadow.Enabled = !ckOverlayOutline.Checked;
                ChangeOverlay(o => o.Outline = ckOverlayOutline.Checked, OSDWin.OSDType.Local, false);
            };
            numOutlineWidth.ValueChanged += (s, e) => ChangeOverlay(o => o.OutlineWidth = (int)numOutlineWidth.Value, OSDWin.OSDType.Local, false);
            btnOutlineColor.Click += (s, e) => PickColor(o => o.ColorOutline, (o, c) => o.ColorOutline = c, OSDWin.OSDType.Local, false);
            ckOverlayShadow.CheckedChanged += (s, e) => ChangeOverlay(o => o.Shadow = ckOverlayShadow.Checked, OSDWin.OSDType.Local, false);
            ckOverlayPlate.CheckedChanged += (s, e) => ChangeOverlay(o => o.Plate = ckOverlayPlate.Checked, OSDWin.OSDType.Local, false);
            numPlateOpacity.ValueChanged += (s, e) => ChangeOverlay(o => o.PlateOpacityPercent = (int)numPlateOpacity.Value, OSDWin.OSDType.Local, false);
            btnPlateColor.Click += (s, e) => PickColor(o => o.ColorPlate, (o, c) => o.ColorPlate = c, OSDWin.OSDType.Local, false);
            btnOverlayReset.Click += (s, e) =>
            {
                ChangeOverlay(o =>
                {
                    var d = new OverlaySettings();
                    o.TextSize = d.TextSize; o.OpacityPercent = d.OpacityPercent; o.HotkeySeconds = d.HotkeySeconds; o.SwitchSeconds = d.SwitchSeconds;
                    o.ColorTable = d.ColorTable; o.ColorSecondary = d.ColorSecondary; o.ColorGlobal = d.ColorGlobal; o.ColorNight = d.ColorNight; o.ColorSsf = d.ColorSsf;
                    o.Outline = d.Outline; o.OutlineWidth = d.OutlineWidth; o.ColorOutline = d.ColorOutline;
                    o.Shadow = d.Shadow; o.Plate = d.Plate; o.ColorPlate = d.ColorPlate; o.PlateOpacityPercent = d.PlateOpacityPercent;
                }, OSDWin.OSDType.Local, false);
                OverlayUiToControls();
            };

            BuildScreenRows();
            LayoutOverlaySections();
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
                    BeginInvoke((MethodInvoker)(() =>
                    {
                        if (osdwin != null) { osdwin.Close(); osdwin = null; }
                        ResolvePlaces();
                        BuildScreenRows();
                        PlacesToControls();
                        ThemeControl(tabSound);
                        FitTabArea();
                    }));
            }
            catch { }
        }

        // ---- screens: a checkbox, Placement and test button, and position / size / rotation for each

        sealed class ScreenRow
        {
            public string Name;
            public CheckBox On;
            public Button Placement;
            public NumericUpDown X, Y, W, H;
            public ComboBox Rotation;
        }

        void BuildScreenRows()
        {
            foreach (Control c in screenControls)
            {
                if (c.Parent != null)
                    c.Parent.Controls.Remove(c);
                c.Dispose();
            }
            screenControls.Clear();
            screenUi.Clear();

            float f = Math.Max(1f, textScale);
            Func<int, int> S = v => (int)Math.Round(v * f);
            int y = 0;      // relative to the Locations section; LayoutOverlaySections puts it in place
            var rows = new List<Control[]>();
            Screen[] screens = Screen.AllScreens;
            var tips = new ToolTip();

            for (int i = 0; i < screens.Length; i++)
            {
                Screen sc = screens[i];
                Rectangle b = sc.Bounds;
                var row = new ScreenRow { Name = OverlayScreens.ShortName(sc.DeviceName) };
                var controls = new List<Control>();

                row.On = new CheckBox
                {
                    AutoSize = true,
                    Text = "Screen " + (i + 1) + (sc.Primary ? " (main)" : "") + ":  " + b.Width + " x " + b.Height + " at " + b.X + ", " + b.Y,
                    Location = new Point(S(12), y + S(4))
                };
                var placement = new Button { Text = "Placement", Width = S(90), Height = S(26), Location = new Point(S(390), y) };
                var test = new Button { Width = S(28), Height = S(26), Location = new Point(S(486), y), Image = PlayIcon(S(16)), ImageAlign = ContentAlignment.MiddleCenter };
                row.Placement = placement;
                controls.AddRange(new Control[] { row.On, placement, test });

                int y2 = y + S(32);
                Func<string, int, Label> label = (t, x) => new Label { Text = t, AutoSize = true, Location = new Point(S(x), y2 + S(3)) };
                Func<int, int, int, NumericUpDown> num = (x, min, max) => new NumericUpDown { Minimum = min, Maximum = max, Width = S(66), Location = new Point(S(x), y2) };
                var lx = label("X:", 30); row.X = num(52, -32000, 32000);
                var ly = label("Y:", 126); row.Y = num(148, -32000, 32000);
                var lw = label("Width:", 224); row.W = num(270, 20, 10000);
                var lh = label("Height:", 344); row.H = num(394, 20, 10000);
                var lr = label("Rotation:", 468);
                row.Rotation = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(54), Location = new Point(S(532), y2) };
                row.Rotation.Items.AddRange(new object[] { "0", "90", "180", "270" });
                controls.AddRange(new Control[] { lx, row.X, ly, row.Y, lw, row.W, lh, row.H, lr, row.Rotation });

                row.On.CheckedChanged += (s, e) => ScreenToggled(row);
                placement.Click += (s, e) => PlacementFor(row.Name);
                test.Click += (s, e) => TestOnScreen(row.Name);
                EventHandler place = (s, e) => NumbersChanged(row);
                row.X.ValueChanged += place;
                row.Y.ValueChanged += place;
                row.W.ValueChanged += place;
                row.H.ValueChanged += place;
                row.Rotation.SelectedIndexChanged += place;
                tips.SetToolTip(row.On, "Show the overlay on this screen");
                tips.SetToolTip(placement, "Set where the overlay is on this screen, how big, and which way it runs, with the mouse. Press again (Done) when finished.");
                tips.SetToolTip(test, "Show the overlay on this screen for a moment");

                screenControls.AddRange(controls);
                screenUi.Add(row);
                rows.Add(controls.ToArray());
                y = y2 + S(42);
            }
            screenRows = rows.ToArray();
            OverlaySection loc = overlaySections.FirstOrDefault(s => s.Name == "Locations");
            if (loc != null)
            {
                loc.Group.Controls.AddRange(screenControls.ToArray());
                loc.SetControls(screenControls);
                LayoutOverlaySections();
            }
            UpdatePlacementButtons();
            tabSound.Invalidate();
        }

        // ---- the sections of the tab: Visibility, Locations, Style. A row of chips under the tab buttons switches
        // each on or off; a section that is on shows in a box with a thin border (like the SSF box on the main
        // page), one under the other. Which are on is remembered in PinVolExtras.ini.

        // a pill-shaped toggle button, painted like the tab buttons
        sealed class ChipButton : Button
        {
            public bool On;
            public Action<Graphics, Rectangle, string, Font, bool, bool> PaintChip;
            bool hot;

            public ChipButton()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
                FlatStyle = FlatStyle.Flat;
                Cursor = Cursors.Hand;
            }

            protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
            protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(Parent != null ? Parent.BackColor : SystemColors.Control);
                if (PaintChip != null)
                    PaintChip(e.Graphics, new Rectangle(0, 0, Width - 1, Height - 1), Text, Font, On, hot);
                if (Focused && ShowFocusCues)
                    ControlPaint.DrawFocusRectangle(e.Graphics, new Rectangle(3, 3, Width - 7, Height - 7));
            }
        }

        sealed class OverlaySection
        {
            public string Name;
            public ChipButton Chip;
            public GroupBox Group;
            public bool Open;
            public List<Control> Controls = new List<Control>();
            public Dictionary<Control, int> Rel = new Dictionary<Control, int>();   // top, from the section's first row
            public int Height;

            // the controls as they are placed now (their tops are the layout inside the section)
            public void SetControls(IEnumerable<Control> controls)
            {
                Controls = controls.ToList();
                Rel.Clear();
                Height = 0;
                if (Controls.Count == 0)
                    return;
                int top = Controls.Min(c => c.Top);
                foreach (Control c in Controls)
                {
                    Rel[c] = c.Top - top;
                    Height = Math.Max(Height, c.Bottom - top);
                }
            }
        }

        readonly List<OverlaySection> overlaySections = new List<OverlaySection>();
        const string SectionsSetting = "OverlaySectionsOpen";

        OverlaySection NewSection(string name, Control[] controls)
        {
            float f = Math.Max(1f, textScale);
            string saved;
            // off until the user switches it on, except Style (the one that is used most)
            string open = extras.Settings.TryGetValue(SectionsSetting, out saved) ? saved : "Style";
            var sec = new OverlaySection
            {
                Name = name,
                Open = open.Split(',').Any(x => string.Equals(x.Trim(), name, StringComparison.OrdinalIgnoreCase))
            };
            sec.Chip = new ChipButton { Text = name, On = sec.Open, PaintChip = PaintChip, AccessibleName = name, Height = (int)Math.Round(28 * f) };
            sec.Chip.Width = TextRenderer.MeasureText(name, sec.Chip.Font).Width + (int)Math.Round(34 * f);
            sec.Chip.Click += (s, e) => ToggleSection(sec);
            sec.Group = new GroupBox { Text = name };
            sec.SetControls(controls);
            tabSound.Controls.Add(sec.Group);
            foreach (Control c in sec.Controls)
                sec.Group.Controls.Add(c);          // the tops are the ones from before; LayoutOverlaySections moves them
            tabSound.Controls.Add(sec.Chip);
            overlaySections.Add(sec);
            return sec;
        }

        // a chip looks like the tab buttons: filled with the accent color when it is on
        void PaintChip(Graphics g, Rectangle b, string text, Font font, bool on, bool hot)
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Color fill, line, fore;
            if (palette != null)
            {
                fill = on ? Rgb(palette.AccentText) : hot ? Rgb(palette.PageBack) : Rgb(palette.TabSelBack);
                line = on ? Rgb(palette.AccentText) : Rgb(AccentPalette.Mix(darkTheme ? 0x505050 : 0xB0B0B0, palette.Accent, 0.35));
                fore = on ? Rgb(palette.SelText) : Rgb(palette.TabIdleText);
            }
            else
            {
                fill = on ? SystemColors.Highlight : SystemColors.ControlLightLight;
                line = SystemColors.ControlDark;
                fore = on ? SystemColors.HighlightText : SystemColors.ControlText;
            }
            using (var path = RoundRect(b, b.Height / 2))
            using (var br = new SolidBrush(fill))
            using (var pen = new Pen(line))
            {
                g.FillPath(br, path);
                g.DrawPath(pen, path);
            }
            TextRenderer.DrawText(g, text, font, b, fore, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }

        void SizeSectionBoxes()
        {
            float f = Math.Max(1f, textScale);
            int margin = (int)Math.Round(8 * f);
            int w = Math.Max((int)Math.Round(300 * f), tabSound.ClientSize.Width - 2 * margin);
            foreach (OverlaySection sec in overlaySections)
                if (sec.Group.Width != w)
                    sec.Group.Width = w;
        }

        void ToggleSection(OverlaySection sec)
        {
            sec.Open = !sec.Open;
            sec.Chip.On = sec.Open;
            sec.Chip.Invalidate();
            extras.Settings[SectionsSetting] = string.Join(",", overlaySections.Where(s => s.Open).Select(s => s.Name).ToArray());
            MarkExtrasDirty();
            LayoutOverlaySections();
            FitTabArea();
            tabSound.Invalidate(true);
        }

        // the box of a section that is off (hidden; the tab's height leaves it out)
        bool OverlayControlCollapsed(Control c)
        {
            return overlaySections.Any(s => !s.Open && s.Group == c);
        }

        // the chips in a row, then the boxes of the sections that are on, one under the other
        void LayoutOverlaySections()
        {
            if (overlaySections.Count == 0)
                return;
            float f = Math.Max(1f, textScale);
            Func<int, int> S = v => (int)Math.Round(v * f);
            SizeSectionBoxes();
            int y = S(8), x = S(10);
            // the order on the page: Visibility, Locations, Style
            string[] order = { "Visibility", "Locations", "Style" };
            foreach (string name in order)
            {
                OverlaySection sec = overlaySections.FirstOrDefault(s => s.Name == name);
                if (sec == null)
                    continue;
                sec.Chip.Location = new Point(x, y);
                x = sec.Chip.Right + S(8);
            }
            y += S(28) + S(10);
            int title = Math.Max(S(20), Font.Height + S(6));        // room for the box's title line
            foreach (string name in order)
            {
                OverlaySection sec = overlaySections.FirstOrDefault(s => s.Name == name);
                if (sec == null)
                    continue;
                sec.Group.Visible = sec.Open;
                if (!sec.Open)
                    continue;
                foreach (Control c in sec.Controls)
                    c.Top = title + S(4) + sec.Rel[c];
                sec.Group.Location = new Point(S(8), y);
                sec.Group.Height = title + S(4) + sec.Height + S(10);
                y = sec.Group.Bottom + S(8);
            }
        }

        void ScreenToggled(ScreenRow row)
        {
            if (overlayUiLoading)
                return;
            OverlayPlace p = places.FirstOrDefault(x => x.Screen == row.Name);
            if (p == null)
                return;
            if (!row.On.Checked && places.Count(x => x.Enabled) <= 1)
            {
                // one screen stays on; the two check boxes above switch the overlay off altogether
                PlacesToControls();
                return;
            }
            p.Enabled = row.On.Checked;
            if (osdwin != null) { osdwin.Close(); osdwin = null; }
            UpdatePlacementButtons();
            SavePlaces();
            Log.Info("Overlay " + (p.Enabled ? "on" : "off") + " on screen " + p.Screen);
            PreviewOverlay(OSDWin.OSDType.Local, false, 3000);
        }

        // The Placement / Done button of one screen. Placement shows that screen's overlay alone, with a border to
        // drag and size it; Done (here or on the overlay) ends it.
        void PlacementFor(string screen)
        {
            if (osdwin != null && osdwin.InSetup())
            {
                if (osdwin.OnlyScreen == screen)
                {
                    osdwin.Setup(false);            // fades out; PlacementEnded updates the buttons
                    return;
                }
                osdwin.Close();                     // over to this screen (the other place is saved already)
                osdwin = null;
            }
            if (osdwin != null)
                osdwin.Close();
            previewNight = false;
            osdType = OSDWin.OSDType.Local;
            osdwin = new OverlaySet(this, screen);
            osdwin.Open();
            osdwin.ShowOnTop();
            osdwin.Setup(true);
            OverlaySet set = osdwin;
            set.Closed += () =>
            {
                // closed with the X of its border while being placed
                if (osdwin == set)
                    osdwin = null;
                UpdatePlacementButtons();
            };
            UpdatePlacementButtons();
        }

        // the overlay left Placement (its own Done button, or ours)
        public void PlacementEnded()
        {
            UpdatePlacementButtons();
        }

        void UpdatePlacementButtons()
        {
            string placing = osdwin != null && osdwin.InSetup() ? osdwin.OnlyScreen : null;
            foreach (ScreenRow row in screenUi)
                row.Placement.Text = row.Name == placing ? "Done" : "Placement";
        }

        // show the overlay on one screen for a moment, switched on or not
        void TestOnScreen(string screen)
        {
            if (osdwin != null && osdwin.InSetup())
            {
                MessageBox.Show("Close Placement first (press Done on the overlay).", "PinVol Reborn");
                return;
            }
            if (osdwin != null)
                osdwin.Close();
            osdwin = new OverlaySet(this, screen);
            osdwin.Open();
            previewNight = false;
            osdType = OSDWin.OSDType.Local;
            osdwin.Invalidate();
            osdwin.ShowOnTop();
            osdwin.Opacity = OverlayOpacity;
            SetTimer(ref osdOffTime, 3000);
            updateTimer.Enabled = true;
        }

        // ---- position, size and rotation as numbers

        void PlacesToControls()
        {
            bool was = overlayUiLoading;
            overlayUiLoading = true;
            try
            {
                foreach (ScreenRow row in screenUi)
                {
                    OverlayPlace p = PlaceFor(row.Name);
                    row.On.Checked = p.Enabled;
                    SetNum(row.X, p.Rect.X);
                    SetNum(row.Y, p.Rect.Y);
                    SetNum(row.W, p.Rect.Width);
                    SetNum(row.H, p.Rect.Height);
                    int idx = row.Rotation.Items.IndexOf(p.Rotation.ToString());
                    if (idx >= 0)
                        row.Rotation.SelectedIndex = idx;
                }
            }
            finally { overlayUiLoading = was; }
        }

        static void SetNum(NumericUpDown n, int v)
        {
            n.Value = Math.Max(n.Minimum, Math.Min(n.Maximum, v));
        }

        void NumbersChanged(ScreenRow row)
        {
            if (overlayUiLoading)
                return;
            OverlayPlace p = places.FirstOrDefault(x => x.Screen == row.Name);
            if (p == null)
                return;
            p.Rect = new IntRect((int)row.X.Value, (int)row.Y.Value, (int)row.W.Value, (int)row.H.Value);
            int rot;
            if (int.TryParse(Convert.ToString(row.Rotation.SelectedItem), out rot))
                p.Rotation = rot;
            SavePlaces();
            if (osdwin != null && osdwin.InSetup())
            {
                osdwin.ApplyPlacement(p.Screen, ToRect(p.Rect));
                return;
            }
            TestOnScreen(p.Screen);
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
                ckOverlayShadow.Checked = overlay.Shadow;
                ckOverlayShadow.Enabled = !overlay.Outline;
                ckOverlayPlate.Checked = overlay.Plate;
                ShowColor(btnPlateColor, overlay.ColorPlate);
                numPlateOpacity.Value = overlay.PlateOpacityPercent;
            }
            finally { overlayUiLoading = false; }
            PlacesToControls();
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
