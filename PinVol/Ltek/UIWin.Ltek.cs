using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using PinVol.Core;

namespace PinVol
{
    // PinVol (Ltek) additions to the main window. mjr's UIWin.cs calls into here at a few points (marked
    // "PinVol (Ltek)" there); everything else lives in this file, so merging his updates stays easy.
    //
    //   - "table start / table end / reload" messages (LtekMessages.cs): while a table is announced, its
    //     level applies whichever window is in front
    //   - PinVolTables.ini: merge before saving, so changes made by VPin Studio meanwhile are kept
    //   - fade when the level changes because the table changed
    //   - night mode on a schedule
    //   - a measured starting level for new tables (LoudnessCapture.cs)
    //   - all settings on the "Automatic" tab, stored in PinVolExtras.ini
    public partial class UIWin
    {
        // ------------------------------------------------------------------ state

        String extrasPath = "PinVolExtras.ini";
        ExtrasFile extras = new ExtrasFile();
        bool extrasDirty = false;
        DateTime extrasSaveTime = DateTime.Now;

        readonly TableSession tableSession = new TableSession();
        int? overridePid;
        String previousApp;             // for the log: what was current before the change
        String endedNote;               // "VP.x ended (...)", shown with the next change
        DateTime endedAt = DateTime.MinValue;
        DebugOverlay debugOverlay;
        String overrideKey;             // table from a message, applied whichever window is in front
        String overrideName;
        String overrideSource;
        bool ltekStarted = false;

        readonly FadeSet fades = new FadeSet();
        bool fadeNextUpdate = false;
        readonly Dictionary<String, float> lastDeviceLevel = new Dictionary<String, float>();

        NightSchedule nightSchedule = new NightSchedule(false, new TimeSpan(22, 0, 0), new TimeSpan(8, 0, 0));

        // keys PinVol changed since PinVolTables.ini was last read or written (merge-on-save)
        readonly HashSet<String> changedTableKeys = new HashSet<String>(StringComparer.Ordinal);
        DateTime tablesFileTime = DateTime.MinValue;

        // measuring
        MeasureJob measureJob;
        LoudnessCapture capture;
        bool measureBroken = false;     // capture failed this session
        DateTime statusTime = DateTime.MinValue;

        sealed class MeasureJob
        {
            public String Key;
            public String Name;
            public bool Apply;              // a new table: set its level from the result
            public DateTime CaptureAt;      // start listening (skips the loading)
            public DateTime? Started;
            public double DeviceDb;         // the card's dB when the capture started
            public String Invalid;          // why it was stopped
        }

        const int DefaultFadeMs = 400;
        const int MeasureSkipSeconds = 10;
        const int MeasureSeconds = 45;
        const int MeasureMinGatedBlocks = 150;      // 15 s of sound (blocks are 100 ms apart)

        int FadeMs { get { return extras.GetInt(ExtrasFile.FadeMs, DefaultFadeMs, 0, 3000); } }
        bool MeasureEnabled { get { return extras.GetBool(ExtrasFile.MeasureNewTables, false); } }
        bool LoopbackAfterVolume { get { return extras.GetBool(ExtrasFile.LoopbackAfterVolume, false); } }
        bool DebugOverlayOn { get { return extras.GetBool(ExtrasFile.DebugOverlay, false); } }
        bool PluginAutoRepair { get { return extras.GetBool("PluginAutoRepair", true); } }
        int MeasureMinTables { get { return extras.GetInt(ExtrasFile.MinTables, LevelTarget.DefaultMinTables, 1, 100); } }

        public static String LtekVersion
        {
            get
            {
                var v = Assembly.GetExecutingAssembly().GetName().Version;
                return v.Major + "." + v.Minor.ToString("00") + "." + v.Build.ToString("00") + "." + v.Revision;
            }
        }

        // ------------------------------------------------------------------ start-up (end of Form1_Load)

        // ------------------------------------------------------------------ text size

        float textScale = 1.0f;

        // Called from the constructor, before anything else: reads TextSize from PinVolExtras.ini and makes the
        // form's font bigger, which (AutoScaleMode.Font) scales every control and the window with it
        void ApplyTextSize()
        {
            int pct = 100;
            try
            {
                if (File.Exists(extrasPath))
                    pct = ExtrasFile.Parse(File.ReadAllLines(extrasPath), null).GetInt("TextSize", 100, 100, 200);
            }
            catch { }
            if (pct <= 100)
                return;
            textScale = pct / 100f;
            Font = new Font(Font.FontFamily, Font.Size * textScale, Font.Style);
        }

        // the controls PinVol (Ltek) adds after the form was scaled: scale them the same way
        void ScaleNew(Control parent)
        {
            if (textScale <= 1.0f)
                return;
            foreach (Control c in parent.Controls)
                c.Scale(new SizeF(textScale, textScale));
        }

