using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PinVol
{
    // PinVol (Ltek): the settings show and hide with one icon button in the upper right corner (instead of mjr's
    // "Settings" / "Hide Settings" links), and the window's height follows.
    public partial class UIWin
    {
        bool settingsHidden;
        Button btnSettings;
        readonly ToolTip tipSettings = new ToolTip();

        // The window is as tall as what it shows: down to the settings, or with them. Never taller than the screen
        // (then it scrolls, and is made wider by the scroll bar so it doesn't also scroll sideways).
        void ApplyWindowHeight()
        {
            if (WindowState == FormWindowState.Minimized)
                return;
            AutoScrollPosition = Point.Empty;               // the positions below are the unscrolled ones
            int width = settingsPanel.Right + 3;
            int height = settingsHidden ? settingsPanel.Top + 3 : settingsPanel.Bottom;
            Rectangle area = Screen.FromControl(this).WorkingArea;
            int max = area.Height - (Height - ClientSize.Height);
            if (height > max)
            {
                height = max;
                width += SystemInformation.VerticalScrollBarWidth;
            }
            ClientSize = new Size(width, height);
            if (Visible && Bottom > area.Bottom)
                Top = Math.Max(area.Top, area.Bottom - Height);
        }

        void BuildSettingsButton()
        {
            float k = Math.Max(1f, Font.Height / 13f);
            int size = (int)Math.Round(30 * k), margin = (int)Math.Round(6 * k);
            AutoScrollPosition = Point.Empty;
            btnShowSettings.Visible = false;
            btnHideSettings.Visible = false;

            btnSettings = new Button
            {
                Size = new Size(size, size),
                Location = new Point(settingsPanel.Right - size - margin, margin),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                BackColor = Color.Transparent,
                TabStop = true,
                AccessibleName = "Settings"
            };
            btnSettings.FlatAppearance.BorderSize = 0;
            btnSettings.Click += (s, e) =>
            {
                if (settingsHidden)
                    btnShowSettings_LinkClicked(s, null);
                else
                    btnHideSettings_LinkClicked(s, null);
                UpdateSettingsButton();
            };
            Controls.Add(btnSettings);
            btnSettings.BringToFront();

            // the error notice and the night mode icon had that corner: move them beside and below the button
            lblErrorAlert.Left = btnSettings.Left - lblErrorAlert.Width - margin;
            btnViewErrors.Left = btnSettings.Left - btnViewErrors.Width - margin;
            picNightMode.Top = Math.Max(picNightMode.Top, btnSettings.Bottom + margin);
            UpdateSettingsButton();
        }

        void UpdateSettingsButton()
        {
            if (btnSettings == null)
                return;
            Image old = btnSettings.Image;
            Color color = settingsHidden ? Color.FromArgb(0x80, 0x80, 0x80)
                : palette != null ? Rgb(palette.AccentText) : Color.FromArgb(0x1E, 0x6F, 0xB8);
            btnSettings.Image = SettingsIcon(btnSettings.Width - 4, color);
            if (old != null)
                old.Dispose();
            tipSettings.SetToolTip(btnSettings, settingsHidden ? "Show settings" : "Hide settings");
        }

        // an option panel: a window with three dots in its title bar, and a gear in it
        static Bitmap SettingsIcon(int size, Color color)
        {
            var bmp = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bmp))
            using (var fill = new SolidBrush(color))
            using (var pen = new Pen(color, Math.Max(1.5f, size / 14f)) { LineJoin = LineJoin.Round })
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float w = pen.Width, s = size - w;

                // the window and its title bar
                g.DrawRectangle(pen, w / 2, w / 2, s, s);
                float bar = size * 0.24f;
                g.FillRectangle(fill, w / 2, w / 2, s, bar);
                float dot = size * 0.08f;
                for (int i = 0; i < 3; i++)
                    g.FillEllipse(Brushes.White, size * 0.12f + i * dot * 1.7f, w / 2 + (bar - dot) / 2, dot, dot);

                // the gear: teeth around a ring
                float cx = size / 2f, cy = (size + bar) / 2f, r = size * 0.22f;
                for (int i = 0; i < 8; i++)
                {
                    var state = g.Save();
                    g.TranslateTransform(cx, cy);
                    g.RotateTransform(i * 45);
                    g.FillRectangle(fill, -r * 0.2f, -r * 1.25f, r * 0.4f, r * 0.4f);
                    g.Restore(state);
                }
                using (var ring = new Pen(color, r * 0.5f))
                    g.DrawEllipse(ring, cx - r * 0.7f, cy - r * 0.7f, r * 1.4f, r * 1.4f);
            }
            return bmp;
        }
    }
}
