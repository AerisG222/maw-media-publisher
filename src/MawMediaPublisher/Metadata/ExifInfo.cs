using System.Globalization;
using System.Text.Json;

namespace MawMediaPublisher.Metadata;

public class ExifInfo
{
    const string TAG_IMAGE_HEIGHT = "ImageHeight";
    const string TAG_IMAGE_WIDTH = "ImageWidth";
    const string TAG_CREATE_DATE = "CreateDate";
    const string TAG_OFFSET_TIME = "OffsetTime";
    const string TAG_DATETIME_ORIGINAL = "DateTimeOriginal";
    const string TAG_OFFSET_TIME_ORIGINAL = "OffsetTimeOriginal";
    const string TAG_SUBSEC_DATETIME_ORIGINAL = "SubSecDateTimeOriginal";
    const string TAG_GPS_LATITUDE = "GPSLatitude";
    const string TAG_GPS_LONGITUDE = "GPSLongitude";
    const string GROUP_COMPOSITE = "Composite";
    const string TAG_ROTATION = "Rotation";

    // exif dates, w/ or w/o a fraction of a second
    static readonly string[] DATE_FORMATS = ["yyyy:MM:dd HH:mm:ss", "yyyy:MM:dd HH:mm:ss.FFFFFFF"];
    static readonly string[] DATE_FORMATS_WITH_OFFSET = ["yyyy:MM:dd HH:mm:sszzz", "yyyy:MM:dd HH:mm:ss.FFFFFFFzzz"];

    public JsonElement Json { get; init; }
    int _height = int.MinValue;
    int _width = int.MinValue;
    decimal? _latitude;
    decimal? _longitude;
    CaptureTime? _captureTime;
    bool _captureTimeRead;

    public ExifInfo(JsonElement json)
    {
        Json = json;
    }

    public int Height
    {
        get
        {
            if (_height != int.MinValue)
            {
                return _height;
            }

            _height = GetIntFromVal(FindFirstPropertyByName(Json, TAG_IMAGE_HEIGHT));

            return _height;
        }
    }

    public int Width
    {
        get
        {
            if (_width != int.MinValue)
            {
                return _width;
            }

            _width = GetIntFromVal(FindFirstPropertyByName(Json, TAG_IMAGE_WIDTH));

            return _width;
        }
    }

    // rotation for videos (derived by exiftool from the track's display matrix).  phones often store portrait videos
    // as landscape frames w/ a 90 / 270 rotation, which ffmpeg applies when encoding.  0 when not present.
    public int Rotation
    {
        get
        {
            if (
                Json.ValueKind == JsonValueKind.Object &&
                Json.TryGetProperty(GROUP_COMPOSITE, out var composite) &&
                composite.ValueKind == JsonValueKind.Object &&
                composite.TryGetProperty(TAG_ROTATION, out var rotation)
            )
            {
                var val = GetIntFromVal(rotation);

                return val == int.MinValue ? 0 : val;
            }

            return 0;
        }
    }

    /*
        when the media was captured, from the most precise tag the file has:

        - Composite:SubSecDateTimeOriginal - exiftool's combination of DateTimeOriginal, SubSecTimeOriginal and
          OffsetTimeOriginal (ex: 2025:10:04 14:29:04.75-04:00).  nikon and pixel files have it.  used rather than
          putting the parts together here, as exiftool reports SubSecTimeOriginal as a number, which loses a leading
          zero (.05 would read as .5).
        - DateTimeOriginal, w/ OffsetTimeOriginal when present
        - CreateDate, w/ OffsetTime when present.  for videos this is the quicktime date, which exiftool has already
          converted from utc and given an offset (-api QuickTimeUTC)

        the offset is what keeps media in capture order when the device's clock setting changes.  a camera whose
        daylight saving setting was switched off partway through a shoot records 22:21 -04:00 and then 21:26 -05:00
        three frames later: out of order as clock times, in order as instants.
    */
    public CaptureTime? CaptureTime
    {
        get
        {
            if (_captureTimeRead)
            {
                return _captureTime;
            }

            _captureTime =
                ParseCaptureTime(TAG_SUBSEC_DATETIME_ORIGINAL, null)
                ?? ParseCaptureTime(TAG_DATETIME_ORIGINAL, TAG_OFFSET_TIME_ORIGINAL)
                ?? ParseCaptureTime(TAG_CREATE_DATE, TAG_OFFSET_TIME);
            _captureTimeRead = true;

            return _captureTime;
        }
    }

