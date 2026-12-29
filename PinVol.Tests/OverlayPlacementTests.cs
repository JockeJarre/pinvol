using PinVol.Core;
using Xunit;

namespace PinVol.Tests
{
    public class OverlayPlacementTests
    {
        static readonly IntRect Hd = new IntRect(0, 0, 1920, 1080);
        static readonly IntRect Second = new IntRect(1920, 0, 3840, 2160);

        [Fact]
        public void SameScreenStaysPut()
        {
            var r = new IntRect(1690, 50, 180, 955);
            var m = OverlayPlacement.MapToScreen(r, Hd, Hd);
            Assert.Equal(r.X, m.X);
            Assert.Equal(r.Y, m.Y);
            Assert.Equal(180, m.Width);
        }

        [Fact]
        public void KeepsTheRelativePlace()
        {
            // the right edge of a 1920 wide screen is the right edge of a 3840 wide one
            var m = OverlayPlacement.MapToScreen(new IntRect(1740, 100, 180, 800), Hd, Second);
            Assert.Equal(180, m.Width);
            Assert.True(m.X > 1920 + 3500 && m.Right <= Second.Right);
            Assert.True(m.Y >= 0 && m.Bottom <= 2160);
        }

        [Fact]
        public void CutDownToASmallerScreen()
        {
            var m = OverlayPlacement.MapToScreen(new IntRect(5000, 100, 400, 3000), Second, Hd);
            Assert.Equal(400, m.Width);
            Assert.Equal(1080, m.Height);
            Assert.True(m.X >= 0 && m.Right <= 1920 && m.Y == 0);
        }

        [Fact]
        public void OffEveryScreenGoesToTheRight()
        {
            var m = OverlayPlacement.MapToScreen(new IntRect(-9000, 0, 180, 600), null, Hd);
            Assert.True(m.X > 1600 && m.Right <= 1920);
            Assert.False(OverlayPlacement.OnAnyScreen(new IntRect(-9000, 0, 180, 600), new[] { Hd, Second }));
            Assert.True(OverlayPlacement.OnAnyScreen(new IntRect(1800, 0, 180, 600), new[] { Hd, Second }));
        }
    }
}
