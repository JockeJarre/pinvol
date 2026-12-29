using System;
using System.Collections.Generic;
using System.Linq;
using PinVol.Core;
using Xunit;

namespace PinVol.Tests
{
    public class TableKeyTests
    {
        [Theory]
        [InlineData(@"C:\vPinball\VisualPinball\Tables\TRON_NEON-3.0.vpx", "VP.TRON_NEON-3.0")]
        [InlineData(@"C:\Tables\Batman [The Dark Knight] (Stern 2008).vpx", "VP.Batman [The Dark Knight] (Stern 2008)")]
        [InlineData(@"C:\Tables\JP's Avengers Classic LE (Stern - 2012) v5_VPX8.vpx", "VP.JP's Avengers Classic LE (Stern - 2012) v5_VPX8")]
        [InlineData(@"C:\Tables\Wuthering Waves (2026)  v1.02.VPX", "VP.Wuthering Waves (2026)  v1.02")]
        [InlineData(@"C:\Tables\Odd Name [x].vpx", "VP.Odd Name [x")]           // trailing ']' goes, as VPX's title match does
        [InlineData(@"C:\Tables\Starred*.vpx", "VP.Starred")]
        [InlineData("/mnt/tables/Linux Table.vpx", "VP.Linux Table")]
        [InlineData("\"C:\\Tables\\Quoted.vpx\"", "VP.Quoted")]
        [InlineData(@"C:\FP\Tables\Rocky.fpt", "FP.Rocky")]
        [InlineData("NoFolder.vpx", "VP.NoFolder")]
        [InlineData(@"C:\Tables\Diablo 2 (ChuckRibbits Original 2026) 1.1.vpx", "VP.Diablo 2 (ChuckRibbits Original 2026) 1.1")]
        public void FromPath(string path, string key)
        {
            Assert.Equal(key, TableKey.FromPath(path));
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData(null)]
        [InlineData(@"C:\Tables\")]
        [InlineData(@"C:\Tables\].vpx")]
        public void FromPathEmpty(string path)
        {
            Assert.Null(TableKey.FromPath(path));
        }

        [Fact]
        public void IsTable()
        {
            Assert.True(TableKey.IsTable("VP.x"));
            Assert.True(TableKey.IsTable("FP.x"));
            Assert.False(TableKey.IsTable("System"));
            Assert.False(TableKey.IsTable("Visual Pinball"));
            Assert.False(TableKey.IsTable("PinUP Popper"));
        }

        [Fact]
        public void NotResponding()
        {
            Assert.Equal("Visual Pinball - [Transformers MarcadeMod*]",
                TableKey.StripNotResponding("Visual Pinball - [Transformers MarcadeMod*] (Not Responding)"));
            Assert.Equal("Visual Pinball - [x]", TableKey.StripNotResponding("Visual Pinball - [x]"));
        }
    }

    public class TableMessageTests
    {
        [Fact]
        public void StartFull()
        {
            var m = TableMessage.Parse(@"table start 4242|C:\Tables\Dark (1986).vpx|Dark (Williams 1986)");
            Assert.Equal(TableMessageKind.Start, m.Kind);
            Assert.Equal(4242, m.Pid);
            Assert.Equal(@"C:\Tables\Dark (1986).vpx", m.Path);
            Assert.Equal("Dark (Williams 1986)", m.Title);
        }

        [Fact]
        public void StartNoPidNoTitle()
        {
            var m = TableMessage.Parse(@"table start |C:\Tables\Dark.vpx|");
            Assert.Equal(TableMessageKind.Start, m.Kind);
            Assert.Null(m.Pid);
            Assert.Equal("", m.Title);
            m = TableMessage.Parse(@"table start |C:\Tables\Dark.vpx");
            Assert.Equal(TableMessageKind.Start, m.Kind);
            Assert.Equal("", m.Title);
        }

        [Fact]
        public void TitleMayHoldBars()
        {
            var m = TableMessage.Parse(@"table start 1|C:\T\a.vpx|A | B");
            Assert.Equal("A | B", m.Title);
        }

        [Fact]
        public void TrailingNulAndNewline()
        {
            var m = TableMessage.Parse("table start 7|C:\\T\\a.vpx|A\0");
            Assert.Equal("A", m.Title);
            m = TableMessage.Parse("table end 7\r\n");
            Assert.Equal(TableMessageKind.End, m.Kind);
            Assert.Equal(7, m.Pid);
        }

        [Fact]
        public void End()
        {
            Assert.Equal(TableMessageKind.End, TableMessage.Parse("table end").Kind);
            Assert.Null(TableMessage.Parse("table end ").Pid);
            Assert.Equal(12, TableMessage.Parse("table end 12").Pid);
        }

        [Fact]
        public void Reload()
        {
            Assert.Equal(TableMessageKind.Reload, TableMessage.Parse("reload").Kind);
            Assert.Equal(TableMessageKind.Reload, TableMessage.Parse("Reload\0").Kind);
        }

        [Fact]
        public void Quit()
        {
            Assert.Equal(TableMessageKind.Quit, TableMessage.Parse("quit").Kind);
            Assert.Null(TableMessage.Parse("quit now"));
        }

        [Theory]
        [InlineData("table start")]
        [InlineData("table start 12")]
        [InlineData("table start abc|C:\\a.vpx|x")]
        [InlineData("table start -3|C:\\a.vpx|x")]
        [InlineData("table start 1||title")]
        [InlineData("table start 1|C:\\Tables\\|x")]
        [InlineData("table end x")]
        [InlineData("table stop 1")]
        [InlineData("table")]
        public void Broken(string text)
        {
            var m = TableMessage.Parse(text);
            Assert.NotNull(m);
            Assert.Equal(TableMessageKind.Invalid, m.Kind);
            Assert.False(string.IsNullOrEmpty(m.Error));
        }

        [Theory]
        [InlineData("game C:\\x.vpx|X")]
        [InlineData("PinballY Select x\ny")]
        [InlineData("PinballY SelectNone")]
        [InlineData("nop")]
        [InlineData("tables start")]
        [InlineData("")]
        [InlineData(null)]
        public void NotOurs(string text)
        {
            Assert.Null(TableMessage.Parse(text));
        }

        [Fact]
        public void BuildersRoundTrip()
        {
            var m = TableMessage.Parse(TableMessage.StartText(99, @"C:\T\b.vpx", "B"));
            Assert.Equal(99, m.Pid);
            Assert.Equal("B", m.Title);
            Assert.Equal("table start |C:\\T\\b.vpx|", TableMessage.StartText(null, @"C:\T\b.vpx", null));
            Assert.Equal("table end 99", TableMessage.EndText(99));
            Assert.Equal("table end", TableMessage.EndText(null));
        }
    }

    public class TableSessionTests
    {
        static readonly DateTime T0 = new DateTime(2026, 12, 25, 20, 0, 0);

        [Fact]
        public void StartRepeatEnd()
        {
            var s = new TableSession();
            Assert.Equal(SessionChange.Started, s.Start(10, @"C:\T\A.vpx", "A", T0));
            Assert.Equal("VP.A", s.Current.Key);
            Assert.Equal(SessionChange.Repeated, s.Start(10, @"C:\T\A.vpx", "A", T0.AddSeconds(5)));
            Assert.Equal(SessionChange.Repeated, s.Start(null, @"C:\T\A.vpx", "", T0.AddSeconds(10)));
            Assert.Equal("A", s.Current.Title);
            Assert.Equal(SessionChange.Ended, s.End(10, T0.AddSeconds(20)));
            Assert.Null(s.Current);
            Assert.Equal(SessionChange.None, s.End(10, T0.AddSeconds(21)));
        }

        [Fact]
        public void OtherTableStarts()
        {
            var s = new TableSession();
            s.Start(10, @"C:\T\A.vpx", "", T0);
            Assert.Equal(SessionChange.Started, s.Start(11, @"C:\T\B.vpx", "", T0.AddSeconds(1)));
            Assert.Equal("VP.B", s.Current.Key);
            // the old VPX's late end doesn't end B
            Assert.Equal(SessionChange.None, s.End(10, T0.AddSeconds(2)));
            Assert.Equal("VP.B", s.Current.Key);
        }

        [Fact]
        public void SameTableNewProcessIsANewStart()
        {
            var s = new TableSession();
            s.Start(10, @"C:\T\A.vpx", "", T0);
            Assert.Equal(SessionChange.Started, s.Start(11, @"C:\T\A.vpx", "", T0.AddSeconds(30)));
            Assert.Equal(11, s.Current.Pid);
        }

        [Fact]
        public void PidLearnedFromRepeat()
        {
            var s = new TableSession();
            s.Start(null, @"C:\T\A.vpx", "", T0);
            s.Start(10, @"C:\T\A.vpx", "", T0.AddSeconds(5));
            Assert.Equal(10, s.Current.Pid);
        }

        [Fact]
        public void ProcessGone()
        {
            var s = new TableSession();
            s.Start(10, @"C:\T\A.vpx", "", T0);
            bool alive = true;
            Assert.Equal(SessionChange.None, s.Tick(T0.AddSeconds(1), pid => alive, () => true));
            alive = false;
            Assert.Equal(SessionChange.Ended, s.Tick(T0.AddSeconds(2), pid => alive, () => true));
            Assert.Contains("10", s.LastEndReason);
        }

        [Fact]
        public void NoPidWaitsForVpxToBeGoneFiveSeconds()
        {
            var s = new TableSession();
            s.Start(null, @"C:\T\A.vpx", "", T0);
            bool vpx = true;
            Assert.Equal(SessionChange.None, s.Tick(T0.AddSeconds(1), p => false, () => vpx));
            vpx = false;
            Assert.Equal(SessionChange.None, s.Tick(T0.AddSeconds(2), p => false, () => vpx));
            Assert.Equal(SessionChange.None, s.Tick(T0.AddSeconds(6), p => false, () => vpx));
            // VPX back (a restart): the wait starts over
            vpx = true;
            Assert.Equal(SessionChange.None, s.Tick(T0.AddSeconds(6.5), p => false, () => vpx));
            vpx = false;
            Assert.Equal(SessionChange.None, s.Tick(T0.AddSeconds(7), p => false, () => vpx));
            Assert.Equal(SessionChange.Ended, s.Tick(T0.AddSeconds(12), p => false, () => vpx));
        }

        [Fact]
        public void EndWithoutPidEndsAnyTable()
        {
            var s = new TableSession();
            s.Start(10, @"C:\T\A.vpx", "", T0);
            Assert.Equal(SessionChange.Ended, s.End(null, T0));
        }

        [Fact]
        public void NoPidFpTableLivesWhileItsProcessRuns()
        {
            var s = new TableSession();
            s.Start(null, @"C:\T\Fish.fpt", "", T0);
            var asked = new System.Collections.Generic.List<string>();
            bool running = true;
            Func<string, bool> any = k => { asked.Add(k); return running; };
            Assert.Equal(SessionChange.None, s.Tick(T0.AddSeconds(10), p => false, any));
            Assert.Equal("FP.Fish", asked[0]);
            running = false;
            Assert.Equal(SessionChange.None, s.Tick(T0.AddSeconds(11), p => false, any));
            Assert.Equal(SessionChange.Ended, s.Tick(T0.AddSeconds(17), p => false, any));
        }

        [Fact]
        public void ProcessNamesFollowTheKey()
        {
            Assert.Equal(new[] { "VPinball" }, TableKey.ProcessNamesFor("VP.A"));
            Assert.Equal(new[] { "FPLoader", "Future Pinball" }, TableKey.ProcessNamesFor("FP.A"));
            Assert.Equal(new[] { "VPinball" }, TableKey.ProcessNamesFor(null));
        }

        [Fact]
        public void ReplacedNameIsTheSameTableForTheSameProcess()
        {
            // the plugin sent the real name first, then VPX's '_' spelling
            var s = new TableSession();
            Assert.Equal(SessionChange.Started, s.Start(10, "C:\\T\\Caf\u00e9.vpx", "", T0));
            Assert.Equal(SessionChange.Repeated, s.Start(10, "C:\\T\\Caf_.vpx", "", T0.AddSeconds(5)));
            Assert.Equal("VP.Caf\u00e9", s.Current.Key);

            // the other way round: the real name wins
            s = new TableSession();
            s.Start(10, "C:\\T\\Caf_.vpx", "", T0);
            Assert.Equal(SessionChange.Repeated, s.Start(10, "C:\\T\\Caf\u00e9.vpx", "", T0.AddSeconds(5)));
            Assert.Equal("VP.Caf\u00e9", s.Current.Key);
            Assert.Equal("C:\\T\\Caf\u00e9.vpx", s.Current.Path);
        }

        [Fact]
        public void ReplacedNameNeedsTheSameKnownProcess()
        {
            var s = new TableSession();
            s.Start(10, "C:\\T\\Caf\u00e9.vpx", "", T0);
            Assert.Equal(SessionChange.Started, s.Start(11, "C:\\T\\Caf_.vpx", "", T0.AddSeconds(5)));
            s = new TableSession();
            s.Start(null, "C:\\T\\Caf\u00e9.vpx", "", T0);
            Assert.Equal(SessionChange.Started, s.Start(null, "C:\\T\\Caf_.vpx", "", T0.AddSeconds(5)));
        }

        [Theory]
        [InlineData("VP.Caf\u00e9", "VP.Caf_", true)]
        [InlineData("VP.Caf\u00e9", "VP.CAF?", true)]
        [InlineData("VP.A\U0001F600B", "VP.A_B", true)]
        [InlineData("VP.A\U0001F600B", "VP.A__B", false)]
        [InlineData("VP.axb", "VP.a_b", false)]
        [InlineData("VP.a_b", "VP.a_b", true)]
        [InlineData("VP.Caf\u00e9", "VP.Cas_", false)]
        [InlineData("VP.Caf\u00e9", "VP.Caf", false)]
        public void SameModuloReplacement(string real, string replaced, bool want)
        {
            Assert.Equal(want, TableKey.SameModuloReplacement(real, replaced));
        }

        [Fact]
        public void DisplayName()
        {
            var s = new TableSession();
            s.Start(10, @"C:\T\Dark (1986).vpx", "", T0);
            Assert.Equal("Dark (1986)", s.Current.DisplayName);
            s.Start(10, @"C:\T\Dark (1986).vpx", "Dark", T0);
            Assert.Equal("Dark", s.Current.DisplayName);
        }
    }
}
