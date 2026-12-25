using System;
using System.Collections.Generic;
using System.Linq;
using PinVol.Core;
using Xunit;

namespace PinVol.Tests
{
    public class FadeTests
    {
        static readonly DateTime T0 = new DateTime(2026, 12, 25, 20, 0, 0);

        [Fact]
        public void StepsAndTiming()
        {
            var f = new FadeSet();
            f.Start("dev", 0.2f, 0.6f, T0, 400);
            Assert.True(f.Active);
            var s = f.Step(T0.AddMilliseconds(100));
            Assert.Equal(0.3f, s.Single().Value, 3);
            s = f.Step(T0.AddMilliseconds(200));
            Assert.Equal(0.4f, s.Single().Value, 3);
            s = f.Step(T0.AddMilliseconds(400));
            Assert.Equal(0.6f, s.Single().Value, 3);
            Assert.False(f.Active);
        }

        [Fact]
        public void RetargetStartsWhereItIs()
        {
            var f = new FadeSet();
            f.Start("dev", 0.2f, 0.6f, T0, 400);
            // halfway (0.4) a new change down to 0.1: the 'current' given is ignored, the fade's value is used
            f.Start("dev", 0.99f, 0.1f, T0.AddMilliseconds(200), 400);
            float v;
            Assert.True(f.TryValue("dev", T0.AddMilliseconds(200), out v));
            Assert.Equal(0.4f, v, 3);
            Assert.True(f.TryValue("dev", T0.AddMilliseconds(400), out v));
            Assert.Equal(0.25f, v, 3);
        }

        [Fact]
        public void ZeroIsOff()
        {
            var f = new FadeSet();
            f.Start("dev", 0.2f, 0.6f, T0, 0);
            Assert.False(f.Active);
        }

        [Fact]
        public void NoChangeNoFade()
        {
            var f = new FadeSet();
            f.Start("dev", 0.3f, 0.3f, T0, 400);
            Assert.False(f.Active);
        }

        [Fact]
        public void SeveralCards()
        {
            // the default card at relLevel 1.0, a second card at 1.5 (Haptics at 150 %)
            float global = 1.0f, from = 0.16f, to = 0.28f;
            var f = new FadeSet();
            f.Start("main", global * from * 1.0f, global * to * 1.0f, T0, 400);
            f.Start("haptics", Math.Min(1, global * from * 1.5f), Math.Min(1, global * to * 1.5f), T0, 400);
            var s = f.Step(T0.AddMilliseconds(200)).ToDictionary(p => p.Key, p => p.Value);
            Assert.Equal(0.22f, s["main"], 3);
            Assert.Equal(0.33f, s["haptics"], 3);
            s = f.Step(T0.AddMilliseconds(500)).ToDictionary(p => p.Key, p => p.Value);
            Assert.Equal(0.28f, s["main"], 3);
            Assert.Equal(0.42f, s["haptics"], 3);
            Assert.False(f.Active);
        }

        [Fact]
        public void Cancel()
        {
            var f = new FadeSet();
            f.Start("a", 0, 1, T0, 400);
            f.Cancel("a");
            Assert.False(f.Active);
        }
    }

    public class NightScheduleTests
    {
        static DateTime At(int h, int m, int day = 25) { return new DateTime(2026, 12, day, h, m, 0); }

        [Fact]
        public void AcrossMidnight()
        {
            var s = new NightSchedule(true, new TimeSpan(22, 0, 0), new TimeSpan(8, 0, 0));
            Assert.True(s.IsNight(At(22, 0)));
            Assert.True(s.IsNight(At(3, 0)));
            Assert.False(s.IsNight(At(8, 0)));
            Assert.False(s.IsNight(At(12, 0)));
        }

