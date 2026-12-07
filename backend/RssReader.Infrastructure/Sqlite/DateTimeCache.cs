using System.Buffers;
using System.Globalization;

namespace RssReader.Infrastructure.Sqlite;

/// <summary>
/// Cached, allocation-free DateTime parser for SQLite "O" roundtrip format ("yyyy-MM-ddTHH:mm:ss.fffffffZ").
/// SQLite stores DateTime as ISO 8601 strings; ParseExact avoids the heavy culture-aware path.
/// </summary>
internal static class DateTimeCache
{
    private const string RoundtripFormat = "O";
    private static readonly char[] _formatBuffer = new char[40];

    private static readonly DateTimeStyles _styles = DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal;

    public static DateTime Parse(string s)
    {
        // Fast path: most rows use the full "O" roundtrip format.
        if (DateTime.TryParseExact(s, RoundtripFormat, CultureInfo.InvariantCulture, _styles, out var dt))
            return dt;
        // Fallback for older strings without 'Z' suffix or with different precision
        if (DateTime.TryParse(s, CultureInfo.InvariantCulture, _styles, out dt))
            return dt;
        return DateTime.MinValue;
    }

    public static DateTime? TryParse(string? s)
    {
        if (string.IsNullOrEmpty(s)) return null;
        return Parse(s);
    }
}