using JlptTrainer.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.Swagger;

namespace JlptTrainer.Api.IntegrationTests.Swagger;

public sealed class SwaggerSchemaTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    private readonly IDictionary<string, OpenApiSchema> _schemas =
        factory.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1").Components.Schemas;

    [Fact]
    public void Response_AlwaysHasEveryField()
    {
        var vocab = _schemas["VocabDto"];

        Assert.Equal(vocab.Properties.Keys.Order(), vocab.Required.Order());
        Assert.False(vocab.Properties["word"].Nullable);
        Assert.True(vocab.Properties["exampleSentence"].Nullable);
        Assert.True(_schemas["BattleDto"].Properties["question"].Nullable);
        Assert.True(_schemas["BattleDto"].Properties["remainingMs"].Nullable);
    }

    [Fact]
    public void Request_CanLeaveOutNullableFields()
    {
        Assert.Equal(["level", "meaning", "reading", "word"], _schemas["CreateVocabCommand"].Required.Order());
        Assert.Equal(["action"], _schemas["DuelCommand"].Required);
        Assert.Equal(["grade"], _schemas["SubmitReviewRequest"].Required);
        Assert.True(_schemas["SubmitAttemptRequest"].Properties["selectedChoices"].Items.Nullable);
    }

    [Fact]
    public void Enum_HasTheNameOfEachValue()
    {
        var level = _schemas[nameof(JlptLevel)];
        var names = Assert.IsType<OpenApiArray>(level.Extensions["x-enum-varnames"]).Cast<OpenApiString>().Select(name => name.Value);
        var values = level.Enum.Cast<OpenApiInteger>().Select(value => (JlptLevel)value.Value);

        Assert.Equal(values.Select(value => value.ToString()), names);
    }
}
