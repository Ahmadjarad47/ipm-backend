using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Projects.Projects.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Projects;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Projects.Favorites.Commands.AddProjectFavorite;

internal sealed class AddProjectFavoriteCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog, TimeProvider time)
    : ICommandHandler<AddProjectFavoriteCommand>
{
    public async ValueTask<Result> Handle(AddProjectFavoriteCommand command, CancellationToken cancellationToken)
    {
        var guarded = await ProjectGuard.ReadAsync(db, currentUser, access, securityLog, command.ProjectId, cancellationToken); // R10
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        var me = guarded.Value.Caller.UserId;
        if (await db.ProjectFavorites.AnyAsync(f => f.UserId == me && f.ProjectId == command.ProjectId, cancellationToken))
        {
            return Result.Success();
        }

        db.ProjectFavorites.Add(ProjectFavorite.Create(me, command.ProjectId, time.GetUtcNow()));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
