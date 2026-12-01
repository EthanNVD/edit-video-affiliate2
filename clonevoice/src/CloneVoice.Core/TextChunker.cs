using System.Globalization;
using System.Text;

namespace CloneVoice.Core;

public static class TextChunker
{
    private static readonly HashSet<string> Abbreviations = new(StringComparer.OrdinalIgnoreCase)
        { "TS", "ThS", "PGS", "GS", "TP", "Mr", "Mrs", "Ms", "Dr", "Prof", "v", "vd" };

    public static IReadOnlyList<string> Split(string text, int maxCharacters = 250)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (maxCharacters < 40 || maxCharacters > 2000) throw new ArgumentOutOfRangeException(nameof(maxCharacters));
        var normalized = text.Normalize(NormalizationForm.FormC).Replace("\r\n", "\n").Replace('\r', '\n');
        var result = new List<string>();
        foreach (var paragraph in normalized.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var current = new StringBuilder();
            foreach (var sentenceText in Sentences(paragraph))
            {
                foreach (var sentence in SplitLong(sentenceText.Trim(), maxCharacters))
                {
                    if (current.Length > 0 && Count(current.ToString()) + Count(sentence) + 1 > maxCharacters)
                    {
                        result.Add(current.ToString());
                        current.Clear();
                    }
                    if (current.Length > 0) current.Append(' ');
                    current.Append(sentence);
                }
            }
            if (current.Length > 0) result.Add(current.ToString());
        }
        return result;
    }

    public static int Count(string text) => StringInfo.ParseCombiningCharacters(text).Length;

    private static IEnumerable<string> Sentences(string paragraph)
    {
        var start = 0;
        for (var index = 0; index < paragraph.Length; index++)
        {
            if (!".!?。！？".Contains(paragraph[index])) continue;
            var end = index + 1;
            while (end < paragraph.Length && ".!?。！？\"'”’»)".Contains(paragraph[end])) end++;
            // Decimal numbers, dates, abbreviations and punctuation inside a word are not sentence boundaries.
            if (end < paragraph.Length && !char.IsWhiteSpace(paragraph[end])) continue;
            if (paragraph[index] == '.' && end == index + 1)
            {
                var wordStart = index - 1;
                while (wordStart >= start && char.IsLetter(paragraph[wordStart])) wordStart--;
                var word = paragraph[(wordStart + 1)..index];
                if (Abbreviations.Contains(word) || word.Length == 1 && char.IsLetter(word[0])) continue;
            }
            yield return paragraph[start..end];
            start = end;
            index = end - 1;
        }
        if (start < paragraph.Length) yield return paragraph[start..];
    }

    private static IEnumerable<string> SplitLong(string sentence, int max)
    {
        // Scan Unicode boundaries once, rather than repeatedly rescanning/copying a long remainder.
        var indexes = StringInfo.ParseCombiningCharacters(sentence);
        var first = 0;
        while (indexes.Length - first > max)
        {
            var start = indexes[first];
            var end = indexes[first + max];
            var minimum = start + (end - start) / 3;
            // Prefer a clause, then a word. Never cut a surrogate pair or a combining mark.
            var split = sentence.LastIndexOfAny([',', ';', ':', '，', '；', '：'], end - 1, end - start);
            if (split >= minimum) split++;
            else split = sentence.LastIndexOf(' ', end - 1, end - start);
            if (split < minimum) split = end;
            var next = Array.BinarySearch(indexes, split);
            if (next < 0) { split = end; next = first + max; }
            var part = sentence[start..split].Trim();
            if (part.Length > 0) yield return part;
            first = next;
            while (first < indexes.Length && char.IsWhiteSpace(sentence[indexes[first]])) first++;
        }
        if (first < indexes.Length)
        {
            var remaining = sentence[indexes[first]..].Trim();
            if (remaining.Length > 0) yield return remaining;
        }
    }
}
