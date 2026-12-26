using System.Security.Cryptography;
using System.Text.Json;
using JlptTrainer.Application.Common.Interfaces;
using Microsoft.AspNetCore.DataProtection;

namespace JlptTrainer.Infrastructure.Auth;

internal sealed class ExternalLinkTickets(IDataProtectionProvider protection) : IExternalLinkTickets
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private readonly ITimeLimitedDataProtector _protector =
        protection.CreateProtector("JlptTrainer.ExternalLinkTicket.v2").ToTimeLimitedDataProtector();

    public string Issue(ExternalLinkTicket ticket) => _protector.Protect(JsonSerializer.Serialize(ticket), Lifetime);

    public ExternalLinkTicket? Read(string ticket)
    {
        try
        {
            return JsonSerializer.Deserialize<ExternalLinkTicket>(_protector.Unprotect(ticket));
        }
        catch (Exception error) when (error is CryptographicException or FormatException or JsonException)
        {
            return null;
        }
    }
}
