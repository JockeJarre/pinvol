using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using PinVol.Core;

namespace PinVol
{
    // PinVol (Ltek): the top of the window. "Master" (mjr's "global volume") times "Table" is the Windows volume,
    // shown and changed in the "System" row, which can also be set when PinVol starts.
    public partial class UIWin
    {
        TrackBar trkSystemVol;
        Label lblSystemVol, lblSystemSum;
        CheckBox ckSystemStart;
        NumericUpDown numSystemStart;
        bool systemUiLoading;
        float systemBaseMaster = 1f, systemBaseTable = 1f;

        void BuildSystemRow()
        {
            float s = Math.Max(1f, textScale);
            float k = Math.Max(1f, Font.Height / 13f);
            int step = trkLocalVol.Top - trkGlobalVol.Top;          // the distance between two sliders
            int extra = (int)Math.Round(28 * k);                    // the "when PinVol Reborn starts" line
            int labelRight = label11.Right, labelDrop = label11.Top - trkLocalVol.Top;
            int valueDrop = lblLocalVol.Top - trkLocalVol.Top;
            int y = trkLocalVol.Top + step;

            // make room: the default slider, the SSF box and the settings move down
            AutoScrollPosition = Point.Empty;
            foreach (Control c in new Control[] { label20, trkDefaultVol, lblDefaultVol, SSFGroupBox, settingsPanel })
                c.Top += step + extra;

            var label = new Label { Text = "System:", AutoSize = true };
            trkSystemVol = new TrackBar
            {
                Minimum = 0,
                Maximum = 100,
                TickFrequency = trkLocalVol.TickFrequency,
                TickStyle = trkLocalVol.TickStyle,
                LargeChange = 5,
                AutoSize = false,
                Bounds = new Rectangle(trkLocalVol.Left, y, trkLocalVol.Width, trkLocalVol.Height)
            };
            lblSystemVol = new Label { AutoSize = true, Location = new Point(lblLocalVol.Left, y + valueDrop) };
            int y2 = y + step - (int)Math.Round(4 * k);
            ckSystemStart = new CheckBox { Text = "System volume on start:", AutoSize = true, Location = new Point(trkLocalVol.Left - (int)Math.Round(110 * k), y2) };
            Controls.AddRange(new Control[] { label, trkSystemVol, lblSystemVol, ckSystemStart });
            numSystemStart = new NumericUpDown { Minimum = 1, Maximum = 100, Width = (int)Math.Round(52 * k), Location = new Point(ckSystemStart.Left + ckSystemStart.PreferredSize.Width + (int)Math.Round(4 * k), y2 - 1) };
            var percent = new Label { Text = "%", AutoSize = true, Location = new Point(numSystemStart.Right + (int)Math.Round(2 * k), y2 + (int)Math.Round(3 * k)) };
            lblSystemSum = new Label { AutoSize = true, ForeColor = Color.FromArgb(0x60, 0x60, 0x60), Location = new Point(percent.Left + (int)Math.Round(26 * k), y2 + (int)Math.Round(3 * k)) };
            Controls.AddRange(new Control[] { numSystemStart, percent, lblSystemSum });
            label.Location = new Point(labelRight - label.PreferredWidth, y + labelDrop);

            // shorter names; "volume" goes without saying next to a slider
            int icon = (int)Math.Round(16 * k);
            btnInfo = new Button
            {
                Size = new Size(icon + 4, icon + 4),
                Location = new Point(labelRight - icon - 2, label10.Top + (label10.Height - icon - 4) / 2),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.Transparent,
                Cursor = Cursors.Hand,
                Image = InfoIcon(icon, Color.FromArgb(0x1E, 0x6F, 0xB8)),
                AccessibleName = "About the Master level"
            };
            btnInfo.FlatAppearance.BorderSize = 0;
            btnInfo.Click += (se, e) => ShowMasterInfo();
            Controls.Add(btnInfo);
            btnInfo.BringToFront();
            Relabel(label10, "Master (Default = 100%):", btnInfo.Left - (int)Math.Round(2 * k));
            label10.BringToFront();                 // it reaches into the empty edge of the logo's box
            Relabel(label11, "Table:", labelRight);
            Relabel(label20, "New && Not-set Table Default:", label20.Right);

            // the same word everywhere
            tabPage3.Text = "Master Keys";
            label2.Text = "Master keys:  These keys adjust the master level for ALL tables/programs.";
            label4.Text = "Master up:";
            label5.Text = "Master down:";
            label34.Text = "Night level (Master):";
            label12.Text = label12.Text.Replace("\"Global\"", "\"Master\"");
            if (btnColorGlobal != null)
                btnColorGlobal.Text = "Master";

            var tips = new ToolTip();
            tips.SetToolTip(label10, "Applies to every table and program");
            tips.SetToolTip(label11, "The current table or program only");
            tips.SetToolTip(trkSystemVol, "Windows' volume: Master x Table. Moving it changes the Master level (or the Table level, "
                + "with \"Apply external volume changes to the current table only\"); the other one changes too when it has to.");
            tips.SetToolTip(ckSystemStart, "Set Windows' volume to this when PinVol Reborn starts. It is kept as the desktop's level, so tables are not changed "
                + "(unless it is above the Master level).");

            systemUiLoading = true;
            ckSystemStart.Checked = extras.GetBool("SystemStart", false);
            numSystemStart.Value = extras.GetInt("SystemStartVolume", 50, 1, 100);
            systemUiLoading = false;
            EventHandler store = (se, e) =>
            {
                if (systemUiLoading) return;
                extras.Set("SystemStart", ckSystemStart.Checked);
                extras.Set("SystemStartVolume", (int)numSystemStart.Value);
                MarkExtrasDirty();
            };
            ckSystemStart.CheckedChanged += store;
            numSystemStart.ValueChanged += store;

            // the split is worked out from where the levels were when the slider was taken hold of, so dragging up
            // and back down leaves them as they were
            trkSystemVol.MouseDown += (se, e) => NoteSystemBase();
            trkSystemVol.KeyDown += (se, e) => NoteSystemBase();
            trkSystemVol.MouseWheel += (se, e) => NoteSystemBase();
            trkSystemVol.Scroll += (se, e) =>
            {
                SetSystemVolume(trkSystemVol.Value / 100f, systemBaseMaster, systemBaseTable, cfg.ExtVolIsLocal);
                NoteManualLevel();
            };

            NoteSystemBase();
            UpdateSystemRow();
            ApplyWindowHeight();

            if (ckSystemStart.Checked)
            {
                // once PinVol knows what is running
                var start = new Timer { Interval = 2000 };
                start.Tick += (se, e) =>
                {
                    start.Stop();
                    start.Dispose();
                    ApplyStartVolume();
                };
                start.Start();
            }
        }

