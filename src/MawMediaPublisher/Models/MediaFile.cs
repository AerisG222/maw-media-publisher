using MawMediaPublisher.Metadata;
using MawMediaPublisher.Scale;

namespace MawMediaPublisher.Models;

public class MediaFile
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public string OriginalFilepath { get; private set; }
    public MediaType MediaType { get; private set; }
    public string? ProcessingFilepath { get; set; }
    public string? SupportFilepath { get; set; }
    public ExifInfo? Exif { get; set; }
    public float? VideoDuration { get; set; }

    // the instant the media was captured - from exif when available (see ResolveCreateDate)
    public DateTimeOffset CreateDate { get; set; }
    public IEnumerable<ScaledFile> ScaledFiles { get; set; } = [];
    // defaults to the filename, but may be changed by the finder if it collides w/ another media in the category
    public string Slug { get; set; }
    public string FilepathToProcess => ProcessingFilepath ?? OriginalFilepath;

    public MediaFile(string file, MediaType type)
    {
        OriginalFilepath = file;
        MediaType = type;
        Slug = SlugHelper.MakeSafeSlug(Path.GetFileNameWithoutExtension(file));
    }

    /*
        the zone a capture time is read in when the file does not say which: where the media is almost always taken.
        a time zone rather than a fixed offset, so a summer date gets daylight time and a winter date standard time.
    */
    internal static readonly TimeZoneInfo AssumedTimeZone = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");

    // the instant the media was captured, which is what media are ordered by in a category (media.created).  an
    // instant rather than the device's clock time, so a clock setting changed partway through - daylight saving, or
    // a time zone when travelling - still leaves them in the order they were taken (see ExifInfo.CaptureTime).
    //
    // some files have no (or an invalid, ex: 0000:00:00) create date - screenshots, pngs, images from messaging apps
    // that strip metadata - so fall back to the file's last modified time, which typically still reflects when it was
    // created and keeps the media in a sensible order.
    internal static DateTimeOffset ResolveCreateDate(ExifInfo? exif, FileInfo file, TimeZoneInfo? assumeZone = null) =>
        exif?.CaptureTime?.ToInstant(assumeZone ?? AssumedTimeZone)
        ?? new DateTimeOffset(file.LastWriteTimeUtc, TimeSpan.Zero);
}
