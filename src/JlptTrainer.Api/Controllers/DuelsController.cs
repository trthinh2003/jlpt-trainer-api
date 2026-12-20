using JlptTrainer.Application.Battles.Duels;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.SignalR;

namespace JlptTrainer.Api.Controllers;

[Authorize]
public sealed class DuelHub : Hub { }

[ApiController, Authorize, Route("api/duels"), EnableRateLimiting("duels")]
public sealed class DuelsController(ISender sender, IHubContext<DuelHub> hub, IConfiguration config,
    IWebHostEnvironment environment, ILogger<DuelsController> logger) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<DuelView>> Act(DuelCommand request, CancellationToken ct)
    {
        if (request.Action is "create" or "join" &&
            !config.GetValue("Battle:AllowNewDuels", environment.IsDevelopment()))
            return Conflict(new { error = "Tạm ngừng nhận phòng mới." });

        var update = await sender.Send(request, ct);
        if (update.Other != null)
        {
            try
            {
                await hub.Clients.User(update.OtherId!.Value.ToString()).SendAsync("State", update.Other, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning("Duel notification failed. Client will resync.");
            }
        }
        return update.Mine;
    }
}
