using System;
using System.Collections.Generic;
using System.Linq;
using PinVol.Core;
using Xunit;

namespace PinVol.Tests
{
    public class TablesFileTests
    {
        // Made-up data in the cabinet file's shape (the real file stays private)
        static readonly string[] Sample =
        {
            "# PinVol volume levels list",
            "# Saved 12/25/2026 7:54:42 AM",
            "",
            "System\t20\t20\t4\t0\t0",
            "Visual Pinball\t16\t20\t0\t0\t0",
            "VP.Some Table*] (Not Responding)\t20\t20\t0\t0\t0",
            "PinUP Popper\t12\t20\t0\t0\t0",
            "VP.Batman [The Dark Knight] (Stern 2008)\t16\t20\t0\t0\t0",
            "VP.Old One Level Table\t35",
            "VP.Two Levels\t40\t30",
            "VP.Five Columns\t40\t30\t1\t2",
            "VP.Gains\t25\t25\t-3\t2\t-1",
            "VP.Bad\tx\t20",
            "garbage line",
            "VP.Gains\t26\t25\t-3\t2\t-1",
        };

        List<KeyValuePair<string, TableLevel>> Parse(List<int> errors = null)
        {
            return TablesFile.Parse(Sample, (n, m) => { if (errors != null) errors.Add(n); });
        }

        [Fact]
        public void ReadsEveryGoodLine()
        {
            var errors = new List<int>();
            var e = Parse(errors);
            Assert.Equal(new[] { "System", "Visual Pinball", "VP.Some Table*] (Not Responding)", "PinUP Popper",
                "VP.Batman [The Dark Knight] (Stern 2008)", "VP.Old One Level Table", "VP.Two Levels", "VP.Five Columns", "VP.Gains" },
                e.Select(p => p.Key).ToArray());
            Assert.Equal(new[] { 13, 14 }, errors.ToArray());
        }

        [Fact]
        public void OneLevelLineIsKept()
        {
            var v = Parse().Single(p => p.Key == "VP.Old One Level Table").Value;
            Assert.Equal(0.35f, v.Primary, 3);
            Assert.Equal(0.35f, v.Secondary, 3);
            Assert.Equal(0, v.SSFBG);
        }

        [Fact]
        public void SsfNeedsAllThreeColumns()
        {
            var v = Parse().Single(p => p.Key == "VP.Five Columns").Value;
            Assert.Equal(0, v.SSFBG);
            var g = Parse().Single(p => p.Key == "VP.Gains").Value;
            Assert.Equal(-3, g.SSFBG);
            Assert.Equal(2, g.SSFRS);
            Assert.Equal(-1, g.SSFFS);
        }

        [Fact]
        public void LastLineWinsFirstPositionKept()
        {
            var e = Parse();
            Assert.Equal(0.26f, e.Single(p => p.Key == "VP.Gains").Value.Primary, 3);
            Assert.Equal("VP.Gains", e.Last().Key);
        }

        [Fact]
        public void FormatRoundTrips()
        {
            var e = Parse();
            var lines = TablesFile.Format(e, new DateTime(2026, 12, 25));
            Assert.StartsWith("# PinVol volume levels list", lines[0]);
            Assert.Equal("System\t20\t20\t4\t0\t0", lines[3]);
            Assert.Equal("VP.Old One Level Table\t35\t35\t0\t0\t0", lines.Single(l => l.StartsWith("VP.Old")));
            var again = TablesFile.Parse(lines, null);
            Assert.Equal(e.Count, again.Count);
            for (int i = 0; i < e.Count; ++i)
            {
                Assert.Equal(e[i].Key, again[i].Key);
                Assert.True(e[i].Value.SameAs(again[i].Value));
            }
        }

        [Fact]
        public void ReadsGermanDecimalGains()
        {
            var e = TablesFile.Parse(new[] { "VP.X\t20\t20\t-1,0\t2.0\t0" }, null);
            Assert.Equal(-1, e[0].Value.SSFBG);
            Assert.Equal(2, e[0].Value.SSFRS);
        }

        [Fact]
        public void CrLfLines()
        {
            var e = TablesFile.Parse(new[] { "VP.X\t20\t20\t0\t0\t0\r" }, null);
            Assert.Equal(0, e[0].Value.SSFFS);
        }
    }

    public class MergeTests
    {
        static KeyValuePair<string, TableLevel> E(string k, int p) { return new KeyValuePair<string, TableLevel>(k, new TableLevel(p / 100f, p / 100f)); }

