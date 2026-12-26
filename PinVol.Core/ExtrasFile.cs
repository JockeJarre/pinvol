using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace PinVol.Core
{
    // How a table's level came about, kept in PinVolExtras.ini
    public enum LevelSource
    {
        Unknown,    // a level from before PinVol (Ltek), or never touched
        New,        // a new table at the default level, waiting for its measurement
        Measured,   // PinVol set it from a measurement
        Manual      // you set it (key, slider, VPin Studio); never measured over again
    }

    public sealed class TableExtra
    {
        public LevelSource Source = LevelSource.Unknown;
        public double? Native;          // measured loudness before PinVol's level, LUFS
        public DateTime? MeasuredAt;    // local time

        public TableExtra Copy()
        {
            return new TableExtra { Source = Source, Native = Native, MeasuredAt = MeasuredAt };
        }
    }

    // PinVolExtras.ini: PinVol (Ltek)'s settings and per-table data. mjr's PinVol drops columns it doesn't
    // know from PinVolTables.ini and reports unknown lines in PinVolSettings.ini as errors, so everything new
    // lives here. Neither mjr's PinVol nor VPin Studio reads it.
    //
    //   [Settings]       Name = Value
    //   [Tables]         <key><TAB><source><TAB><native LUFS><TAB><measured yyyy-MM-dd HH:mm>
    //   [Curve]          <scalar><TAB><dB>   (default sound card, see VolumeCurve)
    public sealed class ExtrasFile
    {
        public readonly Dictionary<string, string> Settings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, TableExtra> Tables = new Dictionary<string, TableExtra>(StringComparer.Ordinal);
        public VolumeCurve Curve { get; private set; } = new VolumeCurve();

        public void ResetCurve() { Curve = new VolumeCurve(); }

        // setting names
        public const string FadeMs = "FadeMs";
        public const string NightSchedule = "NightSchedule";
        public const string NightFrom = "NightFrom";
        public const string NightTo = "NightTo";
        public const string MeasureNewTables = "MeasureNewTables";
        public const string LoopbackAfterVolume = "LoopbackAfterVolume";
        public const string MinTables = "MeasureMinTables";
        public const string DebugOverlay = "DebugOverlay";

        public static ExtrasFile Parse(IEnumerable<string> lines, Action<int, string> onError)
        {
            var x = new ExtrasFile();
            string section = "";
            int n = 0;
            foreach (string raw in lines)
            {
                ++n;
                string line = raw.TrimEnd('\r', '\n');
                string t = line.Trim();
                if (t.Length == 0 || t.StartsWith("#", StringComparison.Ordinal) || t.StartsWith(";", StringComparison.Ordinal))
                    continue;
                if (t.StartsWith("[", StringComparison.Ordinal) && t.EndsWith("]", StringComparison.Ordinal))
                {
                    section = t.Substring(1, t.Length - 2).Trim().ToLowerInvariant();
                    continue;
                }

                if (section == "settings")
                {
                    int eq = t.IndexOf('=');
                    if (eq <= 0) { Err(onError, n, "expected Name = Value"); continue; }
                    x.Settings[t.Substring(0, eq).Trim()] = t.Substring(eq + 1).Trim();
                }
                else if (section == "tables")
                {
                    string[] c = line.Split('\t');
                    if (c.Length < 2 || c[0].Length == 0) { Err(onError, n, "expected <key><TAB><source>..."); continue; }
                    var e = new TableExtra { Source = ParseSource(c[1]) };
                    double d;
                    if (c.Length >= 3 && double.TryParse(c[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out d) && !double.IsInfinity(d) && !double.IsNaN(d))
                        e.Native = d;
                    DateTime when;
                    if (c.Length >= 4 && DateTime.TryParseExact(c[3].Trim(), "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out when))
                        e.MeasuredAt = when;
                    x.Tables[c[0]] = e;
                }
                else if (section == "curve")
                {
                    string[] c = t.Split('\t');
                    float s, db;
                    if (c.Length >= 2
                        && float.TryParse(c[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out s)
                        && float.TryParse(c[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out db))
                        x.Curve.Add(s, db);
                    else
                        Err(onError, n, "expected <scalar><TAB><dB>");
                }
                else
                    Err(onError, n, "line outside [Settings], [Tables] or [Curve]");
            }
            return x;
        }

        static void Err(Action<int, string> onError, int line, string msg)
        {
            if (onError != null) onError(line, msg);
        }

        static LevelSource ParseSource(string s)
        {
            switch (s.Trim().ToLowerInvariant())
            {
                case "new": return LevelSource.New;
                case "measured": return LevelSource.Measured;
                case "manual": return LevelSource.Manual;
                default: return LevelSource.Unknown;
            }
        }

        public List<string> Format(DateTime saved)
        {
            var lines = new List<string>
            {
                "# PinVol (Ltek) settings and table data. mjr's PinVol and VPin Studio don't use this file.",
                "# Saved " + saved.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                "",
                "[Settings]"
            };
            foreach (var p in Settings.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
                lines.Add(p.Key + " = " + p.Value);

            lines.Add("");
            lines.Add("[Tables]");
            lines.Add("# key, how the level was set (new / measured / manual / unknown), loudness before PinVol's level (LUFS), when measured");
            foreach (var p in Tables.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                TableExtra e = p.Value;
                lines.Add(p.Key + "\t" + e.Source.ToString().ToLowerInvariant()
                    + "\t" + (e.Native.HasValue ? e.Native.Value.ToString("0.0", CultureInfo.InvariantCulture) : "")
                    + "\t" + (e.MeasuredAt.HasValue ? e.MeasuredAt.Value.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : ""));
            }

            lines.Add("");
            lines.Add("[Curve]");
            lines.Add("# the default sound card: Windows volume scalar, dB");
            foreach (var p in Curve.Points)
                lines.Add(p.Key.ToString("0.000", CultureInfo.InvariantCulture) + "\t" + p.Value.ToString("0.00", CultureInfo.InvariantCulture));
            return lines;
        }

        // typed settings
        public int GetInt(string name, int def, int min, int max)
        {
            string s;
            int v;
            if (Settings.TryGetValue(name, out s) && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v))
                return Math.Max(min, Math.Min(max, v));
            return def;
        }

        public bool GetBool(string name, bool def)
        {
            string s;
            bool v;
            if (Settings.TryGetValue(name, out s) && bool.TryParse(s, out v))
                return v;
            return def;
        }

        public TimeSpan GetTime(string name, TimeSpan def)
        {
            string s;
            TimeSpan t;
            if (Settings.TryGetValue(name, out s) && PinVol.Core.NightSchedule.TryParseTime(s, out t))
                return t;
            return def;
        }

        public void Set(string name, int v) { Settings[name] = v.ToString(CultureInfo.InvariantCulture); }
        public void Set(string name, bool v) { Settings[name] = v ? "True" : "False"; }
        public void Set(string name, TimeSpan v) { Settings[name] = PinVol.Core.NightSchedule.FormatTime(v); }

        public TableExtra Table(string key)
        {
            TableExtra e;
            if (!Tables.TryGetValue(key, out e))
                Tables[key] = e = new TableExtra();
            return e;
        }
    }
}
