using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace PinVol.Core
{
    // What goes into PinVolSSF.txt besides the three gains
    public sealed class SsfOptions
    {
        public bool ClippingProtection;     // lower all three by the largest boost, so nothing goes above 0 dB
        public bool JacksSwapped;           // the sound card swaps the side and rear jacks
        public int LowCutBackbox;           // Hz, 0 = off
        public int LowCutFront;
        public int LowCutRear;
    }

    public static class SsfFile
    {
        public const string Name = "PinVolSSF.txt";

        // With no options this is byte for byte what PinVol has always written. Front exciters are RL RR and
        // rear exciters SL SR, as PinVol has them.
        public static string Build(float backbox, float front, float rear, SsfOptions o)
        {
            float headroom = o.ClippingProtection ? Math.Max(0f, Math.Max(backbox, Math.Max(front, rear))) : 0f;
            var lines = new List<string> { "# Updated by PinVol Automatically -- do not edit", "Stage: post-mix" };
            Group(lines, "L R", o.LowCutBackbox, backbox - headroom);
            Group(lines, "RL RR", o.LowCutFront, front - headroom);
            Group(lines, "SL SR", o.LowCutRear, rear - headroom);
            lines.Add("Channel: all");
            if (o.JacksSwapped)
                lines.Add("Copy: SL=RL SR=RR RL=SL RR=SR");
            return string.Join("\r\n", lines) + "\r\n";
        }

        static void Group(List<string> lines, string channels, int lowCut, float db)
        {
            lines.Add("Channel: " + channels);
            if (lowCut > 0)
                lines.Add("Filter: ON HP Fc " + lowCut.ToString(CultureInfo.InvariantCulture) + " Hz");
            lines.Add("Preamp: " + db.ToString(CultureInfo.InvariantCulture) + " DB");
        }
    }

    // Equalizer APO's config.txt
    public static class ApoConfig
    {
        // is `file` included by this text, directly or through another included file? read(name) returns an
        // included file's text, or null
        public static bool Includes(string text, string file, Func<string, string> read)
        {
            return Includes(text, file, read, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        }

        static bool Includes(string text, string file, Func<string, string> read, HashSet<string> seen)
        {
            foreach (string raw in (text ?? "").Split('\n'))
            {
                string line = raw.Trim().TrimStart('\uFEFF');
                if (!line.StartsWith("Include:", StringComparison.OrdinalIgnoreCase))
                    continue;
                string name = line.Substring(8).Trim().Trim('"');
                if (name.Length == 0)
                    continue;
                string leaf = name.Substring(Math.Max(name.LastIndexOf('\\'), name.LastIndexOf('/')) + 1);
                if (string.Equals(leaf, file, StringComparison.OrdinalIgnoreCase))
                    return true;
                if (seen.Add(name) && read != null && Includes(read(name), file, read, seen))
                    return true;
            }
            return false;
        }

        // The text to append so `file` is included for every device, whatever the file ends with
        public static string Addition(string existing, string file)
        {
            var sb = new StringBuilder();
            if (!string.IsNullOrEmpty(existing) && !existing.EndsWith("\n", StringComparison.Ordinal))
                sb.Append("\r\n");
            bool devices = (existing ?? "").Split('\n').Any(l => l.Trim().StartsWith("Device:", StringComparison.OrdinalIgnoreCase));
            if (devices)
                sb.Append("Device: all\r\n");
            sb.Append("Include: " + file + "\r\n");
            return sb.ToString();
        }
    }

    public enum ApoState { NotInstalled, NotOnDevice, EnhancementsOff, NotIncluded, Active }

    // Does Equalizer APO reach the sound? From the sound card's FxProperties registry values and config.txt
    public static class ApoHealth
    {
        static readonly string[] Clsids = { "EACD2258-FCAC-4FF4-B36D-419E924A6D79", "EC1CC9CE-FAED-4822-828A-82A81A6F018F" };
        public const string EnhancementsOffValue = "{1da5d803-d492-4edd-8c23-e0c0ffee7f0e},5";

        // fx: the FxProperties values by name, null when the key can't be read (then the card isn't judged)
        public static ApoState State(bool installed, bool cardKnown, IDictionary<string, object> fx, bool included)
        {
            if (!installed)
                return ApoState.NotInstalled;
            if (cardKnown)
            {
                if (fx == null || !fx.Values.Any(IsApo))
                    return ApoState.NotOnDevice;
                if (fx.Any(p => p.Key.Equals(EnhancementsOffValue, StringComparison.OrdinalIgnoreCase) && p.Value is int && (int)p.Value != 0))
                    return ApoState.EnhancementsOff;
            }
            return included ? ApoState.Active : ApoState.NotIncluded;
        }

        static bool IsApo(object value)
        {
            var list = value as string[] ?? new[] { value as string };
            return list.Any(s => s != null && Clsids.Any(c => s.IndexOf(c, StringComparison.OrdinalIgnoreCase) >= 0));
        }
    }

    // The programs Windows' volume mixer guard keeps at 100 %
    public static class MixerGuard
    {
        static readonly string[] Prefixes = { "VPinballX", "Future Pinball" };

        public static bool IsGuarded(string processName)
        {
            return processName != null && Prefixes.Any(p => processName.StartsWith(p, StringComparison.OrdinalIgnoreCase));
        }
    }

    // VPX 10.9's keyboard keys, to warn when a PinVol hotkey uses one. VPinballX.ini has
    // [Input] Mapping.<action> = Key;<SDL scancode> [& ...] [| ...] for keys changed from the default.
    public static class VpxKeys
    {
        static readonly string[][] Defaults =
        {
            new[] { "LeftFlipper", "Left Flipper", "225" }, new[] { "RightFlipper", "Right Flipper", "229" },
            new[] { "LeftStagedFlipper", "Left Staged Flipper", "225" }, new[] { "RightStagedFlipper", "Right Staged Flipper", "229" },
            new[] { "LeftMagna", "Left Magna", "224" }, new[] { "RightMagna", "Right Magna", "228" },
            new[] { "LaunchBall", "Launch Ball", "40" }, new[] { "LeftNudge", "Left Nudge", "29" },
            new[] { "RightNudge", "Right Nudge", "56" }, new[] { "CenterNudge", "Center Nudge", "44" },
            new[] { "Tilt", "Tilt", "23" }, new[] { "Credit1", "Credit 1", "34" }, new[] { "Credit2", "Credit 2", "33" },
            new[] { "Credit3", "Credit 3", "32" }, new[] { "Credit4", "Credit 4", "35" }, new[] { "Start", "Start", "30" },
            new[] { "ExtraBall", "Extra Ball", "31" }, new[] { "Lockbar", "Lockbar", "226" }, new[] { "Pause", "Pause", "19" },
            new[] { "PerfOverlay", "Performance Overlay", "68" }, new[] { "ExitGame", "Exit Game", "41" },
            new[] { "InGameUI", "In-game Menu", "69" }, new[] { "VolumeDown", "VPX Volume Down", "45" },
            new[] { "VolumeUp", "VPX Volume Up", "46" }, new[] { "SlamTilt", "Slam Tilt", "74" },
            new[] { "CoinDoor", "Coin Door", "77" }, new[] { "Reset", "Reset", "60" },
        };

        // Windows virtual-key code -> the VPX action using it
        public static Dictionary<int, string> Used(string iniText)
        {
            var mapped = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            bool input = false;
            foreach (string raw in (iniText ?? "").Split('\n'))
            {
                string line = raw.Trim().TrimStart('\uFEFF');
                if (line.StartsWith("[", StringComparison.Ordinal))
                {
                    input = line.Equals("[Input]", StringComparison.OrdinalIgnoreCase);
                    continue;
                }
                int eq = line.IndexOf('=');
                if (!input || eq < 0 || !line.StartsWith("Mapping.", StringComparison.OrdinalIgnoreCase))
                    continue;
                string value = line.Substring(eq + 1).Trim();
                if (value.Length > 0)
                    mapped[line.Substring(8, eq - 8).Trim()] = value;
            }

            var used = new Dictionary<int, string>();
            foreach (string[] d in Defaults)
            {
                string value;
                if (!mapped.TryGetValue(d[0], out value))
                    value = "Key;" + d[2];
                foreach (string alternative in value.Split('|'))
                {
                    if (alternative.Contains("&"))
                        continue;                   // a combination of keys: one of them alone does nothing
                    string[] p = alternative.Trim().Split(';');
                    int scan;
                    if (p.Length < 2 || p[0].Trim() != "Key" || !int.TryParse(p[1].Trim(), out scan))
                        continue;
                    int vk = VirtualKey(scan);
                    if (vk != 0 && !used.ContainsKey(vk))
                        used[vk] = d[1];
                }
            }
            return used;
        }

        // SDL scancode (USB HID usage) -> Windows virtual-key code, 0 if not mapped
        public static int VirtualKey(int scan)
        {
            if (scan >= 4 && scan <= 29) return 'A' + (scan - 4);
            if (scan >= 30 && scan <= 38) return '1' + (scan - 30);
            if (scan == 39) return '0';
            if (scan >= 58 && scan <= 69) return 0x70 + (scan - 58);
            if (scan >= 89 && scan <= 97) return 0x61 + (scan - 89);
            switch (scan)
            {
                case 40: return 0x0D; case 41: return 0x1B; case 42: return 0x08; case 43: return 0x09; case 44: return 0x20;
                case 45: return 0xBD; case 46: return 0xBB; case 47: return 0xDB; case 48: return 0xDD; case 49: return 0xDC;
                case 51: return 0xBA; case 52: return 0xDE; case 53: return 0xC0; case 54: return 0xBC; case 55: return 0xBE;
                case 56: return 0xBF; case 57: return 0x14; case 74: return 0x24; case 75: return 0x21; case 76: return 0x2E;
                case 77: return 0x23; case 78: return 0x22; case 79: return 0x27; case 80: return 0x25; case 81: return 0x28;
                case 82: return 0x26; case 98: return 0x60; case 127: return 0xAD; case 128: return 0xAF; case 129: return 0xAE;
                case 224: return 0xA2; case 225: return 0xA0; case 226: return 0xA4; case 227: return 0x5B;
                case 228: return 0xA3; case 229: return 0xA1; case 230: return 0xA5; case 231: return 0x5C;
                default: return 0;
            }
        }
    }
}
