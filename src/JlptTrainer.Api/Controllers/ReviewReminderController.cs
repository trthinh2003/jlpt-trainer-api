using JlptTrainer.Application.ReviewReminders;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace JlptTrainer.Api.Controllers;

[ApiController]
[Route("api/review-reminder")]
[Authorize]
public sealed class ReviewReminderController(ISender mediator) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ReviewReminderDto>> Get(CancellationToken ct) =>
        Ok(await mediator.Send(new GetReviewReminder(), ct));

    [HttpPut]
    public async Task<ActionResult<ReviewReminderDto>> Set(SetReviewReminder command, CancellationToken ct) =>
        Ok(await mediator.Send(command, ct));

    // Liên kết tắt nhắc trong email, dùng được khi chưa đăng nhập.
    [AllowAnonymous]
    [EnableRateLimiting("password-reset")]
    [HttpPost("stop")]
    public async Task<IActionResult> Stop(StopReviewReminder command, CancellationToken ct)
    {
        await mediator.Send(command, ct);
        return NoContent();
    }
}
