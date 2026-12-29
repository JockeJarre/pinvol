using PinVol.Core;
using Xunit;

namespace PinVol.Tests
{
    public class SystemVolumeTests
    {
        [Theory]
        // wanted, master, table, table first -> master, table
        [InlineData(0.10f, 1.0f, 0.2f, false, 0.5f, 0.2f)]      // the master moves
        [InlineData(0.50f, 1.0f, 0.2f, false, 1.0f, 0.5f)]      // above the table level: the table rises too
        [InlineData(0.10f, 0.8f, 0.5f, true, 0.8f, 0.125f)]     // the table moves
        [InlineData(0.90f, 0.8f, 0.5f, true, 0.9f, 1.0f)]       // above the master: the master rises too
        public void TheProductIsTheWantedVolume(float want, float master, float table, bool tableFirst, float m, float t)
        {
            float nm, nt;
            SystemVolume.Split(want, master, table, tableFirst, out nm, out nt);
            Assert.Equal(m, nm, 3);
            Assert.Equal(t, nt, 3);
            Assert.Equal(want, nm * nt, 3);
        }
    }
}
