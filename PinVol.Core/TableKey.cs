using System;

namespace PinVol.Core
{
    // The key PinVol saves a table's level under.
    public static class TableKey
    {
        // Key from a table file path: "VP." + the file name without its extension, with trailing ']' and '*'
        // removed. This is the same key PinVol makes from VPX's window title "Visual Pinball - [<name>]"
        // (AppMonitor) and the same one VPin Studio's PinVolPreferences.getKey makes, so saved levels match.
        // Future Pinball tables (.fpt) get "FP.". Returns null for an empty path.
        public static string FromPath(string path)
        {
            if (path == null)
                return null;
            string p = path.Trim().Trim('"').Trim();
            if (p.Length == 0)
                return null;

            int slash = Math.Max(p.LastIndexOf('\\'), p.LastIndexOf('/'));
            string name = slash >= 0 ? p.Substring(slash + 1) : p;
            string ext = "";
            int dot = name.LastIndexOf('.');
            if (dot > 0)
            {
                ext = name.Substring(dot).ToLowerInvariant();
                name = name.Substring(0, dot);
            }

            name = name.TrimEnd(']', '*');
            if (name.Length == 0)
                return null;

            return (ext == ".fpt" ? "FP." : "VP.") + name;
        }

        // Windows' ANSI code page can't hold every character of a table's name: VPX gives such a character as '_'
        // in the path it reports, while the command line (and VPin Studio) have the real one. Is `replaced` the
        // same key as `real` once that is allowed for? A '_' or '?' in `replaced` stands for one character
        // outside ASCII in `real` (a surrogate pair counts as one); case is ignored; everything else must match.
        public static bool SameModuloReplacement(string real, string replaced)
        {
            if (real == null || replaced == null)
                return false;
            int i = 0, j = 0;
            while (i < real.Length && j < replaced.Length)
            {
                char r = real[i], a = replaced[j];
                if (char.ToLowerInvariant(r) == char.ToLowerInvariant(a))
                {
                    i++;
                    j++;
                    continue;
                }
                if ((a == '_' || a == '?') && r >= 0x80)
                {
                    bool pair = char.IsHighSurrogate(r) && i + 1 < real.Length && char.IsLowSurrogate(real[i + 1]);
                    i += pair ? 2 : 1;
                    j++;
                    continue;
                }
                return false;
            }
            return i == real.Length && j == replaced.Length;
        }

        // The names of the processes (without ".exe") that show a table of this key is running. A sender that
        // gives no process ID is believed while one of them runs. Future Pinball starts through BAM's
        // FPLoader.exe, which starts Future Pinball.exe.
        public static string[] ProcessNamesFor(string key)
        {
            if (key != null && key.StartsWith("FP.", StringComparison.Ordinal))
                return new[] { "FPLoader", "Future Pinball" };
            return new[] { "VPinball" };
        }

        // Is this the key of a pinball table (as opposed to a program such as "System" or "PinUP Popper")?
        public static bool IsTable(string key)
        {
            return key != null && (key.StartsWith("VP.", StringComparison.Ordinal) || key.StartsWith("FP.", StringComparison.Ordinal));
        }

        // Windows adds " (Not Responding)" to the title of a hung window, and PinVol 2.3 then saved a level
        // under a key such as "VP.Table*] (Not Responding)". Returns the title without it.
        public static string StripNotResponding(string title)
        {
            const string suffix = " (Not Responding)";
            if (title != null && title.EndsWith(suffix, StringComparison.Ordinal))
                return title.Substring(0, title.Length - suffix.Length);
            return title;
        }
    }
}
