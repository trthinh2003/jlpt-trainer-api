namespace JlptTrainer.Application.Dashboard.Queries.GetStudyHeatmap
{
    /// <param name="GameCount">Số lượt chơi có ít nhất một câu trả lời, gồm cả Đấu bạn bè và Vườn từ vựng.</param>
    public sealed record HeatmapEntryDto(DateOnly StudyDate, long ReviewCount, long GameCount = 0);
}
