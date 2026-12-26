using JlptTrainer.Domain.Enums;

namespace JlptTrainer.Application.Dashboard.Queries.GetProgressStats
{
    public sealed record MockTestTrendDto(DateOnly TakenDate, CardType CardType, JlptLevel Level, double AverageScore, long TestCount);
}
