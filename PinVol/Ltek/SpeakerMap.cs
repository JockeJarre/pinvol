using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PinVol
{
    // PinVol (Ltek): the cabinet seen from above with its six speakers, drawn (mjr's picture is black lines on
    // nothing, unreadable dark). The speaker being tested lights up. Speakers are named by their sound card
    // channel: 0 / 1 backbox left / right, 6 / 7 rear exciters (near the backbox), 4 / 5 front (near the player).
    public sealed class SpeakerMap : Control
    {
        public Func<bool> Dark;
        public Func<Color> Accent;
        int lit = -1;

        public SpeakerMap()
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            BackColor = Color.Transparent;
        }

        public int Lit
        {
            get { return lit; }
            set { lit = value; Invalidate(); }
        }

        // in a drawing that runs from (50, -14) to (313, 454)
        static readonly int[] Channels = { 0, 1, 6, 7, 4, 5 };
        static readonly float[][] At =
        {
            new[] { 105f, 41f, 31f }, new[] { 260f, 41f, 31f },
            new[] { 133f, 185f, 21f }, new[] { 230f, 185f, 21f },
            new[] { 133f, 335f, 21f }, new[] { 230f, 335f, 21f },
        };

        static GraphicsPath Rounded(float x, float y, float w, float h, float r)
        {
            var p = new GraphicsPath();
            p.AddArc(x, y, r * 2, r * 2, 180, 90);
            p.AddArc(x + w - r * 2, y, r * 2, r * 2, 270, 90);
            p.AddArc(x + w - r * 2, y + h - r * 2, r * 2, r * 2, 0, 90);
            p.AddArc(x, y + h - r * 2, r * 2, r * 2, 90, 90);
            p.CloseFigure();
            return p;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            bool dark = Dark != null && Dark();
            Color accent = Accent != null ? Accent() : Color.FromArgb(0x2B, 0x7B, 0xC4);
            Color cabinet = !Enabled ? Color.Gray : dark ? Color.FromArgb(0xB9, 0x86, 0xD6) : Color.FromArgb(0x9B, 0x59, 0xB6);
            Color ink = !Enabled ? Color.Gray : dark ? Color.FromArgb(0xD8, 0xD8, 0xD8) : Color.FromArgb(0x20, 0x20, 0x20);

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            // the same shape at any size: scaled evenly and centered
            float scale = Math.Min(Width / 263f, Height / 468f);
            g.TranslateTransform((Width - 263f * scale) / 2f, (Height - 468f * scale) / 2f);
            g.ScaleTransform(scale, scale);
            g.TranslateTransform(-50f, 14f);

            using (var pen = new Pen(cabinet, 7f) { LineJoin = LineJoin.Round })
            {
                using (var backbox = Rounded(56, -7, 251, 94, 18))
                    g.DrawPath(pen, backbox);
                g.DrawRectangle(pen, 90, 98, 183, 329);         // cabinet
                pen.StartCap = pen.EndCap = LineCap.Round;
                g.DrawLine(pen, 260, 427, 260, 446);            // plunger
                g.DrawLine(pen, 251, 446, 269, 446);
            }
            using (var flipper = new Pen(cabinet, 9f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(flipper, 146, 402, 172, 414);
                g.DrawLine(flipper, 218, 402, 192, 414);
            }

            for (int i = 0; i < Channels.Length; i++)
            {
                float x = At[i][0], y = At[i][1], r = At[i][2];
                bool on = Channels[i] == lit;
                if (on)
                {
                    using (var glow = new SolidBrush(Color.FromArgb(90, accent)))
                        g.FillEllipse(glow, x - r * 1.75f, y - r * 1.75f, r * 3.5f, r * 3.5f);
                }
                using (var rim = new SolidBrush(on ? accent : ink))
                    g.FillEllipse(rim, x - r * 1.25f, y - r * 1.25f, r * 2.5f, r * 2.5f);
                using (var cone = new SolidBrush(on ? Color.White : dark ? Color.FromArgb(0x50, 0x50, 0x50) : Color.FromArgb(0xC8, 0xC8, 0xC8)))
                    g.FillEllipse(cone, x - r * 0.8f, y - r * 0.8f, r * 1.6f, r * 1.6f);
                using (var cap = new SolidBrush(on ? accent : ink))
                    g.FillEllipse(cap, x - r * 0.35f, y - r * 0.35f, r * 0.7f, r * 0.7f);
            }
        }
    }
}
