using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Identity.Common;
using Ipm.Application.Features.Work.SavedViews.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Projects;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.SavedViews.Commands.UpdateSavedView;

internal sealed class UpdateSavedViewCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : ICommandHandler<UpdateSavedViewCommand, SavedViewResponse>
{
    public async ValueTask<Result<SavedViewResponse>> Handle(UpdateSavedViewCommand command, CancellationToken cancellationToken)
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

        if (command.ProjectId is { } projectId && projectId != view.ProjectId
            && (!caller.Value.Can(Permissions.ProjectsView, projectId) || !await db.Projects.AnyAsync(p => p.Id == projectId, cancellationToken)))
        {
            return ProjectErrors.NotFound;
        }

        // R9: making a view public, or moving a public view, needs views.publish in the new scope.
        var publishes = command.IsPublic && (!view.IsPublic || command.ProjectId != view.ProjectId);
        if (publishes && !SavedViewRules.CanPublish(caller.Value, command.ProjectId))
        {
            await securityLog.LogAsync(SecurityEventType.PermissionDenied, caller.Value.UserId, null, permission: Permissions.ViewsPublish, cancellationToken: cancellationToken);
            return AuthErrors.Forbidden;
        }

        var state = command.State.ValueKind == System.Text.Json.JsonValueKind.Undefined ? string.Empty : command.State.GetRawText();
        var updated = view.Update(command.ProjectId, command.Name, command.IsPublic, state);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await SavedViewRules.ToResponsesAsync(db, caller.Value, [view], cancellationToken)).Single();
    }
}
