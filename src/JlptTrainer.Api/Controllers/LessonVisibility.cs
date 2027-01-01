using System.Text.Json.Serialization;

namespace JlptTrainer.Api.Controllers;

public sealed record LessonVisibility([property: JsonRequired] bool IsHidden);
