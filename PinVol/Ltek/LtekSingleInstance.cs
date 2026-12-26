using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace PinVol
{
    // PinVol (Ltek): a second start exits at once, with a line in the log saying which PinVol already runs
    public static class LtekSingleInstance
    {
        static Mutex mutex;

        public static bool OtherRunning()
        {
            bool created;
            mutex = new Mutex(true, @"Local\PinVolLtek.SingleInstance", out created);
            String other = null;
            if (created)
            {
                // mjr's or VPin Studio's PinVol doesn't hold the mutex: look for its process
                int me = Process.GetCurrentProcess().Id;
                foreach (var p in Process.GetProcessesByName("PinVol"))
                {
                    try { if (p.Id != me) other = SafePath(p); } catch { }
                    p.Dispose();
                }
            }
            else
                other = "PinVol (Ltek)";
            if (other == null)
                return false;
            try
            {
                Log.Info("======================================================================");
                Log.Info("PinVol start at " + DateTime.Now + " skipped: another PinVol is already running (" + other + ")");
            }
            catch { }
            return true;
        }

        static String SafePath(Process p)
        {
            try { return p.MainModule.FileName; } catch { return "process " + p.Id; }
        }
    }
}
