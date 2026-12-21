using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Identity.Common;
using Ipm.Application.Features.Work.SavedViews.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.SavedViews.Commands.DeleteSavedView;

internal sealed class DeleteSavedViewCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : ICommandHandler<DeleteSavedViewCommand>
{
    public async ValueTask<Result> Handle(DeleteSavedViewCommand command, CancellationToken cancellationToken)
    {
        var caller = await AccessChecks.CallerAsync(currentUser, access, cancellationToken);
        if (caller.IsFailure)
        {
            return caller.Error;
        }

        var view = await db.SavedViews.SingleOrDefaultAsync(v => v.Id == command.Id, cancellationToken);
        if (view is null || !SavedViewRules.CanSee(caller.Value, view))
        {
            return SavedViewErrors.NotFound; // R9
        }

        if (!SavedViewRules.CanEdit(caller.Value, view))
        {
            await securityLog.LogAsync(SecurityEventType.PermissionDenied, caller.Value.UserId, null, permission: Permissions.ViewsPublish, cancellationToken: cancellationToken);
            return AuthErrors.Forbidden;
        }

        if (!view.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        db.SavedViews.Remove(view);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
