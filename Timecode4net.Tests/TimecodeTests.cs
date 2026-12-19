using System;
using Xunit;

namespace Timecode4net.Tests
{
    public class TimecodeTests
    {
        [Fact]
        public void CreateFailingTest()
        {
            Assert.Throws<ArgumentException>(
                "isDropFrame",
                () => Timecode.FromFrames(0, FrameRate.fps23_98, true));
            Assert.Throws<ArgumentException>(
                "isDropFrame",
                () => Timecode.FromString("DROPFRAME", FrameRate.fps23_98, true));
            Assert.Throws<ArgumentNullException>(
                "input",
                () => Timecode.FromString(string.Empty, FrameRate.fps23_98, false));
            Assert.Throws<ArgumentException>(
                "input",
                () => Timecode.FromString("NOTVALID", FrameRate.fps23_98, false));
            Assert.Throws<ArgumentOutOfRangeException>(
                "frameRate",
                () => Timecode.FromFrames(0, (FrameRate)100, false));
        }

        [Theory, MemberData(nameof(TestData))]
        public void CreateByFrameTest(int frames, FrameRate frameRate, bool isDropFrame, string expected)
        {
            var actual = Timecode.FromFrames(frames, frameRate, isDropFrame);
            Assert.Equal(expected, actual.ToString());
        }

        [Theory, MemberData(nameof(TestData))]
        public void CreateByStringTest(int expected, FrameRate frameRate, bool isDropFrame, string input)
        {
            var actual = Timecode.FromString(input, frameRate, isDropFrame);
            Assert.Equal(expected, actual.TotalFrames);
        }

        [Theory, MemberData(nameof(TestData))]
        public void CreateByTimeSpanTest(int expected, FrameRate frameRate, bool isDropFrame, string input)
        {
            var attempt = Timecode.FromString(input, frameRate, isDropFrame).ToTimeSpan();
            var actual = Timecode.FromTimeSpan(attempt, frameRate, isDropFrame);
            Assert.Equal(expected, actual.TotalFrames);
        }

        public static object[][] TestData =
        [
            [1800, FrameRate.fps29_97, true, "00:01:00;02"],
            [3600, FrameRate.fps59_94, true, "00:01:00;04"],
            [1387252, FrameRate.fps29_97, true, "12:51:28;00"],
            [1078920, FrameRate.fps29_97, true, "10:00:00;00"],
            [215999, FrameRate.fps59_94, true, "01:00:03;35"],
            [215999, FrameRate.fps29_97, false, "01:59:59:29"],
            [215999, FrameRate.fps23_98, false, "02:29:59:23"],
            [1800, FrameRate.fps23_98, false, "00:01:15:00"],
            [15920, FrameRate.fps23_98, false, "00:11:03:08"],
            [1800, FrameRate.fps24, false, "00:01:15:00"],
            [1800, FrameRate.fps25, false, "00:01:12:00"],
            [1800, FrameRate.fps30, false, "00:01:00:00"],
            [1800, FrameRate.fps48, false, "00:00:37:24"],
            [1800, FrameRate.fps50, false, "00:00:36:00"],
            [1800, FrameRate.fps60, false, "00:00:30:00"],
            [1500, FrameRate.msec, false, "00:00:01:500"],
            [1005, FrameRate.msec, false, "00:00:01:005"],
            [2589407, FrameRate.fps29_97, true, "23:59:59;29"],
            [2159999, FrameRate.fps25, false, "23:59:59:24"]
        ];

        [Theory]
        [InlineData(FrameRate.fps29_97, true)]
        [InlineData(FrameRate.fps59_94, true)]
        [InlineData(FrameRate.fps29_97, false)]
        [InlineData(FrameRate.fps25, false)]
        [InlineData(FrameRate.fps23_98, false)]
        public void RoundTripWholeDayTest(FrameRate frameRate, bool isDropFrame)
        {
            var first = Timecode.FromFrames(0, frameRate, isDropFrame);
            var framesPerDay = first.AddFrames(-1).TotalFrames + 1;
            var previous = "";
            for (var i = 0; i < framesPerDay; i++)
            {
                var text = Timecode.FromFrames(i, frameRate, isDropFrame).ToString();
                Assert.True(string.CompareOrdinal(previous, text) < 0, $"{text} after {previous}");
                Assert.Equal(i, Timecode.FromString(text, frameRate, isDropFrame).TotalFrames);
                previous = text;
            }
            Assert.Equal("00:00:00" + (isDropFrame ? ";" : ":") + "00",
                Timecode.FromFrames(framesPerDay, frameRate, isDropFrame).ToString());
        }

