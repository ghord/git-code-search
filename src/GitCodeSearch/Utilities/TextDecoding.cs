using System;
using System.Globalization;
using System.Text;

namespace GitCodeSearch.Utilities;

/// <summary>
/// Decodes the content of files, which git gives as it is stored: UTF-8 mostly, but older files are often in the
/// ANSI code page of Windows, e.g. Windows-1250 for Polish, where a 'ą' is one byte that is no UTF-8 at all.
/// </summary>
internal static class TextDecoding
{
    /// <summary>
    /// The ANSI code page of the user's language (Windows-1250 for Polish), for text which is no UTF-8.
    /// Not the code page of the system: an English Windows used by a Polish developer has Windows-1252,
    /// which would turn a Polish 'ą' into a '¹'.
    /// </summary>
    public static Encoding Fallback { get; } = CreateFallback();

    private static Encoding CreateFallback()
    {
        try
        {
            return CodePagesEncodingProvider.Instance.GetEncoding(CultureInfo.CurrentCulture.TextInfo.ANSICodePage) ?? Encoding.Latin1;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
        {
            return Encoding.Latin1;
        }
    }

    /// <summary>
    /// UTF-8 when the text is valid UTF-8 (ASCII is too), otherwise <see cref="Fallback"/>.
    /// </summary>
    public static Encoding Detect(ReadOnlySpan<byte> bytes) => System.Text.Unicode.Utf8.IsValid(bytes) ? Encoding.UTF8 : Fallback;

    /// <summary>
    /// Decodes a line of a file, see <see cref="Detect"/>.
    /// </summary>
    public static string Decode(ReadOnlySpan<byte> bytes) => Detect(bytes).GetString(bytes);

    /// <summary>
    /// Decodes a whole file: by its byte order mark if it has one, otherwise as <see cref="Decode"/>.
    /// </summary>
    public static string DecodeFile(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]))
            return Encoding.UTF8.GetString(bytes[3..]);

        if (bytes.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE]))
            return Encoding.Unicode.GetString(bytes[2..]);

        if (bytes.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF]))
            return Encoding.BigEndianUnicode.GetString(bytes[2..]);

        return Decode(bytes);
    }
}
