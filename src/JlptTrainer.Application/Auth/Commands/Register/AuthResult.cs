using System.Text.Json.Serialization;

namespace JlptTrainer.Application.Auth.Commands.Register
{
    /// `Token` chỉ đi ra ngoài qua cookie, không nằm trong JSON.
    public sealed record AuthResult(
        Guid UserId,
        string Email,
        string DisplayName,
        [property: JsonIgnore] string Token);
}