        void RestartPinVol()
        {
            String exe = Application.ExecutablePath;
            // the new PinVol waits 2 s, so this one is gone (only one PinVol runs at a time)
            var psi = new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & start \"\" \"" + exe + "\"" + (InTray ? " /tray" : ""))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = OurFolder
            };
            Process.Start(psi);
            Close();
        }

        // the window is hidden in the tray (or minimized)
        bool InTray { get { return !Visible || WindowState == FormWindowState.Minimized; } }

        void LtekLoad()
        {
            // started with /tray (after an update begun from the tray): go back to the tray
            if (Environment.GetCommandLineArgs().Skip(1).Any(a => a.Equals("/tray", StringComparison.OrdinalIgnoreCase) || a.Equals("-tray", StringComparison.OrdinalIgnoreCase)))
                Shown += (s, e) => BeginInvoke((MethodInvoker)delegate { WindowState = FormWindowState.Minimized; });

            Log.Info("PinVol (Ltek) " + LtekVersion + ", based on mjr's PinVol 2.3");
            LoadExtras();
            ApplyScheduleSettings(false);
            BuildLtekTab();
            ApplyTheme();
            TidyTopOfWindow();
            BuildSettingsButton();
            BuildSystemRow();
            BuildThemeChoice();
            BuildSettingsBackupRow();
            StartSoundChecks();
            CloseGapAboveSettings();
            BuildLtekTrayMenu();    // before the theme: it colors the menu's items
            windowComplete = true;
            ApplyTheme();           // again, now that every control is there
            LtekMessages.Arrived += OnLtekMessageArrived;
            ltekStarted = true;
            StartAutoUpdateCheck();
            RefreshStudioButton();
            Log.Info("  Fade on table change: " + (FadeMs == 0 ? "off" : FadeMs + " ms")
                + "; night schedule: " + (nightSchedule.Enabled ? NightSchedule.FormatTime(nightSchedule.From) + " to " + NightSchedule.FormatTime(nightSchedule.To) : "off")
                + "; measure new tables: " + (MeasureEnabled ? "on" : "off")
                + "; debug overlay: " + (DebugOverlayOn ? "on" : "off"));
        }

        void LtekClosed()
        {
            LtekMessages.Arrived -= OnLtekMessageArrived;
            StopTheme();
            StopOverlay();
            StopSoundChecks();
            StopCapture();
            if (debugOverlay != null)
            {
                debugOverlay.Close();
                debugOverlay = null;
            }
            if (extrasDirty)
                SaveExtras();
        }

        // ------------------------------------------------------------------ PinVolExtras.ini

        void LoadExtras()
        {
            if (!File.Exists(extrasPath))
            {
                extras = new ExtrasFile();
                return;
            }
            try
            {
                extras = ExtrasFile.Parse(File.ReadAllLines(extrasPath),
                    (n, msg) => Log.Error("PinVolExtras.ini line " + n + ": " + msg));
            }
            catch (Exception exc)
            {
                Log.Error("Error reading " + extrasPath + ": " + exc.Message);
                extras = new ExtrasFile();
            }
        }

        void MarkExtrasDirty()
        {
            extrasDirty = true;
            DateTime t = DateTime.Now.AddSeconds(5);
            if (extrasSaveTime < t)
                extrasSaveTime = t;
        }

        int extrasSaveErrCnt = 0;
        void SaveExtras()
        {
            extrasDirty = false;
            try
            {
                WriteFileReplacing(extrasPath, extras.Format(DateTime.Now));
            }
            catch (Exception exc)
            {
                if (extrasSaveErrCnt++ < 5)
                    Log.Error("Error saving " + extrasPath + ": " + exc.Message);
            }
        }

        // Write a whole file in one step (a temporary file, then a rename), so a reader never sees half of it
        static void WriteFileReplacing(String path, IEnumerable<String> lines)
        {
            String full = Path.GetFullPath(path);
            File.WriteAllLines(full + ".tmp", lines);
            ReplaceWithTemp(full);
        }

        static void WriteFileReplacing(String path, String text)
        {
            String full = Path.GetFullPath(path);
            File.WriteAllText(full + ".tmp", text);
            ReplaceWithTemp(full);
        }

        static void ReplaceWithTemp(String full)
        {
            String tmp = full + ".tmp";
            try
            {
                if (File.Exists(full))
                    File.Replace(tmp, full, null);
                else
                    File.Move(tmp, full);
            }
            catch (IOException)
            {
                // another program has the file open in a way that stops a rename: copy over it instead
                File.Copy(tmp, full, true);
                try { File.Delete(tmp); } catch { }
            }
        }

        // ------------------------------------------------------------------ PinVolTables.ini

        static TableLevel ToTableLevel(LocalVol v) { return new TableLevel(v.primary, v.secondary, v.SSFBG, v.SSFRS, v.SSFFS); }
        static LocalVol ToLocalVol(TableLevel t) { return new LocalVol(t.Primary, t.Secondary, t.SSFBG, t.SSFRS, t.SSFFS); }

        DateTime TablesFileTime()
        {
            try { return File.Exists(dbPath) ? File.GetLastWriteTimeUtc(dbPath) : DateTime.MinValue; }
            catch { return DateTime.MinValue; }
        }

        // Called by LoadSavedVols with the file's lines
        void LoadTablesLines(String[] lines)
        {
            foreach (var p in TablesFile.Parse(lines, (n, msg) => Log.Error("Invalid line " + n + " in the volume database (" + dbPath + "): " + msg)))
                appVol[p.Key] = ToLocalVol(p.Value);
            tablesFileTime = TablesFileTime();
            changedTableKeys.Clear();
        }

        // Called by SetLocalVolDirty: the current table's level changed
        void NoteTableChanged(String key)
        {
            if (key != null)
                changedTableKeys.Add(key);
        }

        // Save PinVolTables.ini. If someone else changed it since PinVol read or wrote it, read it first and
        // apply PinVol's own changes on top, so neither side's edit is lost.
        void SaveTablesFile()
        {
            DateTime t = TablesFileTime();
            if (t != tablesFileTime && File.Exists(dbPath))
            {
                try
                {
                    var fromFile = TablesFile.Parse(File.ReadAllLines(dbPath), null);
                    var ours = appVol.ToDictionary(p => p.Key, p => ToTableLevel(p.Value), StringComparer.Ordinal);
                    var merged = TablesFile.Merge(fromFile, ours, changedTableKeys);
                    int theirs = 0;
                    foreach (var p in merged)
                    {
                        TableLevel mine;
                        if (!changedTableKeys.Contains(p.Key) && (!ours.TryGetValue(p.Key, out mine) || !mine.SameAs(p.Value)))
                        {
                            ++theirs;
                            NoteLevelSetElsewhere(p.Key);
                        }
                    }
                    int removed = ours.Keys.Count(k => !merged.Any(p => p.Key == k));
                    appVol.Clear();
                    foreach (var p in merged)
                        appVol[p.Key] = ToLocalVol(p.Value);
                    Log.Info("PinVolTables.ini was changed by another program; kept its changes (" + theirs + " changed or added, "
                        + removed + " removed) and saved PinVol Reborn's (" + changedTableKeys.Count + ")");
                }
                catch (Exception exc)
                {
                    Log.Error("Error reading the table volume database before saving: " + exc.Message);
                }
            }

            WriteFileReplacing(dbPath, TablesFile.Format(appVol.Select(p => new KeyValuePair<String, TableLevel>(p.Key, ToTableLevel(p.Value))), DateTime.Now));
            tablesFileTime = TablesFileTime();
            changedTableKeys.Clear();
        }

        // a level changed by VPin Studio (or by hand in the file) is a level you set
        void NoteLevelSetElsewhere(String key)
        {
            if (TableKey.IsTable(key))
            {
                TableExtra e = extras.Table(key);
                if (e.Source != LevelSource.Manual)
                {
                    e.Source = LevelSource.Manual;
                    MarkExtrasDirty();
                }
            }
        }

        // ------------------------------------------------------------------ reload

        void LtekReload()
        {
            Log.Info("Message: reload. Reading PinVolTables.ini, PinVolVol.ini and PinVolExtras.ini again");

            // PinVol's pending changes go out first (merged with the file, so nothing is lost)
            if (localVolDirty) { localVolDirty = false; SaveLocalVols(); }
            if (globalVolDirty) { globalVolDirty = false; SaveGlobalVols(); }
            if (extrasDirty) SaveExtras();

            var before = appVol.ToDictionary(p => p.Key, p => ToTableLevel(p.Value), StringComparer.Ordinal);
            appVol.Clear();
            LoadSavedVols();
            LoadExtras();
            ApplyOverlaySettings();
            OverlayUiToControls();
            SoundUiToControls();
            foreach (var p in appVol)
            {
                TableLevel old;
                if (!before.TryGetValue(p.Key, out old) || !old.SameAs(ToTableLevel(p.Value)))
                    NoteLevelSetElsewhere(p.Key);
            }

            ApplyScheduleSettings(true);
            LtekSettingsToUI();

            int nominalDefaultVolume = (int)Math.Round(LimitVolume(defaultVolume) * 100.0f);
            lblDefaultVol.Text = nominalDefaultVolume + "%";
            trkDefaultVol.Value = Math.Max(trkDefaultVol.Minimum, Math.Min(trkDefaultVol.Maximum, nominalDefaultVolume));

            // the current table's level, from the file
            if (curApp != null && appVol.ContainsKey(curApp))
                SetLocalVol(appVol[curApp]);
            UpdateVolumeFaded();
            UpdateSSFVolume();
            Log.Info("  Reloaded " + appVol.Count + " table levels; current: " + (curApp ?? "none") + " at " + Math.Round(localVolume * 100) + "%");
        }

        // ------------------------------------------------------------------ messages and the current table

        void OnLtekMessageArrived()
        {
            // mailslot thread: handle it on the UI thread now rather than at the next 1 s tick
            try
            {
                if (IsHandleCreated && !IsDisposed)
                    BeginInvoke((MethodInvoker)delegate { appCheckTimer_Tick(this, EventArgs.Empty); });
            }
            catch
            {
            }
        }

        void DrainLtekMessages()
        {
            TableMessage m;
            DateTime now = DateTime.Now;
            while (LtekMessages.TryDequeue(out m))
            {
                switch (m.Kind)
                {
                    case TableMessageKind.Invalid:
                        Log.Info("Message ignored (" + m.Error + "): " + m.Text);
                        ShowDebug("PinVol Reborn: message ignored", m.Error + "\n" + Shorten(m.Text, 80), DebugOverlay.IgnoredColor);
                        break;

                    case TableMessageKind.Start:
                        if (m.Pid.HasValue)
                            lastPluginMessage = now;
                        if (tableSession.Start(m.Pid, m.Path, m.Title, now) == SessionChange.Started)
                            Log.Info("Message: table start " + TableKey.FromPath(m.Path)
                                + (m.Pid.HasValue ? " (VPX process " + m.Pid.Value + ")" : " (no process ID)")
                                + (String.IsNullOrEmpty(m.Title) ? "" : ", \"" + m.Title + "\""));
                        break;

                    case TableMessageKind.End:
                        {
                            String key = tableSession.Current != null ? tableSession.Current.Key : null;
                            if (tableSession.End(m.Pid, now) == SessionChange.Ended)
                            {
                                Log.Info("Message: table end " + key);
                                NoteEnded(key, "table end message");
                            }
                            else
                                Log.Info("Message: table end" + (m.Pid.HasValue ? " " + m.Pid.Value : "") + " (no announced table" + (key != null ? " with that process" : "") + ")");
                        }
                        break;

                    case TableMessageKind.Reload:
                        if (ltekStarted)
                            LtekReload();
                        break;

                    case TableMessageKind.Quit:
                        // from install-pinvol.ps1 / update-pinvol.ps1: close the normal way, so everything is saved
                        Log.Info("Message: quit. Closing PinVol (it saves first)");
                        BeginInvoke((MethodInvoker)delegate { Close(); });
                        return;
                }
            }
        }

        static bool ProcessAlive(int pid)
        {
            try
            {
                using (var p = Process.GetProcessById(pid))
                {
                    try { return !p.HasExited; }
                    catch { return true; }      // running, but we may not ask (elevated)
                }
            }
            catch (ArgumentException)
            {
                return false;                   // no such process
            }
            catch
            {
                return true;
            }
        }

        // Is a process running that shows a table of this key is running (VPinball* for a VP. table, FPLoader or
        // Future Pinball for an FP. one)? Used only for a table whose sender gave no process ID.
        static bool AnyEmulatorRunning(string key)
        {
            string[] names = TableKey.ProcessNamesFor(key);
            bool found = false;
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    if (!found && names.Any(n => p.ProcessName.StartsWith(n, StringComparison.OrdinalIgnoreCase)))
                        found = true;
                }
                catch { }
                p.Dispose();
            }
            return found;
        }

        // Replaces appmon.CheckActiveApp in appCheckTimer_Tick: an announced table wins over the window
        // in front. Returns true if the active app/table changed.
        bool CheckActiveAppExt()
        {
            DrainLtekMessages();

            String endingKey = tableSession.Current != null ? tableSession.Current.Key : null;
            if (tableSession.Tick(DateTime.Now, ProcessAlive, AnyEmulatorRunning) == SessionChange.Ended)
            {
                Log.Info("Table " + endingKey + " ended (" + tableSession.LastEndReason + ")");
                NoteEnded(endingKey, tableSession.LastEndReason);
            }

            TableSession.ActiveTable cur = tableSession.Current;
            if (cur != null)
            {
                if (overrideKey != cur.Key || overridePid != cur.Pid)
                {
                    bool changed = overrideKey != cur.Key;
                    overrideKey = cur.Key;
                    overrideName = cur.DisplayName;
                    overridePid = cur.Pid;
                    overrideSource = cur.Pid.HasValue ? "VPX plugin" : "table message";
                    if (changed)
                        return true;
                }
                if (overrideName != cur.DisplayName)
                {
                    overrideName = cur.DisplayName;
                    RefreshCurAppLabel();
                }
                return false;
            }

            if (overrideKey != null)
            {
                // back to window detection; make it report whatever is in front as a change
                overrideKey = null;
                overridePid = null;
                appmon.Reset();
            }
            return appmon.CheckActiveApp(cfg);
        }

        String ActiveApp { get { return overrideKey ?? appmon.App; } }

        String ActiveFriendlyName
        {
            get { return overrideKey != null ? overrideName + "   [" + overrideSource + "]" : appmon.FriendlyName; }
        }

        // the name on the volume overlay: the announced table (from the plugin), else the window in front
        public String OverlayName { get { return overrideKey != null ? overrideName : appmon.FriendlyName; } }

        String ActiveAppType
        {
            get { return overrideKey != null ? (overrideKey.StartsWith("FP.", StringComparison.Ordinal) ? "FP" : "VP") : appmon.GetAppType(); }
        }

        // the current table in the main window, with where the table comes from and "measured level"
        void RefreshCurAppLabel()
        {
            TableExtra e;
            bool measured = curApp != null && extras.Tables.TryGetValue(curApp, out e) && e.Source == LevelSource.Measured;
            lblCurApp.Text = ActiveFriendlyName + (measured ? "   (measured level)" : "");
        }

        // Called by appCheckTimer_Tick after the new app's level is set and applied
        void OnActiveAppChanged(bool hadNoLevel)
        {
            RefreshCurAppLabel();
            String source = overrideKey != null ? overrideSource : "window title";
            String level = Math.Round(localVolume * 100) + "%" + (hadNoLevel ? " (new: the default level)" : "");
            Log.Info("Now: " + (curApp ?? "none") + " (" + source + "), level " + level
                + (previousApp != null && previousApp != curApp ? "; was " + previousApp : ""));

            if (DebugOverlayOn)
            {
                String how = overrideKey == null ? "from the window title"
                    : overridePid.HasValue ? "from the VPX plugin (VPX process " + overridePid.Value + ")"
                    : "from a table message (no process ID)";
                String text = how + "\nlevel " + level;
                if (endedNote != null && (DateTime.Now - endedAt).TotalSeconds < 5)
                    text += "\n" + endedNote;
                Color c = overrideKey == null ? DebugOverlay.WindowTitleColor
                    : overridePid.HasValue ? DebugOverlay.PluginColor : DebugOverlay.MessageColor;
                ShowDebug("PinVol Reborn: " + (overrideKey != null ? overrideName : appmon.FriendlyName), text, c);
            }
            endedNote = null;
            previousApp = curApp;
            StartMeasureFor(curApp, hadNoLevel);
            CaptureCheckForTable(curApp);
        }

        // an announced table ended: shown on the overlay with the change that follows
        void NoteEnded(String key, String why)
        {
            endedNote = (key ?? "the table") + " ended (" + why + ")";
            endedAt = DateTime.Now;
        }

        // the debug overlay (Automatic tab: "Debug overlay")
        void ShowDebug(String title, String text, Color color)
        {
            if (!DebugOverlayOn)
                return;
            try
            {
                if (debugOverlay == null || debugOverlay.IsDisposed)
                    debugOverlay = new DebugOverlay(() => cfg.OSDPos, () => cfg.OSDRotation);
                debugOverlay.ShowText(title, text, color, 6);
                Log.Info("Debug overlay: " + title + " (" + (color == DebugOverlay.PluginColor ? "red, VPX plugin" : color == DebugOverlay.MessageColor ? "orange, table message" : color == DebugOverlay.WindowTitleColor ? "grey, window title" : "yellow") + ")");
            }
            catch (Exception exc)
            {
                Log.Error("Debug overlay: " + exc.Message);
            }
        }

        static String Shorten(String s, int max)
        {
            if (s == null) return "";
            return s.Length <= max ? s : s.Substring(0, max - 3) + "...";
        }

        // Called at the end of appCheckTimer_Tick (once a second)
        void LtekTick()
        {
            if (!ltekStarted)
                return;
            DateTime now = DateTime.Now;

            // night mode schedule
            bool? night = nightSchedule.Check(now);
            if (night.HasValue)
            {
                Log.Info("Night mode schedule: night mode " + (night.Value ? "on" : "off") + " ("
                    + NightSchedule.FormatTime(nightSchedule.From) + " to " + NightSchedule.FormatTime(nightSchedule.To) + ")");
                SetNightMode(VolumeModeSource.Schedule, night.Value, OSDWin.OSDType.None);
            }

            MeasureTick(now);
            CaptureCheckTick(now);

            if (extrasDirty && now >= extrasSaveTime)
                SaveExtras();

            if (now >= statusTime)
            {
                statusTime = now.AddSeconds(2);
                UpdateLtekStatus();
            }
            if (now >= pluginCheckTime)
            {
                pluginCheckTime = now.AddSeconds(10);
                RefreshPluginStatus();
            }
        }

        // ------------------------------------------------------------------ fade

        // UpdateVolume for a table change: ramps to the new level instead of jumping
        void UpdateVolumeFaded()
        {
            fadeNextUpdate = FadeMs > 0;
            try
            {
                UpdateVolume(OSDWin.OSDType.None);
            }
            finally
            {
                fadeNextUpdate = false;
            }
        }

        // Replaces SetMasterVolumeLevelScalar in UpdateVolume. Hotkeys, sliders and night mode (no fade
        // requested) set the level at once and stop a fade in progress.
        void SetDeviceLevel(AudioDevice ad, float level)
        {
            DateTime now = DateTime.Now;
            if (fadeNextUpdate && !globalMute)
            {
                float cur;
                if (!fades.TryValue(ad.id, now, out cur) && !lastDeviceLevel.TryGetValue(ad.id, out cur))
                    ad.epvol.GetMasterVolumeLevelScalar(out cur);
                fades.Start(ad.id, cur, level, now, FadeMs);
                if (fades.IsFading(ad.id))
                {
                    updateTimer.Enabled = true;
                    return;
                }
            }
            else
                fades.Cancel(ad.id);

            ad.epvol.SetMasterVolumeLevelScalar(level, ref OurEventGuid);
            lastDeviceLevel[ad.id] = level;
            NoteCurvePoint(ad, level);
        }

        bool FadeActive { get { return fades.Active; } }

        // Called by updateTimer_Tick (every 33 ms)
        void FadeStep()
        {
            if (!fades.Active)
                return;
            DateTime now = DateTime.Now;
            foreach (var p in fades.Step(now))
            {
                AudioDevice ad;
                if (!audioDevices.TryGetValue(p.Key, out ad) || ad.epvol == null)
                    continue;
                ad.epvol.SetMasterVolumeLevelScalar(p.Value, ref OurEventGuid);
                lastDeviceLevel[ad.id] = p.Value;
                if (!fades.IsFading(ad.id))
                    NoteCurvePoint(ad, p.Value);
            }
        }

        // The default card's dB at each level PinVol sets: the curve for the measured level
        void NoteCurvePoint(AudioDevice ad, float level)
        {
            if (ad != defaultDevice)
                return;
            try
            {
                float db;
                if (ad.epvol.GetMasterVolumeLevel(out db) == 0 && extras.Curve.Add(level, db))
                    MarkExtrasDirty();
            }
            catch
            {
            }
        }

        // ------------------------------------------------------------------ night schedule

        void ApplyScheduleSettings(bool log)
        {
            bool on = extras.GetBool(ExtrasFile.NightSchedule, false);
            TimeSpan from = extras.GetTime(ExtrasFile.NightFrom, new TimeSpan(22, 0, 0));
            TimeSpan to = extras.GetTime(ExtrasFile.NightTo, new TimeSpan(8, 0, 0));
            if (on != nightSchedule.Enabled || from != nightSchedule.From || to != nightSchedule.To)
            {
                nightSchedule.Set(on, from, to);
                if (log)
                    Log.Info("Night mode schedule: " + (on ? NightSchedule.FormatTime(from) + " to " + NightSchedule.FormatTime(to) : "off"));
            }
        }

        // ------------------------------------------------------------------ measured level

        // Called by the volume hotkeys and the slider (and external changes when they go to the table level):
        // you set this table's level, so it is never measured over again.
        void NoteManualLevel()
        {
            if (!TableKey.IsTable(curApp))
                return;
            TableExtra e = extras.Table(curApp);
            if (e.Source != LevelSource.Manual)
            {
                e.Source = LevelSource.Manual;
                MarkExtrasDirty();
            }
            if (measureJob != null && measureJob.Key == curApp && measureJob.Apply)
            {
                measureJob.Apply = false;
                Log.Info("Measuring " + measureJob.Name + ": you set the level, so PinVol won't change it");
            }
            NoteLevelChangeDuringCapture("the table level changed");
        }

        // a change of the volume itself spoils a capture taken after the Windows volume
        void NoteLevelChangeDuringCapture(String why)
        {
            if (measureJob != null && measureJob.Started.HasValue && LoopbackAfterVolume && measureJob.Invalid == null)
                measureJob.Invalid = why;
        }

        void StartMeasureFor(String key, bool hadNoLevel)
        {
            if (measureJob != null)
            {
                if (measureJob.Started.HasValue && measureJob.Key != key)
                    Log.Info("Measuring " + measureJob.Name + " stopped: the table changed");
                StopMeasure();
            }
            if (!MeasureEnabled || measureBroken || !TableKey.IsTable(key))
                return;

            // a table seen for the first time waits for its measurement (also if this one gets interrupted)
            TableExtra e = extras.Table(key);
            if (hadNoLevel && e.Source != LevelSource.Manual && e.Source != LevelSource.New)
            {
                e.Source = LevelSource.New;
                MarkExtrasDirty();
            }
            bool apply = e.Source == LevelSource.New;
            bool calibrate = !apply && !e.Native.HasValue;
            if (!apply && !calibrate)
                return;

            measureJob = new MeasureJob
            {
                Key = key,
                Name = key.Substring(3),
                Apply = apply,
                CaptureAt = DateTime.Now.AddSeconds(MeasureSkipSeconds)
            };
        }

        void StopMeasure()
        {
            measureJob = null;
            StopCapture();
        }

        void StopCapture()
        {
            if (capture != null)
            {
                capture.Dispose();
                capture = null;
            }
        }

        void MeasureTick(DateTime now)
        {
            MeasureJob job = measureJob;
            if (job == null)
                return;

            if (job.Invalid != null)
            {
                Log.Info("Measuring " + job.Name + " stopped: " + job.Invalid);
                StopMeasure();
                return;
            }
            if (curApp != job.Key)
            {
                StopMeasure();
                return;
            }
            if (now < job.CaptureAt)
                return;

            if (!job.Started.HasValue)
            {
                if (defaultDevice == null)
                {
                    StopMeasure();
                    return;
                }
                try
                {
                    // created on a pool (MTA) thread, as the capture thread that uses it
                    String id = defaultDevice.id;
                    capture = Task.Run(() => new LoudnessCapture(id)).GetAwaiter().GetResult();
                }
                catch (Exception exc)
                {
                    measureBroken = true;
                    Log.Error("Can't capture the sound of " + defaultDevice.name + " to measure tables (" + exc.Message + "); measuring is off until PinVol restarts");
                    StopMeasure();
                    return;
                }
                float db = 0;
                try { defaultDevice.epvol.GetMasterVolumeLevel(out db); } catch { }
                job.DeviceDb = db;
                job.Started = now;
                Log.Info("Measuring " + job.Name + " for " + MeasureSeconds + " s on " + defaultDevice.name + " (" + capture.Format + ", "
                    + (job.Apply ? "new table: PinVol Reborn sets its level from this" : "your level stays; PinVol Reborn learns from it") + ")");
                return;
            }

            if (capture != null && capture.Error != null)
            {
                Log.Error("Measuring " + job.Name + " stopped: the sound capture failed (" + capture.Error + ")");
                StopMeasure();
                return;
            }

            if ((now - job.Started.Value).TotalSeconds < MeasureSeconds)
                return;
            if (capture == null)
            {
                StopMeasure();
                return;
            }

            int gated;
            double lufs = capture.Loudness(out gated);
            StopCapture();
            measureJob = null;
            FinishMeasure(job, lufs, gated);
        }

        void FinishMeasure(MeasureJob job, double lufs, int gated)
        {
            if (double.IsInfinity(lufs) || gated < MeasureMinGatedBlocks)
            {
                Log.Info("Measuring " + job.Name + ": too little sound (" + (gated / 10.0).ToString("0.0", CultureInfo.InvariantCulture)
                    + " s above the gates); nothing saved, PinVol Reborn tries again next time");
                return;
            }

            double native = LevelTarget.Native(lufs, job.DeviceDb, LoopbackAfterVolume);
            TableExtra e = extras.Table(job.Key);
            e.Native = Math.Round(native, 1);
            e.MeasuredAt = DateTime.Now;
            MarkExtrasDirty();

            String result = "Measured " + job.Name + ": " + Lufs(lufs) + " captured (card at " + job.DeviceDb.ToString("0.0", CultureInfo.InvariantCulture)
                + " dB), " + Lufs(native) + " before PinVol Reborn's level";

            if (!job.Apply)
            {
                Log.Info(result);
                return;
            }

            int samples;
            double? target = MeasureTarget(job.Key, out samples);
            if (!target.HasValue)
            {
                Log.Info(result + ". " + samples + " of " + MeasureMinTables + " tables with a level you set are measured so far: keeping the default level");
                return;
            }

            float rel = defaultDevice != null ? defaultDevice.relLevel : 1.0f;
            float level = LevelTarget.LevelFor(native, target.Value, globalVolume[(int)VolumeMode.Day], rel, extras.Curve);
            int oldPct = (int)Math.Round(localVolume * 100);
            if (curApp == job.Key)
            {
                float secondary = Math.Abs(local2Volume - localVolume) < 0.005f ? level : local2Volume;
                SetLocalVol(level, secondary, SSFBGVolume, SSFRSVolume, SSFFSVolume);
                UpdateVolumeFaded();
            }
            else if (appVol.ContainsKey(job.Key))
            {
                LocalVol v = appVol[job.Key];
                v.primary = level;
                NoteTableChanged(job.Key);
                SetLocalVolDirty();
            }
            e.Source = LevelSource.Measured;
            RefreshCurAppLabel();
            Log.Info(result + ". Level " + oldPct + "% -> " + Math.Round(level * 100) + "% (target " + Lufs(target.Value) + ", the middle of " + samples + " tables)");
        }

        static String Lufs(double v) { return v.ToString("0.0", CultureInfo.InvariantCulture) + " LUFS"; }

        // The loudness you like: from the measured tables whose level you chose (not PinVol, and not the
        // untouched default level)
        List<LevelTarget.Sample> MeasureSamples(String except)
        {
            int defPct = (int)Math.Round(defaultVolume * 100);
            var list = new List<LevelTarget.Sample>();
            foreach (var p in extras.Tables)
            {
                if (p.Key == except || !p.Value.Native.HasValue || p.Value.Source == LevelSource.Measured || p.Value.Source == LevelSource.New)
                    continue;
                LocalVol v;
                if (!appVol.TryGetValue(p.Key, out v))
                    continue;
                if (p.Value.Source != LevelSource.Manual && (int)Math.Round(v.primary * 100) == defPct)
                    continue;
                list.Add(new LevelTarget.Sample { Key = p.Key, Native = p.Value.Native.Value, Level = v.primary });
            }
            return list;
        }

        double? MeasureTarget(String except, out int samples)
        {
            var list = MeasureSamples(except);
            samples = list.Count;
            float rel = defaultDevice != null ? defaultDevice.relLevel : 1.0f;
            return LevelTarget.Target(list, globalVolume[(int)VolumeMode.Day], rel, extras.Curve, MeasureMinTables);
        }

        // Forget everything measuring learned: each table's loudness, the sound capture check's answer and the
        // sound card's dB curve, so it is all done again. Levels you set are never touched. Levels PinVol set by
        // measuring are kept, or (if you choose) measured and set again.
        void ResetMeasurements()
        {
            int measured = extras.Tables.Count(p => p.Value.Native.HasValue);
            int setByPinVol = extras.Tables.Count(p => p.Value.Source == LevelSource.Measured);
            var r = MessageBox.Show("Reset what measuring has learned?\n\n"
                + "- the loudness of " + measured + " measured table" + (measured == 1 ? "" : "s") + "\n"
                + "- the sound capture check (it runs again during the next table)\n"
                + "- the sound card's volume curve (it is learned again as PinVol Reborn sets levels)\n\n"
                + "Levels you set yourself are not changed.\n\n"
                + "Yes: also measure and set again the " + setByPinVol + " table level" + (setByPinVol == 1 ? "" : "s") + " PinVol Reborn set by measuring (they may change).\n"
                + "No: keep those levels as they are.",
                "PinVol Reborn: reset measurements", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (r == DialogResult.Cancel)
                return;
            bool redoLevels = r == DialogResult.Yes;

            StopMeasure();
            foreach (var p in extras.Tables)
            {
                p.Value.Native = null;
                p.Value.MeasuredAt = null;
                if (p.Value.Source == LevelSource.Measured)
                    p.Value.Source = redoLevels ? LevelSource.New : LevelSource.Unknown;
            }
            extras.Settings.Remove(ExtrasFile.LoopbackAfterVolume);
            extras.ResetCurve();
            MarkExtrasDirty();
            SaveExtras();
            Log.Info("Measurements reset: " + measured + " table loudness values, the sound capture check and the volume curve cleared; "
                + setByPinVol + " level(s) PinVol Reborn had set " + (redoLevels ? "will be measured and set again" : "kept"));
            CaptureCheckForTable(curApp);
            if (TableKey.IsTable(curApp))
                StartMeasureFor(curApp, false);
            UpdateLtekStatus();
        }

        // tray menu: measure the current table again now
        void MeasureAgain()
        {
            if (!TableKey.IsTable(curApp))
            {
                MessageBox.Show("No table is running.", "PinVol Reborn");
                return;
            }
            if (!MeasureEnabled)
            {
                MessageBox.Show("Measuring is off. Turn on \"Set the level of new tables by measuring them\" on the Limits tab.", "PinVol Reborn");
                return;
            }
            StopMeasure();
            TableExtra e = extras.Table(curApp);
            measureJob = new MeasureJob
            {
                Key = curApp,
                Name = curApp.Substring(3),
                Apply = e.Source == LevelSource.New || e.Source == LevelSource.Measured,
                CaptureAt = DateTime.Now.AddSeconds(1)
            };
            Log.Info("Measure again: " + curApp + (measureJob.Apply ? "" : " (your level stays)"));
        }

        // Tray menu: is the loopback capture taken before or after the Windows volume? Plays on at the current
        // level for 3 s, then 6 dB lower for 3 s, and compares.
        bool captureCheckRunning = false;
        // the capture check runs by itself during a table (tables run full screen): 20 s after a table starts,
        // once while "before or after the volume" isn't known yet, or when you asked for it in the tray menu
        bool captureCheckAsked = false;
        DateTime? captureCheckAt;
        bool CaptureKnown { get { return extras.Settings.ContainsKey(ExtrasFile.LoopbackAfterVolume); } }

        void CaptureCheckForTable(String key)
        {
            captureCheckAt = null;
            if (!TableKey.IsTable(key) || captureCheckRunning)
                return;
            if (captureCheckAsked || (MeasureEnabled && !CaptureKnown))
                captureCheckAt = DateTime.Now.AddSeconds(20);
        }

        void CaptureCheckTick(DateTime now)
        {
            if (captureCheckAt.HasValue && now >= captureCheckAt.Value)
            {
                captureCheckAt = null;
                if (TableKey.IsTable(curApp))
                {
                    captureCheckAsked = false;
                    CaptureCheck(false);
                }
            }
        }

        void CaptureCheckMenu()
        {
            if (TableKey.IsTable(curApp))
            {
                captureCheckAsked = false;
                CaptureCheck(false);
                return;
            }
            captureCheckAsked = true;
            Log.Info("Sound capture check: runs 20 s after the next table starts (the sound dips 6 dB for 3 s); the result goes to this log");
            try { notifyIcon1.ShowBalloonTip(5000, "PinVol Reborn", "The sound capture check runs 20 s after the next table starts. The result goes to PinVol Reborn's log.", ToolTipIcon.Info); } catch { }
        }

        async void CaptureCheck(bool ask)
        {
            if (captureCheckRunning || defaultDevice == null)
                return;
            if (ask && MessageBox.Show("PinVol Reborn will listen to what " + defaultDevice.name + " plays for 6 seconds, the last 3 of them 6 dB quieter, "
                + "to find out how Windows hands it the sound.\n\nStart something that plays steadily first (a table, or a front end video). Go on?",
                "PinVol Reborn: check sound capture", MessageBoxButtons.OKCancel) != DialogResult.OK)
                return;

            captureCheckRunning = true;
            bool resumeMeasure = measureJob != null;
            String resumeKey = curApp;
            StopMeasure();
            Log.Info("Sound capture check on " + defaultDevice.name + " (the Windows default device; " + audioDevices.Values.Count(d => d.isActive) + " device(s) PinVol controls): 3 s as it is, then 3 s 6 dB lower");
            LoudnessCapture cap = null;
            float scalar = 0, db = 0;
            String report;
            try
            {
                defaultDevice.epvol.GetMasterVolumeLevelScalar(out scalar);
                defaultDevice.epvol.GetMasterVolumeLevel(out db);
                String id = defaultDevice.id;
                cap = await Task.Run(() => new LoudnessCapture(id));
                await Task.Delay(3000);
                int g1, g2;
                double l1 = cap.Loudness(out g1);
                fades.Cancel(defaultDevice.id);
                defaultDevice.epvol.SetMasterVolumeLevel(db - 6.0f, ref OurEventGuid);
                await Task.Delay(300);
                cap.Restart();
                await Task.Delay(2700);
                double l2 = cap.Loudness(out g2);
                defaultDevice.epvol.SetMasterVolumeLevelScalar(scalar, ref OurEventGuid);

                float minDb, maxDb, stepDb;
                defaultDevice.epvol.GetVolumeRange(out minDb, out maxDb, out stepDb);
                String range = "The card's volume range is " + minDb.ToString("0.0", CultureInfo.InvariantCulture) + " to "
                    + maxDb.ToString("0.0", CultureInfo.InvariantCulture) + " dB; it is at " + db.ToString("0.0", CultureInfo.InvariantCulture)
                    + " dB now (Windows volume " + Math.Round(scalar * 100) + "). PinVol Reborn has " + extras.Curve.Count + " points of its curve.";

                if (double.IsInfinity(l1) || double.IsInfinity(l2) || g1 < 15 || g2 < 15)
                {
                    report = "There was too little sound to tell (" + Lufs(l1) + ", then " + Lufs(l2) + "). PinVol Reborn tries again at the next table.\n\n" + range;
                    captureCheckAsked = true;
                }
                else
                {
                    double diff = l1 - l2;
                    String d = diff.ToString("0.0", CultureInfo.InvariantCulture);
                    if (diff > 3.0)
                    {
                        extras.Set(ExtrasFile.LoopbackAfterVolume, true);
                        report = "The capture got " + d + " dB quieter with the volume: Windows hands PinVol Reborn the sound after the volume. Saved.";
                    }
                    else if (diff < 1.5)
                    {
                        extras.Set(ExtrasFile.LoopbackAfterVolume, false);
                        report = "The capture stayed the same (" + d + " dB) with the volume: Windows hands PinVol Reborn the sound before the volume. Saved.";
                    }
                    else
                    {
                        report = "The capture changed " + d + " dB, which doesn't tell either way (the sound itself may have changed). Nothing saved; PinVol Reborn tries again at the next table.";
                        captureCheckAsked = true;
                    }
                    MarkExtrasDirty();
                    report += "\n\n(" + Lufs(l1) + ", then " + Lufs(l2) + ".) " + range;
                }
            }
            catch (Exception exc)
            {
                report = "The check failed: " + exc.Message;
                try { if (scalar > 0) defaultDevice.epvol.SetMasterVolumeLevelScalar(scalar, ref OurEventGuid); } catch { }
            }
            finally
            {
                if (cap != null) cap.Dispose();
                captureCheckRunning = false;
            }
            Log.Info("Sound capture check: " + report.Replace("\n\n", " "));
            if (ask)
                MessageBox.Show(report, "PinVol Reborn: check sound capture");
            // the measurement it interrupted starts over
            if (resumeMeasure && resumeKey == curApp)
                StartMeasureFor(curApp, false);
        }

        // ------------------------------------------------------------------ updates

        Updates.Release pendingUpdate;
        bool updateBusy = false;
        Timer autoUpdateTimer;

        // once, 30 s after PinVol starts (PinVolExtras.ini: UpdateCheck = False turns it off)
        void StartAutoUpdateCheck()
        {
            if (!extras.GetBool("UpdateCheck", true))
                return;
            autoUpdateTimer = new Timer { Interval = 30000 };
            autoUpdateTimer.Tick += (s, e) =>
            {
                autoUpdateTimer.Stop();
                autoUpdateTimer.Dispose();
                autoUpdateTimer = null;
                CheckForUpdate(false);
            };
            autoUpdateTimer.Start();
        }

        static WebClient NewWebClient()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var wc = new WebClient();
            wc.Headers[HttpRequestHeader.UserAgent] = "PinVol-Ltek/" + LtekVersion;
            return wc;
        }

        async void CheckForUpdate(bool byHand)
        {
            if (updateBusy)
                return;
            updateBusy = true;
            if (btnUpdate != null) { btnUpdate.Enabled = false; btnUpdate.Text = "Checking..."; }
            String error = null;
            Updates.Release r = null;
            try
            {
                String json = await Task.Run(() => { using (var wc = NewWebClient()) return wc.DownloadString(Updates.ListUrl); });
                r = Updates.NewerThan(json, LtekVersion);
            }
            catch (Exception exc)
            {
                error = exc.Message;
            }
            updateBusy = false;
            pendingUpdate = r;
            if (btnUpdate != null)
            {
                btnUpdate.Enabled = true;
                btnUpdate.Text = r != null ? "Update to " + r.Version : "Check for update";
            }

            if (error != null)
            {
                Log.Info("Update check: couldn't reach GitHub (" + error + ")");
                if (byHand)
                    MessageBox.Show("PinVol Reborn couldn't look for a newer version on GitHub:\n\n" + error, "PinVol Reborn");
            }
            else if (r != null)
            {
                Log.Info("Update check: version " + r.Version + " is available (installed: " + LtekVersion + ")");
                if (byHand)
                    UpdateButtonClicked();
            }
            else
            {
                Log.Info("Update check: the newest version is installed (" + LtekVersion + ")");
                if (byHand)
                    MessageBox.Show("The newest version is installed (" + LtekVersion + ").", "PinVol Reborn");
            }
        }

        void UpdateButtonClicked()
        {
            if (pendingUpdate == null)
                CheckForUpdate(true);
            else
                InstallUpdate(pendingUpdate);
        }

        async void InstallUpdate(Updates.Release r)
        {
            if (updateBusy)
                return;
            if (MessageBox.Show("Update PinVol Reborn from " + LtekVersion + " to " + r.Version + "?\n\n"
                + "PinVol Reborn closes, update-pinvol.ps1 installs the new version (the old PinVol.exe is kept in _previous), "
                + "updates the PinVolLink plugin if VPX isn't running, and starts PinVol Reborn again. Your levels and settings stay.",
                "PinVol Reborn update", MessageBoxButtons.OKCancel) != DialogResult.OK)
                return;

            updateBusy = true;
            if (btnUpdate != null) { btnUpdate.Enabled = false; btnUpdate.Text = "Downloading..."; }
            try
            {
                String baseDir = AppDomain.CurrentDomain.BaseDirectory;
                String updDir = Path.Combine(baseDir, "_update");
                String zip = Path.Combine(updDir, r.Name);
                String src = Path.Combine(updDir, r.Version);
                Directory.CreateDirectory(updDir);

                byte[] data = await Task.Run(() => { using (var wc = NewWebClient()) return wc.DownloadData(r.Url); });
                String sha = Updates.GitBlobSha(data);
                if (!String.Equals(sha, r.GitSha, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("the download doesn't match GitHub's hash (" + sha + ", expected " + r.GitSha + ")");
                File.WriteAllBytes(zip, data);
                if (Directory.Exists(src))
                    Directory.Delete(src, true);
                ZipFile.ExtractToDirectory(zip, src);

                String script = Path.Combine(src, "update-pinvol.ps1");
                if (!File.Exists(script))
                    throw new FileNotFoundException("update-pinvol.ps1 is not in the download");

                Log.Info("Update: downloaded and checked " + r.Name + "; PinVol closes and update-pinvol.ps1 installs it (log: pinvol-update.log)");
                var psi = new ProcessStartInfo("powershell.exe",
                    "-NoProfile -ExecutionPolicy Bypass -WindowStyle Minimized -File \"" + script + "\""
                    + " -Source \"" + src.TrimEnd('\\') + "\" -Target \"" + baseDir.TrimEnd('\\') + "\""
                    + " -WaitPid " + Process.GetCurrentProcess().Id + " -Restart" + (InTray ? " -Tray" : ""))
                {
                    UseShellExecute = false,
                    WorkingDirectory = src
                };
                Process.Start(psi);
                Close();
            }
            catch (Exception exc)
            {
                updateBusy = false;
                if (btnUpdate != null) { btnUpdate.Enabled = true; btnUpdate.Text = "Update to " + r.Version; }
                Log.Error("Update failed: " + exc.Message);
                MessageBox.Show("The update failed:\n\n" + exc.Message, "PinVol Reborn update");
            }
        }

        // ------------------------------------------------------------------ VPin Studio

        const String StudioApi = "http://localhost:8089/api/v1/";
        const String StudioFolderKey = "pinVolInstallationFolder";
        bool? studioUsesUs;     // null: VPin Studio isn't answering

        [System.Runtime.Serialization.DataContract]
        sealed class StudioPref
        {
            [System.Runtime.Serialization.DataMember(Name = "value")] public String Value = null;
        }

        static String OurFolder { get { return AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'); } }

        // Ask VPin Studio's server which PinVol folder it uses, and label the button
        async void RefreshStudioButton()
        {
            if (btnStudio == null)
                return;
            String folder = null;
            bool answered = false;
            try
            {
                String json = await Task.Run(() => { using (var wc = NewWebClient()) return wc.DownloadString(StudioApi + "preferences/" + StudioFolderKey); });
                var ser = new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(StudioPref));
                using (var ms = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json)))
                    folder = ((StudioPref)ser.ReadObject(ms)).Value;
                answered = true;
            }
            catch
            {
            }
            if (!answered)
            {
                studioUsesUs = null;
                btnStudio.Text = "VPin Studio: not running";
                btnStudio.Enabled = true;     // a click looks again
                return;
            }
            studioUsesUs = !String.IsNullOrEmpty(folder) && String.Equals(Path.GetFullPath(folder).TrimEnd('\\'), OurFolder, StringComparison.OrdinalIgnoreCase);
            btnStudio.Text = studioUsesUs.Value ? "Studio: back to its own" : "Use with VPin Studio";
            btnStudio.Enabled = true;
            Log.Info("VPin Studio uses " + (String.IsNullOrEmpty(folder) ? "its own PinVol (resources folder)" : "the PinVol in " + folder)
                + (studioUsesUs.Value ? " (this one)" : ""));
        }

        // Runs use-with-vpin-studio.ps1 (next to PinVol.exe): PinVol closes first (it saves), the script moves
        // VPin Studio's levels and settings here, points Studio at this folder, and starts PinVol again.
        void StudioButtonClicked()
        {
            if (studioUsesUs == null)
            {
                RefreshStudioButton();
                if (studioUsesUs == null)
                    MessageBox.Show("VPin Studio isn't answering (its server, VPin-Studio-Server.exe, on localhost:8089). Start VPin Studio, then press the button again.", "PinVol Reborn");
                return;
            }
            String script = Path.Combine(OurFolder, "use-with-vpin-studio.ps1");
            if (!File.Exists(script))
            {
                MessageBox.Show("use-with-vpin-studio.ps1 isn't in " + OurFolder + ". Update PinVol Reborn (Check for update) or run run-me.bat, choice 3.", "PinVol Reborn");
                return;
            }
            String q = studioUsesUs.Value
                ? "Switch VPin Studio back to its own PinVol (in its resources folder)?\n\nPinVol Reborn closes. Levels changed here are not copied back to VPin Studio's PinVol."
                : "Make VPin Studio use this PinVol Reborn?\n\nPinVol Reborn closes; then VPin Studio's PinVol is stopped, its table levels and settings are copied into "
                  + OurFolder + " (the .ini files here are backed up first; VPin Studio's stay as they are), VPin Studio's PinVol folder is set to this one, "
                  + "and PinVol Reborn starts again. A window shows each step.";
            if (MessageBox.Show(q, "PinVol Reborn and VPin Studio", MessageBoxButtons.OKCancel) != DialogResult.OK)
                return;

            Log.Info("VPin Studio: " + (studioUsesUs.Value ? "switching it back to its own PinVol" : "moving its PinVol settings here") + " with use-with-vpin-studio.ps1 (log: pinvol-update.log)");
            var psi = new ProcessStartInfo("powershell.exe",
                "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\" -Target \"" + OurFolder + "\" -Yes -WaitPid "
                + Process.GetCurrentProcess().Id + (studioUsesUs.Value ? " -Undo" : "") + (InTray ? " -Tray" : ""))
            {
                UseShellExecute = false,
                WorkingDirectory = OurFolder
            };
            Process.Start(psi);
            Close();
        }

        // ------------------------------------------------------------------ the PinVolLink plugin

        PluginStatus ReadPluginStatus()
        {
            var candidates = new List<String>();
            try
            {
                String saved = Path.Combine(OurFolder, "vpx-folder.txt");
                if (File.Exists(saved))
                    candidates.Add(File.ReadAllLines(saved).FirstOrDefault());
            }
            catch { }
            candidates.Add(@"C:\vPinball\VPinballX");
            return PluginStatus.Read(candidates, Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
        }

        // the App Config tab's plugin line and button, every 10 s
        void RefreshPluginStatus()
        {
            if (lblPlugin == null)
                return;
            PluginStatus st;
            try { st = ReadPluginStatus(); }
            catch (Exception exc) { lblPlugin.Text = "PinVolLink plugin: can't check (" + exc.Message + ")"; return; }
            bool olderThanUs = st.Installed && st.Version != null && Updates.Compare(st.Version, LtekVersion) < 0;

            // once per start: log what was found, repair it if that's on
            if (!pluginRepairDone)
            {
                pluginRepairDone = true;
                String what = st.VpxFolder == null ? "VPX 10.9 not found (vpx-folder.txt or C:\\vPinball\\VPinballX)"
                    : !st.Installed ? "not installed in " + st.VpxFolder
                    : !st.On ? (st.Version ?? "") + " installed, not switched on in " + st.IniOff.Count + " VPinballX.ini" + (st.IniOn.Count + st.IniOff.Count == 0 ? " (none yet)" : "")
                    : (st.Version ?? "") + " installed and on" + (olderThanUs ? ", older than this PinVol Reborn" : "");
                Log.Info("PinVolLink plugin: " + what);
                bool broken = st.VpxFolder != null && (!st.Installed || (!st.On && st.IniOff.Count > 0) || olderThanUs);
                if (broken && st.SwitchedOffOnPurpose)
                    Log.Info("PinVolLink repair: it is switched off on purpose (Enable = 0 in " + String.Join(", ", st.IniDisabled.Select(Path.GetFileName).Distinct()) + "), left alone. The button below switches it on.");
                else if (broken && PluginAutoRepair)
                    RunPluginScript(st.VpxFolder, true);
            }

            String seen = lastPluginMessage.HasValue ? " Last message from it: " + lastPluginMessage.Value.ToString("HH:mm") + "." : "";
            bool older = olderThanUs;
            if (pluginRepairRunning)
            {
                lblPlugin.Text = "PinVolLink plugin: repairing...";
                return;
            }
            if (st.VpxFolder == null)
            {
                lblPlugin.Text = "PinVolLink plugin: VPX 10.9 not found yet. The button looks for it.";
                btnPlugin.Text = "Install PinVolLink";
            }
            else if (!st.Installed)
            {
                lblPlugin.Text = "PinVolLink plugin: NOT INSTALLED in " + st.VpxFolder + "\\plugins.";
                btnPlugin.Text = "Install PinVolLink";
            }
            else if (!st.On)
            {
                if (st.SwitchedOffOnPurpose)
                {
                    lblPlugin.Text = "PinVolLink plugin " + (st.Version ?? "") + ": installed, switched OFF on purpose in " + st.IniDisabled.Count + " VPinballX.ini. PinVol Reborn leaves it off.";
                    btnPlugin.Text = "Switch PinVolLink on";
                }
                else
                {
                    lblPlugin.Text = "PinVolLink plugin " + (st.Version ?? "") + ": installed but NOT SWITCHED ON in "
                        + (st.IniOff.Count == 0 ? "VPinballX.ini (start VPX 10.9 once first)" : String.Join(", ", st.IniOff.Select(Path.GetFileName).Distinct()) + " (" + st.IniOff.Count + " file" + (st.IniOff.Count == 1 ? "" : "s") + ")") + "." + seen;
                    btnPlugin.Text = "Switch PinVolLink on";
                }
            }
            else
            {
                lblPlugin.Text = "PinVolLink plugin " + (st.Version ?? "") + ": installed and on (" + st.IniOn.Count + " VPinballX.ini)." + (older ? " A newer one comes with this PinVol Reborn." : "") + seen;
                btnPlugin.Text = older ? "Update PinVolLink" : "Reinstall PinVolLink";
            }
        }

        // Runs install-plugin.ps1 (next to PinVol.exe) in a window; PinVol keeps running
        void PluginButtonClicked()
        {
            String script = Path.Combine(OurFolder, "install-plugin.ps1");
            if (!File.Exists(script))
            {
                MessageBox.Show("install-plugin.ps1 isn't in " + OurFolder + ". Update PinVol Reborn first (Check for update).", "PinVol Reborn");
                return;
            }
            if (Process.GetProcesses().Any(p => { try { return p.ProcessName.StartsWith("VPinballX", StringComparison.OrdinalIgnoreCase); } catch { return false; } }))
            {
                MessageBox.Show("VPX is running. Close VPX first: it writes its settings when it exits and would undo the change.", "PinVol Reborn");
                return;
            }
            RunPluginScript(null, false);
        }

        // install-plugin.ps1: in a window when you pressed the button, hidden for the repair at start
        void RunPluginScript(String vpxFolder, bool hidden)
        {
            String script = Path.Combine(OurFolder, "install-plugin.ps1");
            if (!File.Exists(script))
            {
                if (hidden) Log.Info("PinVolLink repair: install-plugin.ps1 isn't here (update PinVol)");
                return;
            }
            if (hidden && Process.GetProcesses().Any(p => { try { return p.ProcessName.StartsWith("VPinballX", StringComparison.OrdinalIgnoreCase); } catch { return false; } }))
            {
                Log.Info("PinVolLink repair: VPX is running, skipped (PinVol tries again on its next start)");
                return;
            }
            Log.Info("PinVolLink: " + (hidden ? "repairing" : "running install-plugin.ps1") + " (log: pinvol-update.log)");
            var psi = new ProcessStartInfo("powershell.exe",
                "-NoProfile -ExecutionPolicy Bypass" + (hidden ? " -WindowStyle Hidden" : "") + " -File \"" + script + "\" -Target \"" + OurFolder + "\""
                + (vpxFolder != null ? " -VpxFolder \"" + vpxFolder.TrimEnd('\\') + "\"" : "") + (hidden ? "" : " -Pause"))
            {
                UseShellExecute = false,
                CreateNoWindow = hidden,
                WorkingDirectory = OurFolder
            };
            try
            {
                var p = Process.Start(psi);
                pluginRepairRunning = hidden;
                p.EnableRaisingEvents = true;
                p.Exited += (s, e) =>
                {
                    int code = -1;
                    try { code = p.ExitCode; } catch { }
                    try
                    {
                        BeginInvoke((MethodInvoker)delegate
                        {
                            if (pluginRepairRunning)
                                Log.Info("PinVolLink repair " + (code == 0 ? "done" : "failed (see pinvol-update.log)"));
                            pluginRepairRunning = false;
                            pluginCheckTime = DateTime.MinValue;
                            RefreshPluginStatus();
                        });
                    }
                    catch { }
                };
            }
            catch (Exception exc)
            {
                pluginRepairRunning = false;
                Log.Error("Couldn't start install-plugin.ps1: " + exc.Message);
                if (!hidden) MessageBox.Show("Couldn't start install-plugin.ps1: " + exc.Message, "PinVol Reborn");
            }
        }

        // ------------------------------------------------------------------ the "Automatic" tab

        TabPage tabLtek;
        NumericUpDown numFadeMs;
        CheckBox ckNightSchedule;
        TimeField dtNightFrom, dtNightTo;
        CheckBox ckMeasureNew;
        CheckBox ckDebugOverlay;
        Button btnUpdate;
        Button btnStudio;
        Button btnPlugin;
        Label lblPlugin;
        CheckBox ckPluginRepair;
        bool pluginRepairDone = false;     // once per start
        bool pluginRepairRunning = false;
        DateTime? lastPluginMessage;
        DateTime pluginCheckTime = DateTime.Now.AddSeconds(5);
        Label lblLtekStatus;
        bool ltekUiLoading = false;

        void BuildLtekTab()
        {
            // the general settings that were in a long list under the tabs: two tabs of their own
            MoveSettingsIntoTabs();
            BuildOverlayStyleUi();
            BuildSoundTab();

            // "Limits": what PinVol (Ltek) does with the volume, and the SSF slider limit and night volume (moved here)
            tabLtek = new TabPage("Limits") { BackColor = SystemColors.Control, Padding = new Padding(3) };
            int y = 10;
            var lblFade = new Label { Text = "Fade when the table changes:", AutoSize = true, Location = new Point(10, y + 3) };
            numFadeMs = new NumericUpDown { Minimum = 0, Maximum = 3000, Increment = 50, Width = 64, Location = new Point(190, y) };
            var lblFadeUnit = new Label { Text = "ms (0 = off; keys and sliders never fade)", AutoSize = true, Location = new Point(260, y + 3) };

            y += 30;
            ckNightSchedule = new CheckBox { Text = "Night mode from", AutoSize = true, Location = new Point(12, y + 2) };
            dtNightFrom = new TimeField { Width = 64, Location = new Point(130, y) };
            var lblTo = new Label { Text = "to", AutoSize = true, Location = new Point(200, y + 3) };
            dtNightTo = new TimeField { Width = 64, Location = new Point(222, y) };
            var lblNightNote = new Label { Text = "(a key press wins until the next change)", AutoSize = true, Location = new Point(294, y + 3) };

            y += 30;
            ckMeasureNew = new CheckBox { Text = "Set the level of new tables by measuring them (needs " + MeasureMinTables + " tables with a level you set, measured first)", AutoSize = true, Location = new Point(12, y) };

            y += 26;
            lblLtekStatus = new Label { Text = "", AutoSize = false, Width = 435, Height = 40, Location = new Point(10, y) };
            var btnReset = new Button { Text = "Reset measurements...", Width = 150, Height = 26, Location = new Point(455, y) };
            btnReset.Click += (s, e) => ResetMeasurements();

            tabLtek.Controls.AddRange(new Control[] { lblFade, numFadeMs, lblFadeUnit, ckNightSchedule, dtNightFrom, lblTo, dtNightTo, lblNightNote, ckMeasureNew, lblLtekStatus, btnReset });
            tabControl1.TabPages.Add(tabLtek);
            advancedRowGroups = new[]
            {
                new Control[] { lblFade, numFadeMs, lblFadeUnit },
                new Control[] { ckNightSchedule, dtNightFrom, lblTo, dtNightTo, lblNightNote },
                new Control[] { ckMeasureNew, lblLtekStatus, btnReset },
                new Control[] { label31, numSSFdBLimit, label32, label33 },
                new Control[] { panel1 },
            };

            // "App Config": PinVol (Ltek) itself: updates, VPin Studio, the debug overlay
            var tabApp = new TabPage("App Config") { BackColor = SystemColors.Control, Padding = new Padding(3) };
            // five rows, each on its own card (room for two lines of text)
            y = 8;
            var lblVer = new Label { Text = "PinVol Reborn " + LtekVersion, AutoSize = true, Location = new Point(10, y + 5) };
            var lblSize = new Label { Text = "Text size:", AutoSize = true, Location = new Point(10, y + 47) };
            var numSize = new NumericUpDown { Minimum = 100, Maximum = 200, Increment = 5, Width = 52, Location = new Point(78, y + 44) };
            numSize.Value = extras.GetInt("TextSize", 100, 100, 200);
            var lblPct = new Label { Text = "%", AutoSize = true, Location = new Point(133, y + 47) };
            var btnSize = new Button { Text = "Apply", Width = 60, Height = 24, Location = new Point(151, y + 43), Enabled = false };
            numSize.ValueChanged += (s, e) => btnSize.Enabled = (int)numSize.Value != extras.GetInt("TextSize", 100, 100, 200);
            btnSize.Click += (s, e) =>
            {
                int pct = (int)numSize.Value;
                extras.Set("TextSize", pct);
                SaveExtras();
                Log.Info("Text size: " + pct + " %");
                RestartPinVol();
            };
            btnUpdate = new Button { Text = "Check for update", Width = 170, Height = 26, Location = new Point(430, y) };
            btnUpdate.Click += (s, e) => UpdateButtonClicked();

            y += 126;      // the Text size row and the Audio Device Setup row (UIWin.Theme.cs) come first
            var lblStudio = new Label { Text = "VPin Studio: move its PinVol levels and settings here and make it use this PinVol Reborn, or back", AutoSize = false, Width = 410, Height = 32, Location = new Point(10, y) };
            btnStudio = new Button { Text = "VPin Studio...", Width = 170, Height = 26, Location = new Point(430, y), Enabled = false };
            btnStudio.Click += (s, e) => StudioButtonClicked();

            y += 42;
            lblPlugin = new Label { Text = "PinVolLink plugin: checking...", AutoSize = false, Width = 410, Height = 32, Location = new Point(10, y) };
            btnPlugin = new Button { Text = "Install PinVolLink", Width = 170, Height = 26, Location = new Point(430, y) };
            btnPlugin.Click += (s, e) => PluginButtonClicked();

            y += 42;
            ckPluginRepair = new CheckBox { Text = "Repair PinVolLink when PinVol Reborn starts (install it, switch it on, update it)", AutoSize = true, Location = new Point(12, y) };

            y += 26;
            ckDebugOverlay = new CheckBox { Text = "Debug overlay: show each detected table (red = VPX plugin, orange = message, grey = window title)", AutoSize = true, Location = new Point(12, y) };

            tabApp.Controls.AddRange(new Control[] { lblVer, lblSize, numSize, lblPct, btnSize, btnUpdate, lblStudio, btnStudio, lblPlugin, btnPlugin, ckPluginRepair, ckDebugOverlay });
            tabControl1.TabPages.Add(tabApp);
            tabAppPage = tabApp;
            appRowGroups = new[]
            {
                new Control[] { lblVer, btnUpdate },
                new Control[] { lblSize, numSize, lblPct, btnSize },
                new Control[] { lblStudio, btnStudio },
                new Control[] { lblPlugin, btnPlugin },
                new Control[] { ckPluginRepair, ckDebugOverlay },
            };
            ScaleNew(tabLtek);
            ScaleNew(tabApp);
            MoveIntoLimits();
            FitTabArea();

            LtekSettingsToUI();

            numFadeMs.ValueChanged += (s, e) =>
            {
                if (ltekUiLoading) return;
                extras.Set(ExtrasFile.FadeMs, (int)numFadeMs.Value);
                MarkExtrasDirty();
            };
            EventHandler night = (s, e) =>
            {
                if (ltekUiLoading) return;
                extras.Set(ExtrasFile.NightSchedule, ckNightSchedule.Checked);
                extras.Set(ExtrasFile.NightFrom, dtNightFrom.Time);
                extras.Set(ExtrasFile.NightTo, dtNightTo.Time);
                MarkExtrasDirty();
                ApplyScheduleSettings(true);
            };
            ckNightSchedule.CheckedChanged += night;
            dtNightFrom.ValueChanged += night;
            dtNightTo.ValueChanged += night;
            ckMeasureNew.CheckedChanged += (s, e) =>
            {
                if (ltekUiLoading) return;
                extras.Set(ExtrasFile.MeasureNewTables, ckMeasureNew.Checked);
                MarkExtrasDirty();
                Log.Info("Measure new tables: " + (ckMeasureNew.Checked ? "on" : "off"));
                if (!ckMeasureNew.Checked)
                    StopMeasure();
                UpdateLtekStatus();
            };
            ckPluginRepair.CheckedChanged += (s, e) =>
            {
                if (ltekUiLoading) return;
                extras.Set("PluginAutoRepair", ckPluginRepair.Checked);
                MarkExtrasDirty();
                Log.Info("Repair PinVolLink when PinVol starts: " + (ckPluginRepair.Checked ? "on" : "off"));
            };
            ckDebugOverlay.CheckedChanged += (s, e) =>
            {
                if (ltekUiLoading) return;
                extras.Set(ExtrasFile.DebugOverlay, ckDebugOverlay.Checked);
                MarkExtrasDirty();
                Log.Info("Debug overlay: " + (ckDebugOverlay.Checked ? "on" : "off"));
                if (ckDebugOverlay.Checked)
                    ShowDebug("PinVol Reborn: debug overlay on", "now: " + (curApp ?? "none") + "\nred = VPX plugin, orange = table message, grey = window title", DebugOverlay.PluginColor);
                else if (debugOverlay != null)
                    debugOverlay.Hide();
            };
        }

        void LtekSettingsToUI()
        {
            if (tabLtek == null)
                return;
            ltekUiLoading = true;
            try
            {
                numFadeMs.Value = FadeMs;
                ckNightSchedule.Checked = nightSchedule.Enabled;
                dtNightFrom.Time = nightSchedule.From;
                dtNightTo.Time = nightSchedule.To;
                ckMeasureNew.Checked = MeasureEnabled;
                ckDebugOverlay.Checked = DebugOverlayOn;
                ckPluginRepair.Checked = PluginAutoRepair;
            }
            finally
            {
                ltekUiLoading = false;
            }
            UpdateLtekStatus();
        }

        void UpdateLtekStatus()
        {
            if (lblLtekStatus == null)
                return;
            String s;
            if (!MeasureEnabled)
                s = "Measuring is off.";
            else if (measureBroken)
                s = "Measuring is off until PinVol Reborn restarts: the sound can't be captured (see the log).";
            else
            {
                int samples;
                double? target = MeasureTarget(null, out samples);
                int all = extras.Tables.Count(p => p.Value.Native.HasValue);
                s = "Measured: " + all + " table" + (all == 1 ? "" : "s") + ", " + samples + " with a level you set"
                    + (target.HasValue ? "; new tables are set to " + Lufs(target.Value) : "; new tables keep the default level until " + MeasureMinTables + " are measured")
                    + ". Capture " + (LoopbackAfterVolume ? "after" : "before") + " the volume.";
                if (measureJob != null)
                {
                    if (measureJob.Started.HasValue)
                        s += "\nMeasuring " + measureJob.Name + ": " + Math.Max(0, MeasureSeconds - (int)(DateTime.Now - measureJob.Started.Value).TotalSeconds) + " s left.";
                    else
                        s += "\nMeasuring " + measureJob.Name + " soon (after the table has loaded).";
                }
            }
            lblLtekStatus.Text = s;
        }

        // ------------------------------------------------------------------ tray menu

        void BuildLtekTrayMenu()
        {
            var measure = new ToolStripMenuItem("Measure this table again");
            measure.Click += (s, e) => MeasureAgain();
            var check = new ToolStripMenuItem("Check sound capture (during the next table)");
            check.Click += (s, e) => CaptureCheckMenu();
            var reset = new ToolStripMenuItem("Reset measurements...");
            reset.Click += (s, e) => ResetMeasurements();
            var reload = new ToolStripMenuItem("Reload the .ini files");
            reload.Click += (s, e) => LtekReload();
            var update = new ToolStripMenuItem("Check for update");
            update.Click += (s, e) => UpdateButtonClicked();
            int at = Math.Max(0, notifyIconMenu.Items.IndexOf(notifyIconMenuItem_Quit));
            notifyIconMenu.Items.Insert(at, new ToolStripSeparator());
            notifyIconMenu.Items.Insert(at, update);
            notifyIconMenu.Items.Insert(at, reload);
            notifyIconMenu.Items.Insert(at, reset);
            notifyIconMenu.Items.Insert(at, check);
            notifyIconMenu.Items.Insert(at, measure);

            // the menus follow the Text size setting like the window
            if (textScale > 1.0f)
            {
                var big = new Font(SystemFonts.MenuFont.FontFamily, SystemFonts.MenuFont.Size * textScale, SystemFonts.MenuFont.Style);
                notifyIconMenu.Font = big;
                KeyMenu.Font = big;
            }
        }
    }
}
