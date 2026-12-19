# Changelog

## 2.0.0 - 2026-12-19

### Breaking changes
- Targets .NET 10 (LTS) or later. .NET 8 is no longer targeted (end of support: 2026-11). Tested on .NET 10 and .NET 11.
- `Timecode` is now `sealed` and immutable.
- All values are normalized into a 24-hour period. Negative frame counts and counts of 24 hours or more wrap around
  (e.g. `FromFrames(-1, fps25, false)` is `23:59:59:24`).
- `FromString` now rejects hours above 23, frames not lower than the frame rate, and drop-frame labels that do not exist
  (e.g. `00:01:00;00` at 29.97 DF). The `|` character is no longer accepted as a frame separator.
- `AddHours`, `AddMinutes`, `AddSeconds` and `AddFrames(uint)`, which only threw `NotImplementedException`, are replaced
  by the arithmetic API below.
- `FrameRate.msec.ToDouble()` now returns `1000` (was `1`).

### Added
- Arithmetic: `AddFrames(int)`, `Add`/`Subtract` with `TimeSpan` or `Timecode`, and the `+` / `-` operators.
  Mixing frame rates or drop-frame settings throws `ArgumentException`.
- `IEquatable<Timecode>`, `IComparable<Timecode>`, `==`, `!=`, `<`, `<=`, `>`, `>=`.
- `TryParse`.
- `FrameRate` and `IsDropFrame` properties.

### Fixed
- `ToTimeSpan()` overflowed for long timecodes (e.g. `23:59:59:00` at 25 fps). Thanks to @vulzee (#7).
- `FromTimeSpan` / `ToTimeSpan` returned wrong values for `FrameRate.msec`.
- `ToString()` padded milliseconds to 2 digits (`00:00:01:05` instead of `00:00:01:005`).
- Non-drop-frame negative counts produced output such as `00:00:00:-01`.
