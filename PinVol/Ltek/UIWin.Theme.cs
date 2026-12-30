using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;
using PinVol.Core;

namespace PinVol
{
    // PinVol (Ltek): colors that follow Windows' accent color, so the tabs, the tab pages and the groups of
    // settings can be told apart (mjr's window has them all in the same grey). PinVolExtras.ini:
    // ColorTheme = False goes back to the plain grey. The palette arithmetic is PinVol.Core.AccentPalette.
    public partial class UIWin
    {
        AccentPalette palette;
        bool themeHooked;
        TabPage tabAppPage;
        TabPage tabOptions, tabSound;
        Control[][] appRowGroups;
        Control[][] advancedRowGroups;

        static Color Rgb(int rgb)
        {
            return Color.FromArgb((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
        }

        // Windows' accent color as 0xRRGGBB (the one Settings > Personalization > Colors shows)
        static int WindowsAccent()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM"))
                {
                    if (k != null)
                    {
                        object v = k.GetValue("AccentColor");
                        if (v is int)
                            return AccentPalette.FromAbgr(unchecked((uint)(int)v));
                        v = k.GetValue("ColorizationColor");
                        if (v is int)
                            return AccentPalette.FromArgb(unchecked((uint)(int)v));
                    }
                }
            }
            catch { }
            return AccentPalette.Default;
        }

        void ApplyTheme()
        {
            darkTheme = WantDark();
            // dark needs the colored, flat tabs, whatever ColorTheme says
            if (!extras.GetBool("ColorTheme", true) && !darkTheme && !themeHooked)
                return;

            palette = AccentPalette.From(WindowsAccent(), darkTheme);
            // the pages keep the form's plain grey (a tint also colors the buttons on them, which take their
            // color from the page); the accent is on the tabs and on the cards
            foreach (TabPage page in tabControl1.TabPages)
            {
                page.UseVisualStyleBackColor = false;
                page.BackColor = SystemColors.Control;
            }

            if (!themeHooked)
            {
                themeHooked = true;
                // text and check boxes show what is behind them (the cards), not the grey they took from their parent
                MakeTransparent(settingsPanel);
                // the tabs are separate, spaced-out buttons; the line above them goes
                tabControl1.Padding = new Point(20, 6);
                tabControl1.PaintTabs += PaintTabButtons;
                label8.Visible = false;
                tabControl1.Flat = true;
                if (tabOptions != null)
                {
                    tabOptions.Paint += (s, e) => PaintGroups(e.Graphics, tabOptions, OptionsGroups(), 3);
                    tabOptions.Resize += (s, e) => tabOptions.Invalidate();
                }
                if (tabSoundFx != null)
                {
                    tabSoundFx.Paint += (s, e) => PaintGroups(e.Graphics, tabSoundFx, soundRows, 3);
                    tabSoundFx.Resize += (s, e) => tabSoundFx.Invalidate();
                }
                if (tabSound != null)
                {
                    tabSound.Paint += (s, e) => PaintGroups(e.Graphics, tabSound, SoundGroups(), 3);
                    tabSound.Resize += (s, e) => tabSound.Invalidate();
                }
                if (tabAppPage != null)
                {
                    tabAppPage.Paint += (s, e) => PaintGroups(e.Graphics, tabAppPage, appRowGroups, 2);
                    tabAppPage.Resize += (s, e) => tabAppPage.Invalidate();
                }
                if (tabLtek != null)
                {
                    tabLtek.Paint += (s, e) => PaintGroups(e.Graphics, tabLtek, advancedRowGroups, 2);
                    tabLtek.Resize += (s, e) => tabLtek.Invalidate();
                }
                // the user changes the accent color while PinVol runs
                SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            }
            if (tabControl1.IsHandleCreated)
            {
                // make the control work out where its pages go again
                tabControl1.Height += 1;
                tabControl1.Height -= 1;
            }
            ApplyColorMode();
            tabControl1.Invalidate(true);
            settingsPanel.Invalidate(true);
            Invalidate(true);
        }

