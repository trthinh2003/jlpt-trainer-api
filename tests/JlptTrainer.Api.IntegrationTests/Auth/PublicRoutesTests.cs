using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace JlptTrainer.Api.IntegrationTests.Auth;

public sealed class PublicRoutesTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    [Fact]
    public void OnlyTheseRoutes_OpenWithoutAnAccount()
    {
        var open = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null
                || endpoint.Metadata.GetMetadata<IAuthorizeData>() is null)
            .SelectMany(endpoint => (endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["*"])
                .Select(method => $"{method} {endpoint.RoutePattern.RawText}"))
            .Order(StringComparer.Ordinal);

        Assert.Equal(
        [
            "* /api/health/live",
            "* /api/health/ready",
            "GET api/Auth/external",
            "GET api/GrammarPoints",
            "GET api/Kanjis",
            "GET api/Vocabs",
            "GET api/Vocabs/{id:guid}/image",
            "POST api/Auth/external/link",
            "POST api/Auth/external/{provider}",
            "POST api/Auth/forgot-password",
            "POST api/Auth/login",
            "POST api/Auth/register",
            "POST api/Auth/reset-password",
            "POST api/review-reminder/stop",
        ], open);
    }
}
