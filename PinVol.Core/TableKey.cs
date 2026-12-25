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
