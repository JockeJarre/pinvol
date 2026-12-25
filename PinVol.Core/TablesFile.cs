using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace PinVol.Core
{
    // One table's levels, as stored in PinVolTables.ini
    public sealed class TableLevel
    {
        public float Primary;       // fraction, 0.01 .. 1.0 (the file holds percent)
        public float Secondary;     // fraction, for secondary devices when "independent secondary" is on
        public float SSFBG;         // SSF gains, dB
        public float SSFRS;
        public float SSFFS;

        public TableLevel() { }
        public TableLevel(float primary, float secondary, float bg = 0, float rs = 0, float fs = 0)
        {
            Primary = primary; Secondary = secondary; SSFBG = bg; SSFRS = rs; SSFFS = fs;
        }

        public TableLevel Copy() { return new TableLevel(Primary, Secondary, SSFBG, SSFRS, SSFFS); }

        // equal as saved in the file (percent and whole dB)
        public bool SameAs(TableLevel o)
        {
            return o != null
                && Pct(Primary) == Pct(o.Primary) && Pct(Secondary) == Pct(o.Secondary)
                && SSFBG == o.SSFBG && SSFRS == o.SSFRS && SSFFS == o.SSFFS;
        }

        internal static long Pct(float f) { return (long)Math.Round(f * 100.0f); }
    }

    // PinVolTables.ini: "<key><TAB><primary %>[<TAB><secondary %>[<TAB><BG dB><TAB><RS dB><TAB><FS dB>]]",
    // '#' comments. Same format as mjr's PinVol 2.3 and VPin Studio read and write.
    public static class TablesFile
    {
        // Parse the lines. The last line for a key wins (as in PinVol and VPin Studio); the first line's
        // position is kept. Fixes against PinVol 2.3: a line with one level is kept (2.3 dropped it with an
        // error), the secondary level then equals the primary; SSF gains that aren't whole numbers are read.
        public static List<KeyValuePair<string, TableLevel>> Parse(IEnumerable<string> lines, Action<int, string> onError)
        {
            var order = new List<string>();
            var map = new Dictionary<string, TableLevel>(StringComparer.Ordinal);
            int lineNum = 0;
            foreach (string raw in lines)
            {
                ++lineNum;
                string line = raw.TrimEnd('\r', '\n');
                string trimmed = line.Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith("#", StringComparison.Ordinal))
                    continue;

                string[] cols = line.Split('\t');
                int primary;
                if (cols.Length < 2 || !int.TryParse(cols[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out primary))
                {
                    if (onError != null) onError(lineNum, "not '<name><TAB><level>'");
                    continue;
                }

                int secondary = primary;
                if (cols.Length >= 3 && cols[2].Trim().Length > 0
                    && !int.TryParse(cols[2].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out secondary))
                {
                    if (onError != null) onError(lineNum, "the secondary level '" + cols[2] + "' is not a number");
                    secondary = primary;
                }

                var lv = new TableLevel(primary / 100.0f, secondary / 100.0f);
                if (cols.Length >= 6)
                {
                    lv.SSFBG = Gain(cols[3]);
                    lv.SSFRS = Gain(cols[4]);
                    lv.SSFFS = Gain(cols[5]);
                }

                string key = cols[0];
                if (!map.ContainsKey(key))
                    order.Add(key);
                map[key] = lv;
            }
            return order.Select(k => new KeyValuePair<string, TableLevel>(k, map[k])).ToList();
        }

        static float Gain(string s)
        {
            float f;
            string t = s.Trim().Replace(',', '.');
            if (float.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out f))
                return (float)Math.Round(f);
            return 0;
        }

        // The file text, in mjr's format (PinVol 2.3 writes the same lines)
        public static List<string> Format(IEnumerable<KeyValuePair<string, TableLevel>> entries, DateTime saved)
        {
            var lines = new List<string>
            {
                "# PinVol volume levels list",
                "# Saved " + saved.ToString(CultureInfo.CurrentCulture),
                ""
            };
            foreach (var p in entries)
            {
                TableLevel v = p.Value;
                lines.Add(p.Key
                    + "\t" + TableLevel.Pct(v.Primary).ToString(CultureInfo.InvariantCulture)
                    + "\t" + TableLevel.Pct(v.Secondary).ToString(CultureInfo.InvariantCulture)
                    + "\t" + ((long)Math.Round(v.SSFBG)).ToString(CultureInfo.InvariantCulture)
                    + "\t" + ((long)Math.Round(v.SSFRS)).ToString(CultureInfo.InvariantCulture)
                    + "\t" + ((long)Math.Round(v.SSFFS)).ToString(CultureInfo.InvariantCulture));
            }
            return lines;
        }

        // Merge before a save. 'fromFile' is what is in the file now (someone else, such as VPin Studio, may
        // have changed it since PinVol read it). 'ours' is PinVol's table in memory; 'changedByUs' the keys
        // PinVol changed since it last read or wrote the file. The file's entries are kept, in its order,
        // except those PinVol changed; keys PinVol added go at the end. A key someone else deleted stays
        // deleted unless PinVol changed it since. Neither side's edit is lost.
        public static List<KeyValuePair<string, TableLevel>> Merge(
            IList<KeyValuePair<string, TableLevel>> fromFile,
            IDictionary<string, TableLevel> ours,
            ICollection<string> changedByUs)
        {
            var result = new List<KeyValuePair<string, TableLevel>>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in fromFile)
            {
                TableLevel mine;
                if (changedByUs.Contains(p.Key) && ours.TryGetValue(p.Key, out mine))
                    result.Add(new KeyValuePair<string, TableLevel>(p.Key, mine.Copy()));
                else
                    result.Add(new KeyValuePair<string, TableLevel>(p.Key, p.Value.Copy()));
                seen.Add(p.Key);
            }
            foreach (var p in ours)
            {
                if (!seen.Contains(p.Key) && changedByUs.Contains(p.Key))
                    result.Add(new KeyValuePair<string, TableLevel>(p.Key, p.Value.Copy()));
            }
            return result;
        }
    }
}
