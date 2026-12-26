using System;
using System.IO;
using PinVol.Core;
using Xunit;

namespace PinVol.Tests
{
    public class PluginStatusTests
    {
        [Theory]
        [InlineData("[Plugin.PinVolLink]\r\nEnable = 1\r\n", true)]
        [InlineData("[plugin.pinvollink]\nenable=true\n", true)]
        [InlineData("[Plugin.PinVolLink]\nEnable = 0\n", false)]
        [InlineData("[Plugin.MediaLoop]\nEnable = 1\n[Plugin.PinVolLink]\n", false)]
        [InlineData("[Plugin.PinVolLink]\n[Other]\nEnable = 1\n", false)]
        [InlineData("", false)]
        public void IsEnabled(string text, bool on)
        {
            Assert.Equal(on, PluginStatus.IsEnabled(text));
        }

        [Fact]
        public void VersionFromCfg()
        {
            Assert.Equal("2026.12.26.12", PluginStatus.VersionFromCfg("[configuration]\nid = \"PinVolLink\"\nversion = \"2026.12.26.12\"\n"));
            Assert.Null(PluginStatus.VersionFromCfg("[configuration]\n"));
        }

        [Fact]
        public void ReadFolders()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "pvps-" + Guid.NewGuid());
            try
            {
                string v108 = Path.Combine(tmp, "VisualPinball"), v109 = Path.Combine(tmp, "VPinballX"), app = Path.Combine(tmp, "AppData");
                Directory.CreateDirectory(Path.Combine(v109, "plugins"));
                File.WriteAllText(Path.Combine(v109, "VPinballX_BGFX64.exe"), "x");
                Directory.CreateDirectory(Path.Combine(v109, "Settings", "10.9"));
                File.WriteAllText(Path.Combine(v109, "Settings", "10.9", "VPinballX.ini"), "[Player]\n");
                Directory.CreateDirectory(Path.Combine(app, "VPinballX", "10.9"));
                File.WriteAllText(Path.Combine(app, "VPinballX", "10.9", "VPinballX.ini"), "[Plugin.PinVolLink]\nEnable = 1\n");

                var s = PluginStatus.Read(new[] { v108, v109 }, app);       // v108 isn't there: skipped
                Assert.Equal(v109, s.VpxFolder);
                Assert.False(s.Installed);
                Assert.Single(s.IniOn);
                Assert.Single(s.IniOff);
                Assert.False(s.On);

                Directory.CreateDirectory(Path.Combine(v109, "plugins", "pinvollink"));
                File.WriteAllText(Path.Combine(v109, "plugins", "pinvollink", "plugin.cfg"), "version = \"2026.12.26.12\"\n");
                File.WriteAllText(Path.Combine(v109, "Settings", "10.9", "VPinballX.ini"), "[Plugin.PinVolLink]\nEnable = 1\n");
                s = PluginStatus.Read(new[] { v109 }, app);
                Assert.True(s.Installed);
                Assert.Equal("2026.12.26.12", s.Version);
                Assert.True(s.On);

                Assert.Null(PluginStatus.Read(new[] { v108, "" }, app).VpxFolder);
            }
            finally { Directory.Delete(tmp, true); }
        }
    }
}
