using JlptTrainer.Infrastructure.Services;

namespace JlptTrainer.Api.Auth;

public static class CatalogAuthorization
{
    public const string ManagePolicy = "ManageCatalog";
    internal const string ManageClaim = CurrentUserService.ManageCatalogClaim;
}
