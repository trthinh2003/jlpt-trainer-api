using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace JlptTrainer.Application.MockTests;

internal static class MockTestQuestionGenerator
{
    private const int ChoicesPerQuestion = 4;

    internal sealed record Question(Guid SourceId, string Word, string Reading, string[] Choices, int CorrectChoiceIndex);

    private sealed record Entry(Guid Id, string Word, string Reading, string Meaning);

    public static async Task<List<Question>> GenerateAsync(
        IApplicationDbContext dbContext, CardType cardType, JlptLevel level, int count, CancellationToken cancellationToken)
    {
        var pool = await Entries(dbContext, cardType, level).ToArrayAsync(cancellationToken);
        var comparer = StringComparer.OrdinalIgnoreCase;
        var meanings = pool.Select(entry => entry.Meaning.Trim()).Distinct(comparer).ToArray();

        // Một mẫu ngữ pháp có thể có nhiều nghĩa, các nghĩa còn lại không được làm phương án sai.
        var meaningsByWord = pool.ToLookup(entry => entry.Word, entry => entry.Meaning.Trim());

        Random.Shared.Shuffle(pool.AsSpan());
        var questions = new List<Question>(Math.Min(count, pool.Length));
        foreach (var entry in pool)
        {
            if (questions.Count == count) break;
            var correct = entry.Meaning.Trim();
            var wrong = meanings.Except(meaningsByWord[entry.Word], comparer).ToArray();
            if (wrong.Length < ChoicesPerQuestion - 1) continue;
            Random.Shared.Shuffle(wrong.AsSpan());
            string[] choices = [correct, .. wrong.Take(ChoicesPerQuestion - 1)];
            Random.Shared.Shuffle(choices.AsSpan());
            questions.Add(new Question(entry.Id, entry.Word, entry.Reading, choices, Array.IndexOf(choices, correct)));
        }

        return questions.Count > 0
            ? questions
            : throw new InsufficientDataException($"Cần ít nhất {ChoicesPerQuestion} nghĩa khác nhau ở cấp {level} để tạo đề.");
    }

    private static IQueryable<Entry> Entries(IApplicationDbContext dbContext, CardType cardType, JlptLevel level) => cardType switch
    {
        CardType.Kanji => dbContext.Kanjis.Where(kanji => kanji.Level == level)
            .Select(kanji => new Entry(kanji.Id, kanji.Character, KanjiReading(kanji.OnYomi, kanji.KunYomi), kanji.Meaning)),
        CardType.Grammar => dbContext.GrammarPoints.Where(grammar => grammar.Level == level)
            .Select(grammar => new Entry(grammar.Id, grammar.Pattern, "", grammar.Meaning)),
        _ => dbContext.Vocabs.Where(vocab => vocab.Level == level)
            .Select(vocab => new Entry(vocab.Id, vocab.Word, vocab.Reading, vocab.Meaning)),
    };

    private static string KanjiReading(string onYomi, string kunYomi)
    {
        string[] readings = [onYomi.Length > 0 ? $"On {onYomi}" : "", kunYomi.Length > 0 ? $"Kun {kunYomi}" : ""];
        return string.Join(" · ", readings.Where(reading => reading.Length > 0));
    }
}
