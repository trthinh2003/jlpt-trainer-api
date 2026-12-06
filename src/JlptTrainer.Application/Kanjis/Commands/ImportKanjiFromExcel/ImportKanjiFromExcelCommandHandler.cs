using FluentValidation;
using JlptTrainer.Application.Common.ExcelImport;
using JlptTrainer.Application.Common.Helpers;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Application.Kanjis.Commands.CreateKanji;
using JlptTrainer.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace JlptTrainer.Application.Kanjis.Commands.ImportKanjiFromExcel;

public sealed class ImportKanjiFromExcelCommandHandler(
    IKanjiCatalogWriter writer,
    IApplicationDbContext dbContext,
    IExcelReader excelReader,
    IValidator<CreateKanjiCommand> validator) : IRequestHandler<ImportKanjiFromExcelCommand, CatalogImportResult>
{
    public async Task<CatalogImportResult> Handle(ImportKanjiFromExcelCommand request, CancellationToken cancellationToken)
    {
        using var stream = new MemoryStream(request.FileContent);
        var rows = excelReader.ReadSheet(stream);
        var keysInWorkbook = new HashSet<string>();
        var errors = new List<CatalogImportRowError>();
        var candidates = new List<Kanji>();

        foreach (var row in rows)
        {
            var levelCell = row.Get("Level");
            if (!JlptLevelParser.TryParse(levelCell, out var level))
            {
                errors.Add(new CatalogImportRowError(row.Number, $"Level \"{levelCell}\" không hợp lệ (chấp nhận N1-N5 hoặc 1-5)."));
                continue;
            }

            if (!int.TryParse(row.Get("StrokeCount"), out var strokeCount))
            {
                errors.Add(new CatalogImportRowError(row.Number, "StrokeCount phải là số nguyên."));
                continue;
            }

            var input = new CreateKanjiCommand(row.Get("Character") ?? "", row.Get("OnYomi") ?? "", row.Get("KunYomi") ?? "",
                row.Get("Meaning") ?? "", strokeCount, level);
            var validation = await validator.ValidateAsync(input, cancellationToken);
            if (!validation.IsValid)
            {
                errors.Add(new CatalogImportRowError(row.Number,
                    string.Join(" · ", validation.Errors.Select(error => error.ErrorMessage))));
                continue;
            }

            if (!keysInWorkbook.Add(input.Character))
            {
                continue;
            }

            candidates.Add(new Kanji
            {
                Character = input.Character,
                OnYomi = input.OnYomi,
                KunYomi = input.KunYomi,
                Meaning = input.Meaning,
                StrokeCount = input.StrokeCount,
                Level = input.Level,
            });
        }

        var acceptedCount = request.PreviewOnly
            ? await CountMissingAsync(keysInWorkbook, cancellationToken)
            : await writer.InsertMissingAsync(candidates, cancellationToken);
        var duplicates = rows.Count - errors.Count - acceptedCount;
        return new CatalogImportResult(rows.Count, acceptedCount, duplicates, errors);
    }

    private async Task<int> CountMissingAsync(HashSet<string> characters, CancellationToken cancellationToken)
    {
        if (characters.Count == 0)
        {
            return 0;
        }

        var existingCount = await dbContext.Kanjis.CountAsync(
            kanji => characters.Contains(kanji.Character), cancellationToken);
        return characters.Count - existingCount;
    }
}
