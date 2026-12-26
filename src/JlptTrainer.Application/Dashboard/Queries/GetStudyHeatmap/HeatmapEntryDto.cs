namespace JlptTrainer.Application.Dashboard.Queries.GetStudyHeatmap
{
    /// <param name="GameCount">Số trận đã lưu, có ít nhất một câu trả lời.</param>
    public sealed record HeatmapEntryDto(DateOnly StudyDate, long ReviewCount, long GameCount = 0);
}