    CaptureTime? ParseCaptureTime(string dateTag, string? offsetTag)
    {
        var date = GetStringFromVal(FindFirstPropertyByName(Json, dateTag));

        if (date == null)
        {
            return null;
        }

        // the value carries its own offset
        if (
            DateTimeOffset.TryParseExact(
                date,
                DATE_FORMATS_WITH_OFFSET,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces,
                out var withOffset
            )
        )
        {
            return new CaptureTime(withOffset.DateTime, withOffset.Offset);
        }

        // an invalid placeholder (ex: 0000:00:00 00:00:00) fails here, and is treated as no date
        if (
            !DateTime.TryParseExact(
                date,
                DATE_FORMATS,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces,
                out var local
            )
        )
        {
            return null;
        }

        var offset = offsetTag == null ? null : ParseOffset(GetStringFromVal(FindFirstPropertyByName(Json, offsetTag)));

        return new CaptureTime(local, offset);
    }

    // an exif offset tag, ex: -04:00
    static TimeSpan? ParseOffset(string? val)
    {
        if (
            val != null
            && DateTimeOffset.TryParseExact(
                $"2000:01:01 00:00:00{val.Trim()}",
                "yyyy:MM:dd HH:mm:sszzz",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var dto
            )
        )
        {
            return dto.Offset;
        }

        return null;
    }

    public decimal? Latitude
    {
        get
        {
            if (_latitude != null)
            {
                return _latitude;
            }

            var composite = CompositeElement;

            if(composite != null)
            {
                _latitude = GetDecimalFromNum(
                    FindFirstPropertyByName(composite.Value, TAG_GPS_LATITUDE)
                );
            }

            return _latitude;
        }
    }

    public decimal? Longitude
    {
        get
        {
            if (_longitude != null)
            {
                return _longitude;
            }

            var composite = CompositeElement;

            if(composite != null)
            {
                _longitude = GetDecimalFromNum(
                    FindFirstPropertyByName(composite.Value, TAG_GPS_LONGITUDE)
                );
            }

            return _longitude;
        }
    }

    public JsonElement? CompositeElement
    {
        get
        {
            return FindFirstPropertyByName(Json, "Composite");
        }
    }

    private static JsonElement? FindFirstPropertyByName(JsonElement root, string name)
    {
        if (root.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in root.EnumerateObject())
            {
                if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return prop.Value;
                }

                var found = FindFirstPropertyByName(prop.Value, name);

                if (found.HasValue)
                {
                    return found;
                }
            }
        }

        if (root.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in root.EnumerateArray())
            {
                var found = FindFirstPropertyByName(item, name);

                if (found.HasValue)
                {
                    return found;
                }
            }
        }

        return null;
    }

    private static int GetIntFromVal(JsonElement? prop)
    {
        if (prop == null)
        {
            return int.MinValue;
        }

        var valElem = prop.Value.ValueKind == JsonValueKind.Object && prop.Value.TryGetProperty("val", out var v)
            ? v
            : default;

        if (valElem.ValueKind == JsonValueKind.Number && valElem.TryGetInt32(out var i))
        {
            return i;
        }

        return int.MinValue;
    }

    private static string? GetStringFromVal(JsonElement? prop)
    {
        if (prop == null)
        {
            return null;
        }

        var valElem = prop.Value.ValueKind == JsonValueKind.Object && prop.Value.TryGetProperty("val", out var v)
            ? v
            : default;

        return valElem.ValueKind == JsonValueKind.String ? valElem.GetString() : null;
    }

    private static decimal? GetDecimalFromNum(JsonElement? prop)
    {
        if (prop == null)
        {
            return null;
        }

        var valElem = prop.Value.ValueKind == JsonValueKind.Object && prop.Value.TryGetProperty("num", out var v)
            ? v
            : default;

        if (valElem.ValueKind == JsonValueKind.Number && valElem.TryGetDecimal(out var d))
        {
            return d;
        }

        return null;
    }
}
