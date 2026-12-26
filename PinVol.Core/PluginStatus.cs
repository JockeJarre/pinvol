using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace PinVol.Core
{
    // Is the PinVolLink VPX plugin installed and switched on? Read from VPX's folder and its VPinballX.ini
    // files (the Unified layout's <VPX>\Settings\10.9 and %APPDATA%\VPinballX\10.9).
    public sealed class PluginStatus
    {
        public string VpxFolder;            // null: no VPX 10.9 folder known
        public string PluginFolder;         // <VPX>\plugins\pinvollink, if it's there
        public string Version;              // from its plugin.cfg
        public List<string> IniOn = new List<string>();
        public List<string> IniOff = new List<string>();

        public bool Installed { get { return PluginFolder != null; } }
        public bool On { get { return Installed && IniOn.Count > 0 && IniOff.Count == 0; } }

        // [Plugin.PinVolLink] Enable = 1 in an ini text
        public static bool IsEnabled(string iniText)
        {
            bool inSection = false;
            foreach (string raw in (iniText ?? "").Split('\n'))
            {
                string l = raw.Trim();
                if (l.StartsWith("[", StringComparison.Ordinal))
                {
                    inSection = string.Equals(l, "[Plugin.PinVolLink]", StringComparison.OrdinalIgnoreCase);
                    continue;
                }
                if (!inSection) continue;
                Match m = Regex.Match(l, @"^Enable\s*=\s*(\S+)", RegexOptions.IgnoreCase);
                if (m.Success)
                    return m.Groups[1].Value == "1" || m.Groups[1].Value.Equals("true", StringComparison.OrdinalIgnoreCase);
            }
            return false;
        }

        public static string VersionFromCfg(string cfgText)
        {
            Match m = Regex.Match(cfgText ?? "", @"(?im)^\s*version\s*=\s*""?([^""\r\n]+)""?");
            return m.Success ? m.Groups[1].Value.Trim() : null;
        }

        static string Child(string dir, string name)
        {
            if (dir == null || !Directory.Exists(dir)) return null;
            return Directory.GetDirectories(dir).FirstOrDefault(d => string.Equals(Path.GetFileName(d), name, StringComparison.OrdinalIgnoreCase));
        }

        // vpxFolders: candidates, best first (the saved folder, the usual places); the first with a plugins
        // folder and VPinballX*.exe is used. appData: %APPDATA%.
        public static PluginStatus Read(IEnumerable<string> vpxFolders, string appData)
        {
            var s = new PluginStatus();
            foreach (string f in vpxFolders.Where(x => !string.IsNullOrWhiteSpace(x)))
            {
                string d = f.Trim().Trim('"');
                if (Child(d, "plugins") != null && Directory.Exists(d) && Directory.GetFiles(d, "VPinballX*.exe").Length > 0)
                {
                    s.VpxFolder = d;
                    break;
                }
            }
            if (s.VpxFolder == null)
                return s;

            s.PluginFolder = Child(Child(s.VpxFolder, "plugins"), "pinvollink");
            if (s.PluginFolder != null)
            {
                string cfg = Path.Combine(s.PluginFolder, "plugin.cfg");
                if (File.Exists(cfg))
                    s.Version = VersionFromCfg(File.ReadAllText(cfg));
            }

            var inis = new List<string>
            {
                Path.Combine(s.VpxFolder, "Settings", "10.9", "VPinballX.ini"),
                Path.Combine(s.VpxFolder, "10.9", "Settings", "VPinballX.ini")
            };
            if (!string.IsNullOrEmpty(appData))
                inis.Add(Path.Combine(appData, "VPinballX", "10.9", "VPinballX.ini"));
            foreach (string ini in inis.Where(File.Exists))
                (IsEnabled(File.ReadAllText(ini)) ? s.IniOn : s.IniOff).Add(ini);
            return s;
        }
    }
}
