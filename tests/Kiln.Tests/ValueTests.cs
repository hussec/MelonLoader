using Kiln.Logging;

namespace Kiln.Tests;

internal static class ValueTests
{
    internal static void Run()
    {
        Check.Section("LaunchArgs");

        var args = LaunchArgs.Parse(new[] { "Game.exe", "--kiln.debug", "--kiln.basedir=/tmp/x y", "-screen-width", "1280", "loose", "--Flag", "--", "--last" });
        Check.Equal(5, args.Count, "five options parsed; bare words and an empty '--' are skipped");
        Check.Equal("kiln.debug", args[0].Key, "leading dashes are stripped");
        Check.Equal(null, args[0].Value, "a switch followed by another option has no value");
        Check.Equal("/tmp/x y", args[1].Value, "name=value keeps everything after the first '='");
        Check.Equal("1280", args[2].Value, "a following bare word becomes the value");
        Check.Equal(null, args[3].Value, "a switch followed by '--' has no value");
        Check.Equal("last", args[4].Key, "options after '--' still parse");

        Check.Section("Argb");

        Check.That(Argb.TryParse("#C8643C", out var clay) && clay == Argb.Clay, "parses #RRGGBB as opaque");
        Check.That(Argb.TryParse("80112233", out var faded) && faded.A == 0x80 && faded.R == 0x11 && faded.B == 0x33, "parses AARRGGBB");
        Check.That(!Argb.TryParse("#12345", out _) && !Argb.TryParse("nope!!", out _) && !Argb.TryParse(null, out _), "rejects malformed text");
        Check.Equal("\u001b[38;2;200;100;60mhi\u001b[0m", Argb.Clay.Paint("hi"), "Paint wraps text in a true-colour escape and a reset");
        Check.Equal(new Argb(1, 2, 3).Packed, 0xFF010203u, "byte constructor packs as AARRGGBB");

        Check.Section("KilnInfo");

        Check.That(KilnInfo.Version != null && KilnInfo.Banner.StartsWith("Kiln v"), "reports a semantic version: " + KilnInfo.Banner);
    }
}