        // mjr's window has the general settings in a long list under the tabs. They go into two tabs of their own,
        // so what shows is the selected tab's settings only. Nothing about the controls changes but their parent.
        void MoveSettingsIntoTabs()
        {
            float k = Math.Max(1f, Font.Height / 13f);
            int pad = (int)Math.Round(8 * k);

            tabOptions = new TabPage("Options") { Padding = new Padding(3) };
            MoveInto(tabOptions, pad, ckEnableLocal2, label19, ckEnableJoystick, label15, ckExtIsLocal, label12);
            tabSound = new TabPage("Screen Overlay") { Padding = new Padding(3) };
            MoveInto(tabSound, pad, ckOSDOnHotkeys, btnSetUpOSD, pictureBox3, ckOSDOnAppSwitch);
            label13.Visible = false;            // the line that separated the overlay settings in the long list
            tabControl1.TabPages.Add(tabOptions);
            tabControl1.TabPages.Add(tabSound);
        }

        static void MoveInto(TabPage page, int pad, params Control[] controls)
        {
            int top = controls.Min(c => c.Top);
            foreach (Control c in controls)
            {
                Point p = c.Location;
                page.Controls.Add(c);
                c.Location = new Point(p.X, p.Y - top + pad);
            }
        }

        // The tab area has to be tall enough for the tallest page; the settings panel and the window then
        // end right below it (they used to be as tall as the long list).
        // The tab area is as tall as the selected tab's content; the settings panel and the window end right below it.
        void FitTabArea()
        {
            TabPage page = tabControl1.SelectedTab;
            if (page == null)
                return;
            float k = Math.Max(1f, Font.Height / 13f);
            int header = (int)Math.Round(tabControl1.Font.Height * 1.5) + (int)Math.Round(14 * k);
            int need = 0;
            foreach (Control c in page.Controls)
            {
                // Visible can't be asked before the window is shown, so the controls that are hidden are named
                if (c == label13 || c == pictureBox2 || c == pictureBox3 || c == btnSetUpOSD)
                    continue;
                if (page == tabSound && OverlayControlCollapsed(c))
                    continue;
                if (keyWarnings.Contains(c as Label) && c.Text.Length == 0)
                    continue;
                need = Math.Max(need, c.Bottom);
            }
            need += header + (int)Math.Round(8 * k);
            if (tabControl1.Height != need)
                tabControl1.Height = need;

            int panelHeight = tabControl1.Bottom + (int)Math.Round(8 * k);
            if (settingsPanel.Height != panelHeight)
            {
                Point scrolled = AutoScrollPosition;
                settingsPanel.Height = panelHeight;
                ApplyWindowHeight();
                AutoScrollPosition = new Point(-scrolled.X, -scrolled.Y);
            }
        }

        // no divider and no empty band between the SSF box and the text under it
        void CloseGapAboveSettings()
        {
            float k = Math.Max(1f, Font.Height / 13f);
            AutoScrollPosition = Point.Empty;
            pictureBox2.Visible = false;            // the keyboard picture on the Master Keys tab
            lblSettingsBar.Visible = false;
            int delta = label1.Top - (int)Math.Round(4 * k);
            foreach (Control c in settingsPanel.Controls)
                c.Top -= delta;
            settingsPanel.Top = SSFGroupBox.Bottom + (int)Math.Round(8 * k);
            tabControl1.SelectedIndexChanged += (s, e) => FitTabArea();
            FitTabArea();
            ApplyWindowHeight();
        }

        static void MakeTransparent(Control parent)
        {
            foreach (Control c in parent.Controls)
            {
                if (c is Label || c is CheckBox || c is RadioButton || (c is Panel && !(c is TabPage)))
                    c.BackColor = Color.Transparent;
                if (c.HasChildren)
                    MakeTransparent(c);
            }
        }

        Label lblDeviceName;

