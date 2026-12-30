using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;
using PinVol.Core;

namespace PinVol
{
    // PinVol (Ltek): light or dark, following Windows or as chosen on App Config, for all of PinVol's windows except
    // the volume overlay. Windows Forms has no dark mode of its own, so each kind of control is colored here; what
    // a control looked like before is kept and put back for light.
    public partial class UIWin
    {
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hwnd, string app, string idList);

        // Windows' dark scroll bars need two functions uxtheme only exports by number (Windows 10 1903 and newer)
        [DllImport("uxtheme.dll", EntryPoint = "#135")]
        static extern int SetPreferredAppMode(int mode);

        [DllImport("uxtheme.dll", EntryPoint = "#133")]
        static extern bool AllowDarkModeForWindow(IntPtr hwnd, bool allow);

        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);

        static bool appModeSet;

        static void WindowTheme(IntPtr handle, bool dark, string name)
        {
            try
            {
                if (dark && !appModeSet)
                {
                    appModeSet = true;
                    SetPreferredAppMode(1);             // dark allowed, window by window
                }
                if (appModeSet)
                    AllowDarkModeForWindow(handle, dark);
            }
            catch (EntryPointNotFoundException) { }
            SetWindowTheme(handle, dark ? name : null, null);
            SendMessage(handle, 0x031A, IntPtr.Zero, IntPtr.Zero);      // WM_THEMECHANGED
        }

        // a flat button that is switched off draws its text almost in the background color: draw it readably
        readonly ConditionalWeakTable<Control, object> disabledPainted = new ConditionalWeakTable<Control, object>();

        void PaintWhenDisabled(Button button)
        {
            object done;
            if (disabledPainted.TryGetValue(button, out done))
                return;
            disabledPainted.Add(button, null);
            button.Paint += (s, e) =>
            {
                if (button.Enabled || !darkTheme)
                    return;
                Rectangle r = button.ClientRectangle;
                using (var back = new SolidBrush(DarkCard))
                    e.Graphics.FillRectangle(back, r);
                using (var line = new Pen(DarkLine))
                    e.Graphics.DrawRectangle(line, 0, 0, r.Width - 1, r.Height - 1);
                TextRenderer.DrawText(e.Graphics, button.Text, button.Font, r, DarkGray,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            };
            button.EnabledChanged += (s, e) => button.Invalidate();
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        sealed class Look
        {
            public Color Back, Fore, Link;
            public bool VisualStyle;
            public FlatStyle Flat;
            public BorderStyle Border;
        }

        readonly ConditionalWeakTable<Control, Look> lightLook = new ConditionalWeakTable<Control, Look>();
        readonly HashSet<Form> themedForms = new HashSet<Form>();
        bool darkTheme;
        bool themeForms;
        bool windowComplete;            // every control of the main window is there
        bool mainWasDark;               // the main window has been colored dark at least once
        ComboBox cboTheme;

        static readonly Color DarkBack = Color.FromArgb(0x1C, 0x1C, 0x1C);
        static readonly Color DarkPage = Color.FromArgb(0x20, 0x20, 0x20);
        static readonly Color DarkCard = Color.FromArgb(0x2B, 0x2B, 0x2B);
        static readonly Color DarkControl = Color.FromArgb(0x38, 0x38, 0x38);
        static readonly Color DarkLine = Color.FromArgb(0x58, 0x58, 0x58);
        static readonly Color DarkText = Color.FromArgb(0xF0, 0xF0, 0xF0);
        static readonly Color DarkGray = Color.FromArgb(0xB0, 0xB0, 0xB0);
        static readonly Color DarkWarn = Color.FromArgb(0xFF, 0xA5, 0x4D);

        static bool AppsUseLight()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    object v = k == null ? null : k.GetValue("AppsUseLightTheme");
                    return !(v is int) || (int)v != 0;
                }
            }
            catch { return true; }
        }

        bool WantDark()
        {
            string choice;
            extras.Settings.TryGetValue(ThemeChoice.Name, out choice);
            return ThemeChoice.Dark(choice, AppsUseLight(), SystemInformation.HighContrast);
        }

        // ---- the App Config tab's choice

        void BuildThemeChoice()
        {
            float f = Math.Max(1f, textScale);
            Func<int, int> S = v => (int)Math.Round(v * f);
            int y = 8 + 44;                             // the Text size row
            var label = new Label { Text = "Theme:", AutoSize = true, Location = new Point(S(300), S(y + 3)) };
            cboTheme = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(130), Location = new Point(S(352), S(y)) };
            cboTheme.Items.AddRange(new object[] { "Follow Windows", "Light", "Dark" });
            string choice;
            extras.Settings.TryGetValue(ThemeChoice.Name, out choice);
            cboTheme.SelectedIndex = Array.IndexOf(ThemeChoice.Names, ThemeChoice.Parse(choice));
            cboTheme.SelectedIndexChanged += (s, e) =>
            {
                if (cboTheme.SelectedIndex < 0)
                    return;
                extras.Settings[ThemeChoice.Name] = ThemeChoice.Names[cboTheme.SelectedIndex];
                MarkExtrasDirty();
                Log.Info("Theme: " + ThemeChoice.Names[cboTheme.SelectedIndex]);
                BeginInvoke((MethodInvoker)ApplyTheme);
            };
            tabAppPage.Controls.Add(label);
            tabAppPage.Controls.Add(cboTheme);
        }

        // ---- applying it

        // the whole window and any other window that is open
        void ApplyColorMode()
        {
            if (!themeForms)
            {
                themeForms = true;
                // the log, audio device and key windows are themed when they open
                Application.Idle += OnIdleTheme;
                components.Add(new Disposer(() => Application.Idle -= OnIdleTheme));
            }
            if (!windowComplete)
                return;                     // StartSoundChecks' caller applies it once the window is built
            themedForms.RemoveWhere(x => x.IsDisposed);
            ThemeForm(this);
            foreach (Form form in Application.OpenForms.Cast<Form>().ToArray())
                if (IsThemed(form))
                    ThemeForm(form);
            foreach (ContextMenuStrip menu in components.Components.OfType<ContextMenuStrip>())
                ThemeMenu(menu);
            UpdateSettingsButton();
        }

        sealed class Disposer : System.ComponentModel.Component
        {
            readonly Action done;
            public Disposer(Action done) { this.done = done; }
            protected override void Dispose(bool disposing)
            {
                if (disposing)
                    done();
                base.Dispose(disposing);
            }
        }

        bool IsThemed(Form form)
        {
            // the key window is dark blue already
            return form != this && !(form is OSDWin) && !(form is DebugOverlay) && !(form is GetKey);
        }

        void OnIdleTheme(object sender, EventArgs e)
        {
            foreach (Form form in Application.OpenForms)
                if (IsThemed(form) && !themedForms.Contains(form) && form.IsHandleCreated)
                {
                    ThemeForm(form);
                    break;                  // the collection may have changed
                }
        }

        void ThemeForm(Form form)
        {
            themedForms.Add(form);
            ThemeControl(form);
            if (form.IsHandleCreated)
            {
                int on = darkTheme ? 1 : 0;
                try
                {
                    if (DwmSetWindowAttribute(form.Handle, 20, ref on, 4) != 0)
                        DwmSetWindowAttribute(form.Handle, 19, ref on, 4);     // older Windows 10
                    WindowTheme(form.Handle, darkTheme, "DarkMode_Explorer");   // the window's scroll bar
                }
                catch { }
            }
        }

        // color a control and everything in it; for light, only what was made dark before is put back
        void ThemeControl(Control root)
        {
            Look look;
            if (!darkTheme && !lightLook.TryGetValue(root, out look))
                return;
            bool lateControls = mainWasDark && root != this && root.FindForm() == this;
            // first what every control looks like, then the colors: a control without colors of its own reports
            // its parent's
            Remember(root, lateControls);
            ColorAll(root);
            if (darkTheme && root == this)
                mainWasDark = true;
        }

        void Remember(Control c, bool late)
        {
            Look look;
            if (!lightLook.TryGetValue(c, out look))
            {
                if (late)
                    look = DefaultLook(c);          // made while dark: the usual light colors
                else
                {
                    look = new Look { Back = c.BackColor, Fore = c.ForeColor };
                    var link = c as LinkLabel;
                    if (link != null) look.Link = link.LinkColor;
                    var button = c as ButtonBase;
                    if (button != null) { look.VisualStyle = button.UseVisualStyleBackColor; look.Flat = button.FlatStyle; }
                    var text = c as TextBoxBase;
                    if (text != null) look.Border = text.BorderStyle;
                }
                lightLook.Add(c, look);
            }
            foreach (Control child in c.Controls)
                Remember(child, late);
        }

        static Look DefaultLook(Control c)
        {
            bool box = c is TextBoxBase || c is UpDownBase || c is ComboBox;
            return new Look
            {
                Back = box ? SystemColors.Window : c is Label || c is CheckBox || c is RadioButton ? Color.Transparent : SystemColors.Control,
                Fore = box ? SystemColors.WindowText : SystemColors.ControlText,
                Link = Color.Blue,
                VisualStyle = true,
                Flat = FlatStyle.Standard,
                Border = BorderStyle.Fixed3D
            };
        }

        void ColorAll(Control c)
        {
            Look look;
            if (lightLook.TryGetValue(c, out look))
                ColorOne(c, look);
            foreach (Control child in c.Controls)
                ColorAll(child);
        }

        bool IsSwatch(Control c)
        {
            return c == btnColorTable || c == btnColorSecondary || c == btnColorGlobal || c == btnColorNight || c == btnColorSsf || c == btnOutlineColor || c == btnPlateColor;
        }

        static Color TextColorFor(Color was)
        {
            if (was.GetSaturation() > 0.5f && was.R > 120 && was.G < 130 && was.B < 80)
                return DarkWarn;                        // the orange and red notices
            if (was.ToArgb() == SystemColors.ControlText.ToArgb() || was.GetBrightness() < 0.2f)
                return DarkText;
            if (was.GetBrightness() < 0.7f && was.GetSaturation() < 0.15f)
                return DarkGray;
            return was;
        }

        void SetNativeTheme(Control c, string name)
        {
            if (c.IsHandleCreated)
                WindowTheme(c.Handle, darkTheme, name);
            else
                c.HandleCreated += (s, e) => { if (darkTheme) WindowTheme(c.Handle, true, name); };
        }

        void ColorOne(Control c, Look was)
        {
            bool dark = darkTheme;
            if (c is Form || c is Panel || c is GroupBox)
            {
                // cards are painted behind transparent controls; a plain panel is window or card colored
                c.BackColor = !dark ? was.Back : was.Back == Color.Transparent ? Color.Transparent
                    : c is TabPage ? DarkPage : c == panel1 ? Color.Transparent : DarkBack;
                c.ForeColor = dark ? DarkText : was.Fore;
            }
            else if (c is LinkLabel)
            {
                var link = (LinkLabel)c;
                link.LinkColor = dark ? (palette != null ? Rgb(palette.AccentText) : Color.LightSkyBlue) : was.Link;
                link.ForeColor = dark ? DarkText : was.Fore;
            }
            else if (c is Label || c is CheckBox || c is RadioButton)
            {
                // the one pixel divider lines
                bool line = c is Label && c.Height <= 3;
                c.ForeColor = dark ? TextColorFor(was.Fore) : was.Fore;
                c.BackColor = !dark ? was.Back : line ? DarkLine : Color.Transparent;
            }
            else if (c is Button)
            {
                var b = (Button)c;
                if (b == btnSettings || b == btnInfo)
                    return;                             // flat, borderless and see-through already
                if (IsSwatch(c))
                    return;                             // shows the chosen color
                if (dark)
                {
                    b.FlatStyle = FlatStyle.Flat;
                    b.FlatAppearance.BorderColor = DarkLine;
                    b.BackColor = DarkControl;
                    b.ForeColor = DarkText;
                    PaintWhenDisabled(b);
                }
                else
                {
                    b.FlatStyle = was.Flat;
                    b.BackColor = was.Back;
                    b.ForeColor = was.Fore;
                    b.UseVisualStyleBackColor = was.VisualStyle;
                }
            }
            else if (c is TextBoxBase)
            {
                var t = (TextBoxBase)c;
                t.BackColor = dark ? DarkControl : was.Back;
                t.ForeColor = dark ? DarkText : was.Fore;
                if (t is TextBox)
                    t.BorderStyle = dark ? BorderStyle.FixedSingle : was.Border;
                else
                    SetNativeTheme(t, "DarkMode_Explorer");
            }
            else if (c is UpDownBase)
            {
                c.BackColor = dark ? DarkControl : was.Back;
                c.ForeColor = dark ? DarkText : was.Fore;
                foreach (Control part in c.Controls)
                    SetNativeTheme(part, "DarkMode_Explorer");
            }
            else if (c is ComboBox)
            {
                c.BackColor = dark ? DarkControl : was.Back;
                c.ForeColor = dark ? DarkText : was.Fore;
                ((ComboBox)c).FlatStyle = dark ? FlatStyle.Flat : FlatStyle.Standard;
                SetNativeTheme(c, "DarkMode_CFD");
            }
            else if (c is TrackBar)
            {
                // a slider can't be see-through: the color of what is behind it
                Control p = c.Parent;
                c.BackColor = !dark ? was.Back : p is TabPage ? DarkCard : DarkBack;
            }
            else if (c is PictureBox)
            {
                // drawings in black on nothing need a light patch behind them
                if (c == pictureBox1 || c == pictureBox2)
                    c.BackColor = dark ? Color.FromArgb(0xD8, 0xD8, 0xD8) : was.Back;
            }
            else if (c is ScrollableControl || c is TabControl)
            {
                c.ForeColor = dark ? DarkText : was.Fore;
            }
        }

        sealed class DarkMenuColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return DarkCard; } }
            public override Color ImageMarginGradientBegin { get { return DarkCard; } }
            public override Color ImageMarginGradientMiddle { get { return DarkCard; } }
            public override Color ImageMarginGradientEnd { get { return DarkCard; } }
            public override Color MenuBorder { get { return DarkLine; } }
            public override Color MenuItemBorder { get { return DarkLine; } }
            public override Color MenuItemSelected { get { return DarkControl; } }
            public override Color SeparatorDark { get { return DarkLine; } }
            public override Color SeparatorLight { get { return DarkCard; } }
        }

        void ThemeMenu(ContextMenuStrip menu)
        {
            if (darkTheme)
                menu.Renderer = new ToolStripProfessionalRenderer(new DarkMenuColors());
            else
                menu.RenderMode = ToolStripRenderMode.ManagerRenderMode;
            foreach (ToolStripItem item in menu.Items)
                item.ForeColor = darkTheme ? DarkText : SystemColors.ControlText;
        }

        // ---- the Master level's explanation

        Button btnInfo;

        static Bitmap InfoIcon(int size, Color color)
        {
            var bmp = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bmp))
            using (var fill = new SolidBrush(color))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.FillEllipse(fill, 0, 0, size - 1, size - 1);
                g.FillEllipse(Brushes.White, size * 0.42f, size * 0.18f, size * 0.17f, size * 0.17f);
                g.FillRectangle(Brushes.White, size * 0.43f, size * 0.43f, size * 0.15f, size * 0.38f);
            }
            return bmp;
        }

        void ShowMasterInfo()
        {
            const string text =
                "For most cabinets, yes. Set the overall loudness on your amplifier, leave Master at 100%, and let each table's level do the balancing. A table then has the full range up to 100%, while a lower Master caps every table at that value.\r\n\r\n"
                + "Lower Master when you want everything quieter for a while without touching the table levels. Night mode already does that with its own value. It can also help if your amp is so loud that your tables all sit at very low numbers, though turning the amp down is better.\r\n\r\n"
                + "If your Master isn't at 100% now, raising it makes every table louder by the same proportion, so turn the amp down first.";
            float k = Math.Max(1f, Font.Height / 13f);
            Func<int, int> S = v => (int)Math.Round(v * k);
            using (var form = new Form
            {
                Text = "Should Master stay at 100%?",
                Font = Font,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                ShowInTaskbar = false,
                StartPosition = FormStartPosition.CenterParent,
                AutoScaleMode = AutoScaleMode.None
            })
            {
                int width = S(420);
                var label = new Label { Text = text, UseMnemonic = false, Location = new Point(S(16), S(16)), MaximumSize = new Size(width, 0), AutoSize = true };
                form.Controls.Add(label);
                int h = label.GetPreferredSize(new Size(width, 0)).Height;
                var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Size = new Size(S(80), S(28)), Location = new Point(S(16) + width - S(80), S(28) + h) };
                form.Controls.Add(ok);
                form.AcceptButton = ok;
                form.CancelButton = ok;
                form.ClientSize = new Size(width + S(32), S(28) + h + S(44));
                form.ShowDialog(this);
                themedForms.Remove(form);
            }
        }
    }
}