        [Fact]
        public void ToTimeSpanDoesNotOverflowTest()
        {
            var tc = Timecode.FromString("23:59:59:00", FrameRate.fps25, false);
            Assert.Equal(new TimeSpan(23, 59, 59), tc.ToTimeSpan());
        }

        [Fact]
        public void MillisecondsTest()
        {
            var tc = Timecode.FromTimeSpan(TimeSpan.FromSeconds(1.5), FrameRate.msec, false);
            Assert.Equal(1500, tc.TotalFrames);
            Assert.Equal("00:00:01:500", tc.ToString());
            Assert.Equal(TimeSpan.FromSeconds(1.5), tc.ToTimeSpan());
        }

        [Fact]
        public void ToTimeSpanUsesActualFrameRateTest()
        {
            var tc = Timecode.FromString("01:00:00;00", FrameRate.fps29_97, true);
            Assert.Equal(107892, tc.TotalFrames);
            Assert.Equal(TimeSpan.FromTicks(35_999_964_000L), tc.ToTimeSpan());
        }

        [Theory]
        [InlineData(-1, FrameRate.fps25, false, "23:59:59:24")]
        [InlineData(-1, FrameRate.fps29_97, true, "23:59:59;29")]
        [InlineData(2160000, FrameRate.fps25, false, "00:00:00:00")]
        [InlineData(2250000, FrameRate.fps25, false, "01:00:00:00")]
        public void WrapAroundTest(int frames, FrameRate frameRate, bool isDropFrame, string expected)
        {
            Assert.Equal(expected, Timecode.FromFrames(frames, frameRate, isDropFrame).ToString());
        }

        [Fact]
        public void FromTimeSpanWrapsTest()
        {
            Assert.Equal("01:00:00:00",
                Timecode.FromTimeSpan(TimeSpan.FromHours(25), FrameRate.fps25, false).ToString());
            Assert.Equal("23:59:59:00",
                Timecode.FromTimeSpan(TimeSpan.FromSeconds(-1), FrameRate.fps25, false).ToString());
        }

        [Theory]
        [InlineData("00:00:00:25", FrameRate.fps25, false)]
        [InlineData("00:00:00:40", FrameRate.fps25, false)]
        [InlineData("24:00:00:00", FrameRate.fps25, false)]
        [InlineData("29:00:00:00", FrameRate.fps25, false)]
        [InlineData("00:00:01|00", FrameRate.fps25, false)]
        [InlineData("00:00:00:1000", FrameRate.msec, false)]
        [InlineData("00:01:00;00", FrameRate.fps29_97, true)]
        [InlineData("00:01:00;01", FrameRate.fps29_97, true)]
        [InlineData("00:01:00;03", FrameRate.fps59_94, true)]
        public void InvalidStringTest(string input, FrameRate frameRate, bool isDropFrame)
        {
            Assert.Throws<ArgumentException>("input", () => Timecode.FromString(input, frameRate, isDropFrame));
            Assert.False(Timecode.TryParse(input, frameRate, isDropFrame, out var result));
            Assert.Null(result);
        }

        [Theory]
        [InlineData("00:10:00;00", FrameRate.fps29_97, true)]
        [InlineData("00:01:00;02", FrameRate.fps29_97, true)]
        [InlineData("00:00:00.00", FrameRate.fps25, false)]
        [InlineData("00:00:00;00", FrameRate.fps25, false)]
        public void ValidStringTest(string input, FrameRate frameRate, bool isDropFrame)
        {
            Assert.True(Timecode.TryParse(input, frameRate, isDropFrame, out var result));
            Assert.NotNull(result);
        }

