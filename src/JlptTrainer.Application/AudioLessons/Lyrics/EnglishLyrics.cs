using FluentValidation;
using FluentValidation.Results;

namespace JlptTrainer.Application.AudioLessons.Lyrics;

internal static class EnglishLyrics
{
    public static string? Stored(string? source) => string.IsNullOrWhiteSpace(source) ? null : source;

    public static LyricLine[] AddTo(LyricLine[] lines, string? source)
    {
        if (Stored(source) is not { } lrc) return lines;
        var english = LrcLyrics.Parse(lrc).ToDictionary(line => line.StartMs, line => line.Text);
        var unknown = english.Keys.Except(lines.Select(line => line.StartMs)).ToArray();
        if (unknown.Length > 0)
            throw new ValidationException([new ValidationFailure(nameof(EnglishLyrics),
                $"Mốc [{TimeSpan.FromMilliseconds(unknown[0]):mm\\:ss\\.fff}] của lời Anh không có trong lời gốc.")]);

        return lines.Select(line => english.TryGetValue(line.StartMs, out var text) && text.Length > 0
            ? line with { English = text } : line).ToArray();
    }
}
