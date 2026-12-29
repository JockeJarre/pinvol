using System.Linq;
using PinVol.Core;
using Xunit;

namespace PinVol.Tests
{
    public class OverlayScreensTests
    {
        static readonly ScreenArea A = new ScreenArea { Name = "DISPLAY1", Bounds = new IntRect(0, 0, 1920, 1080), Primary = true };
        static readonly ScreenArea B = new ScreenArea { Name = "DISPLAY2", Bounds = new IntRect(1920, 0, 1920, 1080) };
        static readonly IntRect OnA = new IntRect(1690, 50, 180, 955);

        [Fact]
        public void FirstTimeOnlyTheScreenWithTheOverlayIsOn()
        {
            var list = OverlayScreens.Resolve(new[] { A, B }, new ExtrasFile(), OnA, 90);
            Assert.True(list[0].Enabled);
            Assert.False(list[1].Enabled);
            Assert.Equal(OnA.X, list[0].Rect.X);
            Assert.True(list[1].Rect.X >= 1920);            // the same place on the other screen
        }

        [Fact]
        public void EachScreenKeepsItsOwnPlaceAndAbsentOnesStay()
        {
            var x = new ExtrasFile();
            var list = OverlayScreens.Resolve(new[] { A, B }, x, OnA, 90);
            list[1].Enabled = true;
            list[1].Rect = new IntRect(2000, 100, 600, 200);
            list[1].Rotation = 0;
            var main = OverlayScreens.Store(list, x);
            Assert.Equal("DISPLAY1", main.Screen);

            var again = OverlayScreens.Resolve(new[] { A, B }, x, main.Rect, main.Rotation);
            Assert.True(again.All(p => p.Enabled));
            Assert.Equal(2000, again[1].Rect.X);
            Assert.Equal(0, again[1].Rotation);

            // B unplugged and back: its line is still there
            var only = OverlayScreens.Resolve(new[] { A }, x, main.Rect, main.Rotation);
            OverlayScreens.Store(only, x);
            Assert.Equal(2000, OverlayScreens.Resolve(new[] { A, B }, x, main.Rect, main.Rotation)[1].Rect.X);
        }

        [Fact]
        public void TheMainScreenUnpluggedAndBackStaysOn()
        {
            var x = new ExtrasFile();
            var list = OverlayScreens.Resolve(new[] { A, B }, x, OnA, 90);
            list[1].Enabled = true;
            OverlayScreens.Store(list, x);

            var only = OverlayScreens.Resolve(new[] { B }, x, OnA, 90);        // OSDPos is on no screen now
            var main = OverlayScreens.Store(only, x);
            var back = OverlayScreens.Resolve(new[] { A, B }, x, main.Rect, main.Rotation);
            Assert.True(back[0].Enabled);
            Assert.True(back[1].Enabled);
        }

        [Fact]
        public void AMoveByAnotherProgramIsTakenOver()
        {
            var x = new ExtrasFile();
            OverlayScreens.Store(OverlayScreens.Resolve(new[] { A, B }, x, OnA, 90), x);
            var moved = OverlayScreens.Resolve(new[] { A, B }, x, new IntRect(2100, 10, 180, 600), 270);
            Assert.False(moved[0].Enabled);
            Assert.True(moved[1].Enabled);
            Assert.Equal(2100, moved[1].Rect.X);
            Assert.Equal(270, moved[1].Rotation);
        }

        [Fact]
        public void AtLeastOneIsOnAndBadLinesAreIgnored()
        {
            var x = new ExtrasFile();
            x.Settings["OverlayScreen.DISPLAY1"] = "nonsense";
            x.Settings["OverlayScreen.DISPLAY2"] = "0,2000,0,100,100,0";
            x.Settings["OverlayMain"] = OverlayPlace.FormatRect(OnA, 90);
            var list = OverlayScreens.Resolve(new[] { A, B }, x, OnA, 90);
            Assert.True(list[0].Enabled);
            Assert.False(list[1].Enabled);
            Assert.Null(OverlayPlace.Parse("x", "1,0,0,0,10,0"));
            Assert.Equal("DISPLAY1", OverlayScreens.ShortName(@"\\.\DISPLAY1"));
        }
    }
}
