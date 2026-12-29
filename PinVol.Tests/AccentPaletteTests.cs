using PinVol.Core;
using Xunit;

namespace PinVol.Tests
{
    public class AccentPaletteTests
    {
        [Theory]
        [InlineData(0x0078D7)]      // Windows blue
        [InlineData(0xFFB900)]      // yellow
        [InlineData(0xE81123)]      // red
        [InlineData(0x00CC6A)]      // green
        [InlineData(0xFFFFFF)]      // white
        [InlineData(0x000000)]      // black
        [InlineData(0x767676)]      // grey
        public void TextIsReadableOnWhiteAndOnThePage(int accent)
        {
            var p = AccentPalette.From(accent);
            Assert.True(AccentPalette.Contrast(p.AccentText, 0xFFFFFF) >= 4.5, "on white");
            Assert.True(AccentPalette.Contrast(p.AccentText, p.PageBack) >= 4.5, "on the page");
            Assert.True(AccentPalette.Contrast(p.TabIdleText, p.TabIdleBack) >= 7, "idle tab");
        }

        [Theory]
        [InlineData(0x0078D7)]
        [InlineData(0xFFB900)]
        [InlineData(0xE81123)]
        public void PageIsDistinctFromTheFormGrey(int accent)
        {
            var p = AccentPalette.From(accent);
            Assert.NotEqual(0xF0F0F0, p.PageBack);
            Assert.NotEqual(p.PageBack, p.CardBack);
            Assert.NotEqual(p.TabIdleBack, p.TabSelBack);
            Assert.NotEqual(0xF0F0F0, p.TabIdleBack);
        }

        [Fact]
        public void Mix()
        {
            Assert.Equal(0xFFFFFF, AccentPalette.Mix(0xFFFFFF, 0x000000, 0));
            Assert.Equal(0x000000, AccentPalette.Mix(0xFFFFFF, 0x000000, 1));
            Assert.Equal(0x808080, AccentPalette.Mix(0xFFFFFF, 0x000000, 0.5));
        }

        [Fact]
        public void RegistryValues()
        {
            // 0xAABBGGRR: Windows blue 0078D7 is stored as FFD77800
            Assert.Equal(0x0078D7, AccentPalette.FromAbgr(0xFFD77800u));
            Assert.Equal(0x0078D7, AccentPalette.FromArgb(0xC40078D7u));
        }
    }
}
