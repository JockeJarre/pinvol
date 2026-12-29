using PinVol.Core;
using Xunit;

namespace PinVol.Tests
{
    public class ThemeChoiceTests
    {
        [Theory]
        [InlineData(null, true, false, false)]
        [InlineData(null, false, false, true)]
        [InlineData("dark", true, false, true)]
        [InlineData("Light", false, false, false)]
        [InlineData("nonsense", false, false, true)]
        [InlineData("Dark", false, true, false)]
        public void Dark(string choice, bool appsLight, bool highContrast, bool want)
        {
            Assert.Equal(want, ThemeChoice.Dark(choice, appsLight, highContrast));
        }

        [Theory]
        [InlineData(0x0078D7)]
        [InlineData(0x000000)]
        [InlineData(0x4C4A48)]
        [InlineData(0xFFB900)]
        public void DarkPaletteIsReadable(int accent)
        {
            var p = AccentPalette.From(accent, true);
            Assert.True(AccentPalette.Contrast(p.AccentText, p.CardBack) >= 4.5);
            Assert.True(AccentPalette.Contrast(p.AccentText, p.PageBack) >= 4.5);
            Assert.True(AccentPalette.Contrast(p.TabIdleText, p.TabIdleBack) >= 7);
            Assert.True(AccentPalette.Contrast(p.SelText, p.AccentText) >= 4.5);
        }
    }
}
