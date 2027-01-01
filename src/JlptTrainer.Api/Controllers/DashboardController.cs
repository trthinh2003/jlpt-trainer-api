using JlptTrainer.Application.Dashboard.Queries.GetProgressStats;
using JlptTrainer.Application.Dashboard.Queries.GetStudyHeatmap;
using JlptTrainer.Application.Dashboard.Commands.OfferStudyRecommendations;
using JlptTrainer.Application.Dashboard.Commands.RecordGame;
using JlptTrainer.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json.Serialization;

namespace JlptTrainer.Api.Controllers
{

    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class DashboardController(ISender mediator) : ControllerBase
    {
        [HttpGet("heatmap")] // heatmap
        public async Task<ActionResult<List<HeatmapEntryDto>>> GetHeatmap(
            [FromQuery] int days = 365,
            CancellationToken cancellationToken = default)
        {
            var result = await mediator.Send(new GetStudyHeatmapQuery(days), cancellationToken);
            return Ok(result);
        }

        // tiến độ theo loại thẻ (Vocab/Kanji/Grammar) + xu hướng điểm Mock Test
        [HttpGet("progress")]
        public async Task<ActionResult<ProgressStatsResult>> GetProgress(CancellationToken cancellationToken)
        {
            var result = await mediator.Send(new GetProgressStatsQuery(), cancellationToken);
            return Ok(result);
        }

        [HttpPut("garden-plays/{id:guid}")]
        public async Task<IActionResult> RecordGarden(Guid id, CancellationToken cancellationToken)
        {
            await mediator.Send(new RecordGameCommand(id, GameKind.Garden), cancellationToken);
            return NoContent();
        }

        [HttpPut("stall-plays/{id:guid}")]
        public async Task<IActionResult> RecordStall(Guid id, CancellationToken cancellationToken)
        {
            await mediator.Send(new RecordGameCommand(id, GameKind.Stall), cancellationToken);
            return NoContent();
        }

        [HttpPut("talk-plays/{id:guid}")]
        public async Task<IActionResult> RecordTalk(Guid id, CancellationToken cancellationToken, [FromQuery] int secondsAgo = 0)
        {
            await mediator.Send(new RecordGameCommand(id, GameKind.Talk, secondsAgo), cancellationToken);
            return NoContent();
        }

        [HttpPost("study-recommendations")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<ActionResult<IReadOnlyList<StudyRecommendationDto>>> OfferStudyRecommendations(
            [FromBody] OfferStudyRecommendationsRequest request, CancellationToken cancellationToken)
        {
            var command = new OfferStudyRecommendationsCommand(request.CardType, request.Level);
            return Ok(await mediator.Send(command, cancellationToken));
        }

        public sealed record OfferStudyRecommendationsRequest(
            [property: JsonRequired] CardType CardType,
            [property: JsonRequired] JlptLevel Level);
    }
}
