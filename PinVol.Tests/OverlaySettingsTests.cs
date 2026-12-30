using System.Collections.Generic;
using PinVol.Core;
using Xunit;

namespace PinVol.Tests
{
    public class OverlaySettingsTests
    {
        [Fact]
        public void DefaultsAreMjrsLook()
        {
            var o = OverlaySettings.From(new ExtrasFile());
            Assert.Equal(24, o.TextSize);
            Assert.Equal(100, o.OpacityPercent);
            Assert.Equal(2000, o.HotkeyMs);
            Assert.Equal(4000, o.SwitchMs);
            Assert.Equal(0x00FF00, o.ColorTable);
            Assert.Equal(0xFFFFFF, o.ColorSsf);
        }

        [Fact]
        public void RoundTripWritesOnlyWhatChanged()
        {
            var x = new ExtrasFile();
            var o = new OverlaySettings { TextSize = 32, ColorTable = 0xFFAA00, SwitchSeconds = 6.5 };
            o.Store(x);
            Assert.Equal(3, x.Settings.Count);
            Assert.Equal("#FFAA00", x.Settings["OverlayColorTable"]);
            var back = OverlaySettings.From(x);
            Assert.Equal(32, back.TextSize);
            Assert.Equal(0xFFAA00, back.ColorTable);
            Assert.Equal(6500, back.SwitchMs);
            Assert.Equal(2000, back.HotkeyMs);

            // back to the defaults removes the lines again
            new OverlaySettings().Store(x);
            Assert.Empty(x.Settings);
        }

        [Theory]
        [InlineData(8f, 16f, 0.5f)]
        [InlineData(16f, 16f, 1f)]
        [InlineData(4f, 16f, 0.25f)]
        [InlineData(0f, 16f, 0f)]
        [InlineData(-6f, 16f, 0f)]
        [InlineData(30f, 16f, 1f)]
        [InlineData(5f, 0f, 0f)]
        public void GainFillsThePartOfTheBarThatTheLimitSays(float db, float limit, float want)
        {
            Assert.Equal(want, OverlaySettings.GainFraction(db, limit), 4);
        }

        [Fact]
        public void OutlineIsOnByDefaultAndRoundTrips()
        {
            var d = OverlaySettings.From(new ExtrasFile());
            Assert.True(d.Outline);
            Assert.Equal(2, d.OutlineWidth);
            Assert.Equal(0x000000, d.ColorOutline);
            Assert.False(d.Shadow);
            var x = new ExtrasFile();
            new OverlaySettings { Outline = true, OutlineWidth = 4, ColorOutline = 0x202020 }.Store(x);
            var o = OverlaySettings.From(x);
            Assert.True(o.Outline);
            Assert.Equal(4, o.OutlineWidth);
            Assert.Equal(0x202020, o.ColorOutline);
            x.Settings["OverlayOutlineWidth"] = "40";
            Assert.Equal(6, OverlaySettings.From(x).OutlineWidth);

            // switched off, it is written, because on is the default
            var off = new ExtrasFile();
            new OverlaySettings { Outline = false }.Store(off);
            Assert.False(OverlaySettings.From(off).Outline);
            // the defaults write nothing
            var untouched = new ExtrasFile();
            new OverlaySettings().Store(untouched);
            Assert.Empty(untouched.Settings);
        }

        [Fact]
        public void ShadowAndPlateAreOffByDefaultAndRoundTrip()
        {
            var d = OverlaySettings.From(new ExtrasFile());
            Assert.False(d.Shadow);
            Assert.False(d.Plate);
            Assert.Equal(0x000000, d.ColorPlate);
            Assert.Equal(60, d.PlateOpacityPercent);
            Assert.Equal(0.6, d.PlateOpacity, 3);

            var x = new ExtrasFile();
            new OverlaySettings { Shadow = true, Plate = true, ColorPlate = 0x112233, PlateOpacityPercent = 35 }.Store(x);
            var o = OverlaySettings.From(x);
            Assert.True(o.Shadow);
            Assert.True(o.Plate);
            Assert.Equal(0x112233, o.ColorPlate);
            Assert.Equal(35, o.PlateOpacityPercent);

            x.Settings["OverlayPlateOpacity"] = "1";
            Assert.Equal(10, OverlaySettings.From(x).PlateOpacityPercent);
            x.Settings["OverlayPlateOpacity"] = "400";
            Assert.Equal(100, OverlaySettings.From(x).PlateOpacityPercent);
        }

        [Fact]
        public void TheSeeThroughColorIsNextToTheOutlineColorButNotTheSame()
        {
            Assert.Equal(0x000001, OverlaySettings.ColorKeyFor(0x000000));
            Assert.Equal(0xFFFFFE, OverlaySettings.ColorKeyFor(0xFFFFFF));
            Assert.NotEqual(0x123456, OverlaySettings.ColorKeyFor(0x123456));
        }

        [Fact]
        public void BadValuesFallBackAndLimitsApply()
        {
            var x = new ExtrasFile();
            x.Settings["OverlayTextSize"] = "500";
            x.Settings["OverlayOpacity"] = "3";
            x.Settings["OverlayHotkeySeconds"] = "abc";
            x.Settings["OverlaySwitchSeconds"] = "99";
            x.Settings["OverlayColorGlobal"] = "red";
            var o = OverlaySettings.From(x);
            Assert.Equal(72, o.TextSize);
            Assert.Equal(20, o.OpacityPercent);
            Assert.Equal(2000, o.HotkeyMs);
            Assert.Equal(15000, o.SwitchMs);
            Assert.Equal(0x00BFFF, o.ColorGlobal);
        }

        [Theory]
        [InlineData("#00ff7f", true, 0x00FF7F)]
        [InlineData("ABCDEF", true, 0xABCDEF)]
        [InlineData("#12345", false, 0)]
        [InlineData("", false, 0)]
        [InlineData(null, false, 0)]
        public void ParseColor(string s, bool ok, int want)
        {
            int rgb;
            Assert.Equal(ok, OverlaySettings.TryParseColor(s, out rgb));
            if (ok)
                Assert.Equal(want, rgb);
        }
    }
}
