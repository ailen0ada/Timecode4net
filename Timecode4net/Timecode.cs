using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Timecode4net
{
    /// <summary>
    ///     An immutable SMPTE timecode. Values are always normalized into a single 24-hour period:
    ///     results that fall below 00:00:00:00 or reach 24:00:00:00 wrap around.
    /// </summary>
    public sealed partial class Timecode : IEquatable<Timecode>, IComparable<Timecode>, IComparable
    {
        private const int SecondsInHour = 3600;
        private const int SecondsInMinute = 60;

        private const string TimeCodePattern =
            @"^(?<hours>[0-9]{2}):(?<minutes>[0-5][0-9]):(?<seconds>[0-5][0-9])[:;.](?<frames>[0-9]{2,3})$";

        private readonly int _nominalFrameRate;

        private Timecode(FrameRate frameRate, bool isDropFrame, long totalFrames)
        {
            this.FrameRate = frameRate;
            this.IsDropFrame = isDropFrame;
            this._nominalFrameRate = frameRate.ToInt();

            var framesPerDay = FramesPerDay(frameRate, isDropFrame);
            var normalized = totalFrames % framesPerDay;
            if (normalized < 0)
            {
                normalized += framesPerDay;
            }
            this.TotalFrames = (int)normalized;
            this.UpdateComponents();
        }

        /// <summary>The frame rate of this timecode.</summary>
        public FrameRate FrameRate { get; }

        /// <summary>Whether this timecode uses drop-frame counting.</summary>
        public bool IsDropFrame { get; }

        /// <summary>The number of frames since 00:00:00:00.</summary>
        public int TotalFrames { get; }

        public int Hours { get; private set; }

        public int Minutes { get; private set; }

        public int Seconds { get; private set; }

        public int Frames { get; private set; }

        /// <summary>Creates a timecode from a frame count. Counts outside a 24-hour period wrap around.</summary>
        public static Timecode FromFrames(int totalFrames, FrameRate frameRate, bool isDropFrame)
        {
            FrameRateSanityCheck(frameRate, isDropFrame);
            return new Timecode(frameRate, isDropFrame, totalFrames);
        }

        /// <summary>
        ///     Parses a timecode string such as <c>01:00:00:00</c> or <c>01:00:00;00</c>.
        ///     The frame separator may be <c>:</c>, <c>;</c> or <c>.</c>.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="input" /> is null or empty.</exception>
        /// <exception cref="ArgumentException">
        ///     The input is not a valid timecode for the frame rate, e.g. the frames field is not lower than the frame rate,
        ///     the hours field exceeds 23, or the frame is skipped by drop-frame counting.
        /// </exception>
        public static Timecode FromString(string input, FrameRate frameRate, bool isDropFrame)
        {
            if (string.IsNullOrEmpty(input))
            {
                throw new ArgumentNullException(nameof(input));
            }
            FrameRateSanityCheck(frameRate, isDropFrame);

            var error = TryParseCore(input, frameRate, isDropFrame, out var result);
            if (error != null)
            {
                throw new ArgumentException(error, nameof(input));
            }
            return result!;
        }

        /// <summary>
        ///     Tries to parse a timecode string. Returns <c>false</c> instead of throwing when the input is invalid.
        /// </summary>
        /// <exception cref="ArgumentException">The frame rate and drop-frame combination is not supported.</exception>
        public static bool TryParse(string? input, FrameRate frameRate, bool isDropFrame, [NotNullWhen(true)] out Timecode? result)
        {
            FrameRateSanityCheck(frameRate, isDropFrame);
            result = null;
            if (string.IsNullOrEmpty(input))
            {
                return false;
            }
            return TryParseCore(input, frameRate, isDropFrame, out result) == null;
        }

        /// <summary>
        ///     Creates a timecode from a real-time duration, rounded to the nearest frame.
        ///     Durations outside a 24-hour period wrap around.
        /// </summary>
        public static Timecode FromTimeSpan(TimeSpan ts, FrameRate frameRate, bool isDropFrame)
        {
            FrameRateSanityCheck(frameRate, isDropFrame);
            return new Timecode(frameRate, isDropFrame, TimeSpanToFrames(ts, frameRate));
        }

        /// <summary>Returns a new timecode moved by the given number of frames (negative values move backwards).</summary>
        public Timecode AddFrames(int frames)
        {
            return new Timecode(this.FrameRate, this.IsDropFrame, (long)this.TotalFrames + frames);
        }

        /// <summary>
        ///     Returns a new timecode moved by a real-time duration, rounded to the nearest frame.
        ///     For 23.98, 29.97 and 59.94 fps this uses the actual frame rate (e.g. 30000/1001).
        /// </summary>
        public Timecode Add(TimeSpan duration)
        {
            var frames = TimeSpanToFrames(duration, this.FrameRate);
            return new Timecode(this.FrameRate, this.IsDropFrame, this.TotalFrames + frames);
        }

        /// <summary>Returns a new timecode moved backwards by a real-time duration, rounded to the nearest frame.</summary>
        public Timecode Subtract(TimeSpan duration)
        {
            var frames = TimeSpanToFrames(duration, this.FrameRate);
            return new Timecode(this.FrameRate, this.IsDropFrame, this.TotalFrames - frames);
        }

        /// <summary>Returns the sum of two timecodes, treating <paramref name="other" /> as a duration.</summary>
        /// <exception cref="ArgumentException">The timecodes have different frame rates or drop-frame settings.</exception>
        public Timecode Add(Timecode other)
        {
            this.EnsureCompatible(other, nameof(other));
            return new Timecode(this.FrameRate, this.IsDropFrame, (long)this.TotalFrames + other.TotalFrames);
        }

        /// <summary>Returns the difference of two timecodes, wrapped into a 24-hour period.</summary>
        /// <exception cref="ArgumentException">The timecodes have different frame rates or drop-frame settings.</exception>
        public Timecode Subtract(Timecode other)
        {
            this.EnsureCompatible(other, nameof(other));
            return new Timecode(this.FrameRate, this.IsDropFrame, (long)this.TotalFrames - other.TotalFrames);
        }

        /// <summary>Converts the frame count to real time using the actual frame rate.</summary>
        public TimeSpan ToTimeSpan()
        {
            var ticks = this.TotalFrames * (double)TimeSpan.TicksPerSecond / this.FrameRate.ToDouble();
            return TimeSpan.FromTicks((long)Math.Round(ticks, MidpointRounding.AwayFromZero));
        }

        public override string ToString()
        {
            var frameSeparator = this.IsDropFrame ? ";" : ":";
            var frameFormat = this.FrameRate == FrameRate.msec ? "D3" : "D2";
            return string.Concat(
                this.Hours.ToString("D2", CultureInfo.InvariantCulture), ":",
                this.Minutes.ToString("D2", CultureInfo.InvariantCulture), ":",
                this.Seconds.ToString("D2", CultureInfo.InvariantCulture), frameSeparator,
                this.Frames.ToString(frameFormat, CultureInfo.InvariantCulture));
        }

        public bool Equals(Timecode? other)
        {
            if (other is null)
            {
                return false;
            }
            return this.FrameRate == other.FrameRate &&
                   this.IsDropFrame == other.IsDropFrame &&
                   this.TotalFrames == other.TotalFrames;
        }

        public override bool Equals(object? obj) => obj is Timecode other && this.Equals(other);

        public override int GetHashCode() => HashCode.Combine(this.FrameRate, this.IsDropFrame, this.TotalFrames);

        /// <exception cref="ArgumentException">The timecodes have different frame rates or drop-frame settings.</exception>
        public int CompareTo(Timecode? other)
        {
            if (other is null)
            {
                return 1;
            }
            this.EnsureCompatible(other, nameof(other));
            return this.TotalFrames.CompareTo(other.TotalFrames);
        }

        int IComparable.CompareTo(object? obj)
        {
            return obj switch
            {
                null => 1,
                Timecode other => this.CompareTo(other),
                _ => throw new ArgumentException($"Object must be of type {nameof(Timecode)}.", nameof(obj))
            };
        }

        public static Timecode operator +(Timecode timecode, int frames) => timecode.AddFrames(frames);

        public static Timecode operator -(Timecode timecode, int frames) => timecode.AddFrames(-frames);

        public static Timecode operator +(Timecode timecode, TimeSpan duration) => timecode.Add(duration);

        public static Timecode operator -(Timecode timecode, TimeSpan duration) => timecode.Subtract(duration);

        public static Timecode operator +(Timecode left, Timecode right) => left.Add(right);

        public static Timecode operator -(Timecode left, Timecode right) => left.Subtract(right);

        public static bool operator ==(Timecode? left, Timecode? right) =>
            left is null ? right is null : left.Equals(right);

        public static bool operator !=(Timecode? left, Timecode? right) => !(left == right);

        public static bool operator <(Timecode? left, Timecode? right) => Compare(left, right) < 0;

        public static bool operator <=(Timecode? left, Timecode? right) => Compare(left, right) <= 0;

        public static bool operator >(Timecode? left, Timecode? right) => Compare(left, right) > 0;

        public static bool operator >=(Timecode? left, Timecode? right) => Compare(left, right) >= 0;

        private static int Compare(Timecode? left, Timecode? right)
        {
            if (left is null)
            {
                return right is null ? 0 : -1;
            }
            return left.CompareTo(right);
        }

        private void EnsureCompatible(Timecode other, string paramName)
        {
            ArgumentNullException.ThrowIfNull(other, paramName);
            if (this.FrameRate != other.FrameRate || this.IsDropFrame != other.IsDropFrame)
            {
                throw new ArgumentException(
                    "Timecodes must have the same frame rate and drop-frame setting.", paramName);
            }
        }

        private static string? TryParseCore(string input, FrameRate frameRate, bool isDropFrame, out Timecode? result)
        {
            result = null;
            var match = TimecodeRegex().Match(input);
            if (!match.Success)
            {
                return "Input text was not in valid timecode format.";
            }

            var hours = int.Parse(match.Groups["hours"].Value, CultureInfo.InvariantCulture);
            var minutes = int.Parse(match.Groups["minutes"].Value, CultureInfo.InvariantCulture);
            var seconds = int.Parse(match.Groups["seconds"].Value, CultureInfo.InvariantCulture);
            var frames = int.Parse(match.Groups["frames"].Value, CultureInfo.InvariantCulture);
            var nominal = frameRate.ToInt();

            if (hours > 23)
            {
                return "Hours must be between 00 and 23.";
            }
            if (frames >= nominal)
            {
                return $"Frames must be lower than {nominal} for {frameRate}.";
            }
            if (isDropFrame && seconds == 0 && minutes % 10 != 0 && frames < DropFramesPerMinute(frameRate))
            {
                return "The timecode does not exist in drop-frame counting.";
            }

            long total = ((hours * SecondsInHour) + (minutes * SecondsInMinute) + seconds) * (long)nominal + frames;
            if (isDropFrame)
            {
                var totalMinutes = hours * 60 + minutes;
                total -= DropFramesPerMinute(frameRate) * (totalMinutes - totalMinutes / 10);
            }

            result = new Timecode(frameRate, isDropFrame, total);
            return null;
        }

        private void UpdateComponents()
        {
            long frameCount = this.TotalFrames;
            if (this.IsDropFrame)
            {
                // Convert the actual frame count into a nominal (non-drop) frame count by adding back the dropped labels.
                var drop = DropFramesPerMinute(this.FrameRate);
                var framesPerMinute = this._nominalFrameRate * SecondsInMinute - drop;
                var framesPer10Minutes = this._nominalFrameRate * SecondsInMinute * 10 - drop * 9;

                var tenMinuteBlocks = frameCount / framesPer10Minutes;
                var remainder = frameCount % framesPer10Minutes;
                frameCount += drop * 9 * tenMinuteBlocks;
                if (remainder > drop)
                {
                    frameCount += drop * ((remainder - drop) / framesPerMinute);
                }
            }

            var totalSeconds = frameCount / this._nominalFrameRate;
            this.Frames = (int)(frameCount % this._nominalFrameRate);
            this.Seconds = (int)(totalSeconds % SecondsInMinute);
            this.Minutes = (int)(totalSeconds / SecondsInMinute % 60);
            this.Hours = (int)(totalSeconds / SecondsInHour);
        }

        private static long TimeSpanToFrames(TimeSpan ts, FrameRate frameRate)
        {
            return (long)Math.Round(ts.TotalSeconds * frameRate.ToDouble(), MidpointRounding.AwayFromZero);
        }

        private static int DropFramesPerMinute(FrameRate frameRate) => frameRate == FrameRate.fps59_94 ? 4 : 2;

        private static long FramesPerDay(FrameRate frameRate, bool isDropFrame)
        {
            long nominalPerDay = (long)frameRate.ToInt() * SecondsInHour * 24;
            if (!isDropFrame)
            {
                return nominalPerDay;
            }
            // 9 of every 10 minutes drop frames: 24h * 54 minutes per hour.
            return nominalPerDay - (long)DropFramesPerMinute(frameRate) * 54 * 24;
        }

        private static void FrameRateSanityCheck(FrameRate frameRate, bool isDropFrame)
        {
            if (!Enum.IsDefined(frameRate))
            {
                throw new ArgumentOutOfRangeException(nameof(frameRate),
                    "Value should be defined in the FrameRate enum.");
            }
            if (isDropFrame && frameRate != FrameRate.fps29_97 && frameRate != FrameRate.fps59_94)
            {
                throw new ArgumentException("Dropframe is supported with 29.97 or 59.94 fps.", nameof(isDropFrame));
            }
        }

        [GeneratedRegex(TimeCodePattern, RegexOptions.CultureInvariant)]
        private static partial Regex TimecodeRegex();
    }
}
