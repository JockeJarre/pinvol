using System;
using System.Linq;
using System.Text;
using PinVol.Core;
using Xunit;

namespace PinVol.Tests
{
    public class UpdateTests
    {
        const string Listing = @"[
 {""name"":""PinVol-Ltek-2026.12.25.1.zip"",""path"":""PinVol-Ltek-2026.12.25.1.zip"",""sha"":""aaa"",""size"":10,""download_url"":""https://raw.githubusercontent.com/Ltek/pinvol/release-files/PinVol-Ltek-2026.12.25.1.zip"",""type"":""file""},
 {""name"":""PinVol-Ltek-2026.12.25.10.zip"",""path"":""x"",""sha"":""ccc"",""size"":30,""download_url"":""https://raw.githubusercontent.com/Ltek/pinvol/release-files/PinVol-Ltek-2026.12.25.10.zip"",""type"":""file""},
 {""name"":""PinVol-Ltek-2026.12.25.2.zip"",""path"":""x"",""sha"":""bbb"",""size"":20,""download_url"":""https://raw.githubusercontent.com/Ltek/pinvol/release-files/PinVol-Ltek-2026.12.25.2.zip"",""type"":""file""},
 {""name"":""PinVol-Ltek-latest.zip"",""path"":""x"",""sha"":""ddd"",""size"":30,""download_url"":""https://raw.githubusercontent.com/Ltek/pinvol/release-files/PinVol-Ltek-latest.zip"",""type"":""file""},
 {""name"":""PinVol-Ltek-2099.01.01.1.zip"",""path"":""x"",""sha"":""eee"",""size"":1,""download_url"":""https://evil.example.com/PinVol-Ltek-2099.01.01.1.zip"",""type"":""file""},
 {""name"":""README.md"",""path"":""README.md"",""sha"":""fff"",""size"":1,""download_url"":""https://raw.githubusercontent.com/Ltek/pinvol/release-files/README.md"",""type"":""file""}
]";

        [Fact]
        public void NewestNumericallyAndOnlyFromOurBranch()
        {
            var r = Updates.Newest(Updates.ParseListing(Listing));
            Assert.Equal("2026.12.25.10", r.Version);
            Assert.Equal("ccc", r.GitSha);
            Assert.Equal(30, r.Size);
        }

        [Fact]
        public void NewerThan()
        {
            Assert.Equal("2026.12.25.10", Updates.NewerThan(Listing, "2026.12.25.2").Version);
            Assert.Null(Updates.NewerThan(Listing, "2026.12.25.10"));
            Assert.Null(Updates.NewerThan(Listing, "2026.12.26.1"));
            Assert.Null(Updates.NewerThan("[]", "2026.12.25.1"));
        }

        [Fact]
        public void Compare()
        {
            Assert.True(Updates.Compare("2026.12.25.10", "2026.12.25.9") > 0);
            Assert.True(Updates.Compare("2026.12.26.1", "2026.12.25.99") > 0);
            Assert.Equal(0, Updates.Compare("2026.12.25.2", "v2026.12.25.2"));
            Assert.True(Updates.Compare("2.3", "2026.12.25.1") < 0);
        }

        [Fact]
        public void GitBlobShaMatchesGit()
        {
            // `printf 'hello\n' | git hash-object --stdin`
            Assert.Equal("ce013625030ba8dba906f756967f9e9ca394464a", Updates.GitBlobSha(Encoding.ASCII.GetBytes("hello\n")));
            Assert.Equal("e69de29bb2d1d6434b8b29ae775ad8c2e48c5391", Updates.GitBlobSha(new byte[0]));
        }
    }
}
