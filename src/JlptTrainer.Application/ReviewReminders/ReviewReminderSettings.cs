using FluentValidation;
using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace JlptTrainer.Application.ReviewReminders;

/// Hour là giờ Việt Nam, trống là đang tắt. Available cho biết máy chủ có gửi được email hay không.
public sealed record ReviewReminderDto(bool Available, int? Hour);

public sealed record GetReviewReminder : IRequest<ReviewReminderDto>;
public sealed record SetReviewReminder(int? Hour) : IRequest<ReviewReminderDto>;
public sealed record StopReviewReminder(Guid Token) : IRequest;

public sealed class SetReviewReminderValidator : AbstractValidator<SetReviewReminder>
{
    public SetReviewReminderValidator() => RuleFor(command => command.Hour).InclusiveBetween(0, 23);
}

public sealed class StopReviewReminderValidator : AbstractValidator<StopReviewReminder>
{
    public StopReviewReminderValidator() => RuleFor(command => command.Token).NotEmpty();
}

public sealed class ReviewReminderSettingsHandler(
    IApplicationDbContext db, ICurrentUserService currentUser, IReviewReminderEmailSender email)
    : IRequestHandler<GetReviewReminder, ReviewReminderDto>, IRequestHandler<SetReviewReminder, ReviewReminderDto>
{
    public async Task<ReviewReminderDto> Handle(GetReviewReminder request, CancellationToken ct)
    {
        var userId = currentUser.UserId;
        var hour = await db.Users.Where(user => user.Id == userId).Select(user => user.ReviewReminderHour).SingleAsync(ct);
        return new ReviewReminderDto(email.Enabled, hour);
    }

    public async Task<ReviewReminderDto> Handle(SetReviewReminder request, CancellationToken ct)
    {
        if (request.Hour is not null && !email.Enabled)
        {
            throw new ConflictException("Máy chủ chưa bật gửi email nhắc ôn.");
        }

        var userId = currentUser.UserId;
        var user = await db.Users.SingleOrDefaultAsync(user => user.Id == userId, ct)
            ?? throw new NotFoundException(nameof(User), userId);
        user.SetReviewReminder(request.Hour);
        await db.SaveChangesAsync(ct);
        return new ReviewReminderDto(email.Enabled, user.ReviewReminderHour);
    }
}

public sealed class StopReviewReminderHandler(IApplicationDbContext db) : IRequestHandler<StopReviewReminder>
{
    // Người nhận tắt được mà không cần đăng nhập. Mã lạ không báo lỗi để tránh dò mã.
    public Task Handle(StopReviewReminder request, CancellationToken ct) =>
        db.Users.Where(user => user.ReviewReminderToken == request.Token).ExecuteUpdateAsync(update => update
            .SetProperty(user => user.ReviewReminderHour, (int?)null)
            .SetProperty(user => user.ReviewReminderToken, (Guid?)null), ct);
}
