using JlptTrainer.Application.TalkResults;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JlptTrainer.Api.Controllers;

[ApiController]
[Route("api/talk-results")]
[Authorize]
public sealed class TalkResultsController(ISender mediator) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TalkResult>>> Get(CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new GetTalkResults(), cancellationToken));

    [HttpPut]
    public async Task<IActionResult> Save(SaveTalkResults command, CancellationToken cancellationToken)
    {
        await mediator.Send(command, cancellationToken);
        return NoContent();
    }
}
