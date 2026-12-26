using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PinVol
{
    // PinVol (Ltek): the debug overlay. When "Debug overlay" is on (Automatic tab), each change of the
    // current table or program shows a box for a few seconds saying what PinVol detected and where from:
    //   red box, white border   = from the VPX plugin (a "table start" with a process ID)
    //   orange                  = from a table message without a process ID (pinvol-send-msg.ps1, VPin Studio)
    //   blue-grey               = from the window title (mjr's detection)
    // It is drawn on the screen of PinVol's volume display, turned the same way, never takes the focus and
    // lets clicks through.
    public class DebugOverlay : Form
    {
        public static readonly Color PluginColor = Color.FromArgb(198, 40, 40);
        public static readonly Color MessageColor = Color.FromArgb(230, 108, 0);
        public static readonly Color WindowTitleColor = Color.FromArgb(55, 71, 79);
        public static readonly Color IgnoredColor = Color.FromArgb(120, 100, 0);

        readonly Func<Rectangle> osdPos;
        readonly Func<int> osdRotation;
        readonly Timer hideTimer = new Timer();
        readonly Font titleFont = new Font("Segoe UI", 22f, FontStyle.Bold);
        readonly Font lineFont = new Font("Segoe UI", 14f, FontStyle.Regular);
        String title = "", line = "";
        Color boxColor = PluginColor;
        SizeF textSize;

        const int Pad = 18, Border = 4;

        public DebugOverlay(Func<Rectangle> osdPos, Func<int> osdRotation)
        {
            this.osdPos = osdPos;
            this.osdRotation = osdRotation;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Opacity = 0.93;     // makes it a layered window, which is what lets clicks pass through
            DoubleBuffered = true;
            hideTimer.Tick += (s, e) => { hideTimer.Stop(); topTimer.Stop(); Hide(); };
            // VPX (and PuP, B2S) put their own windows on top when a table starts: take the top again
            // every 250 ms while the box shows
            topTimer.Interval = 250;
            topTimer.Tick += (s, e) => { if (Visible) SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); };
        }

        readonly Timer topTimer = new Timer();

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                const int WS_EX_TOPMOST = 0x00000008, WS_EX_TRANSPARENT = 0x00000020, WS_EX_TOOLWINDOW = 0x00000080, WS_EX_NOACTIVATE = 0x08000000;
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_TOPMOST | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                return cp;
            }
        }

        // Show a box for 'seconds'
        public void ShowText(String title, String line, Color color, int seconds)
        {
            this.title = title ?? "";
            this.line = line ?? "";
            boxColor = color;

            using (Graphics g = CreateGraphics())
            {
                SizeF a = g.MeasureString(this.title, titleFont);
                SizeF b = this.line.Length > 0 ? g.MeasureString(this.line, lineFont) : SizeF.Empty;
                textSize = new SizeF(Math.Max(a.Width, b.Width), a.Height + b.Height);
            }
            int w = (int)Math.Ceiling(textSize.Width) + 2 * Pad;
            int h = (int)Math.Ceiling(textSize.Height) + 2 * Pad;

            // the screen of PinVol's volume display, turned the same way
            int r = ((osdRotation() % 360) + 360) % 360;
            bool sideways = r == 90 || r == 270;
            Rectangle scr = Screen.FromRectangle(osdPos()).Bounds;
            int bw = sideways ? h : w, bh = sideways ? w : h;
            bw = Math.Min(bw, scr.Width);
            bh = Math.Min(bh, scr.Height);
            Bounds = new Rectangle(scr.Left + (scr.Width - bw) / 2, scr.Top + (scr.Height - bh) / 2, bw, bh);

            if (!Visible)
                Show();
            SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 | 0x0040);   // topmost, no move/size/activate, show
            Invalidate();
            hideTimer.Stop();
            hideTimer.Interval = Math.Max(1, seconds) * 1000;
            hideTimer.Start();
            topTimer.Start();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics gr = e.Graphics;
            gr.SmoothingMode = SmoothingMode.AntiAlias;
            gr.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            gr.Clear(boxColor);
            using (var pen = new Pen(Color.White, Border))
                gr.DrawRectangle(pen, Border / 2, Border / 2, ClientSize.Width - Border, ClientSize.Height - Border);

            // the same turn as OSDWin: 90 = text runs bottom to top
            int r = ((osdRotation() % 360) + 360) % 360;
            switch (r)
            {
                case 90: gr.TranslateTransform(0, ClientSize.Height); break;
                case 180: gr.TranslateTransform(ClientSize.Width, ClientSize.Height); break;
                case 270: gr.TranslateTransform(ClientSize.Width, 0); break;
            }
            gr.RotateTransform(-r);

            using (var white = new SolidBrush(Color.White))
            {
                gr.DrawString(title, titleFont, white, Pad, Pad);
                if (line.Length > 0)
                    gr.DrawString(line, lineFont, white, Pad, Pad + gr.MeasureString(title, titleFont).Height);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                hideTimer.Dispose();
                topTimer.Dispose();
                titleFont.Dispose();
                lineFont.Dispose();
            }
            base.Dispose(disposing);
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    }
}
