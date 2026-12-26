using FluentValidation;
using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace JlptTrainer.Application.ReviewCards.Commands.UndoReview;

public sealed record UndoReviewCommand(Guid ReviewCardId, Guid RequestId) : IRequest;

public sealed class UndoReviewCommandValidator : AbstractValidator<UndoReviewCommand>
{
    public UndoReviewCommandValidator()
    {
        RuleFor(command => command.ReviewCardId).NotEmpty();
        RuleFor(command => command.RequestId).NotEmpty();
    }
}

public sealed class UndoReviewCommandHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    TimeProvider timeProvider) : IRequestHandler<UndoReviewCommand>
{
    public async Task Handle(UndoReviewCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        // Đọc thẻ trước. Nếu một lần gửi trùng vừa hoàn tác xong thì lượt chấm đọc sau đã có UndoneAt.
        var card = await dbContext.ReviewCards.SingleOrDefaultAsync(
            c => c.Id == request.ReviewCardId && c.UserId == userId, cancellationToken);
        var review = await dbContext.ReviewEvents.SingleOrDefaultAsync(e =>
            e.UserId == userId && e.RequestId == request.RequestId && e.ReviewCardId == request.ReviewCardId, cancellationToken);
        if (review is null || card is null)
        {
            throw new NotFoundException(nameof(ReviewCard), request.ReviewCardId);
        }

        // Gửi lại yêu cầu hoàn tác không đổi lịch thêm lần nữa.
        if (review.UndoneAt is not null) return;

        if (!card.TryUndo(review, timeProvider.GetUtcNow()))
        {
            throw new ConflictException("Chỉ hoàn tác được lượt chấm gần nhất của thẻ.");
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            if (await dbContext.ReviewEvents.AsNoTracking().AnyAsync(
                e => e.Id == review.Id && e.UndoneAt != null, cancellationToken)) return;
            throw new ConflictException("Thẻ vừa thay đổi. Vui lòng tải lại danh sách ôn tập.");
        }
    }
}
