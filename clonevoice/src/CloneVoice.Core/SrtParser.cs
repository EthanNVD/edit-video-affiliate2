using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace CloneVoice.Core;

public sealed record SrtCue(int Number, double Start, double End, string Text);

/// <summary>Lenient SubRip reader: BOM, CRLF/LF, ',' or '.' milliseconds, multi-line cues, styling tags.</summary>
public static partial class SrtParser
{
    public const double MaxMediaSeconds = 24 * 3600;

    public static IReadOnlyList<SrtCue> Parse(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var text = content.TrimStart('﻿').Replace("\r\n", "\n").Replace('\r', '\n');
        var cues = new List<SrtCue>();
        var lines = text.Split('\n');
        var blockNumber = 0;
        for (var index = 0; index < lines.Length; index++)
        {
            var match = Timing().Match(lines[index]);
            if (!match.Success) continue;
            blockNumber++;
            var number = index > 0 && int.TryParse(lines[index - 1].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
                ? parsed : blockNumber;
            var start = Seconds(match.Groups["s"].Value);
            var end = Seconds(match.Groups["e"].Value);
            if (end <= start)
                throw new ArgumentException($"Câu phụ đề số {number}: thời điểm kết thúc phải sau thời điểm bắt đầu.");
            if (end > MaxMediaSeconds) throw new ArgumentException($"Câu phụ đề số {number}: mốc thời gian vượt quá 24 giờ.");
            var body = new StringBuilder();
            for (index++; index < lines.Length && lines[index].Trim().Length > 0; index++)
            {
                // A following cue's number line with no blank separator would otherwise be read as speech.
                if (index + 1 < lines.Length && Timing().IsMatch(lines[index + 1]) && lines[index].Trim().All(char.IsAsciiDigit)) { index--; break; }
                if (Timing().IsMatch(lines[index])) { index--; break; }
                if (body.Length > 0) body.Append(' ');
                body.Append(lines[index].Trim());
            }
            cues.Add(new(number, start, end, Clean(body.ToString())));
        }
        if (cues.Count == 0) throw new ArgumentException("Không tìm thấy câu phụ đề hợp lệ. File SRT cần dòng thời gian dạng 00:00:01,000 --> 00:00:03,000.");
        if (!cues.Any(cue => cue.Text.Length > 0)) throw new ArgumentException("File SRT không có câu nào có chữ để đọc.");
        return cues.OrderBy(cue => cue.Start).ThenBy(cue => cue.Number).ToArray();
    }

    /// <summary>Speech window per cue: from its start until just before the next cue (or its own end for the last).</summary>
    public static double[] Windows(IReadOnlyList<SrtCue> cues, double gapSeconds = 0.1)
    {
        var windows = new double[cues.Count];
        for (var index = 0; index < cues.Count; index++)
        {
            // Speech may run on into the silence after its cue, but never into the next cue.
            var limit = index + 1 < cues.Count ? cues[index + 1].Start - gapSeconds : cues[index].End;
            windows[index] = Math.Max(0.2, limit - cues[index].Start);
        }
        return windows;
    }

    public static string Clean(string text)
    {
        text = Tags().Replace(text, " ");
        text = AssTags().Replace(text, " ");
        text = System.Net.WebUtility.HtmlDecode(text);
        return Spaces().Replace(text, " ").Trim();
    }

    private static double Seconds(string value)
    {
        var parts = value.Replace('.', ',').Split(':', ',');
        return int.Parse(parts[0], CultureInfo.InvariantCulture) * 3600 + int.Parse(parts[1], CultureInfo.InvariantCulture) * 60 +
            int.Parse(parts[2], CultureInfo.InvariantCulture) + int.Parse(parts[3].PadRight(3, '0')[..3], CultureInfo.InvariantCulture) / 1000.0;
    }

    [GeneratedRegex(@"^\s*(?<s>\d{1,2}:\d{2}:\d{2}[,.]\d{1,3})\s*-->\s*(?<e>\d{1,2}:\d{2}:\d{2}[,.]\d{1,3})")]
    private static partial Regex Timing();
    [GeneratedRegex(@"<[^>]{0,200}>")]
    private static partial Regex Tags();
    [GeneratedRegex(@"\{\\[^}]{0,200}\}")]
    private static partial Regex AssTags();
    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
