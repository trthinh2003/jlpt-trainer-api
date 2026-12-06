using FluentValidation;
using JlptTrainer.Application.Common.ExcelImport;
using JlptTrainer.Application.Common.Helpers;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Application.GrammarPoints.Commands.CreateGrammarPoint;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace JlptTrainer.Application.GrammarPoints.Commands.ImportGrammarPointFromExcel;

public sealed class ImportGrammarPointFromExcelCommandHandler(
    IGrammarCatalogWriter writer,
    IApplicationDbContext dbContext,
    IExcelReader excelReader,
    IValidator<CreateGrammarPointCommand> validator) : IRequestHandler<ImportGrammarPointFromExcelCommand, CatalogImportResult>
{
    public async Task<CatalogImportResult> Handle(ImportGrammarPointFromExcelCommand request, CancellationToken cancellationToken)
    {
        using var stream = new MemoryStream(request.FileContent);
        var rows = excelReader.ReadSheet(stream);
        var keysInWorkbook = new HashSet<(string Pattern, string Meaning, JlptLevel Level)>();
        var errors = new List<CatalogImportRowError>();
        var candidates = new List<GrammarPoint>();

        foreach (var row in rows)
        {
            var levelCell = row.Get("Level");
            if (!JlptLevelParser.TryParse(levelCell, out var level))
            {
                errors.Add(new CatalogImportRowError(row.Number, $"Level \"{levelCell}\" không hợp lệ (chấp nhận N1-N5 hoặc 1-5)."));
                continue;
            }

            var input = new CreateGrammarPointCommand(row.Get("Pattern") ?? "", row.Get("Meaning") ?? "",
                row.Get("ExampleSentence"), row.Get("ExampleSentenceMeaning"), level);
            var validation = await validator.ValidateAsync(input, cancellationToken);
            if (!validation.IsValid)
            {
                errors.Add(new CatalogImportRowError(row.Number,
                    string.Join(" · ", validation.Errors.Select(error => error.ErrorMessage))));
                continue;
            }

            if (!keysInWorkbook.Add((input.Pattern, input.Meaning, input.Level)))
            {
                continue;
            }

            candidates.Add(new GrammarPoint
            {
                Pattern = input.Pattern,
                Meaning = input.Meaning,
                ExampleSentence = input.ExampleSentence,
                ExampleSentenceMeaning = input.ExampleSentenceMeaning,
                Level = input.Level,
            });
        }

        var acceptedCount = request.PreviewOnly
            ? await CountMissingAsync(keysInWorkbook, cancellationToken)
            : await writer.InsertMissingAsync(candidates, cancellationToken);
        var duplicates = rows.Count - errors.Count - acceptedCount;
        return new CatalogImportResult(rows.Count, acceptedCount, duplicates, errors);
    }

    private async Task<int> CountMissingAsync(
        HashSet<(string Pattern, string Meaning, JlptLevel Level)> keys, CancellationToken cancellationToken)
    {
        if (keys.Count == 0)
        {
            return 0;
        }

        var patterns = keys.Select(key => key.Pattern).Distinct().ToArray();
        var existingKeys = await dbContext.GrammarPoints
            .Where(item => patterns.Contains(item.Pattern))
            .Select(item => new { item.Pattern, item.Meaning, item.Level })
            .ToListAsync(cancellationToken);
        return keys.Count - existingKeys.Count(key => keys.Contains((key.Pattern, key.Meaning, key.Level)));
    }
}
