using System;

namespace GitCodeSearch.Utilities;

/// <summary>
/// Matches the text typed in the command palette against the names of the commands, as the palettes of code editors do:
/// the letters of the query must appear in the name in their order, not necessarily side by side ("tgp" finds "Toggle preview").
/// </summary>
internal static class FuzzyMatcher
{
    private const int LetterScore = 1;
    private const int WordStartBonus = 8;
    private const int ConsecutiveBonus = 5;
    private const int SubstringBonus = 20;
    private const int PrefixBonus = 10;

    /// <summary>
    /// The score of the match, higher for a better one, or null when the text does not contain the letters of the query.
    /// An empty query matches every text with a score of 0.
    /// </summary>
    public static int? Score(string query, string text)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(text);

        query = query.Trim();
        if (query.Length == 0)
            return 0;

        // jumping to a word start may skip the only place of a later letter, the leftmost letters match whenever any do
        int? score = ScoreLetters(query, text, preferWordStarts: true) ?? ScoreLetters(query, text, preferWordStarts: false);
        if (score is not int letters)
            return null;

        int substring = text.IndexOf(query, StringComparison.OrdinalIgnoreCase);
        if (substring >= 0)
        {
            letters += SubstringBonus;
            if (substring == 0)
                letters += PrefixBonus;
        }

        return letters;
    }

    private static int? ScoreLetters(string query, string text, bool preferWordStarts)
    {
        int score = 0;
        int textIndex = 0;
        int previousMatch = -2;

        foreach (char letter in query)
        {
            if (char.IsWhiteSpace(letter))
                continue;

            int match = FindLetter(text, letter, textIndex, preferWordStarts);
            if (match < 0)
                return null;

            score += LetterScore;
            if (IsWordStart(text, match))
                score += WordStartBonus;
            if (match == previousMatch + 1)
                score += ConsecutiveBonus;

            previousMatch = match;
            textIndex = match + 1;
        }

        return score;
    }

    /// <summary>
    /// The next occurrence of the letter; with <paramref name="preferWordStarts"/> one which starts a word comes first,
    /// so "sr" in "Save results" takes the "r" of "results".
    /// </summary>
    private static int FindLetter(string text, char letter, int start, bool preferWordStarts)
    {
        int first = -1;
        for (int i = start; i < text.Length; i++)
        {
            if (char.ToUpperInvariant(text[i]) != char.ToUpperInvariant(letter))
                continue;

            if (!preferWordStarts || IsWordStart(text, i))
                return i;

            if (first < 0)
                first = i;
        }

        return first;
    }

    private static bool IsWordStart(string text, int index)
    {
        if (index == 0)
            return true;

        char previous = text[index - 1];
        char current = text[index];
        return !char.IsLetterOrDigit(previous) || (char.IsUpper(current) && char.IsLower(previous));
    }
}