        [Fact]
        public void StudioEditAndOurEditBothKept()
        {
            // the file: VPin Studio changed B and deleted C and added D since PinVol read it
            var file = new List<KeyValuePair<string, TableLevel>> { E("A", 20), E("B", 55), E("D", 30) };
            var ours = new Dictionary<string, TableLevel> { { "A", new TableLevel(0.25f, 0.25f) }, { "B", new TableLevel(0.20f, 0.20f) }, { "C", new TableLevel(0.20f, 0.20f) }, { "E", new TableLevel(0.40f, 0.40f) } };
            var changed = new HashSet<string> { "A", "E" };     // PinVol changed A and added E

            var m = TablesFile.Merge(file, ours, changed);
            Assert.Equal(new[] { "A", "B", "D", "E" }, m.Select(p => p.Key).ToArray());
            Assert.Equal(0.25f, m[0].Value.Primary, 3);   // ours
            Assert.Equal(0.55f, m[1].Value.Primary, 3);   // Studio's
            Assert.Equal(0.30f, m[2].Value.Primary, 3);   // Studio's new one
            Assert.Equal(0.40f, m[3].Value.Primary, 3);   // our new one
        }

        [Fact]
        public void DeletedButChangedByUsComesBack()
        {
            var file = new List<KeyValuePair<string, TableLevel>> { E("A", 20) };
            var ours = new Dictionary<string, TableLevel> { { "A", new TableLevel(0.2f, 0.2f) }, { "C", new TableLevel(0.33f, 0.33f) } };
            var m = TablesFile.Merge(file, ours, new HashSet<string> { "C" });
            Assert.Equal(new[] { "A", "C" }, m.Select(p => p.Key).ToArray());
        }

        [Fact]
        public void NothingChangedMeansTheFile()
        {
            var file = new List<KeyValuePair<string, TableLevel>> { E("A", 20), E("B", 30) };
            var ours = new Dictionary<string, TableLevel> { { "A", new TableLevel(0.9f, 0.9f) } };
            var m = TablesFile.Merge(file, ours, new HashSet<string>());
            Assert.Equal(0.20f, m[0].Value.Primary, 3);
            Assert.Equal(2, m.Count);
        }
    }

    public class ExtrasFileTests
    {
        [Fact]
        public void RoundTrip()
        {
            var x = new ExtrasFile();
            x.Set(ExtrasFile.FadeMs, 400);
            x.Set(ExtrasFile.NightSchedule, true);
            x.Set(ExtrasFile.NightFrom, new TimeSpan(22, 0, 0));
            x.Set(ExtrasFile.NightTo, new TimeSpan(7, 30, 0));
            x.Table("VP.A").Source = LevelSource.Measured;
            x.Table("VP.A").Native = -17.25;
            x.Table("VP.A").MeasuredAt = new DateTime(2026, 12, 25, 21, 5, 0);
            x.Table("VP.B [x]").Source = LevelSource.Manual;
            x.Table("VP.C").Source = LevelSource.New;
            x.Curve.Add(0.2f, -20.5f);
            x.Curve.Add(1.0f, 0f);

            var lines = x.Format(new DateTime(2026, 12, 25));
            var y = ExtrasFile.Parse(lines, (n, m) => Assert.Fail("line " + n + ": " + m));
            Assert.Equal(400, y.GetInt(ExtrasFile.FadeMs, 0, 0, 5000));
            Assert.True(y.GetBool(ExtrasFile.NightSchedule, false));
            Assert.Equal(new TimeSpan(7, 30, 0), y.GetTime(ExtrasFile.NightTo, TimeSpan.Zero));
            Assert.Equal(LevelSource.Measured, y.Tables["VP.A"].Source);
            Assert.Equal(-17.3, y.Tables["VP.A"].Native.Value, 3);     // one decimal in the file
            Assert.Equal(new DateTime(2026, 12, 25, 21, 5, 0), y.Tables["VP.A"].MeasuredAt);
            Assert.Equal(LevelSource.Manual, y.Tables["VP.B [x]"].Source);
            Assert.Null(y.Tables["VP.B [x]"].Native);
            Assert.Equal(LevelSource.New, y.Tables["VP.C"].Source);
            Assert.Equal(2, y.Curve.Count);
            y.ResetCurve();
            Assert.Equal(0, y.Curve.Count);
        }

        [Fact]
        public void DefaultsAndLimits()
        {
            var y = ExtrasFile.Parse(new[] { "[Settings]", "FadeMs = 99999", "NightSchedule = maybe", "NightFrom = 25:00" }, null);
            Assert.Equal(3000, y.GetInt(ExtrasFile.FadeMs, 400, 0, 3000));
            Assert.False(y.GetBool(ExtrasFile.NightSchedule, false));
            Assert.Equal(new TimeSpan(22, 0, 0), y.GetTime(ExtrasFile.NightFrom, new TimeSpan(22, 0, 0)));
        }

        [Fact]
        public void BadLinesReported()
        {
            var errs = new List<int>();
            ExtrasFile.Parse(new[] { "stray", "[Settings]", "novalue", "[Tables]", "VP.A", "[Curve]", "x\ty" }, (n, m) => errs.Add(n));
            Assert.Equal(new[] { 1, 3, 5, 7 }, errs.ToArray());
        }
    }
}
