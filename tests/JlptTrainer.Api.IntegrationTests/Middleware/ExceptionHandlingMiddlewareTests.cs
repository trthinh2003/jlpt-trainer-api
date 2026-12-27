using FluentAssertions;
using JlptTrainer.Api.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace JlptTrainer.Api.IntegrationTests.Middleware;

public class ExceptionHandlingMiddlewareTests
{
    [Theory]
    [InlineData(true, StatusCodes.Status499ClientClosedRequest)]
    [InlineData(false, StatusCodes.Status500InternalServerError)]
    public async Task Canceled_work_is_an_error_only_when_the_client_is_still_waiting(bool clientLeft, int status)
    {
        var context = new DefaultHttpContext { RequestAborted = new CancellationToken(clientLeft) };
        var middleware = new ExceptionHandlingMiddleware(_ => throw new OperationCanceledException(),
            NullLogger<ExceptionHandlingMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(status);
    }
}