        // The logo left of the volume controls is gone, and "Select audio devices" is "Audio Device Setup" with the
        // name of the device PinVol controls next to it.
        void TidyTopOfWindow()
        {
            // the PinVol Reborn logo is taller than it is wide: a little more height, scaled to fit
            picLogo.SizeMode = PictureBoxSizeMode.Zoom;
            picLogo.BackColor = Color.Transparent;
            picLogo.Bounds = new Rectangle(picLogo.Left, picLogo.Top / 2, picLogo.Width, picLogo.Height * 7 / 6);
            lblVersion.BringToFront();          // shown by clicking the logo, over its lower edge

            SetUpSsfHelp();
            NewIntroText();

            // "Audio Device Setup" is a row of the App Config tab: the device's name, and a button like the others
            // on the right (mjr's link is hidden)
            float s = Math.Max(1f, textScale);
            int rowY = (int)Math.Round(92 * s);
            lnkSelectDevices.Visible = false;
            var btnDevices = new Button
            {
                Text = "Audio Device Setup",
                Location = new Point((int)Math.Round(430 * s), rowY),
                Size = new Size((int)Math.Round(170 * s), (int)Math.Round(26 * s))
            };
            lblDeviceName = new Label
            {
                AutoSize = false,
                AutoEllipsis = true,
                UseMnemonic = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Location = new Point((int)Math.Round(10 * s), rowY + (int)Math.Round(1 * s)),
                Size = new Size((int)Math.Round(410 * s), (int)Math.Round(24 * s)),
                BackColor = Color.Transparent
            };
            tabAppPage.Controls.Add(lblDeviceName);
            tabAppPage.Controls.Add(btnDevices);
            appRowGroups = appRowGroups.Concat(new[] { new Control[] { lblDeviceName, btnDevices } }).ToArray();
            btnDevices.Click += (s2, e) =>
            {
                lnkSelectDevices_LinkClicked(s2, null);        // mjr's dialog
                UpdateDeviceName();
            };
            UpdateDeviceName();
            FitTabArea();
        }

        const string EqualizerApoGuide = "https://equalizerapoguide.com/";
        const string EqualizerApoDownload = "https://equalizerapoguide.com/#equalizer-apo-download-official--safe";

