using JlptTrainer.Domain.Enums;

namespace JlptTrainer.Infrastructure.Auth;

public sealed class ExternalSignInSettings
{
    public const string SectionName = "ExternalSignIn";

    public ExternalClientSettings Google { get; set; } = new();
    public ExternalClientSettings GitHub { get; set; } = new();

    internal bool Enabled => Google.Enabled || GitHub.Enabled;
    internal bool IsValid() => Google.IsValid() && GitHub.IsValid();
    internal ExternalClientSettings For(SignInProvider provider) => provider == SignInProvider.Google ? Google : GitHub;
}

public sealed class ExternalClientSettings
{
    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;

    internal bool Enabled => !string.IsNullOrWhiteSpace(ClientId);
    internal bool IsValid() => string.IsNullOrWhiteSpace(ClientId) == string.IsNullOrWhiteSpace(ClientSecret);
}
