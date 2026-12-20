using FluentAssertions;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Application.Vocabs;
using JlptTrainer.Application.Vocabs.Commands.CreateVocab;
using JlptTrainer.Application.Vocabs.ImportVocabFromExcel;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;
using NSubstitute;

namespace JlptTrainer.Application.UnitTests.Vocabs;

public class VocabImportPreviewTests
{
    private static ExcelSheetRow Row(int number, string word, string reading = "read", string level = "N5", string meaning = "meaning") =>
        new(number, new Dictionary<string, string?> { ["Word"] = word, ["Reading"] = reading, ["Meaning"] = meaning, ["Level"] = level });

    [Fact]
    public async Task CompositeLevel_DoesNotReserveKeyOrReachWriter()
    {
        await using var db = new ApplicationDbContextFake();
        var reader = Substitute.For<IExcelReader>();
        reader.ReadSheet(Arg.Any<Stream>()).Returns(new List<ExcelSheetRow>
        {
            Row(7, "A", level: "N1,N2"), Row(9, "A", level: "N4")
        });
        var writer = Substitute.For<IVocabCatalogWriter>();
        Vocab? candidate = null;
        writer.InsertMissingAsync(Arg.Any<IReadOnlyList<Vocab>>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var candidates = call.Arg<IReadOnlyList<Vocab>>()!;
            candidate = candidates.SingleOrDefault();
            return candidates.Count;
        });
        var result = await new ImportVocabFromExcelCommandHandler(writer, db, reader, new CreateVocabCommandValidator()).Handle(new([1]), default);
        result.Errors.Select(e => e.RowNumber).Should().Equal(7);
        result.AcceptedCount.Should().Be(1);
        candidate.Should().NotBeNull();
        candidate!.Level.Should().Be(JlptLevel.N4);
    }

    [Fact]
    public async Task PreviewAndImport_RecheckKeysAndUseActualWriterCount()
    {
        await using var db = new ApplicationDbContextFake();
        db.Vocabs.Add(new Vocab { Word = "C", Reading = "read", Meaning = "meaning" });
        await db.SaveChangesAsync();
        var reader = Substitute.For<IExcelReader>();
        reader.ReadSheet(Arg.Any<Stream>()).Returns(new List<ExcelSheetRow> { Row(2,"A"), Row(4,"A",level:"N4"), Row(7,"X",level:"N6"), Row(9,"C"), Row(12,"B") });
        var writer = Substitute.For<IVocabCatalogWriter>();
        IReadOnlyList<Vocab>? submitted = null;
        writer.InsertMissingAsync(Arg.Any<IReadOnlyList<Vocab>>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            submitted = call.Arg<IReadOnlyList<Vocab>>()!;
            return submitted.Count(item => !db.Vocabs.Any(existing => existing.Word == item.Word && existing.Reading == item.Reading));
        });
        var handler = new ImportVocabFromExcelCommandHandler(writer, db, reader, new CreateVocabCommandValidator());
        var preview = await handler.Handle(new([1], true), default);
        preview.TotalRows.Should().Be(5);
        preview.AcceptedCount.Should().Be(2);
        preview.SkippedDuplicateCount.Should().Be(2);
        preview.Errors.Select(e => e.RowNumber).Should().Equal(7);
        await writer.DidNotReceive().InsertMissingAsync(Arg.Any<IReadOnlyList<Vocab>>(), Arg.Any<CancellationToken>());
        db.Vocabs.Add(new Vocab { Word = "B", Reading = "read", Meaning = "meaning" });
        await db.SaveChangesAsync();
        var import = await handler.Handle(new([1]), default);
        import.AcceptedCount.Should().Be(1);
        import.SkippedDuplicateCount.Should().Be(3);
        submitted!.Select(item => item.Word).Should().Equal("A", "C", "B");
        import.Errors.Select(e => e.RowNumber).Should().Equal(7);
    }

    [Fact]
    public async Task InvalidEarlierRow_DoesNotPreventValidSameKeyAndReadingIsPartOfKey()
    {
        await using var db = new ApplicationDbContextFake();
        var reader = Substitute.For<IExcelReader>();
        reader.ReadSheet(Arg.Any<Stream>()).Returns(new List<ExcelSheetRow> { Row(2,"A",meaning:""), Row(4,"A"), Row(7,"A",reading:"other") });
        var writer = Substitute.For<IVocabCatalogWriter>();
        writer.InsertMissingAsync(Arg.Any<IReadOnlyList<Vocab>>(), Arg.Any<CancellationToken>()).Returns(call => call.Arg<IReadOnlyList<Vocab>>()!.Count);
        var result = await new ImportVocabFromExcelCommandHandler(writer, db, reader, new CreateVocabCommandValidator()).Handle(new([1]), default);
        result.AcceptedCount.Should().Be(2);
        result.Errors.Select(e => e.RowNumber).Should().Equal(2);
    }

    [Fact]
    public async Task MeaningLengthBoundary_DoesNotReserveInvalidKey()
    {
        await using var db = new ApplicationDbContextFake();
        var reader = Substitute.For<IExcelReader>();
        reader.ReadSheet(Arg.Any<Stream>()).Returns(new List<ExcelSheetRow>
        {
            Row(2, "A", meaning: new string('a', 500)),
            Row(4, "B", meaning: new string('a', 501)), Row(7, "B")
        });
        var writer = Substitute.For<IVocabCatalogWriter>();
        writer.InsertMissingAsync(Arg.Any<IReadOnlyList<Vocab>>(), Arg.Any<CancellationToken>()).Returns(call => call.Arg<IReadOnlyList<Vocab>>()!.Count);
        var result = await new ImportVocabFromExcelCommandHandler(writer, db, reader, new CreateVocabCommandValidator()).Handle(new([1]), default);
        result.AcceptedCount.Should().Be(2);
        result.Errors.Select(e => e.RowNumber).Should().Equal(4);
    }
}
