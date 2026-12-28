using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using JlptTrainer.Application.Auth.Commands.Register;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Application.ReviewCards.Commands.SubmitReview;
using JlptTrainer.Application.ReviewReminders;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;
using JlptTrainer.Infrastructure.Persistence;
using MediatR;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JlptTrainer.Api.IntegrationTests.ReviewCards;

public sealed class ReviewReminderTests(ReminderFactory factory) : IClassFixture<ReminderFactory>
{
    private const string Url = "/api/review-reminder";

    [Fact]
    public async Task Reminder_IsOffByDefaultAndValidatesTheHour()
    {
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Url)).StatusCode);
        await client.AuthenticateAsync();

        Assert.Equal(new ReviewReminderDto(true, null), await client.GetFromJsonAsync<ReviewReminderDto>(Url));
        Assert.Equal(HttpStatusCode.BadRequest, (await SetAsync(client, 24)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SetAsync(client, 0)).StatusCode);
        Assert.Equal(new ReviewReminderDto(true, 0), await client.GetFromJsonAsync<ReviewReminderDto>(Url));
        Assert.Equal(HttpStatusCode.OK, (await SetAsync(client, null)).StatusCode);
        Assert.Equal(new ReviewReminderDto(true, null), await client.GetFromJsonAsync<ReviewReminderDto>(Url));

        factory.Mail.Enabled = false;
        try
        {
            Assert.Equal(HttpStatusCode.Conflict, (await SetAsync(client, 8)).StatusCode);
            Assert.False((await client.GetFromJsonAsync<ReviewReminderDto>(Url))!.Available);
            Assert.Equal(HttpStatusCode.OK, (await SetAsync(client, null)).StatusCode);
        }
        finally { factory.Mail.Enabled = true; }
    }

    [Fact]
    public async Task Reminder_IsSentOncePerVietnamDay_OnlyWithDueCards()
    {
        using var learner = factory.CreateClient();
        using var idle = factory.CreateClient();
        using var quiet = factory.CreateClient();
        var account = await SignUpAsync(learner, dueCards: 2, hour: 8);
        var withoutCards = await SignUpAsync(idle, dueCards: 0, hour: 8);
        var turnedOff = await SignUpAsync(quiet, dueCards: 1, hour: null);

        // 00:59 UTC là 7:59 giờ Việt Nam.
        await RunAt(0, 59);
        Assert.Empty(factory.Mail.To(account));
        await RunAt(1, 0);
        await RunAt(1, 10);
        Assert.Equal(2, Assert.Single(factory.Mail.To(account)).DueCards);
        await RunAt(1, 0, day: 6);
        Assert.Equal(2, factory.Mail.To(account).Count);
        Assert.Empty(factory.Mail.To(withoutCards));
        Assert.Empty(factory.Mail.To(turnedOff));
    }

    [Fact]
    public async Task Reminder_IsSkippedWhenTheServerComesBackTooLate()
    {
        using var client = factory.CreateClient();
        var account = await SignUpAsync(client, dueCards: 1, hour: 13);
        await RunAt(8, 0);
        Assert.Empty(factory.Mail.To(account));
        await RunAt(7, 59, day: 6);
        Assert.Single(factory.Mail.To(account));
    }

    [Fact]
    public async Task Reminder_IsRetriedAfterAFailureAndNotDuplicatedByParallelRuns()
    {
        using var client = factory.CreateClient();
        var account = await SignUpAsync(client, dueCards: 1, hour: 20);
        factory.Mail.FailingAddress = account.Email;
        await RunAt(13, 0);
        Assert.Empty(factory.Mail.To(account));
        factory.Mail.FailingAddress = null;

        await Task.WhenAll(RunAt(13, 10), RunAt(13, 10), RunAt(13, 10));
        Assert.Single(factory.Mail.To(account));
    }

    [Fact]
    public async Task Reminder_ContinuesPastRejectedRecipients_AndResumesAfterServiceErrors()
    {
        var addresses = new List<string>();
        for (var i = 0; i < 4; i++)
        {
            using var client = factory.CreateClient();
            addresses.Add((await SignUpAsync(client, dueCards: 1, hour: 5)).Email);
        }
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var cursor = scope.ServiceProvider.GetRequiredService<ReviewReminderCursor>();
        var users = await db.Users.Where(user => addresses.Contains(user.Email)).OrderBy(user => user.Id)
            .Select(user => new { user.Id, user.Email }).ToListAsync();
        var last = (users[3].Id, users[3].Email);
        cursor.After = null;
        try
        {
            factory.Mail.Rejected.UnionWith(users.Take(3).Select(user => user.Email));
            await RunAt(22, 0); // 05:00 giờ Việt Nam hôm sau.
            Assert.Single(factory.Mail.To(last));

            factory.Mail.Rejected.Clear();
            factory.Mail.Unreachable.UnionWith(users.Take(3).Select(user => user.Email));
            cursor.After = null;
            await RunAt(22, 0, day: 6);
            Assert.Equal(users[2].Id, cursor.After);
            await RunAt(22, 10, day: 6);
            Assert.Equal(2, factory.Mail.To(last).Count);
            factory.Mail.Unreachable.Clear();
            factory.Mail.Rejected.UnionWith(users.Take(3).Select(user => user.Email));
            await RunAt(22, 20, day: 6);
            Assert.Equal(2, factory.Mail.To(last).Count);
            factory.Mail.Rejected.Clear();
            await RunAt(22, 30, day: 6);
            foreach (var user in users.Take(3)) Assert.Empty(factory.Mail.To((user.Id, user.Email)));
            await RunAt(22, 0, day: 7);
            foreach (var user in users.Take(3)) Assert.Single(factory.Mail.To((user.Id, user.Email)));
        }
        finally
        {
            cursor.After = null;
            factory.Mail.Rejected.Clear();
            factory.Mail.Unreachable.Clear();
        }
    }

    [Fact]
    public async Task StopLink_TurnsTheReminderOffWithoutSigningIn()
    {
        using var client = factory.CreateClient();
        using var guest = factory.CreateClient();
        var account = await SignUpAsync(client, dueCards: 1, hour: 16);
        await RunAt(9, 0);
        var token = Assert.Single(factory.Mail.To(account)).StopToken;

        Assert.Equal(HttpStatusCode.BadRequest, (await StopAsync(guest, Guid.Empty)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await StopAsync(guest, Guid.NewGuid())).StatusCode);
        Assert.Equal(16, (await client.GetFromJsonAsync<ReviewReminderDto>(Url))!.Hour);
        Assert.Equal(HttpStatusCode.NoContent, (await StopAsync(guest, token)).StatusCode);
        Assert.Null((await client.GetFromJsonAsync<ReviewReminderDto>(Url))!.Hour);

        await RunAt(9, 0, day: 6);
        Assert.Single(factory.Mail.To(account));
    }

    private static Task<HttpResponseMessage> SetAsync(HttpClient client, int? hour) => client.PutAsJsonAsync(Url, new { hour });
    private static Task<HttpResponseMessage> StopAsync(HttpClient client, Guid token) => client.PostAsJsonAsync($"{Url}/stop", new { token });

    private async Task RunAt(int utcHour, int minute, int day = 5)
    {
        factory.Clock.Now = new DateTimeOffset(2026, 12, day, utcHour, minute, 0, TimeSpan.Zero);
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ISender>().Send(new SendReviewReminders());
    }

    private async Task<(Guid Id, string Email)> SignUpAsync(HttpClient client, int dueCards, int? hour)
    {
        factory.Clock.Now = DateTimeOffset.UtcNow;
        AuthResult account = await client.AuthenticateAsync();
        (await SetAsync(client, hour)).EnsureSuccessStatusCode();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var due = SrsCalculator.InitialState(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));
        var later = SrsCalculator.InitialState(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero));
        db.ReviewCards.AddRange(Enumerable.Range(0, dueCards)
            .Select(_ => new ReviewCard(account.UserId, CardType.Vocab, Guid.NewGuid(), due))
            .Append(new ReviewCard(account.UserId, CardType.Vocab, Guid.NewGuid(), later)));
        await db.SaveChangesAsync();
        return (account.UserId, db.Users.Single(user => user.Id == account.UserId).Email);
    }
}

public sealed class ReminderFactory : CustomWebApplicationFactory
{
    public ClockWebApplicationFactory.TestClock Clock { get; } = new();
    public ReminderMail Mail { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            services.AddSingleton<IReviewReminderEmailSender>(Mail);
        });
    }

    public sealed class ReminderMail : IReviewReminderEmailSender
    {
        private readonly ConcurrentQueue<ReviewReminderEmail> _sent = new();
        public bool Enabled { get; set; } = true;
        public string? FailingAddress { get; set; }
        public HashSet<string> Rejected { get; } = [];
        public HashSet<string> Unreachable { get; } = [];

        public Task SendAsync(ReviewReminderEmail message, CancellationToken cancellationToken)
        {
            if (Unreachable.Contains(message.Email) || message.Email == FailingAddress) throw new IOException("offline");
            if (Rejected.Contains(message.Email)) throw new ReminderRecipientRejectedException(new IOException());
            _sent.Enqueue(message);
            return Task.CompletedTask;
        }

        public IReadOnlyList<ReviewReminderEmail> To((Guid Id, string Email) account) =>
            _sent.Where(message => message.Email == account.Email).ToList();
    }
}
