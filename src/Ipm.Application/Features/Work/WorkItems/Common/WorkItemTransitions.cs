using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Features.Approvals.Approvals.Common;
using Ipm.Application.Features.Identity.Common;
using Ipm.Domain.Approvals;
using Ipm.Domain.Common;
using Ipm.Domain.Config;
using Ipm.Domain.Identity;
using Ipm.Domain.Projects;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.WorkItems.Common;

/// <summary>
/// R7 to R9: the rules of moving an item to another status, shared by transition, close, reopen and the bulk transition.
/// The item is changed and its status change added to the context; the caller saves.
/// </summary>
internal static class WorkItemTransitions
{
    /// <summary>The statuses an item can reach from where it is, with the transition that gets there.</summary>
    public static async Task<IReadOnlyList<(Status Status, WorkflowTransition Transition)>> ReachableAsync(
        IApplicationDbContext db, Workflow workflow, Guid fromStatusId, CancellationToken cancellationToken)
    {
        var moves = workflow.Transitions.Where(t => t.FromStatusId == fromStatusId).ToList();
        var ids = moves.Select(m => m.ToStatusId).ToList();
        var statuses = await db.Statuses.AsNoTracking().Where(s => ids.Contains(s.Id) && s.IsActive).ToDictionaryAsync(s => s.Id, cancellationToken);
        return [.. moves.Where(m => statuses.ContainsKey(m.ToStatusId)).Select(m => (statuses[m.ToStatusId], m)).OrderBy(x => x.Item1.SortOrder)];
    }

    public static async Task<Result> ApplyAsync(
        IApplicationDbContext db, ISecurityEventLog securityLog, TimeProvider time,
        WorkItem item, Project project, Workflow workflow, UserAccess caller, Guid toStatusId, string? comment, CancellationToken cancellationToken)
    {
        if (item.IsArchived)
        {
            return WorkItemErrors.Archived;
        }

        if (project.IsArchived)
        {
            return WorkItemErrors.ProjectArchived;
        }

        var statuses = await db.Statuses.AsNoTracking()
            .Where(s => s.Id == item.StatusId || s.Id == toStatusId)
            .ToDictionaryAsync(s => s.Id, cancellationToken);
        if (!statuses.TryGetValue(item.StatusId, out var from) || !statuses.TryGetValue(toStatusId, out var to))
        {
            return WorkItemErrors.TransitionNotAllowed(statuses.GetValueOrDefault(item.StatusId)?.Name ?? "—", "—");
        }

        var transition = workflow.FindTransition(from.Id, to.Id);
        if (transition is null)
        {
            return WorkItemErrors.TransitionNotAllowed(from.Name, to.Name); // R7
        }

        if (!to.IsActive)
        {
            return WorkItemErrors.TargetStatusInactive; // R7
        }

        // Spec 15 R12: the roles (and author/assignee conditions) the transition is limited to.
        if (!TransitionRules.Allows(transition, caller, project.Id, item))
        {
            return WorkItemErrors.TransitionNotAllowed(from.Name, to.Name);
        }

        if (transition.Permission is { } permission && !caller.Can(permission, project.Id))
        {
            await securityLog.LogAsync(SecurityEventType.PermissionDenied, caller.UserId, null, permission: permission, cancellationToken: cancellationToken);
            return AuthErrors.Forbidden; // R7
        }

        if (transition.RequiresAssignee && item.AssigneeIds.Count == 0)
        {
            return WorkItemErrors.AssigneeRequired; // R7
        }

        if (transition.BlockedByOpenDependencies)
        {
            // R9 of part 05b: an item that something still open "blocks" cannot take this move.
            var blockers = await (
                    from r in db.WorkItemRelations.AsNoTracking()
                    join t in db.RelationTypes on r.RelationTypeId equals t.Id
                    join s in db.WorkItems on r.SourceId equals s.Id
                    join st in db.Statuses on s.StatusId equals st.Id
                    where r.TargetId == item.Id && t.Key == "blocks" && st.Category != StatusCategory.Done && st.Category != StatusCategory.Cancelled
                    orderby s.Number
                    select s.Ref)
                .ToListAsync(cancellationToken);
            if (blockers.Count > 0)
            {
                return WorkItemErrors.BlockedBy(blockers);
            }
        }

        // R9 of part 06: a move that needs an approval spends an approved request of the right event, once. Without one, only a holder of
        // audit.override may make it (and it is recorded).
        var overridden = false;
        if (transition.RequiresApproval)
        {
            var subject = new ApprovalSubject(ApprovalSubjectType.WorkItem, item.Id, project, item);
            var gate = await ApprovalGate.FindAsync(db, subject, ApprovalGate.ItemAction(from.Category), to.Id, time.GetUtcNow(), cancellationToken);
            if (gate.Request is { } approval)
            {
                approval.Consume(time.GetUtcNow());
            }
            else if (caller.Has(Permissions.AuditOverride))
            {
                overridden = true;
            }
            else
            {
                return gate.Drifted ? ApprovalErrors.ProtectedFieldsChanged : WorkItemErrors.ApprovalRequired;
            }
        }

        item.MoveTo(to.Id, to.Category, time.GetUtcNow());
        await WorkItemProgress.ApplyStatusAsync(db, item, to, cancellationToken); // spec 14 R14
        db.WorkItemStatusChanges.Add(WorkItemStatusChange.Create(item.Id, from.Id, to.Id, caller.UserId, comment, time.GetUtcNow(), overridden));
        return Result.Success();
    }
}
