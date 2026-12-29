using System;
using System.IO;
using System.IO.Compression;
using PinVol.Core;
using Xunit;

namespace PinVol.Tests
{
    public class SettingsArchiveTests
    {
        static string NewFolder()
        {
            string d = Path.Combine(Path.GetTempPath(), "pvsa-" + Guid.NewGuid());
            Directory.CreateDirectory(d);
            return d;
        }

        [Fact]
        public void RoundTripAndBackup()
        {
            string a = NewFolder(), b = NewFolder();
            try
            {
                File.WriteAllText(Path.Combine(a, "PinVolTables.ini"), "tables");
                File.WriteAllText(Path.Combine(a, "PinVolExtras.ini"), "extras");
                File.WriteAllText(Path.Combine(a, "other.txt"), "no");
                string zip = Path.Combine(a, "s.zip");
                Assert.Equal(2, SettingsArchive.Export(a, zip).Count);

                File.WriteAllText(Path.Combine(b, "PinVolTables.ini"), "old");
                File.WriteAllText(Path.Combine(b, "PinVolVol.ini"), "kept");
                SettingsArchive.Apply(b, SettingsArchive.Read(zip), Path.Combine(b, "_previous"));
                Assert.Equal("tables", File.ReadAllText(Path.Combine(b, "PinVolTables.ini")));
                Assert.Equal("extras", File.ReadAllText(Path.Combine(b, "PinVolExtras.ini")));
                Assert.Equal("kept", File.ReadAllText(Path.Combine(b, "PinVolVol.ini")));
                Assert.Equal("old", File.ReadAllText(Path.Combine(b, "_previous", "PinVolTables.ini")));
                Assert.False(File.Exists(Path.Combine(b, "other.txt")));
            }
            finally
            {
                Directory.Delete(a, true);
                Directory.Delete(b, true);
            }
        }

        [Fact]
        public void OtherZipsAreRefusedAndPathsIgnored()
        {
            string a = NewFolder();
            try
            {
                string zip = Path.Combine(a, "x.zip");
                using (var z = new ZipArchive(File.Create(zip), ZipArchiveMode.Create))
                {
                    z.CreateEntry("../PinVolTables.ini");
                    z.CreateEntry("sub/PinVolVol.ini");
                }
                Assert.Throws<InvalidDataException>(() => SettingsArchive.Read(zip));
            }
            finally { Directory.Delete(a, true); }
        }
    }
}
