namespace JlptTrainer.Domain.Entities;

public sealed class MockTestAttemptQuestion
{
    private MockTestAttemptQuestion() { }

    public MockTestAttemptQuestion(int position, Guid sourceId, string word, string reading, string[] choices, int correctChoiceIndex)
    {
        Position = position;
        SourceId = sourceId;
        Word = word;
        Reading = reading;
        Choices = choices;
        CorrectChoiceIndex = correctChoiceIndex;
    }

    public Guid AttemptId { get; private set; }
    public int Position { get; private set; }
    public Guid? SourceId { get; private set; }
    public string Word { get; private set; } = null!;
    public string Reading { get; private set; } = null!;
    public string[] Choices { get; private set; } = [];
    public int CorrectChoiceIndex { get; private set; }
}
