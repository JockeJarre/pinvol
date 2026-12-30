using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PinVol
{
    public partial class OSDWin : Form
    {
        public enum OSDType
        {
            None,
            Local,      // local table setting for default audio device
            Local2,     // local table setting for secondary audio device
            Global,      // global volume setting
            SSFBG,         // SSF Back Glass volume setting
            SSFRS,         // SSF Rear Sides volume setting
            SSFFS,         // SSF Front Sides volume setting
        };

        public OSDWin(UIWin mainwin)
        {
            this.mainwin = mainwin;
            InitializeComponent();

            // set up drawing objects for the label text
            font = new Font(SystemFonts.CaptionFont.FontFamily, mainwin.OverlayTextSizePt);
            titleFmt = new StringFormat(StringFormatFlags.NoWrap);
            titleFmt.Alignment = StringAlignment.Center;
            titleFmt.LineAlignment = StringAlignment.Far;

            // set the night mode icon transparency
            nightMode.MakeTransparent(nightMode.GetPixel(0, 0));
        }

        // PinVol (Ltek): the text size changed
        public void ApplyStyle()
        {
            Font old = font;
            font = new Font(SystemFonts.CaptionFont.FontFamily, mainwin.OverlayTextSizePt);
            if (old != null)
                old.Dispose();
            ApplyKeyColor();
            SyncPlate();
            Invalidate();
        }

        // PinVol (Ltek): the window is see-through in a color next to the outline's, so the soft edges of the
        // letters don't leave a light halo (the setup window keeps the plain gray, since it isn't see-through)
        void ApplyKeyColor()
        {
            if (setupMode)
                return;
            Color key = mainwin.OverlayKeyColor;
            BackColor = key;
            TransparencyKey = key;
        }

        // PinVol (Ltek): the backing plate is a window of its own right behind this one, with the plate's color and
        // opacity, so it is really see-through (a see-through-color window can't blend). It follows this window's
        // place, opacity and visibility.
        sealed class PlateWin : Form
        {
            const int WS_EX_TOOLWINDOW = 0x80, WS_EX_TRANSPARENT = 0x20, WS_EX_NOACTIVATE = 0x08000000, WS_EX_LAYERED = 0x80000;

            public PlateWin()
            {
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                TopMost = true;
                Opacity = 0;
            }

            protected override bool ShowWithoutActivation { get { return true; } }

            protected override CreateParams CreateParams
            {
                get
                {
                    CreateParams cp = base.CreateParams;
                    cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_LAYERED;     // no taskbar button, clicks pass through
                    return cp;
                }
            }
        }

        PlateWin plate;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);
        const int SW_SHOWNOACTIVATE = 4;
        const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOACTIVATE = 0x10;

        // show, move, color and fade the plate to match this window (or hide it)
        void SyncPlate()
        {
            bool want = mainwin.OverlayPlateOn && !setupMode && base.Opacity > 0 && IsHandleCreated && Visible;
            if (!want)
            {
                if (plate != null && plate.IsHandleCreated)
                    plate.Opacity = 0;
                return;
            }
            if (plate == null || plate.IsDisposed)
                plate = new PlateWin();
            plate.BackColor = mainwin.OverlayPlateColor;
            plate.Bounds = new Rectangle(PointToScreen(Point.Empty), ClientSize);
            plate.Opacity = Math.Max(0.0, Math.Min(1.0, mainwin.OverlayPlateOpacity * base.Opacity));
            if (!plate.Visible)
                plate.Show();
            ShowWindow(plate.Handle, SW_SHOWNOACTIVATE);
            // the plate goes directly behind this window (and so on top of every other window, like this one)
            SetWindowPos(plate.Handle, Handle, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }

        // the overlay's opacity (the fade) also sets the plate's
        public new double Opacity
        {
            get { return base.Opacity; }
            set
            {
                base.Opacity = value;
                SyncPlate();
            }
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            SyncPlate();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (plate != null)
            {
                plate.Close();
                plate.Dispose();
                plate = null;
            }
            base.OnFormClosed(e);
        }

        // the main window (source of the current volume level)
        UIWin mainwin;

        // PinVol (Ltek): the screen this window is for (one window per screen)
        public string ScreenName;

        // show without activation
        protected override bool ShowWithoutActivation { 
            get { return true; } 
        }

        // setup mode
        bool setupMode = false;
        public bool InSetup() { return setupMode; }
        public void Setup(bool f)
        {
            // do nothing if already in the desired mode
            if (setupMode == f)
                return;

            // set the new mode
            if (f)
            {
                // turn off transparency (and the plate: the setup window is plain gray)
                TransparencyKey = Color.Empty;
                BackColor = Color.FromArgb(222, 222, 222);

                // turn the borders on for sizing and positioning
                FormBorderStyle = System.Windows.Forms.FormBorderStyle.Sizable;

                // move to account for the border controls
                Point zero = PointToScreen(new Point(0, 0));
                Location = new Point(Location.X - (zero.X - Location.X), Location.Y - (zero.Y - Location.Y));

                // show the setup controls
                btnDone.Visible = true;
                btnCCW.Visible = true;
                btnCW.Visible = true;

                // show the window
                Opacity = 1.0;
                Visible = true;
                Enabled = true;

                // switch to local volume display, since that uses the larger text caption
                mainwin.osdType = OSDType.Local;

                // flag that we're now in setup mode
                setupMode = true;
                SyncPlate();
            }
            else
            {
                // we're no longer in setup mode
                setupMode = false;

                // restore transparency
                ApplyKeyColor();

                // hide the setup controls
                btnDone.Visible = false;
                btnCCW.Visible = false;
                btnCW.Visible = false;

                // disable the whole window so it won't accidentally grab focus
                Enabled = false;

                // move to account for the the disappearing border controls
                Point zero = PointToScreen(new Point(0, 0));
                Location = new Point(Location.X + (zero.X - Location.X), Location.Y + (zero.Y - Location.Y));

                // turn off the border
                FormBorderStyle = System.Windows.Forms.FormBorderStyle.None;

                // fade the display
                mainwin.BeginFadeOSD();
                mainwin.PlacementEnded();       // PinVol (Ltek): the Screen Overlay tab's button says Placement again
            }
        }

        private void VolumeOverlay_Paint(object sender, PaintEventArgs e)
        {
            // get the graphics context
            Graphics gr = e.Graphics;

            // PinVol (Ltek): plain gray-scale anti-aliasing. The default (ClearType) puts red and blue fringes
            // on the letters over a see-through window, and more when the text is rotated.
            gr.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;

            // rotate the coordinate system
            int r = mainwin.PlaceFor(ScreenName).Rotation;
            switch (r)
            {
                case 0: gr.TranslateTransform(0, 0); break;
                case 90: gr.TranslateTransform(0, ClientSize.Height); break;
                case 180: gr.TranslateTransform(ClientSize.Width, ClientSize.Height); break;
                case 270: gr.TranslateTransform(ClientSize.Width, 0); break;
            }
            gr.RotateTransform(-r);

            // note in the title if muted
            String muted = mainwin.globalMute ? " (Muted)" : "";

            // draw the selected volume level
            switch (mainwin.osdType)
            {
                case OSDType.Local:
                    DrawVolumeBar(gr,
                        "<< " + mainwin.OverlayName + " >>\nTable   " 
                        + Math.Round(mainwin.localVolume * 100) + "%" + muted,
                        mainwin.localVolume, r);
                    break;

                case OSDType.Local2:
                    DrawVolumeBar(gr,
                        "<< " + mainwin.OverlayName + " >>\nTable (Secondary)   "
                        + Math.Round(mainwin.local2Volume * 100) + "%" + muted,
                        mainwin.local2Volume, r);
                    break;

                case OSDType.Global:
                case OSDType.None:
                    var v = mainwin.globalVolume[(int)mainwin.volumeMode];
                    DrawVolumeBar(gr,
                        "Master   " + Math.Round(v * 100) + "%" + muted, v, r);
                    break;

                case OSDType.SSFBG:
                    DrawVolumeBar(gr,
                        "<< " + mainwin.OverlayName + " >>\nSSF Back Glass Gain   "
                        + Math.Round(mainwin.SSFBGVolume) + "db" + muted,
                        mainwin.SsfBarFraction(mainwin.SSFBGVolume), r);
                    break;

                case OSDType.SSFRS:
                    DrawVolumeBar(gr,
                        "<< " + mainwin.OverlayName + " >>\nSSF Rear Exciters Gain   "
                        + Math.Round(mainwin.SSFRSVolume) + "db" + muted,
                        mainwin.SsfBarFraction(mainwin.SSFRSVolume), r);
                    break;

                case OSDType.SSFFS:
                    DrawVolumeBar(gr,
                        "<< " + mainwin.OverlayName + " >>\nSSF Front Exciters Gain   "
                        + Math.Round(mainwin.SSFFSVolume) + "db" + muted,
                        mainwin.SsfBarFraction(mainwin.SSFFSVolume), r);
                    break;
            }
        }

        void DrawVolumeBar(Graphics gr, String title, float vol, int r)
        {
            // Get the window size.  If rotated 90 or 270 degrees, swap width
            // and height for our bar size calculations.
            Size winsz = ClientSize;
            if (r == 90 || r == 270)
            {
                winsz.Width = ClientSize.Height;
                winsz.Height = ClientSize.Width;
            }

            // PinVol (Ltek): a font that fits: big text is made smaller so it stays inside the window
            Font f = FitFont(gr, title, winsz);
            try
            {
            // Figure the bar height, based on the text height
            SizeF txtsz = gr.MeasureString("X", f);
            Size barsz = new Size(winsz.Width, (int)(txtsz.Height * 1.5f));

            // Figure the bar top position, aligning at the bototm
            int left = 0, right = barsz.Width;
            int top = winsz.Height - barsz.Height;

            // figure the volume bar width in pixels
            int volwid = (int)(barsz.Width * vol);

            // Start with a default tick width, then refigure so that we fit an
            // integral number (or as close as possible) into the available width.
            int tickwid = 30, ticksp = 10;
            int availwid = winsz.Width - tickwid;
            int nticks = Math.Max(availwid / (tickwid + ticksp), 1);
            tickwid = Math.Max((availwid / nticks) - ticksp, 1);

            // select the brushes
            Brush black = Brushes.Black;
            // PinVol (Ltek): the color per kind of level comes from the overlay settings
            Brush rcbrush = mainwin.OverlayBrush(mainwin.osdType);
            Brush txbrush = rcbrush;

            // create an outline pen if needed
            bool mute = mainwin.globalMute;
            int penwid = 2;
            bool outline = mainwin.OverlayOutlineOn;
            using (Pen rcpen = mute ? new Pen(rcbrush, penwid) : null)
            using (Pen outpen = outline ? new Pen(mainwin.OverlayOutlineColor, mainwin.OverlayOutlineWidth) : null)
            {
                // draw the ticks
                for (int x = left; x < right; x += tickwid + ticksp)
                {
                    // get the area of this tick
                    Rectangle rc;
                    Rectangle halftick = new Rectangle(x + tickwid / 4, top + barsz.Height / 4, tickwid / 2, barsz.Height / 2);
                    bool drawhalf = false;
                    if (x + tickwid <= volwid)
                    {
                        // we're still below the volume level, so draw a whole tick
                        rc = new Rectangle(x, top, tickwid, barsz.Height);
                    }
                    else if (x < volwid)
                    {
                        // this tick is partially within the volume level, so draw a portion
                        // of the tick plus the small tick
                        rc = new Rectangle(x, top, volwid - x, barsz.Height);
                        if (rc.Right > halftick.Left)
                            halftick = new Rectangle(rc.Right, halftick.Top, halftick.Right - rc.Right, halftick.Height);
                        drawhalf = true;
                    }
                    else
                    {
                        // We're entirely beyond the volume level.  Draw a half tick.
                        rc = halftick;
                    }

                    // draw the rectangle or outline
                    if (mute)
                        gr.DrawRectangle(rcpen, rc);
                    else
                    {
                        gr.FillRectangle(rcbrush, rc);
                        if (outline)
                            gr.DrawRectangle(outpen, rc);
                    }

                    // if we have a partial tick, also draw the half tick
                    if (drawhalf)
                    {
                        if (mute)
                            gr.DrawRectangle(rcpen, halftick);
                        else
                        {
                            gr.FillRectangle(rcbrush, halftick);
                            if (outline)
                                gr.DrawRectangle(outpen, halftick);
                        }
                    }
                }
            }

            // draw the title overlay
            float tx = left + (right - left) / 2;
            float ty = top - 8;
            if (outline)
                DrawOutlinedTitle(gr, title, f, txbrush, tx, ty);
            else
            {
                if (mainwin.OverlayShadowOn)
                    gr.DrawString(title, f, black, tx + 1, ty + 1, titleFmt);   // shadow (an option now)
                gr.DrawString(title, f, txbrush, tx, ty, titleFmt);             // main text
            }

            // add the night mode icon if appropriate
            if (mainwin.OverlayNight)
            {
                SizeF titlesz = gr.MeasureString(title, f);
                SizeF linesz = gr.MeasureString("X", f);
                float psz = linesz.Height * .8f;
                float px = tx - titlesz.Width/2 - 8 - psz;
                float py = ty - titlesz.Height/2 - psz/2;
                gr.DrawImage(nightMode, new PointF[] { 
                    new PointF(px, py), 
                    new PointF(px + psz, py),
                    new PointF(px, py + psz)
                });

                // draw the lock icon next to the level if the requested volume control is currently restricted by a lock
                if (mainwin.cfg.NightVolLock && (mainwin.osdType == OSDType.Global))
                {
                    float drawWidth = psz;  // Match dimensions of nightMode icon
                    float drawHeight = psz; // Match dimensions of nightMode icon
                    float titleMarginH = 8f;
                    PointF lockedBmpOrigin = new PointF(tx + titlesz.Width/2 + titleMarginH, py);
                    gr.DrawImage(lockedVol, new PointF[]
                    {
                        lockedBmpOrigin,
                        new PointF(lockedBmpOrigin.X + drawWidth, lockedBmpOrigin.Y),
                        new PointF(lockedBmpOrigin.X, lockedBmpOrigin.Y + drawHeight)
                    });
                }
            }
            }
            finally
            {
                if (!ReferenceEquals(f, font))
                    f.Dispose();
            }
        }

        // PinVol (Ltek): the title with an outline (the outline is drawn first, the text over it)
        void DrawOutlinedTitle(Graphics gr, string title, Font f, Brush fill, float tx, float ty)
        {
            using (var path = new System.Drawing.Drawing2D.GraphicsPath())
            using (var pen = new Pen(mainwin.OverlayOutlineColor, mainwin.OverlayOutlineWidth * 2) { LineJoin = System.Drawing.Drawing2D.LineJoin.Round })
            {
                path.AddString(title, f.FontFamily, (int)f.Style, gr.DpiY * f.SizeInPoints / 72f, new PointF(tx, ty), titleFmt);
                var old = gr.SmoothingMode;
                gr.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                gr.DrawPath(pen, path);
                gr.FillPath(fill, path);
                gr.SmoothingMode = old;
            }
        }

        // PinVol (Ltek): the overlay font, made smaller when the title and the bar don't fit the window
        // (the narrow side when the overlay is rotated) or the title is wider than the window
        Font FitFont(Graphics gr, string title, Size winsz)
        {
            SizeF t = gr.MeasureString(title, font);
            SizeF x = gr.MeasureString("X", font);
            float barH = x.Height * 1.5f;
            float availH = winsz.Height - 8 - 6;                                    // the gap above the bar, and a margin
            float availW = winsz.Width - 6 - (mainwin.OverlayNight ? x.Height * 2.4f : 0);   // room for the night and lock icons
            float s = 1f;
            if (t.Height + barH > availH && availH > 0)
                s = Math.Min(s, availH / (t.Height + barH));
            if (t.Width > availW && availW > 0)
                s = Math.Min(s, availW / t.Width);
            if (s >= 0.999f)
                return font;
            return new Font(font.FontFamily, Math.Max(6f, font.SizeInPoints * s), font.Style);
        }

        // overlay font
        Font font;
        StringFormat titleFmt;

        // night mode image
        Bitmap nightMode = PinVol.Properties.Resources.nightModeLarge;
        Bitmap lockedVol = PinVol.Properties.Resources.lockedVolIcon;


        private void OSDWin_Resize(object sender, EventArgs e)
        {
            Invalidate();
            btnCCW.Top = ClientSize.Height - btnCCW.Height;
            btnCW.Top = ClientSize.Height - btnCW.Height;
            btnCW.Left = ClientSize.Width - btnCW.Width;
            btnDone.Left = (ClientSize.Width - btnDone.Width) / 2;
            btnDone.Top = (ClientSize.Height - btnDone.Height) / 2;

            SavePos();
        }

        private void OSDWin_Load(object sender, EventArgs e)
        {
            Rectangle r = mainwin.PlaceRect(ScreenName);
            Location = new Point(r.Left, r.Top);
            ClientSize = new Size(r.Width, r.Height);
            ApplyKeyColor();
        }

        private void btnCCW_Click(object sender, EventArgs e)
        {
            RotateBy(90);
        }

        private void btnCW_Click(object sender, EventArgs e)
        {
            RotateBy(-90);
        }

        // Rotate by the given angle.  Note that we only support display 
        // rotations that are multiples of 90, so the delta must also be 
        // a multiple of 90.
        private void RotateBy(int dAngle)
        {
            // apply the delta, limiting to the 0-360 range
            mainwin.SetPlaceRotation(ScreenName, ((mainwin.PlaceFor(ScreenName).Rotation + dAngle) % 360 + 360) % 360);

            // if rotating by +/- 90, swap the window's height and width
            if (Math.Abs(dAngle) % 180 == 90)
            {
                // note the current bottom location
                Point br = new Point(Right, Bottom);

                // rotate it
                int h = Height;
                Height = Width;
                Width = h;

                // The rotation controls are at the bottom of the window,
                // so it seems most intuitive to rotate around the bottom
                // right.  Reposition the window so that the bottom right
                // stays where it was.
                Left = br.X - Width;
                Top = br.Y - Height;

                // ...but make sure the title bar is still on screen
                Rectangle scr = Screen.FromControl(this).Bounds;
                if (Top < scr.Top)
                    Top = scr.Top;
                if (Left < scr.Left)
                    Left = scr.Left;
            }

            // make sure we redraw the interior at the new rotation
            Invalidate();
        }

        // PinVol (Ltek): put the overlay where the Screen Overlay tab says (the rectangle is the drawing area)
        public void ApplyPlacement(Rectangle r)
        {
            if (setupMode)
            {
                Point zero = PointToScreen(new Point(0, 0));
                int dx = zero.X - Location.X, dy = zero.Y - Location.Y;      // the border
                ClientSize = new Size(r.Width, r.Height);
                Location = new Point(r.Left - dx, r.Top - dy);
            }
            else
            {
                Location = new Point(r.Left, r.Top);
                ClientSize = new Size(r.Width, r.Height);
            }
            SyncPlate();
            Invalidate();
        }

        private void btnDone_Click(object sender, EventArgs e)
        {
            Setup(false);
        }

        private void OSDWin_Move(object sender, EventArgs e)
        {
            SavePos();
        }

        void SavePos()
        {
            if (setupMode)
            {
                Point pos = PointToScreen(new Point(0, 0));
                mainwin.SetPlaceRect(ScreenName, new Rectangle(pos.X, pos.Y, ClientSize.Width, ClientSize.Height));
            }
        }
    }
}
