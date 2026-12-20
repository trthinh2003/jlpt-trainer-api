using FluentAssertions;
using JlptTrainer.Application.Common.Helpers;
using JlptTrainer.Domain.Enums;

namespace JlptTrainer.Application.UnitTests.Vocabs;

public class JlptLevelParserTests
{
    [Theory]
    [InlineData(null, JlptLevel.N5)]
    [InlineData(" ", JlptLevel.N5)]
    [InlineData(" n4 ", JlptLevel.N4)]
    [InlineData("N1", JlptLevel.N1)]
    [InlineData("N5", JlptLevel.N5)]
    [InlineData("1", JlptLevel.N1)]
    [InlineData("2", JlptLevel.N2)]
    [InlineData("3", JlptLevel.N3)]
    [InlineData("4", JlptLevel.N4)]
    [InlineData("5", JlptLevel.N5)]
    public void ValidLevels_AreParsed(string? input, JlptLevel expected)
    {
        JlptLevelParser.TryParse(input, out var level).Should().BeTrue();
        level.Should().Be(expected);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("6")]
    [InlineData("N0")]
    [InlineData("N6")]
    [InlineData("unknown")]
    [InlineData("N1,N2")]
    [InlineData(" n2, N2 ")]
    [InlineData("N1,N4")]
    [InlineData("N01")]
    public void InvalidLevels_AreRejected(string input)
    {
        JlptLevelParser.TryParse(input, out _).Should().BeFalse();
    }
}