        [Fact]
        public void TryParseNullTest()
        {
            Assert.False(Timecode.TryParse(null, FrameRate.fps25, false, out _));
        }

        [Theory]
        [InlineData("00:00:59;29", 1, FrameRate.fps29_97, true, "00:01:00;02")]
        [InlineData("00:01:00;02", -1, FrameRate.fps29_97, true, "00:00:59;29")]
        [InlineData("00:09:59;29", 1, FrameRate.fps29_97, true, "00:10:00;00")]
        [InlineData("00:00:59;59", 1, FrameRate.fps59_94, true, "00:01:00;04")]
        [InlineData("00:00:00:00", -1, FrameRate.fps24, false, "23:59:59:23")]
        [InlineData("23:59:59:24", 2, FrameRate.fps25, false, "00:00:00:01")]
        [InlineData("01:00:00:00", int.MaxValue, FrameRate.fps25, false, "05:55:45:22")]
        public void AddFramesTest(string start, int frames, FrameRate frameRate, bool isDropFrame, string expected)
        {
            var tc = Timecode.FromString(start, frameRate, isDropFrame);
            Assert.Equal(expected, tc.AddFrames(frames).ToString());
            Assert.Equal(expected, (tc + frames).ToString());
            Assert.Equal(start, (tc + frames - frames).ToString());
        }

        [Fact]
        public void AddTimecodeTest()
        {
            var a = Timecode.FromString("01:00:00:00", FrameRate.fps25, false);
            var b = Timecode.FromString("00:30:00:10", FrameRate.fps25, false);
            Assert.Equal("01:30:00:10", (a + b).ToString());
            Assert.Equal("00:29:59:15", (a - b).ToString());
            Assert.Equal("23:30:00:10", (b - a).ToString());
        }

        [Fact]
        public void AddTimeSpanTest()
        {
            var tc = Timecode.FromString("00:59:59:00", FrameRate.fps25, false);
            Assert.Equal("01:00:00:13", (tc + TimeSpan.FromSeconds(1.5)).ToString());
            Assert.Equal("00:59:58:12", (tc - TimeSpan.FromMilliseconds(500)).ToString());

            var df = Timecode.FromString("00:00:00;00", FrameRate.fps29_97, true);
            Assert.Equal("01:00:00;00", df.Add(TimeSpan.FromHours(1)).ToString());
        }

        [Fact]
        public void MismatchedFrameRateTest()
        {
            var a = Timecode.FromFrames(0, FrameRate.fps29_97, true);
            var b = Timecode.FromFrames(0, FrameRate.fps29_97, false);
            var c = Timecode.FromFrames(0, FrameRate.fps30, false);
            Assert.Throws<ArgumentException>("other", () => a + b);
            Assert.Throws<ArgumentException>("other", () => b - c);
            Assert.Throws<ArgumentException>("other", () => b < c);
        }

        [Fact]
        public void EqualityAndComparisonTest()
        {
            var a = Timecode.FromFrames(100, FrameRate.fps25, false);
            var a2 = Timecode.FromString("00:00:04:00", FrameRate.fps25, false);
            var b = Timecode.FromFrames(101, FrameRate.fps25, false);
            var other = Timecode.FromFrames(100, FrameRate.fps50, false);

            Assert.Equal(a, a2);
            Assert.True(a == a2);
            Assert.Equal(a.GetHashCode(), a2.GetHashCode());
            Assert.False(a.Equals(other));
            Assert.True(a != b);
            Assert.True(a < b && b > a && a <= a2 && a >= a2);
            Assert.Equal(-1, a.CompareTo(b));
            Assert.Equal(1, a.CompareTo(null));
            Assert.False(a == null);
            Assert.True((Timecode?)null == null);
        }

        [Fact]
        public void PropertiesTest()
        {
            var tc = Timecode.FromString("01:02:03;04", FrameRate.fps29_97, true);
            Assert.Equal(FrameRate.fps29_97, tc.FrameRate);
            Assert.True(tc.IsDropFrame);
            Assert.Equal((1, 2, 3, 4), (tc.Hours, tc.Minutes, tc.Seconds, tc.Frames));
        }
    }
}
