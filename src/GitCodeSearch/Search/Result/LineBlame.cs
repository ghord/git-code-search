using System;
using System.Globalization;

namespace GitCodeSearch.Search.Result;

/// <summary>
/// Who changed a line last, when and in which commit: the result of git blame for one line.
/// </summary>
/// <param name="Hash">The full hash of the commit; zeros for a line changed in the working tree and not committed.</param>
/// <param name="Summary">The first line of the message of the commit.</param>
internal sealed record LineBlame(string Hash, string Author, string AuthorMail, DateTimeOffset Date, string Summary)
{
    private const string UncommittedHash = "0000000000000000000000000000000000000000";

    public bool IsCommitted => !string.Equals(Hash, UncommittedHash, StringComparison.Ordinal);

    public string ShortHash => Hash.Length > 7 ? Hash[..7] : Hash;

    /// <summary>
    /// Parses the output of "git blame --porcelain" for one line.
    /// </summary>
    public static LineBlame? Parse(string porcelain)
    {
        ArgumentNullException.ThrowIfNull(porcelain);

        string? hash = null;
        string author = string.Empty;
        string mail = string.Empty;
        string summary = string.Empty;
        long? time = null;
        var offset = TimeSpan.Zero;

        foreach (var rawLine in porcelain.Split('\n'))
        {
            string line = rawLine.TrimEnd('\r');

            // the content of the line comes last, after a tab
            if (line.StartsWith('\t'))
                break;

            if (hash == null)
            {
                int space = line.IndexOf(' ', StringComparison.Ordinal);
                hash = space > 0 ? line[..space] : null;
                if (hash == null || hash.Length < 7)
                    return null;
                continue;
            }

            if (TryValue(line, "author ", out var value))
                author = value;
            else if (TryValue(line, "author-mail ", out value))
                mail = value.Trim('<', '>');
            else if (TryValue(line, "author-time ", out value) && long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long seconds))
                time = seconds;
            else if (TryValue(line, "author-tz ", out value))
                offset = ParseOffset(value);
            else if (TryValue(line, "summary ", out value))
                summary = value;
        }

        if (hash == null || time == null)
            return null;

        var date = DateTimeOffset.FromUnixTimeSeconds(time.Value).ToOffset(offset);
        return new LineBlame(hash, author, mail, date, summary);
    }

    private static bool TryValue(string line, string key, out string value)
    {
        bool found = line.StartsWith(key, StringComparison.Ordinal);
        value = found ? line[key.Length..] : string.Empty;
        return found;
    }

    /// <summary>
    /// "+0100" or "-0530", as git writes the time zone of the author.
    /// </summary>
    private static TimeSpan ParseOffset(string text)
    {
        if (text.Length != 5 || (text[0] != '+' && text[0] != '-')
            || !int.TryParse(text.AsSpan(1, 2), NumberStyles.None, CultureInfo.InvariantCulture, out int hours)
            || !int.TryParse(text.AsSpan(3, 2), NumberStyles.None, CultureInfo.InvariantCulture, out int minutes))
        {
            return TimeSpan.Zero;
        }

        var offset = new TimeSpan(hours, minutes, 0);
        return text[0] == '-' ? -offset : offset;
    }

    /// <summary>
    /// How long ago, e.g. "3 days ago", as code hosts show it.
    /// </summary>
    public static string Ago(DateTimeOffset date, DateTimeOffset now)
    {
        var age = now - date;
        if (age < TimeSpan.FromMinutes(1))
            return "just now";
        if (age < TimeSpan.FromHours(1))
            return Plural((int)age.TotalMinutes, "minute");
        if (age < TimeSpan.FromDays(1))
            return Plural((int)age.TotalHours, "hour");
        if (age < TimeSpan.FromDays(30))
            return Plural((int)age.TotalDays, "day");
        // 360 to 364 days are a year already, not "12 months"
        int months = (int)(age.TotalDays / 30);
        if (months < 12)
            return Plural(months, "month");
        return Plural(Math.Max(1, (int)(age.TotalDays / 365)), "year");

        static string Plural(int count, string unit) => count == 1 ? $"1 {unit} ago" : $"{count} {unit}s ago";
    }
}
