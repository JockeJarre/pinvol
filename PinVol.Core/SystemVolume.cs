using System;

namespace PinVol.Core
{
    // PinVol's levels and Windows' volume: system = master x table (PinVol calls the master "global")
    public static class SystemVolume
    {
        // The master and table levels that give the wanted system volume. One of the two is changed; only when it
        // would have to go above 100 % does the other one change too.
        public static void Split(float system, float master, float table, bool changeTableFirst, out float newMaster, out float newTable)
        {
            system = Limit(system);
            newMaster = Limit(master);
            newTable = Limit(table);
            if (changeTableFirst)
            {
                if (system <= newMaster)
                    newTable = Limit(system / newMaster);
                else
                {
                    newTable = 1f;
                    newMaster = system;
                }
            }
            else
            {
                if (system <= newTable)
                    newMaster = Limit(system / newTable);
                else
                {
                    newMaster = 1f;
                    newTable = system;
                }
            }
        }

        static float Limit(float v)
        {
            return v < 0.01f ? 0.01f : v > 1f ? 1f : v;
        }
    }
}
