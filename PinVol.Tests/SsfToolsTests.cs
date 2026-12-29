using System.Collections.Generic;
using PinVol.Core;
using Xunit;

namespace PinVol.Tests
{
    public class SsfToolsTests
    {
        [Fact]
        public void WithoutOptionsTheFileIsAsBefore()
        {
            string want = "# Updated by PinVol Automatically -- do not edit\r\nStage: post-mix\r\nChannel: L R\r\nPreamp: 4 DB\r\n"
                + "Channel: RL RR\r\nPreamp: -2 DB\r\nChannel: SL SR\r\nPreamp: 0 DB\r\nChannel: all\r\n";
            Assert.Equal(want, SsfFile.Build(4, -2, 0, new SsfOptions()));
        }

        [Fact]
        public void ClippingProtectionLowersAllByTheLargestBoost()
        {
            string t = SsfFile.Build(4, 10, -2, new SsfOptions { ClippingProtection = true });
            Assert.Contains("Channel: L R\r\nPreamp: -6 DB", t);
            Assert.Contains("Channel: RL RR\r\nPreamp: 0 DB", t);
            Assert.Contains("Channel: SL SR\r\nPreamp: -12 DB", t);
            Assert.Contains("Preamp: -2 DB", SsfFile.Build(-2, -3, -4, new SsfOptions { ClippingProtection = true }));
        }

        [Fact]
        public void LowCutsAndSwap()
        {
            string t = SsfFile.Build(0, 0, 0, new SsfOptions { LowCutFront = 80, JacksSwapped = true });
            Assert.Contains("Channel: RL RR\r\nFilter: ON HP Fc 80 Hz\r\nPreamp", t);
            Assert.DoesNotContain("Channel: L R\r\nFilter", t);
            Assert.EndsWith("Channel: all\r\nCopy: SL=RL SR=RR RL=SL RR=SR\r\n", t);
        }

        [Fact]
        public void FindsTheInclude()
        {
            Assert.True(ApoConfig.Includes("Preamp: -1 dB\r\nInclude: pinvolssf.txt\r\n", SsfFile.Name, null));
            Assert.False(ApoConfig.Includes("# Include: PinVolSSF.txt\r\nInclude: other.txt", SsfFile.Name, n => null));
            var files = new Dictionary<string, string> { { "a.txt", "Include: a.txt\nInclude: C:\\x\\PinVolSSF.txt" } };
            Assert.True(ApoConfig.Includes("Include: a.txt", SsfFile.Name, n => files.ContainsKey(n) ? files[n] : null));
        }

        [Fact]
        public void TheAdditionResetsADeviceSelection()
        {
            Assert.Equal("\r\nInclude: PinVolSSF.txt\r\n", ApoConfig.Addition("Preamp: 0 dB", SsfFile.Name));
            Assert.Equal("Device: all\r\nInclude: PinVolSSF.txt\r\n", ApoConfig.Addition("Device: Headset\r\nPreamp: 1 dB\r\n", SsfFile.Name));
        }

        [Fact]
        public void ApoStates()
        {
            var fx = new Dictionary<string, object> { { "{d},2", "{EC1CC9CE-FAED-4822-828A-82A81A6F018F}" } };
            Assert.Equal(ApoState.NotInstalled, ApoHealth.State(false, true, fx, true));
            Assert.Equal(ApoState.NotOnDevice, ApoHealth.State(true, true, null, true));
            Assert.Equal(ApoState.NotIncluded, ApoHealth.State(true, true, fx, false));
            Assert.Equal(ApoState.Active, ApoHealth.State(true, true, fx, true));
            Assert.Equal(ApoState.Active, ApoHealth.State(true, false, null, true));
            fx[ApoHealth.EnhancementsOffValue] = 1;
            Assert.Equal(ApoState.EnhancementsOff, ApoHealth.State(true, true, fx, true));
        }

        [Fact]
        public void GuardedPrograms()
        {
            Assert.True(MixerGuard.IsGuarded("VPinballX_BGFX64"));
            Assert.True(MixerGuard.IsGuarded("Future Pinball"));
            Assert.False(MixerGuard.IsGuarded("PinUpPlayer"));
        }

        [Fact]
        public void VpxKeysDefaultsAndChanges()
        {
            var used = VpxKeys.Used("");
            Assert.Equal("Left Flipper", used[0xA0]);
            Assert.Equal("VPX Volume Down", used[0xBD]);
            Assert.False(used.ContainsKey(0x70));

            // flipper moved to F1 (or a joystick), Start to a combination
            used = VpxKeys.Used("[Input]\r\nMapping.LeftFlipper = Key;58 | SDL_x;3\r\nMapping.Start = Key;224 & Key;4\r\n[Player]\r\nMapping.Tilt = Key;59\r\n");
            Assert.Equal("Left Flipper", used[0x70]);
            Assert.False(used.ContainsKey('1'));
            Assert.Equal("Tilt", used['T']);
            Assert.False(used.ContainsKey(0x71));
        }
    }
}
