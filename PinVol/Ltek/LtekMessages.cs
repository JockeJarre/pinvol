using System;
using System.Collections.Concurrent;
using PinVol.Core;

namespace PinVol
{
    // PinVol (Ltek): the "table start / table end / reload" messages. The mailslot thread hands every
    // message here first (Program.MailslotThread); ours are queued for the UI thread, which handles them in
    // UIWin.Ltek.cs. Nothing here touches the UI or the log (they belong to the UI thread).
    public static class LtekMessages
    {
        static readonly ConcurrentQueue<TableMessage> queue = new ConcurrentQueue<TableMessage>();

        // raised on the mailslot thread when a message was queued
        public static event Action Arrived;

        // Returns true if the message was ours (handled), false to let PinVol's own code look at it
        public static bool TryHandle(string msg)
        {
            TableMessage m;
            try
            {
                m = TableMessage.Parse(msg);
            }
            catch
            {
                return false;
            }
            if (m == null)
                return false;

            queue.Enqueue(m);
            Action h = Arrived;
            if (h != null)
            {
                try { h(); } catch { }
            }
            return true;
        }

        public static bool TryDequeue(out TableMessage m)
        {
            return queue.TryDequeue(out m);
        }
    }
}
