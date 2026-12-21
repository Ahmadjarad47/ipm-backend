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

namespace Ipm.Application.Features.Work.SavedViews.Commands.CreateSavedView;

internal sealed class CreateSavedViewCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : ICommandHandler<CreateSavedViewCommand, SavedViewResponse>
{
    public async ValueTask<Result<SavedViewResponse>> Handle(CreateSavedViewCommand command, CancellationToken cancellationToken)
    {
        var caller = await AccessChecks.CallerAsync(currentUser, access, cancellationToken);
        if (caller.IsFailure)
        {
            return caller.Error;
        }

        if (command.ProjectId is { } projectId
            && (!caller.Value.Can(Permissions.ProjectsView, projectId) || !await db.Projects.AnyAsync(p => p.Id == projectId, cancellationToken)))
        {
            return ProjectErrors.NotFound;
        }

        if (command.IsPublic && !SavedViewRules.CanPublish(caller.Value, command.ProjectId)) // R9
        {
            await securityLog.LogAsync(SecurityEventType.PermissionDenied, caller.Value.UserId, null, permission: Permissions.ViewsPublish, cancellationToken: cancellationToken);
            return AuthErrors.Forbidden;
        }

        var state = command.State.ValueKind == System.Text.Json.JsonValueKind.Undefined ? string.Empty : command.State.GetRawText();
        var created = SavedView.Create(caller.Value.UserId, command.ProjectId, command.Name, command.IsPublic, state);
        if (created.IsFailure)
        {
            return created.Error;
        }

        db.SavedViews.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await SavedViewRules.ToResponsesAsync(db, caller.Value, [created.Value], cancellationToken)).Single();
    }
}
