namespace JlptTrainer.Application.Common.Helpers;

public static class VietnamTime
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(7);

    public static DateTimeOffset From(DateTimeOffset time) => time.ToOffset(Offset);

    public static DateTimeOffset StartOfDay(DateTimeOffset time) => new DateTimeOffset(From(time).Date, Offset).ToUniversalTime();
}
