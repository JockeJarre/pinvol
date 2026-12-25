using System;

namespace PinVol.Core
{
    public enum SessionChange { None, Started, Repeated, Ended }

    // The table a sender (the VPX plugin, VPin Studio) says is running. While one is current, its level
    // applies whichever window is in front. It ends on "table end", when its process is gone, or (no PID
    // known) when no VPX process has been running for NoPidGraceSeconds.
    public sealed class TableSession
    {
        public const double NoPidGraceSeconds = 5.0;

        public sealed class ActiveTable
        {
            public string Key;
            public string Path;
            public string Title;
            public int? Pid;
            public DateTime Started;
            public DateTime LastSeen;

            // name for the display: the title if the sender gave one, else the file name
            public string DisplayName
            {
                get { return !string.IsNullOrEmpty(Title) ? Title : Key.Substring(3); }
            }
        }

        public ActiveTable Current { get; private set; }
        public string LastEndReason { get; private set; }

        DateTime? noVpxSince;

        public SessionChange Start(int? pid, string path, string title, DateTime now)
        {
            string key = TableKey.FromPath(path);
            if (key == null)
                return SessionChange.None;

            ActiveTable c = Current;
            if (c != null && c.Key == key && (!pid.HasValue || !c.Pid.HasValue || c.Pid == pid))
            {
                // the plugin repeats "table start" while the table runs: nothing changes
                c.LastSeen = now;
                if (pid.HasValue)
                    c.Pid = pid;
                if (!string.IsNullOrEmpty(title))
                    c.Title = title;
                return SessionChange.Repeated;
            }

            Current = new ActiveTable { Key = key, Path = path, Title = title, Pid = pid, Started = now, LastSeen = now };
            noVpxSince = null;
            return SessionChange.Started;
        }

        public SessionChange End(int? pid, DateTime now)
        {
            ActiveTable c = Current;
            if (c == null)
                return SessionChange.None;

            // an end for another process (an older VPX that is still closing) doesn't end this table
            if (pid.HasValue && c.Pid.HasValue && pid != c.Pid)
                return SessionChange.None;

            Current = null;
            LastEndReason = "table end message";
            return SessionChange.Ended;
        }

        // Called about once a second. isProcessAlive(pid): is that process still running?
        // anyVpxRunning(): is any VPinballX process running? (only asked when no PID is known)
        public SessionChange Tick(DateTime now, Func<int, bool> isProcessAlive, Func<bool> anyVpxRunning)
        {
            ActiveTable c = Current;
            if (c == null)
                return SessionChange.None;

            if (c.Pid.HasValue)
            {
                if (isProcessAlive(c.Pid.Value))
                    return SessionChange.None;
                Current = null;
                LastEndReason = "VPX process " + c.Pid.Value + " is gone";
                return SessionChange.Ended;
            }

            if (anyVpxRunning())
            {
                noVpxSince = null;
                return SessionChange.None;
            }
            if (!noVpxSince.HasValue)
                noVpxSince = now;
            if ((now - noVpxSince.Value).TotalSeconds < NoPidGraceSeconds)
                return SessionChange.None;

            Current = null;
            noVpxSince = null;
            LastEndReason = "no VPX process for " + NoPidGraceSeconds + " s";
            return SessionChange.Ended;
        }

        public void Clear()
        {
            Current = null;
            noVpxSince = null;
        }
    }
}