        [Fact]
        public void SameDayWindow()
        {
            var s = new NightSchedule(true, new TimeSpan(13, 0, 0), new TimeSpan(15, 0, 0));
            Assert.True(s.IsNight(At(14, 0)));
            Assert.False(s.IsNight(At(15, 0)));
            Assert.False(s.IsNight(At(12, 59)));
        }

        [Fact]
        public void EqualTimesNeverNight()
        {
            var s = new NightSchedule(true, new TimeSpan(22, 0, 0), new TimeSpan(22, 0, 0));
            Assert.False(s.IsNight(At(22, 0)));
            Assert.Null(s.Check(At(22, 0)));
        }

        [Fact]
        public void StartInside()
        {
            var s = new NightSchedule(true, new TimeSpan(22, 0, 0), new TimeSpan(8, 0, 0));
            Assert.True(s.Check(At(23, 0)));
            Assert.Null(s.Check(At(23, 1)));
            Assert.False(s.Check(At(8, 0, 26)));
        }

        [Fact]
        public void StartOutsideDoesNothingUntilFrom()
        {
            var s = new NightSchedule(true, new TimeSpan(22, 0, 0), new TimeSpan(8, 0, 0));
            Assert.Null(s.Check(At(20, 0)));
            Assert.Null(s.Check(At(21, 59)));
            Assert.True(s.Check(At(22, 0)));
        }

        [Fact]
        public void OverrideHoldsUntilNextChange()
        {
            // The schedule only reports changes; a key press in between is never undone by it until the next one.
            var s = new NightSchedule(true, new TimeSpan(22, 0, 0), new TimeSpan(8, 0, 0));
            Assert.True(s.Check(At(22, 0)));
            // the user turns night mode off with a key at 23:00: the schedule says nothing all night
            for (int h = 23; h < 24; ++h) Assert.Null(s.Check(At(h, 0)));
            for (int h = 0; h < 8; ++h) Assert.Null(s.Check(At(h, 0, 26)));
            Assert.False(s.Check(At(8, 0, 26)));
        }

        [Fact]
        public void MissedTickCaughtUp()
        {
            var s = new NightSchedule(true, new TimeSpan(22, 0, 0), new TimeSpan(8, 0, 0));
            Assert.Null(s.Check(At(21, 0)));
            // the PC slept from 21:00 to 23:30
            Assert.True(s.Check(At(23, 30)));
        }

        [Fact]
        public void ClockMovedBack()
        {
            var s = new NightSchedule(true, new TimeSpan(22, 0, 0), new TimeSpan(8, 0, 0));
            Assert.True(s.Check(At(22, 30)));
            // the clock goes back an hour (to 21:30): night ends, then starts again at 22:00
            Assert.False(s.Check(At(21, 30)));
            Assert.True(s.Check(At(22, 0)));
        }

        [Fact]
        public void DisabledAndReenabled()
        {
            var s = new NightSchedule(false, new TimeSpan(22, 0, 0), new TimeSpan(8, 0, 0));
            Assert.Null(s.Check(At(23, 0)));
            s.Set(true, new TimeSpan(22, 0, 0), new TimeSpan(8, 0, 0));
            Assert.True(s.Check(At(23, 0)));
        }

        [Theory]
        [InlineData("22:00", 22, 0)]
        [InlineData("7:05", 7, 5)]
        [InlineData(" 08:30 ", 8, 30)]
        public void ParseTime(string s, int h, int m)
        {
            TimeSpan t;
            Assert.True(NightSchedule.TryParseTime(s, out t));
            Assert.Equal(new TimeSpan(h, m, 0), t);
        }

        [Theory]
        [InlineData("25:00")]
        [InlineData("x")]
        [InlineData("")]
        public void ParseTimeBad(string s)
        {
            TimeSpan t;
            Assert.False(NightSchedule.TryParseTime(s, out t));
        }

        [Fact]
        public void FormatTime()
        {
            Assert.Equal("07:05", NightSchedule.FormatTime(new TimeSpan(7, 5, 0)));
        }
    }
}
