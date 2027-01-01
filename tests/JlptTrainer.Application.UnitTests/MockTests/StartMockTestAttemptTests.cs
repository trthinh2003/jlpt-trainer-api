using FluentAssertions;
using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Application.MockTests;
using JlptTrainer.Application.MockTests.Commands.StartMockTestAttempt;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;
using NSubstitute;

namespace JlptTrainer.Application.UnitTests.MockTests;

public class StartMockTestAttemptTests
{
    private static async Task<MockTestAttemptDto> StartAsync(int words, int questions)
    {
        await using var db = new ApplicationDbContextFake();
        db.Vocabs.AddRange(Enumerable.Range(0, words).Select(i => new Vocab
            { Word = $"word{i}", Reading = $"reading{i}", Meaning = $"meaning{i}", Level = JlptLevel.N5 }));
        await db.SaveChangesAsync();
        var user = Substitute.For<ICurrentUserService>();
        user.UserId.Returns(Guid.NewGuid());
        return await new StartMockTestAttemptCommandHandler(db, user, TimeProvider.System)
            .Handle(new StartMockTestAttemptCommand(JlptLevel.N5, questions), default);
    }

    [Fact]
    public async Task Start_NeedsFourDifferentMeanings()
    {
        var start = () => StartAsync(words: 2, questions: 10);
        await start.Should().ThrowAsync<InsufficientDataException>();
    }

    [Theory]
    [InlineData(10, 5, 5)]
    [InlineData(5, 50, 5)]
    public async Task Start_OffersFourDifferentChoicesIncludingTheAnswer(int words, int asked, int expected)
    {
        var attempt = await StartAsync(words, asked);
        attempt.Questions.Should().HaveCount(expected);
        attempt.Questions.Should().OnlyContain(question => question.Choices.Length == 4
            && question.Choices.Distinct().Count() == 4
            && question.Choices.Contains(question.Word.Replace("word", "meaning")));
    }
}
