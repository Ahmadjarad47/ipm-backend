using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.Comments.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.Comments.Commands.ReactToComment;

internal sealed class ReactToCommentCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog, TimeProvider time)
    : ICommandHandler<ReactToCommentCommand>
{
    public async ValueTask<Result> Handle(ReactToCommentCommand command, CancellationToken cancellationToken)
    {
        if (!CommentReaction.IsAllowed(command.Emoji))
        {
            return Error.Validation("Reaction.Invalid", "هذا التفاعل غير متاح."); // R8
        }

        var comment = await db.Comments.AsNoTracking().SingleOrDefaultAsync(c => c.Id == command.CommentId, cancellationToken);
        if (comment is null || comment.IsDeleted)
        {
            return CommentErrors.NotFound; // R7
        }

        var guarded = await CommentSubjects.GuardAsync(
            db, currentUser, access, securityLog, comment.SubjectType, comment.SubjectId, Permissions.CommentsCreate, track: false, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        var me = currentUser.UserId!.Value;
        var existing = await db.CommentReactions.SingleOrDefaultAsync(r => r.CommentId == comment.Id && r.UserId == me && r.Emoji == command.Emoji, cancellationToken);
        if (command.Add && existing is null)
        {
            db.CommentReactions.Add(CommentReaction.Create(comment.Id, me, command.Emoji, time.GetUtcNow()));
        }
        else if (!command.Add && existing is not null)
        {
            db.CommentReactions.Remove(existing);
        }
        else
        {
            return Result.Success();
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
