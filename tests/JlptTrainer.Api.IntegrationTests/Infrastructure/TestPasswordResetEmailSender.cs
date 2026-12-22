using System.Collections.Concurrent;
using JlptTrainer.Application.Common.Interfaces;

namespace JlptTrainer.Api.IntegrationTests.Infrastructure;

internal sealed class TestPasswordResetEmailSender : IPasswordResetEmailSender
{
    private readonly ConcurrentDictionary<string, TaskCompletionSource<string>> _messages = new();

    public Task SendAsync(string email, string token, CancellationToken cancellationToken)
    {
        GetMessage(email).TrySetResult(token);
        return Task.CompletedTask;
    }

    public Task<string> ReceiveAsync(string email) => GetMessage(email).Task.WaitAsync(TimeSpan.FromSeconds(10));

    public bool WasSentTo(string email) => _messages.TryGetValue(email, out var message) && message.Task.IsCompletedSuccessfully;

    private TaskCompletionSource<string> GetMessage(string email) => _messages.GetOrAdd(
        email, _ => new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously));
}
