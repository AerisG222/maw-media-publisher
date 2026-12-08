namespace MawMediaPublisher.Metadata;

// when a media was captured, as the file records it: the clock time on the device, and its offset from utc when the
// file says what that was.  most do - cameras and phones write OffsetTimeOriginal, and exiftool gives quicktime
// dates one (see ExifExporter).  scans, old cameras and some edited files do not.
public readonly record struct CaptureTime(DateTime Local, TimeSpan? Offset)
{
    // the instant this names.  a time with no offset is read as the given zone's clock on that date, so summer dates
    // get daylight time and winter dates standard time.
    public DateTimeOffset ToInstant(TimeZoneInfo assumeZone) =>
        new(Local, Offset ?? assumeZone.GetUtcOffset(Local));
}
