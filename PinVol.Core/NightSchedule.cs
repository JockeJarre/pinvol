using System;
using System.Globalization;

namespace PinVol.Core
{
    // Night mode on a schedule: night from From until To (To may be the next morning).
    //
    // The schedule only acts when its state changes (at From, at To), so a key press (or Pinscape) that
    // switches night mode wins until the next scheduled change. When PinVol starts, or the schedule is
    // switched on, inside the night window, night mode goes on. A check missed while the PC slept is caught
    // up on the next one; clock changes are handled the same way, since only the state is compared.
    public sealed class NightSchedule
    {
        public bool Enabled { get; private set; }
        public TimeSpan From { get; private set; }
        public TimeSpan To { get; private set; }

        bool? lastNight;

        public NightSchedule(bool enabled, TimeSpan from, TimeSpan to)
        {
            Set(enabled, from, to);
        }

        // Change the settings. The next Check acts as if PinVol just started.
        public void Set(bool enabled, TimeSpan from, TimeSpan to)
        {
            Enabled = enabled;
            From = Normalize(from);
            To = Normalize(to);
            lastNight = null;
        }

        static TimeSpan Normalize(TimeSpan t)
        {
            long ticks = t.Ticks % TimeSpan.TicksPerDay;
            if (ticks < 0) ticks += TimeSpan.TicksPerDay;
            return new TimeSpan(ticks);
        }

        public bool IsNight(DateTime localTime)
        {
            if (From == To)
                return false;
            TimeSpan t = localTime.TimeOfDay;
            if (From < To)
                return t >= From && t < To;
            return t >= From || t < To;
        }

        // Returns true when night mode should go on now, false when it should go off, null for no change.
        public bool? Check(DateTime localTime)
        {
            if (!Enabled)
            {
                lastNight = null;
                return null;
            }

            bool night = IsNight(localTime);
            if (!lastNight.HasValue)
            {
                lastNight = night;
                return night ? true : (bool?)null;
            }
            if (night == lastNight.Value)
                return null;
            lastNight = night;
            return night;
        }

        // "HH:mm" (24 h) <-> TimeSpan, for the settings file
        public static bool TryParseTime(string s, out TimeSpan t)
        {
            t = TimeSpan.Zero;
            if (s == null)
                return false;
            DateTime d;
            if (DateTime.TryParseExact(s.Trim(), new[] { "H:mm", "HH:mm", "H:mm:ss", "HH:mm:ss" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
            {
                t = d.TimeOfDay;
                return true;
            }
            return false;
        }

        public static string FormatTime(TimeSpan t)
        {
            return new DateTime(2000, 1, 1).Add(Normalize(t)).ToString("HH:mm", CultureInfo.InvariantCulture);
        }
    }
}
