using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using PinVol.Core;

namespace PinVol
{
    // PinVol (Ltek): export and import of all settings (App Config tab)
    public partial class UIWin
    {
        void BuildSettingsBackupRow()
        {
            float f = Math.Max(1f, textScale);
            Func<int, int> S = v => (int)Math.Round(v * f);
            int y = S(278);
            var label = new Label
            {
                Text = "All settings: levels, keys, sound cards and looks, in one file",
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Location = new Point(S(10), y + S(1)),
                Size = new Size(S(410), S(24))
            };
            var export = new Button { Text = "Export...", Location = new Point(S(430), y), Size = new Size(S(82), S(26)) };
            var import = new Button { Text = "Import...", Location = new Point(S(518), y), Size = new Size(S(82), S(26)) };
            export.Click += (s, e) => ExportSettings();
            import.Click += (s, e) => ImportSettings();
            tabAppPage.Controls.AddRange(new Control[] { label, export, import });
            appRowGroups = appRowGroups.Concat(new[] { new Control[] { label, export, import } }).ToArray();
        }

        // what PinVol has in memory goes into the files first
        void SaveEverything()
        {
            if (cfgDirty) { cfgDirty = false; cfg.Save(); }
            if (localVolDirty) { localVolDirty = false; SaveLocalVols(); }
            if (globalVolDirty) { globalVolDirty = false; SaveGlobalVols(); }
            if (extrasDirty) SaveExtras();
        }

        void ExportSettings()
        {
            using (var dialog = new SaveFileDialog
            {
                Filter = "PinVol Reborn settings (*.zip)|*.zip",
                FileName = "PinVol-settings-" + DateTime.Now.ToString("yyyy-MM-dd") + ".zip",
                Title = "Export PinVol Reborn's settings"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                try
                {
                    SaveEverything();
                    var files = SettingsArchive.Export(OurFolder, dialog.FileName);
                    Log.Info("Settings exported to " + dialog.FileName + ": " + string.Join(", ", files));
                    MessageBox.Show("Exported " + files.Count + " settings files to:\n\n" + dialog.FileName, "PinVol Reborn");
                }
                catch (Exception exc)
                {
                    MessageBox.Show("PinVol Reborn couldn't export the settings: " + exc.Message, "PinVol Reborn");
                }
            }
        }

        void ImportSettings()
        {
            using (var dialog = new OpenFileDialog { Filter = "PinVol Reborn settings (*.zip)|*.zip|All files (*.*)|*.*", Title = "Import PinVol Reborn's settings" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                try
                {
                    var files = SettingsArchive.Read(dialog.FileName);
                    if (MessageBox.Show("Replace these with the ones in the file?\n\n    " + string.Join("\n    ", files.Keys)
                            + "\n\nThe current files are kept in the _previous folder, and PinVol Reborn restarts.\n\n"
                            + "From another computer, check the sound cards, joystick buttons and overlay screens afterwards.",
                            "PinVol Reborn", MessageBoxButtons.OKCancel) != DialogResult.OK)
                        return;
                    SaveEverything();               // so the backup is complete
                    string backup = Path.Combine(OurFolder, "_previous", "settings-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                    SettingsArchive.Apply(OurFolder, files, backup);
                    Log.Info("Settings imported from " + dialog.FileName + " (the old ones are in " + backup + ")");
                }
                catch (Exception exc)
                {
                    MessageBox.Show("PinVol Reborn couldn't import the settings: " + exc.Message, "PinVol Reborn");
                    return;
                }
                // nothing PinVol holds may be written over the imported files while it closes
                cfgDirty = localVolDirty = globalVolDirty = extrasDirty = false;
                RestartPinVol();
            }
        }
    }
}
