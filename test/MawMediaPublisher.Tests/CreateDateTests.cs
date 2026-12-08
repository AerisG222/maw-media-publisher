using System.Text.Json;
using MawMediaPublisher.Metadata;
using MawMediaPublisher.Models;
using MawMediaPublisher.Sql;

namespace MawMediaPublisher.Tests;

public class CreateDateTests
{
    static readonly DateTime FILE_MODIFIED_UTC = new(2024, 7, 4, 17, 14, 15, DateTimeKind.Utc);

    static DateTimeOffset Resolve(string json)
    {
        var path = Path.Combine(Path.GetTempPath(), $"mmp-createdate-{Guid.NewGuid()}.png");

        try
        {
            File.WriteAllBytes(path, []);
            File.SetLastWriteTimeUtc(path, FILE_MODIFIED_UTC);

            var exif = new ExifInfo(JsonDocument.Parse(json).RootElement);

            // the zone given explicitly, so the expectations below hold on any machine
            return MediaFile.ResolveCreateDate(exif, new FileInfo(path), MediaFile.AssumedTimeZone);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    // exiftool's composite of the date, sub-seconds and offset - what nikon and pixel files carry
    [InlineData("""{ "Composite": { "SubSecDateTimeOriginal": { "val": "2025:10:04 14:29:04.75-04:00" } } }""", "2025-10-04T18:29:04.75Z")]
    // a fraction of a second w/ a leading zero
    [InlineData("""{ "Composite": { "SubSecDateTimeOriginal": { "val": "2026:12:07 21:30:28.05-05:00" } } }""", "2026-12-08T02:30:28.05Z")]
    // DateTimeOriginal and its offset, w/o sub-seconds
    [InlineData("""{ "ExifIFD": { "DateTimeOriginal": { "val": "2026:08:14 16:50:36" }, "OffsetTimeOriginal": { "val": "+02:00" } } }""", "2026-08-14T14:50:36Z")]
    // quicktime dates, which exiftool converts from utc and gives an offset (-api QuickTimeUTC)
    [InlineData("""{ "QuickTime": { "CreateDate": { "val": "2025:10:03 19:44:35-04:00" } } }""", "2025-10-03T23:44:35Z")]
    // CreateDate and its offset
    [InlineData("""{ "ExifIFD": { "CreateDate": { "val": "2026:01:10 09:00:00" }, "OffsetTime": { "val": "-08:00" } } }""", "2026-01-10T17:00:00Z")]
    // no offset: read as new york time on that date - daylight time in summer, standard time in winter
    [InlineData("""{ "ExifIFD": { "CreateDate": { "val": "2026:08:14 16:50:36" } } }""", "2026-08-14T20:50:36Z")]
    [InlineData("""{ "ExifIFD": { "CreateDate": { "val": "2026:01:14 16:50:36" } } }""", "2026-01-14T21:50:36Z")]
    // the most precise tag wins over a plainer one
    [InlineData("""{ "ExifIFD": { "CreateDate": { "val": "2025:10:04 14:29:04" } }, "Composite": { "SubSecDateTimeOriginal": { "val": "2025:10:04 14:29:04.75-04:00" } } }""", "2025-10-04T18:29:04.75Z")]
    // no create date, or an invalid placeholder, falls back to the file's modified time
    [InlineData("""{ "File": { "FileName": { "val": "x.png" } } }""", "2024-07-04T17:14:15Z")]
    [InlineData("""{ "ExifIFD": { "CreateDate": { "val": "0000:00:00 00:00:00" } } }""", "2024-07-04T17:14:15Z")]
    public void ResolveCreateDate_IsTheInstantOfCapture(string json, string expectedUtc)
    {
        Assert.Equal(DateTimeOffset.Parse(expectedUtc), Resolve(json));
    }

    /*
        the christmas tree shoot (2026-12-07): the camera's daylight saving setting was switched off between
        DSC_2638 and DSC_2641, three frames apart.  as clock times the later frame comes first; as instants they are
        in the order they were taken.
    */
    [Fact]
    public void ResolveCreateDate_KeepsCaptureOrderWhenTheCameraClockSettingChanges()
    {
        var before = Resolve("""{ "Composite": { "SubSecDateTimeOriginal": { "val": "2026:12:07 22:21:00.30-04:00" } } }""");
        var after = Resolve("""{ "Composite": { "SubSecDateTimeOriginal": { "val": "2026:12:07 21:26:41.99-05:00" } } }""");

        Assert.True(before < after);
    }

    // two frames of a burst in the same second stay in order
    [Fact]
    public void ResolveCreateDate_KeepsSubSeconds()
    {
        var first = Resolve("""{ "Composite": { "SubSecDateTimeOriginal": { "val": "2026:12:07 21:39:30.33-05:00" } } }""");
        var second = Resolve("""{ "Composite": { "SubSecDateTimeOriginal": { "val": "2026:12:07 21:39:30.49-05:00" } } }""");

        Assert.True(first < second);
    }

    [Theory]
    [InlineData("2026-12-08T02:21:00.30Z", "'2026-12-08 02:21:00.300000+00'")]
    [InlineData("2025-10-04T14:29:04.75-04:00", "'2025-10-04 18:29:04.750000+00'")]
    public void SqlInstant_IsUtcWithItsOffset(string instant, string expected)
    {
        Assert.Equal(expected, SqlWriter.SqlInstant(DateTimeOffset.Parse(instant)));
    }
}