        static void Relabel(Label l, string text, int right)
        {
            l.Text = text;
            l.Left = right - l.PreferredWidth;
        }

        void NoteSystemBase()
        {
            systemBaseMaster = globalVolume[(int)volumeMode];
            systemBaseTable = localVolume;
        }

        float SystemVolumeNow()
        {
            float master = globalVolume[(int)volumeMode];
            bool useTable = defaultDevice == null || defaultDevice.useLocal;
            return Math.Max(0f, Math.Min(1f, useTable ? master * localVolume : master));
        }

        void SetSystemVolume(float wanted, float master, float table, bool tableFirst)
        {
            if (defaultDevice != null && !defaultDevice.useLocal)
                SetGlobalVol(wanted);
            else
            {
                float m, t;
                SystemVolume.Split(wanted, master, table, tableFirst, out m, out t);
                SetGlobalVol(m);
                if (Math.Abs(t - localVolume) > 0.0005f)
                    SetLocalVol(t, local2Volume, SSFBGVolume, SSFRSVolume, SSFFSVolume);
            }
            UpdateVolume(OSDWin.OSDType.None);
        }

        void ApplyStartVolume()
        {
            if (TableKey.IsTable(curApp))
            {
                Log.Info("System volume on start: not set, a table is running");
                return;
            }
            float wanted = (float)numSystemStart.Value / 100f;
            // the desktop's level moves, not the master, so the tables keep their loudness
            SetSystemVolume(wanted, globalVolume[(int)volumeMode], localVolume, true);
            NoteSystemBase();
            Log.Info("System volume on start: set to " + Math.Round(wanted * 100) + " %");
        }

        void UpdateSystemRow()
        {
            if (trkSystemVol == null)
                return;
            int v = (int)Math.Round(SystemVolumeNow() * 100f);
            trkSystemVol.Value = Math.Max(trkSystemVol.Minimum, Math.Min(trkSystemVol.Maximum, v));
            lblSystemVol.Text = v + "%" + (globalMute ? " (muted)" : "");
            lblSystemSum.Text = "= Master " + Math.Round(globalVolume[(int)volumeMode] * 100f) + "% x Table " + Math.Round(localVolume * 100f) + "%";
        }
    }
}
