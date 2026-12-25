using System;

namespace PinVol.Core
{
    public enum TableMessageKind { Start, End, Reload, Quit, Invalid }

    // A message on PinVol's mailslot (\\.\mailslot\Pinscape.PinVol, UTF-16LE, one message per write):
    //
    //   table start <pid>|<path>|<title>   this table is running now; <pid> may be empty, <title> may be empty
    //   table end <pid>                     that table ended; <pid> may be empty
    //   reload                              read PinVol's .ini files again
    //   quit                                close PinVol the normal way (it saves first); used by the scripts
    //
    // mjr's PinVol ignores messages it doesn't know, so a sender works with either version.
    public sealed class TableMessage
    {
        public TableMessageKind Kind { get; private set; }
        public int? Pid { get; private set; }
        public string Path { get; private set; }
        public string Title { get; private set; }
        public string Error { get; private set; }      // why an Invalid message was refused
        public string Text { get; private set; }       // the message as received (for the log)

        // Parse a mailslot message. Returns null when it isn't one of these messages (so PinVol's own
        // message handling gets it), or a message with Kind == Invalid when it starts like one but is broken.
        public static TableMessage Parse(string msg)
        {
            if (msg == null)
                return null;
            string s = msg.TrimEnd('\0', '\r', '\n');
            string lower = s.ToLowerInvariant();

            if (lower == "reload")
                return new TableMessage { Kind = TableMessageKind.Reload, Text = s };
            if (lower == "quit")
                return new TableMessage { Kind = TableMessageKind.Quit, Text = s };

            if (lower == "table" || lower.StartsWith("table ", StringComparison.Ordinal))
            {
                string rest = s.Substring(5).TrimStart(' ');
                string restLower = rest.ToLowerInvariant();
                if (restLower == "start" || restLower.StartsWith("start ", StringComparison.Ordinal))
                    return ParseStart(s, rest.Substring(5));
                if (restLower == "end" || restLower.StartsWith("end ", StringComparison.Ordinal))
                    return ParseEnd(s, rest.Substring(3));
                return Invalid(s, "unknown table command");
            }

            return null;
        }

        static TableMessage ParseStart(string text, string args)
        {
            // "<pid>|<path>|<title>": the path can't contain '|', the title can
            string a = args.StartsWith(" ", StringComparison.Ordinal) ? args.Substring(1) : args;
            int bar1 = a.IndexOf('|');
            if (bar1 < 0)
                return Invalid(text, "expected 'table start <pid>|<path>|<title>'");
            int? pid;
            string err;
            if (!ParsePid(a.Substring(0, bar1), out pid, out err))
                return Invalid(text, err);
            string afterPid = a.Substring(bar1 + 1);
            int bar2 = afterPid.IndexOf('|');
            string path = (bar2 < 0 ? afterPid : afterPid.Substring(0, bar2)).Trim();
            string title = bar2 < 0 ? "" : afterPid.Substring(bar2 + 1).Trim();
            if (path.Length == 0)
                return Invalid(text, "no table path");
            if (TableKey.FromPath(path) == null)
                return Invalid(text, "no table file name in the path");
            return new TableMessage { Kind = TableMessageKind.Start, Pid = pid, Path = path, Title = title, Text = text };
        }

        static TableMessage ParseEnd(string text, string args)
        {
            int? pid;
            string err;
            if (!ParsePid(args, out pid, out err))
                return Invalid(text, err);
            return new TableMessage { Kind = TableMessageKind.End, Pid = pid, Text = text };
        }

        static bool ParsePid(string s, out int? pid, out string error)
        {
            pid = null;
            error = null;
            string t = s.Trim();
            if (t.Length == 0)
                return true;
            int v;
            if (!int.TryParse(t, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out v) || v <= 0)
            {
                error = "the process ID '" + t + "' is not a number";
                return false;
            }
            pid = v;
            return true;
        }

        static TableMessage Invalid(string text, string error)
        {
            return new TableMessage { Kind = TableMessageKind.Invalid, Text = text, Error = error };
        }

        // Builders, used by tools and tests (the VPX plugin builds the same strings in C++)
        public static string StartText(int? pid, string path, string title)
        {
            return "table start " + (pid.HasValue ? pid.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : "")
                + "|" + path + "|" + (title ?? "");
        }

        public static string EndText(int? pid)
        {
            return "table end" + (pid.HasValue ? " " + pid.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : "");
        }
    }
}
