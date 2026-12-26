using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Domain.Enums;
using MediatR;

namespace JlptTrainer.Application.MockTests.Queries.GetMockTestQuestions;

public sealed class GetMockTestQuestionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetMockTestQuestionsQuery, List<MockTestQuestionDto>>
{
    public async Task<List<MockTestQuestionDto>> Handle(GetMockTestQuestionsQuery request, CancellationToken cancellationToken)
    {
        var questions = await MockTestQuestionGenerator.GenerateAsync(
            dbContext, CardType.Vocab, request.Level, request.QuestionCount, cancellationToken);
        return questions.Select(question => new MockTestQuestionDto(
            question.SourceId, question.Word, question.Reading, question.Choices.ToList())).ToList();
    }
}
