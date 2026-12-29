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
            if (!extras.GetBool("ColorTheme", true))
                return;

            palette = AccentPalette.From(WindowsAccent());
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
                tabControl1.DrawMode = TabDrawMode.OwnerDrawFixed;
                tabControl1.DrawItem += TabControl_DrawItem;
                tabControl1.Flat = true;
                if (tabOptions != null)
                {
                    tabOptions.Paint += (s, e) => PaintGroups(e.Graphics, tabOptions, OptionsGroups(), 3);
                    tabOptions.Resize += (s, e) => tabOptions.Invalidate();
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
            tabControl1.Invalidate(true);
            settingsPanel.Invalidate(true);
        }

        // mjr's window has the general settings in a long list under the tabs. They go into two tabs of their own,
        // so what shows is the selected tab's settings only. Nothing about the controls changes but their parent.
        void MoveSettingsIntoTabs()
        {
            float k = Math.Max(1f, Font.Height / 13f);
            int pad = (int)Math.Round(8 * k);

            tabOptions = new TabPage("Options") { Padding = new Padding(3) };
            MoveInto(tabOptions, pad, ckEnableLocal2, label19, ckEnableJoystick, label15, ckExtIsLocal, label12);
            tabSound = new TabPage("Sound && overlay") { Padding = new Padding(3) };
            MoveInto(tabSound, pad, label31, numSSFdBLimit, label32, label33, ckOSDOnHotkeys, btnSetUpOSD, pictureBox3, ckOSDOnAppSwitch);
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
        void FitTabArea()
        {
            float k = Math.Max(1f, Font.Height / 13f);
            int header = tabControl1.Font.Height + (int)Math.Round(10 * k);
            int need = 0;
            foreach (TabPage page in tabControl1.TabPages)
                foreach (Control c in page.Controls)
                    need = Math.Max(need, c.Bottom);
            need += header + (int)Math.Round(8 * k);
            if (need > tabControl1.Height)
                tabControl1.Height = need;

            int panelHeight = tabControl1.Bottom + (int)Math.Round(8 * k);
            int delta = settingsPanel.Height - panelHeight;
            if (delta > 0)
            {
                settingsPanel.Height = panelHeight;
                // with the settings hidden the window is only as tall as the top part: it is the size it goes back to
                // when they are shown again that gets shorter
                if (settingsPanel.Visible)
                    ClientSize = new Size(ClientSize.Width, ClientSize.Height - delta);
                else
                    origWinSize = new Size(origWinSize.Width, origWinSize.Height - delta);
            }
        }

        static void MakeTransparent(Control parent)
        {
            foreach (Control c in parent.Controls)
            {
                if (c is Label || c is CheckBox || c is RadioButton)
                    c.BackColor = Color.Transparent;
                if (c.HasChildren)
                    MakeTransparent(c);
            }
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
            return new[]
            {
                new Control[] { label31, numSSFdBLimit, label32, label33 },
                new Control[] { ckOSDOnHotkeys, btnSetUpOSD, pictureBox3, ckOSDOnAppSwitch },
            };
        }

        void TabControl_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (palette == null || e.Index < 0 || e.Index >= tabControl1.TabPages.Count)
                return;
            bool selected = e.Index == tabControl1.SelectedIndex;
            Rectangle r = tabControl1.GetTabRect(e.Index);
            Graphics g = e.Graphics;
            using (var back = new SolidBrush(Rgb(selected ? palette.TabSelBack : palette.TabIdleBack)))
                g.FillRectangle(back, r);
            using (var line = new Pen(Rgb(palette.CardBorder)))
                g.DrawRectangle(line, r.X, r.Y, r.Width - 1, r.Height - 1);
            if (selected)
            {
                int bar = Math.Max(3, tabControl1.Font.Height / 5);
                using (var accent = new SolidBrush(Rgb(palette.Accent)))
                    g.FillRectangle(accent, r.X, r.Y, r.Width, bar);
            }
            TextRenderer.DrawText(g, tabControl1.TabPages[e.Index].Text.Replace("&&", "&"), tabControl1.Font, r,
                Rgb(selected ? palette.AccentText : palette.TabIdleText),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }

        // One white card with an accent bar on its left behind each group of controls, made from where the
        // controls really are (so the text size setting needs nothing extra). Cards never overlap: a card is
        // cut short where the next one starts.
        void PaintGroups(Graphics g, Control host, Control[][] groups, int gap)
        {
            if (palette == null || groups == null)
                return;
            float k = Math.Max(1f, host.Font.Height / 13f);
            int pad = (int)Math.Round(3 * k), left = (int)Math.Round(4 * k), bar = (int)Math.Round(4 * k);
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
