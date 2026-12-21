using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Projects.Projects.Common;
using Ipm.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Projects.Favorites.Commands.RemoveProjectFavorite;

internal sealed class RemoveProjectFavoriteCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : ICommandHandler<RemoveProjectFavoriteCommand>
{
    public async ValueTask<Result> Handle(RemoveProjectFavoriteCommand command, CancellationToken cancellationToken)
    {
        var guarded = await ProjectGuard.ReadAsync(db, currentUser, access, securityLog, command.ProjectId, cancellationToken); // R10
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        var me = guarded.Value.Caller.UserId;
        var favorite = await db.ProjectFavorites.SingleOrDefaultAsync(f => f.UserId == me && f.ProjectId == command.ProjectId, cancellationToken);
        if (favorite is not null)
        {
            db.ProjectFavorites.Remove(favorite);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Result.Success();
    }
}
