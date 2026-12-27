using JlptTrainer.Application.PathProgress;
using JlptTrainer.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JlptTrainer.Api.Controllers;

[ApiController]
[Route("api/path-progress")]
[Authorize]
public sealed class PathProgressController(ISender mediator) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PathProgressDto>>> Get(CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new GetPathProgress(), cancellationToken));

    [HttpPut("{level}")]
    public async Task<IActionResult> Save(JlptLevel level, SavePathProgressRequest request, CancellationToken cancellationToken)
    {
        await mediator.Send(new SavePathProgress(level, request.Active, request.Lessons), cancellationToken);
        return NoContent();
    }

    public sealed record SavePathProgressRequest(string Active, IReadOnlyList<LessonProgress> Lessons);
}
