using System.Net;
using System.Net.Http.Json;
using JlptTrainer.Application.PathProgress;
using JlptTrainer.Domain.Enums;

namespace JlptTrainer.Api.IntegrationTests.PathProgress;

public sealed class PathProgressEndpointsTests(ClockWebApplicationFactory factory) : IClassFixture<ClockWebApplicationFactory>
{
    private const string Route = "/api/path-progress";

    private static LessonProgress Lesson(
        string id, int step = -1, int[]? missed = null, int round = 0, bool recap = false, bool completed = false) =>
        new(id, step, missed ?? [], round, recap, completed);

    private static Task<HttpResponseMessage> Send(HttpClient client, JlptLevel level, string active, params LessonProgress[] lessons) =>
        client.PutAsJsonAsync($"{Route}/{(int)level}", new { active, lessons });

    private static async Task Save(HttpClient client, JlptLevel level, string active, params LessonProgress[] lessons) =>
        Assert.Equal(HttpStatusCode.NoContent, (await Send(client, level, active, lessons)).StatusCode);

    private static async Task<PathProgressDto[]> Load(HttpClient client) =>
        (await client.GetFromJsonAsync<PathProgressDto[]>(Route))!;

    [Fact]
    public async Task Progress_BelongsToTheSignedInLearner()
    {
        using var learner = factory.CreateClient();
        using var other = factory.CreateClient();
        using var guest = factory.CreateClient();
        await learner.AuthenticateAsync();
        await other.AuthenticateAsync();

        Assert.Empty(await Load(learner));
        await Save(learner, JlptLevel.N5, "k", Lesson("k", 4, [1, 4]), Lesson("vowels", 8, [], 1, true, true));
        await Save(other, JlptLevel.N5, "k", Lesson("k", 2));

        var path = Assert.Single(await Load(learner));
        Assert.Equal((JlptLevel.N5, "k"), (path.Level, path.Active));
        Assert.Equivalent(
            new[] { Lesson("k", 4, [1, 4]), Lesson("vowels", 8, [], 1, true, true) }, path.Lessons, strict: true);
        Assert.Equal(2, Assert.Single(Assert.Single(await Load(other)).Lessons).Step);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync(Route)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(guest, JlptLevel.N5, "k", Lesson("k"))).StatusCode);
    }

    [Fact]
    public async Task LessonsStudiedOnTwoDevices_KeepTheFurtherCopyInAnyOrder()
    {
        LessonProgress[] copies =
        [
            Lesson("k", 8, [2], 0, true, true),
            Lesson("k", 3, [0], 1, false, true),
            Lesson("k", 3, [1], 1, false, false),
            Lesson("k", -1, [], 1, false, true),
        ];
        var expected = Lesson("k", 3, [0, 1], 1, false, true);

        foreach (var order in new[] { copies, copies.Reverse(), copies.Concat(copies) })
        {
            using var learner = factory.CreateClient();
            await learner.AuthenticateAsync();
            foreach (var copy in order) await Save(learner, JlptLevel.N4, "k", copy);
            Assert.Equivalent(expected, Assert.Single(Assert.Single(await Load(learner)).Lessons), strict: true);
        }

        using var together = factory.CreateClient();
        await together.AuthenticateAsync();
        await Task.WhenAll(copies.Concat(copies).Select((copy, i) => Save(together, JlptLevel.N4, "k",
            i % 2 == 0 ? [copy, Lesson("s", i)] : [Lesson("s", i), copy])));
        var lessons = Assert.Single(await Load(together)).Lessons;
        Assert.Equivalent(new[] { expected, Lesson("s", 7) }, lessons, strict: true);
    }

    [Fact]
    public async Task LastOpenedLessonAndLevel_ComeFirst()
    {
        using var learner = factory.CreateClient();
        await learner.AuthenticateAsync();
        factory.Clock.Now = new DateTimeOffset(2026, 12, 27, 12, 0, 0, TimeSpan.Zero);
        await Save(learner, JlptLevel.N5, "s", Lesson("s", 2), Lesson("k", 1), Lesson("vowels", 5));
        factory.Clock.Now += TimeSpan.FromMinutes(1);
        await Save(learner, JlptLevel.N3, "while", Lesson("while"));
        Assert.Equal([(JlptLevel.N3, "while"), (JlptLevel.N5, "s")], (await Load(learner)).Select(path => (path.Level, path.Active)));

        factory.Clock.Now += TimeSpan.FromMinutes(1);
        await Save(learner, JlptLevel.N5, "vowels", Lesson("vowels"));
        var paths = await Load(learner);
        Assert.Equal([(JlptLevel.N5, "vowels"), (JlptLevel.N3, "while")], paths.Select(path => (path.Level, path.Active)));
        Assert.Equal(5, paths[0].Lessons[0].Step);
    }

    [Fact]
    public async Task N2_HasItsOwnProgressAndKeepsTheFurthestStep()
    {
        using var learner = factory.CreateClient();
        using var other = factory.CreateClient();
        await learner.AuthenticateAsync();
        await other.AuthenticateAsync();
        await Save(learner, JlptLevel.N3, "while", Lesson("while", 2));
        await Save(learner, JlptLevel.N2, "eventDesk", Lesson("eventDesk", 4, [1]));
        await Save(learner, JlptLevel.N2, "eventDesk", Lesson("eventDesk", 2));

        var paths = await Load(learner);
        var n2 = Assert.Single(paths, path => path.Level == JlptLevel.N2);
        Assert.Equal("eventDesk", n2.Active);
        Assert.Equivalent(Lesson("eventDesk", 4, [1]), Assert.Single(n2.Lessons), strict: true);
        Assert.Equal("while", Assert.Single(paths, path => path.Level == JlptLevel.N3).Active);
        Assert.Empty(await Load(other));
    }

    [Fact]
    public async Task InvalidProgress_IsRejectedWithoutSavingTheRest()
    {
        using var learner = factory.CreateClient();
        await learner.AuthenticateAsync();
        var valid = Lesson("k", 2, [2]);
        LessonProgress[][] rejected =
        [
            [],
            [valid, valid],
            [Lesson("vowels")],
            [valid, Lesson("")],
            [valid, Lesson("a b")],
            [valid, Lesson(new string('a', 41))],
            [valid, Lesson("s", -2)],
            [valid, Lesson("s", 100)],
            [valid, Lesson("s", 2, [3])],
            [valid, Lesson("s", 2, [-1])],
            [valid, Lesson("s", 2, [1, 1])],
            [valid, Lesson("s", 2, [], -1)],
            [valid, Lesson("s", 2, [], 10_000)],
            [valid, Lesson("s", 2, [], 0, recap: true)],
            [valid, .. Enumerable.Range(0, SavePathProgressValidator.MaxLessons).Select(i => Lesson($"s{i}"))],
        ];

        foreach (var lessons in rejected)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await Send(learner, JlptLevel.N5, "k", lessons)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(learner, JlptLevel.N1, "k", valid)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await learner.PutAsJsonAsync($"{Route}/5", new { active = "k" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await learner.PutAsJsonAsync($"{Route}/5", new { active = "k", lessons = new LessonProgress?[] { valid, null } })).StatusCode);
        Assert.Empty(await Load(learner));
    }
}
