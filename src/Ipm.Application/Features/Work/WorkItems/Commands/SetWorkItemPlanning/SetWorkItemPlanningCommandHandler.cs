using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Abstractions.Settings;
using Ipm.Application.Features.Work.WorkItems.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Work;

namespace Ipm.Application.Features.Work.WorkItems.Commands.SetWorkItemPlanning;

internal sealed class SetWorkItemPlanningCommandHandler(
    IApplicationDbContext db, IOrganizationSettings settings, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : ICommandHandler<SetWorkItemPlanningCommand, WorkItemResponse>
{
    public async ValueTask<Result<WorkItemResponse>> Handle(SetWorkItemPlanningCommand command, CancellationToken cancellationToken)
    {
        var guarded = await WorkItemGuard.ChangeAsync(db, currentUser, access, securityLog, command.Id, Permissions.TasksView, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        var (item, project, caller) = (guarded.Value.Item, guarded.Value.Project, guarded.Value.Caller);
        if (!item.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        var editable = item.EnsureEditable();
        if (editable.IsFailure)
        {
            return editable.Error;
        }

        if (project.IsArchived)
        {
            return WorkItemErrors.ProjectArchived;
        }

        var planning = command.Planning;
        var checks = await WorkItemPlanningChecks.EnsureAsync(db, securityLog, caller, project, item, planning, cancellationToken);
        if (checks.IsFailure)
        {
            return checks.Error;
        }

        // R14: with progress following the status, the item keeps the progress of its status whatever was sent (null included).
        var progress = await WorkItemProgress.FollowsStatusAsync(db, cancellationToken) ? item.ProgressPercent : planning.ProgressPercent;
        var set = item.SetPlanning(planning.AccountableId, planning.VersionId, planning.EstimateHours, planning.RemainingHours, progress);
        if (set.IsFailure)
        {
            return set.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return item.ToResponse((await settings.GetAsync(cancellationToken)).EffectiveWorkingDays());
    }
}
