# Timecode4net
`Timecode4net` is a C# class for operations with [SMPTE timecodes](https://en.wikipedia.org/wiki/SMPTE_timecode).

[![CI](https://github.com/ailen0ada/Timecode4net/actions/workflows/ci.yml/badge.svg)](https://github.com/ailen0ada/Timecode4net/actions/workflows/ci.yml)
[![NuGet version](https://badge.fury.io/nu/TimeCode4net.svg)](https://badge.fury.io/nu/TimeCode4net)

## Features

- targets .NET 10 or later (tested on .NET 10 and .NET 11)
- supports 23.98, 24, 25, 29.97, 30, 48, 50, 59.94, 60 fps and msec
- supports drop-frame and non-drop-frame codes
- instantiate timecodes from frame count, string time code and `TimeSpan`
- timecode arithmetics: adding / subtracting frame counts, `TimeSpan`s and other timecodes (wraps around 24 hours)
- equality and comparison

## Usage

```cs
var fromFrames = Timecode.FromFrames(totalFrames: 1800, frameRate: FrameRate.fps29_97, isDropFrame: true);
Console.WriteLine(fromFrames.ToString()); // 00:01:00;02

var fromString = Timecode.FromString(input: "01:00:03;35", frameRate: FrameRate.fps59_94, isDropFrame: true);
Console.WriteLine(fromString.TotalFrames); // 215999

var tc = Timecode.FromString("00:00:59;29", FrameRate.fps29_97, isDropFrame: true);
Console.WriteLine(tc + 1);                         // 00:01:00;02
Console.WriteLine(tc - 1800);                      // 23:59:59;29 (wraps around)
Console.WriteLine(tc + TimeSpan.FromSeconds(1));   // 00:01:01;01

if (Timecode.TryParse("01:00:00;00", FrameRate.fps29_97, true, out var parsed))
{
    Console.WriteLine(parsed.ToTimeSpan());        // 00:59:59.9964000
}
```

See [CHANGELOG.md](CHANGELOG.md) for changes in 2.0.0.

## Credits
[smpte-timecode](https://github.com/CrystalComputerCorp/smpte-timecode) by Crystal Computer Corp.
