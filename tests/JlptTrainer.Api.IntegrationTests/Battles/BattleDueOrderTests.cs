using System.Net;
using System.Net.Http.Json;
using JlptTrainer.Application.Battles;
using JlptTrainer.Application.ReviewCards.Commands.SubmitReview;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;
using JlptTrainer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JlptTrainer.Api.IntegrationTests.Battles;

public class BattleDueOrderTests(ClockWebApplicationFactory factory) : IClassFixture<ClockWebApplicationFactory>
{
    [Fact]
    public async Task DueDeck_SelectsFirstFourteenByTimeAndIdAcrossRealPostgresQuery()
    {
        var now = new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);
        factory.Clock.Now = now;
        using var client = factory.CreateClient();
        using var other = factory.CreateClient();
        var owner = await client.AuthenticateAsync();
        var peer = await other.AuthenticateAsync();
        var words = Enumerable.Range(0, 18).Select(i => new Vocab
        {
            Word = $"word{i}", Reading = $"reading{i}", Meaning = $"meaning{i % 4}",
            Level = i == 16 ? JlptLevel.N4 : JlptLevel.N5
        }).ToArray();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.Vocabs.AddRange(words);
            for (var i = 0; i < words.Length; i++)
            {
                var user = i == 15 ? peer.UserId : owner.UserId;
                var due = i == 14 ? now.AddTicks(10) : now;
                db.ReviewCards.Add(new ReviewCard(user, CardType.Vocab, words[i].Id, SrsCalculator.InitialState(due)));
            }
            await db.SaveChangesAsync();
        }
        using var response = await client.PostAsJsonAsync("/api/battles", new { level = JlptLevel.N5, dueOnly = true });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var battleId = (await response.Content.ReadFromJsonAsync<BattleDto>())!.Id;
        using var checkScope = factory.Services.CreateScope();
        var check = checkScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var battle = await check.Battles.AsNoTracking().SingleAsync(b => b.Id == battleId);
        var expected = words.Take(14).Append(words[17]).OrderBy(v => v.Id).Take(14).Select(v => v.Id);
        Assert.Equal(expected, battle.Questions.Select(q => q.VocabId));
        Assert.Equal(14, battle.Questions.Length);
    }
}
