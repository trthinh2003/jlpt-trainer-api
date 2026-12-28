using System.Net.Mail;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Infrastructure;
using JlptTrainer.Infrastructure.Email;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace JlptTrainer.Api.IntegrationTests.ReviewCards;

public sealed class GmailRecipientErrorsTests
{
    [Fact]
    public async Task InvalidAddressIsRejectedBeforeConnectingToSmtp()
    {
        using var services = new ServiceCollection()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().Build())
            .AddInfrastructure()
            .BuildServiceProvider();
        var sender = services.GetRequiredService<IReviewReminderEmailSender>();
        var message = new ReviewReminderEmail("invalid-address", 1, Guid.NewGuid());

        await Assert.ThrowsAsync<ReminderRecipientRejectedException>(() => sender.SendAsync(message, default));
    }

    [Theory]
    [InlineData(550, "5.1.1 No such mailbox", true)]
    [InlineData(550, "5.2.1 Account inactive", true)]
    [InlineData(552, "5.2.2 Mailbox full", true)]
    [InlineData(550, "5.4.5 Daily user sending limit exceeded", false)]
    [InlineData(550, "5.7.1 Daily SMTP relay sending limit exceeded", false)]
    [InlineData(550, "5.1.10 Unknown error", false)]
    [InlineData(550, "Mailbox unavailable", false)]
    [InlineData(450, "4.2.1 Please try again later", false)]
    public void OnlySpecificRecipientFailuresConsumeTodaysAttempt(int status, string reply, bool rejected)
    {
        var error = new SmtpFailedRecipientException((SmtpStatusCode)status, "learner@example.invalid", reply);

        Assert.Equal(rejected, GmailRecipientErrors.IsRecipientRejection(error));
    }
}
