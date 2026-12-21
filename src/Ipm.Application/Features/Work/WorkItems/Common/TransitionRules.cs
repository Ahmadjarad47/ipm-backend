using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Domain.Config;
using Ipm.Domain.Identity;
using Ipm.Domain.Projects;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.WorkItems.Common;

/// <summary>
/// Spec 15 R12, R13: who may take a transition. A transition without rules is open to anyone with <c>workflow.transition</c>; with rules,
/// the caller needs one of the listed project roles, and the rule's condition (always, as the author, as an assignee). Someone who holds
/// <c>workflow.transition</c> system-wide (the system administrator) is not bound by the rules, as in OpenProject.
/// </summary>
internal static class TransitionRules
{
    public static bool Allows(WorkflowTransition transition, UserAccess caller, Guid projectId, WorkItem item)
    {
        if (!transition.IsRestricted || caller.Has(Permissions.WorkflowTransition))
        {
            return true;
        }

        var roles = caller.ProjectRoles.GetValueOrDefault(projectId) ?? [];
        return transition.Rules!.Any(rule => roles.Contains(rule.RoleId) && rule.When switch
        {
            TransitionCondition.Author => item.CreatedBy == caller.UserId,
            TransitionCondition.Assignee => item.AssigneeIds.Contains(caller.UserId),
            _ => true,
        });
    }

    /// <summary>R13: the active statuses the caller may move this item to right now (empty when the item or its project is archived).</summary>
    public static async Task<IReadOnlyList<Guid>> AllowedTargetsAsync(
        IApplicationDbContext db, WorkItem item, Project project, UserAccess caller, CancellationToken cancellationToken)
    {
        if (item.IsArchived || project.IsArchived || !caller.Can(Permissions.WorkflowTransition, project.Id))
        {
            return [];
        }

        var type = await db.WorkItemTypes.AsNoTracking().SingleAsync(t => t.Id == item.TypeId, cancellationToken);
        var workflow = await WorkItemWorkflows.ForAsync(db, project, type, cancellationToken);
        if (workflow is null)
        {
            return [];
        }

        var reachable = await WorkItemTransitions.ReachableAsync(db, workflow, item.StatusId, cancellationToken);
        return [.. reachable
            .Where(r => r.Transition.Permission is null || caller.Can(r.Transition.Permission, project.Id))
            .Where(r => Allows(r.Transition, caller, project.Id, item))
            .Select(r => r.Status.Id)];
    }
}