        static void OpenUrl(string url)
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception exc) { Log.Info("Couldn't open " + url + ": " + exc.Message); }
        }

        // The SSF box is always there. In place of the big SSF picture (left of the sliders): the Equalizer APO
        // logo (a link to its install guide) and under it "Installed" or "Not installed (Sound tab)".
        // Without Equalizer APO the sliders are switched off but this stays usable.
        void SetUpSsfHelp()
        {
            bool apoInstalled = SSFGroupBox.Enabled;        // the start-up check switches the box on when it finds it
            pictureBox4.Visible = false;
            SSFGroupBox.Enabled = true;
            SSFGroupBox.Text = "Surround Sound Feedback (SSF) " + (apoInstalled ? "enabled" : "not enabled");
            if (!apoInstalled)
            {
                foreach (Control c in new Control[] { pictureBox1, trkSSFBGVol, lblSSFBGVol, label26, trkSSFFSVol, lblSSFFSVol, label24, trkSSFRSVol, lblSSFRSVol, label22 })
                    c.Enabled = false;
            }
            lnkAboutSSF.Visible = false;                    // its text is what this replaces

            // under each gain's name, the sound card channels it is (VPX's SSF modes)
            var channelNames = new[]
            {
                new KeyValuePair<Label, string>(label26, "sound card front channels"),
                new KeyValuePair<Label, string>(label22, "sound card side channels"),
                new KeyValuePair<Label, string>(label24, "sound card rear channels")
            };
            Font tiny = new Font(Font.FontFamily, Math.Max(6f, Font.Size - 1f), FontStyle.Regular);
            foreach (var row in channelNames)
            {
                var channel = new Label { Text = row.Value, AutoSize = true, UseMnemonic = false, Font = tiny, ForeColor = Color.FromArgb(0x60, 0x60, 0x60) };
                channel.Location = new Point(row.Key.Right - channel.PreferredWidth, row.Key.Bottom + 1);
                SSFGroupBox.Controls.Add(channel);
                channel.BringToFront();
            }

            // the drawn speaker diagram, where mjr's picture is
            mapSsf = NewSpeakerMap();
            mapSsf.Bounds = pictureBox1.Bounds;
            mapSsf.Enabled = apoInstalled;
            pictureBox1.Visible = false;
            SSFGroupBox.Controls.Add(mapSsf);

            float f = Math.Max(1f, AutoScaleFactor.Height);
            int x = (int)Math.Round(10 * f), w = (int)Math.Round(168 * f);
            Font small = new Font(Font.FontFamily, Math.Max(6f, Font.Size - 1f), FontStyle.Regular);
            var tips = new ToolTip();

            var logo = new PictureBox
            {
                SizeMode = PictureBoxSizeMode.Zoom,
                Cursor = Cursors.Hand,
                Location = new Point(x, (int)Math.Round(54 * f)),
                Size = new Size(w, (int)Math.Round(38 * f))
            };
            try
            {
                using (var s = typeof(UIWin).Assembly.GetManifestResourceStream("PinVol.Ltek.equalizer-apo.png"))
                    if (s != null)
                        using (var img = Image.FromStream(s))
                            logo.Image = new Bitmap(img);
            }
            catch { }
            logo.Click += (s, e) => OpenUrl(EqualizerApoGuide);
            tips.SetToolTip(logo, EqualizerApoGuide);
            var state = new Label
            {
                AutoSize = false,
                UseMnemonic = false,
                Text = apoInstalled ? "Installed" : "Not installed (Sound tab)",
                Font = small,
                Location = new Point(x, (int)Math.Round(96 * f)),
                Size = new Size(w, (int)Math.Round(30 * f)),
                TextAlign = ContentAlignment.TopCenter
            };
            state.Height = (int)Math.Round(46 * f);
            lblSsfState = state;
            SSFGroupBox.Controls.AddRange(new Control[] { logo, state });
        }

        // The introduction above the tabs, shorter, and the space it no longer needs given back
        void NewIntroText()
        {
            label1.Text = "PinVol Reborn makes it easy to control your vPin's volume levels.\r\n\r\n"
                + "It is a background app that intercepts keys / buttons you assign and will use during game play to adjust the volume of any audio component, per table and/or system wide.";
            int h = TextRenderer.MeasureText(label1.Text, label1.Font, new Size(label1.Width, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 4;
            int delta = label1.Height - h;
            if (delta <= 0)
                return;
            label1.Height = h;
            tabControl1.Top -= delta;
        }

        void UpdateDeviceName()
        {
            if (lblDeviceName == null)
                return;
            string text = defaultDevice != null ? defaultDevice.name : "";
            int more = audioDevices.Values.Count(d => d.isActive && d != defaultDevice);
            if (text.Length > 0 && more > 0)
                text += "  (+" + more + " more)";
            lblDeviceName.Text = "Audio device:  " + text;
        }

        void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category != UserPreferenceCategory.General && e.Category != UserPreferenceCategory.Color)
                return;
            try
            {
                if (IsHandleCreated && !IsDisposed)
                    BeginInvoke((MethodInvoker)ApplyTheme);
            }
            catch { }
        }

        void StopTheme()
        {
            if (themeHooked)
                SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        }

        // the settings in the two new tabs, grouped the way mjr's window lays them out (each: a check box and its text)
        Control[][] OptionsGroups()
        {
            return new[]
            {
                new Control[] { ckEnableLocal2, label19 },
                new Control[] { ckEnableJoystick, label15 },
                new Control[] { ckExtIsLocal, label12 },
            };
        }

        Control[][] SoundGroups()
        {
            var groups = new List<Control[]> { new Control[] { ckOSDOnHotkeys, ckOSDOnAppSwitch } };
            if (overlayRows != null)
                groups.AddRange(overlayRows);
            groups.AddRange(screenRows);
            return groups.ToArray();
        }

        // The SSF slider limit and the night volume (it was alone on the Locks tab) go under the other settings of
        // the Limits tab. Done after that tab was scaled: these controls were scaled with the form already.
        void MoveIntoLimits()
        {
            float k = Math.Max(1f, Font.Height / 13f);
            int x0 = (int)Math.Round(12 * k);
            int y = tabLtek.Controls.Cast<Control>().Max(c => c.Bottom) + (int)Math.Round(14 * k);

            Control[] ssf = { label31, numSSFdBLimit, label32, label33 };
            int dx = x0 - ssf.Min(c => c.Left), dy = y - ssf.Min(c => c.Top);
            foreach (Control c in ssf)
            {
                Point p = c.Location;
                tabLtek.Controls.Add(c);
                c.Location = new Point(p.X + dx, p.Y + dy);
            }
            y = ssf.Max(c => c.Bottom) + (int)Math.Round(14 * k);

            tabLtek.Controls.Add(panel1);
            panel1.BackColor = Color.Transparent;
            panel1.Location = new Point(x0, y);
            tabControl1.TabPages.Remove(tabPage4);      // the Locks tab has nothing else on it
        }

        // The tab row: one bordered button per tab with a gap between them. The selected one is filled with the
        // (darkened) accent color and has white text; the one under the mouse gets a light accent tint.
        void PaintTabButtons(Graphics g)
        {
            if (palette == null)
                return;
            int count = tabControl1.TabPages.Count;
            if (count == 0)
                return;
            float k = Math.Max(1f, tabControl1.Font.Height / 13f);
            int gap = (int)Math.Round(3 * k);
            int sel = tabControl1.SelectedIndex;

            // the native selected tab is a little bigger than the others: use a plain tab's top and height for all
            int refIndex = sel == 0 && count > 1 ? 1 : 0;
            Rectangle rr = tabControl1.GetTabRect(refIndex);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            for (int i = 0; i < count; i++)
            {
                Rectangle r = tabControl1.GetTabRect(i);
                if (i == sel)
                    r.Inflate(-2, 0);
                var b = new Rectangle(r.X + gap, rr.Y, r.Width - 2 * gap, rr.Height - 1);
                bool selected = i == sel, hot = i == tabControl1.HoverIndex && !selected;
                Color fill = selected ? Rgb(palette.AccentText) : hot ? Rgb(palette.PageBack) : Rgb(palette.TabSelBack);
                Color line = selected ? Rgb(palette.AccentText) : Rgb(AccentPalette.Mix(darkTheme ? 0x505050 : 0xB0B0B0, palette.Accent, 0.35));
                Color text = selected ? Rgb(palette.SelText) : Rgb(palette.TabIdleText);
                using (var path = RoundRect(b, (int)Math.Round(4 * k)))
                using (var br = new SolidBrush(fill))
                using (var pen = new Pen(line))
                {
                    g.FillPath(br, path);
                    g.DrawPath(pen, path);
                }
                TextRenderer.DrawText(g, tabControl1.TabPages[i].Text.Replace("&&", "&"), tabControl1.Font, b, text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }
        }

        static System.Drawing.Drawing2D.GraphicsPath RoundRect(Rectangle r, int radius)
        {
            int d = Math.Max(2, radius * 2);
            var p = new System.Drawing.Drawing2D.GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        // One white card with an accent bar on its left behind each group of controls, made from where the
        // controls really are (so the text size setting needs nothing extra). Cards never overlap: a card is
        // cut short where the next one starts.
        void PaintGroups(Graphics g, Control host, Control[][] groups, int gap)
        {
            if (palette == null || groups == null)
                return;
            float k = Math.Max(1f, host.Font.Height / 13f);
            int pad = (int)Math.Round(4 * k), left = (int)Math.Round(2 * k), bar = (int)Math.Round(3 * k);
            int gapPx = (int)Math.Round(gap * k);
            var rects = new List<Rectangle>();
            foreach (Control[] group in groups)
            {
                Rectangle u = Rectangle.Empty;
                foreach (Control c in group.Where(c => c != null && c.Visible && c.Parent == host))
                {
                    Rectangle b = c.Bounds;
                    Label lab = c as Label;
                    if (lab != null && !lab.AutoSize && !string.IsNullOrEmpty(lab.Text))
                    {
                        int h = TextRenderer.MeasureText(lab.Text, lab.Font, new Size(lab.Width, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
                        b.Height = Math.Min(b.Height, h);
                    }
                    u = u.IsEmpty ? b : Rectangle.Union(u, b);
                }
                if (u.IsEmpty)
                    continue;
                rects.Add(Rectangle.FromLTRB(left, u.Top - pad, host.ClientSize.Width - left, u.Bottom + pad));
            }
            rects = rects.OrderBy(r => r.Top).ToList();
            for (int i = 0; i + 1 < rects.Count; i++)
            {
                int maxBottom = rects[i + 1].Top - gapPx;
                if (rects[i].Bottom > maxBottom)
                    rects[i] = Rectangle.FromLTRB(rects[i].Left, rects[i].Top, rects[i].Right, Math.Max(rects[i].Top + 4, maxBottom));
            }
            using (var card = new SolidBrush(Rgb(palette.CardBack)))
            using (var border = new Pen(Rgb(palette.CardBorder)))
            using (var accent = new SolidBrush(Rgb(palette.Accent)))
                foreach (Rectangle r in rects)
                {
                    g.FillRectangle(card, r);
                    g.DrawRectangle(border, r.X, r.Y, r.Width - 1, r.Height - 1);
                    g.FillRectangle(accent, r.X, r.Y, bar, r.Height);
                }
        }
    }
}
