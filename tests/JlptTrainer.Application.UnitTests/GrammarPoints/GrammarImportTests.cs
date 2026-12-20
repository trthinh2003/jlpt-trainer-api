using FluentAssertions;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Application.GrammarPoints;
using JlptTrainer.Application.GrammarPoints.Commands.CreateGrammarPoint;
using JlptTrainer.Application.GrammarPoints.Commands.ImportGrammarPointFromExcel;
using JlptTrainer.Domain.Entities;
using NSubstitute;

namespace JlptTrainer.Application.UnitTests.GrammarPoints;

public class GrammarImportTests
{
    private static ExcelSheetRow Row(int number, string pattern, string meaning = "meaning", string level = "N5", string example = "example") =>
        new(number, new Dictionary<string, string?> { ["Pattern"] = pattern, ["Meaning"] = meaning, ["Level"] = level, ["ExampleSentence"] = example });

    [Fact]
    public async Task PreviewAndImport_RecheckKeysAndIgnoreExampleInDuplicateKey()
    {
        await using var db = new ApplicationDbContextFake();
        db.GrammarPoints.Add(new GrammarPoint { Pattern = "C", Meaning = "meaning" });
        await db.SaveChangesAsync();
        var reader = Substitute.For<IExcelReader>();
        reader.ReadSheet(Arg.Any<Stream>()).Returns(new List<ExcelSheetRow> { Row(2,"A"), Row(4," A "," meaning ",example:"other"), Row(7,"X",level:"N6"), Row(9,"C"), Row(12,"B") });
        var writer = Substitute.For<IGrammarCatalogWriter>();
        IReadOnlyList<GrammarPoint>? submitted = null;
        writer.InsertMissingAsync(Arg.Any<IReadOnlyList<GrammarPoint>>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            submitted = call.Arg<IReadOnlyList<GrammarPoint>>()!;
            return submitted.Count(item => !db.GrammarPoints.Any(existing => existing.Pattern == item.Pattern && existing.Meaning == item.Meaning && existing.Level == item.Level));
        });
        var handler = new ImportGrammarPointFromExcelCommandHandler(writer, db, reader, new CreateGrammarPointCommandValidator());
        var preview = await handler.Handle(new([1], true), default);
        preview.TotalRows.Should().Be(5);
        preview.AcceptedCount.Should().Be(2);
        preview.SkippedDuplicateCount.Should().Be(2);
        preview.Errors.Select(e => e.RowNumber).Should().Equal(7);
        await writer.DidNotReceive().InsertMissingAsync(Arg.Any<IReadOnlyList<GrammarPoint>>(), Arg.Any<CancellationToken>());
        db.GrammarPoints.Add(new GrammarPoint { Pattern = "B", Meaning = "meaning" });
        await db.SaveChangesAsync();
        var import = await handler.Handle(new([1]), default);
        import.AcceptedCount.Should().Be(1);
        import.SkippedDuplicateCount.Should().Be(3);
        submitted!.Select(item => item.Pattern).Should().Equal("A", "C", "B");
        import.Errors.Select(e => e.RowNumber).Should().Equal(7);
    }

    [Fact]
    public async Task InvalidRowDoesNotReserveKey_AndMeaningLengthHasBoundary()
    {
        var reader = Substitute.For<IExcelReader>();
        reader.ReadSheet(Arg.Any<Stream>()).Returns(new List<ExcelSheetRow>
        {
            Row(2, "A", new string('a', 501)), Row(4, "A", new string('a', 500)), Row(7, "B", "")
        });
        var writer = Substitute.For<IGrammarCatalogWriter>();
        writer.InsertMissingAsync(Arg.Any<IReadOnlyList<GrammarPoint>>(), Arg.Any<CancellationToken>()).Returns(call => call.Arg<IReadOnlyList<GrammarPoint>>()!.Count);
        await using var db = new ApplicationDbContextFake();
        var result = await new ImportGrammarPointFromExcelCommandHandler(writer, db, reader, new CreateGrammarPointCommandValidator()).Handle(new([1]), default);
        result.AcceptedCount.Should().Be(1);
        result.Errors.Select(e => e.RowNumber).Should().Equal(2, 7);
    }

    [Fact]
    public async Task DuplicateKey_UsesTrimmedPatternMeaningAndLevelButNotExample()
    {
        var reader = Substitute.For<IExcelReader>();
        reader.ReadSheet(Arg.Any<Stream>()).Returns(new List<ExcelSheetRow>
        {
            Row(2, "A"), Row(3, " A ", " meaning ", example: "different"),
            Row(4, "B"), Row(5, "A", "other"), Row(6, "A", level: "N4")
        });
        var writer = Substitute.For<IGrammarCatalogWriter>();
        writer.InsertMissingAsync(Arg.Any<IReadOnlyList<GrammarPoint>>(), Arg.Any<CancellationToken>()).Returns(call => call.Arg<IReadOnlyList<GrammarPoint>>()!.Count);
        await using var db = new ApplicationDbContextFake();
        var result = await new ImportGrammarPointFromExcelCommandHandler(writer, db, reader, new CreateGrammarPointCommandValidator()).Handle(new([1]), default);
        result.AcceptedCount.Should().Be(4);
        result.SkippedDuplicateCount.Should().Be(1);
        result.Errors.Should().BeEmpty();
    }
}
