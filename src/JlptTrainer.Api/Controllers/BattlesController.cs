using System.Text.Json.Serialization;
using JlptTrainer.Application.Battles;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JlptTrainer.Api.Controllers;

[ApiController, Authorize, Route("api/battles")]
public sealed class BattlesController(ISender sender) : ControllerBase
{
    public record Choice(Guid QuestionId, [property: JsonRequired] int ChoiceId, Guid RequestId);

    [HttpPost]
    public async Task<ActionResult<BattleDto>> Start(StartBattle request, CancellationToken ct)
    {
        var battle = await sender.Send(request, ct);
        return CreatedAtAction(nameof(Get), new { id = battle.Id }, battle);
    }

    [HttpGet("{id:guid}")]
    public Task<BattleDto> Get(Guid id, CancellationToken ct) => sender.Send(new GetBattle(id), ct);

    [HttpGet]
    public Task<BattleSummary[]> History(CancellationToken ct, [FromQuery] int page = 1) =>
        sender.Send(new GetBattles(page), ct);

    [HttpPost("{id:guid}/answers")]
    public Task<BattleDto> Answer(Guid id, Choice input, CancellationToken ct) =>
        sender.Send(new AnswerBattle(id, input.QuestionId, input.ChoiceId, input.RequestId), ct);
}
