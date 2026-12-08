using MawMediaPublisher.Metadata;
using MawMediaPublisher.Models;

namespace MawMediaPublisher.Tests;

public class ExifTests
{
    public static TheoryData<string, int, int> MediaSamples => new()
    {
        { Constants.DNG,  5504, 8256 },
        { Constants.NEF,  5520, 8280 },
        { Constants.JPG,  4080, 3072 },
        { Constants.MP4,  1080, 1920 },
    };

    [Theory]
    [MemberData(nameof(MediaSamples))]
    public async Task ValidMedia_CanReadExif(string filename, int height, int width)
    {
        var file = new FileInfo(filename);

        Assert.True(file.Exists);

        var e = new ExifExporter();
        var exif = await e.Export(file);

        Assert.Equal(height, exif.Height);
        Assert.Equal(width, exif.Width);
    }

    // samples were captured in America/New_York (EDT, -04:00).  each resolves to the instant it was taken: the photos
    // from their offset tags, and the mp4 from its quicktime date, stored in utc (23:44:35).
    public static TheoryData<string, string> CaptureInstantSamples => new()
    {
        { Constants.NEF, "2025-10-04T18:29:04.75Z" },
        { Constants.DNG, "2025-10-04T18:28:49.64Z" },
        { Constants.JPG, "2025-10-04T18:30:57.915Z" },
        { Constants.MP4, "2025-10-03T23:44:35Z" },
    };

    [Theory]
    [MemberData(nameof(CaptureInstantSamples))]
    public async Task ValidMedia_HasItsCaptureInstant(string filename, string expectedUtc)
    {
        var exif = await new ExifExporter().Export(new FileInfo(filename));

        Assert.Equal(DateTimeOffset.Parse(expectedUtc), exif.CaptureTime?.ToInstant(MediaFile.AssumedTimeZone));
    }
}
