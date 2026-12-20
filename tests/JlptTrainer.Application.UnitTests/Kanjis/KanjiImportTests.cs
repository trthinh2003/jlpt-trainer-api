using FluentAssertions;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Application.Kanjis;
using JlptTrainer.Application.Kanjis.Commands.CreateKanji;
using JlptTrainer.Application.Kanjis.Commands.ImportKanjiFromExcel;
using JlptTrainer.Domain.Entities;
using NSubstitute;

namespace JlptTrainer.Application.UnitTests.Kanjis;

public class KanjiImportTests
{
    private static ExcelSheetRow Row(int number, string character, string level = "N5", string strokes = "2", string meaning = "meaning") =>
        new(number, new Dictionary<string, string?> { ["Character"] = character, ["Meaning"] = meaning, ["StrokeCount"] = strokes, ["Level"] = level });

    [Fact]
    public async Task PreviewAndImport_RecheckExistingKeysAndPreserveRowErrors()
    {
        await using var db = new ApplicationDbContextFake();
        db.Kanjis.Add(new Kanji { Character = "C", Meaning = "meaning", StrokeCount = 2 });
        await db.SaveChangesAsync();
        var reader = Substitute.For<IExcelReader>();
        reader.ReadSheet(Arg.Any<Stream>()).Returns(new List<ExcelSheetRow> { Row(2,"A"), Row(4,"A"), Row(7,"X","N6"), Row(9,"C"), Row(12,"B") });
        var writer = Substitute.For<IKanjiCatalogWriter>();
        IReadOnlyList<Kanji>? submitted = null;
        writer.InsertMissingAsync(Arg.Any<IReadOnlyList<Kanji>>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            submitted = call.Arg<IReadOnlyList<Kanji>>()!;
            return submitted.Count(item => !db.Kanjis.Any(existing => existing.Character == item.Character));
        });
        var handler = new ImportKanjiFromExcelCommandHandler(writer, db, reader, new CreateKanjiCommandValidator());
        var preview = await handler.Handle(new([1], true), default);
        preview.TotalRows.Should().Be(5);
        preview.AcceptedCount.Should().Be(2);
        preview.SkippedDuplicateCount.Should().Be(2);
        preview.Errors.Select(e => e.RowNumber).Should().Equal(7);
        await writer.DidNotReceive().InsertMissingAsync(Arg.Any<IReadOnlyList<Kanji>>(), Arg.Any<CancellationToken>());
        db.Kanjis.Add(new Kanji { Character = "B", Meaning = "meaning", StrokeCount = 2 });
        await db.SaveChangesAsync();
        var import = await handler.Handle(new([1]), default);
        import.AcceptedCount.Should().Be(1);
        import.SkippedDuplicateCount.Should().Be(3);
        submitted!.Select(item => item.Character).Should().Equal("A", "C", "B");
        submitted![0].OnYomi.Should().BeEmpty();
        submitted![0].KunYomi.Should().BeEmpty();
        import.Errors.Select(e => e.RowNumber).Should().Equal(7);
    }

    [Fact]
    public async Task InvalidFirstRowDoesNotReserveKey_AndStrokeCountMustBePositiveInteger()
    {
        var reader = Substitute.For<IExcelReader>();
        reader.ReadSheet(Arg.Any<Stream>()).Returns(new List<ExcelSheetRow> { Row(2,"A",strokes:"0"), Row(4,"A"), Row(7,"B",strokes:"1.5") });
        var writer = Substitute.For<IKanjiCatalogWriter>();
        writer.InsertMissingAsync(Arg.Any<IReadOnlyList<Kanji>>(), Arg.Any<CancellationToken>()).Returns(call => call.Arg<IReadOnlyList<Kanji>>()!.Count);
        await using var db = new ApplicationDbContextFake();
        var result = await new ImportKanjiFromExcelCommandHandler(writer, db, reader, new CreateKanjiCommandValidator()).Handle(new([1]), default);
        result.AcceptedCount.Should().Be(1);
        result.Errors.Select(e => e.RowNumber).Should().Equal(2, 7);
    }

    [Fact]
    public async Task MeaningLengthAndCharacterKey_AreValidatedAcrossLevels()
    {
        await using var db = new ApplicationDbContextFake();
        var reader = Substitute.For<IExcelReader>();
        reader.ReadSheet(Arg.Any<Stream>()).Returns(new List<ExcelSheetRow>
        {
            Row(2, "A", meaning: new string('a', 500)), Row(4, "A", level: "N4"),
            Row(7, "B", meaning: new string('a', 501)), Row(9, "B")
        });
        var writer = Substitute.For<IKanjiCatalogWriter>();
        writer.InsertMissingAsync(Arg.Any<IReadOnlyList<Kanji>>(), Arg.Any<CancellationToken>()).Returns(call => call.Arg<IReadOnlyList<Kanji>>()!.Count);
        var result = await new ImportKanjiFromExcelCommandHandler(writer, db, reader, new CreateKanjiCommandValidator()).Handle(new([1]), default);
        result.AcceptedCount.Should().Be(2);
        result.SkippedDuplicateCount.Should().Be(1);
        result.Errors.Select(e => e.RowNumber).Should().Equal(7);
    }
}
