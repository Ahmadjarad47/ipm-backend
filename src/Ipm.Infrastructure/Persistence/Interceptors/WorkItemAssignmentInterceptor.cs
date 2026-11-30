using Ipm.Application.Abstractions.Authentication;
using Ipm.Domain.Identity;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Ipm.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Spec 12 R6, the one place the assignment history is written. For every saved work item whose assignees changed, it opens a
/// <see cref="WorkItemAssignment"/> for each added user (with the department they are in now) and closes the open one of each removed user,
/// inside the same SaveChanges. So create, update, the bulk actions, an applied sensitive change and the seed are all covered. Must run first,
/// before the stamp and audit interceptors, so the rows it adds are stamped and audited too. It is the only writer of these rows.
/// <para>
/// A save that failed leaves its new and closed rows in the change tracker. If the same context is saved again, they are reconciled with the
/// assignees as they are then: a new row of someone no longer added is dropped, and a closing of someone no longer removed is undone.
/// </para>
/// <para>
/// Limitation: the change is the difference between the original and the current <see cref="WorkItem.AssigneeIds"/>, so the item must be
/// loaded and tracked before it changes. A detached item attached with <c>db.Update()</c> has no real original values and writes no history.
/// </para>
/// </summary>
public sealed class WorkItemAssignmentInterceptor(IUserContext userContext, TimeProvider timeProvider) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is not null)
        {
            RecordAsync(eventData.Context, CancellationToken.None).GetAwaiter().GetResult();
        }

        return base.SavingChanges(eventData, result);
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
        {
            await RecordAsync(eventData.Context, cancellationToken);
        }

        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private async Task RecordAsync(DbContext context, CancellationToken cancellationToken)
    {
        // Unchanged items are included (their difference is empty) for the rows an earlier failed save may have left waiting.
        var tracked = context.ChangeTracker.Entries<WorkItem>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Unchanged)
            .Select(Diff)
            .ToList();
        if (tracked.Count == 0)
        {
            return;
        }

        Reconcile(context, tracked);
        var changes = tracked.Where(c => c.Added.Count > 0 || c.Removed.Count > 0).ToList();
        if (changes.Count == 0)
        {
            return;
        }

        var now = timeProvider.GetUtcNow();
        var by = userContext.UserId;
        await CloseAsync(context, changes, now, by, cancellationToken);
        await OpenAsync(context, changes, now, by, cancellationToken);
    }

    private static (WorkItem Item, List<Guid> Added, List<Guid> Removed) Diff(EntityEntry<WorkItem> entry)
    {
        var assignees = entry.Property(i => i.AssigneeIds);
        if (entry.State == EntityState.Added)
        {
            return (entry.Entity, [.. entry.Entity.AssigneeIds.Distinct()], []);
        }

        if (!assignees.IsModified)
        {
            return (entry.Entity, [], []);
        }

        var before = assignees.OriginalValue ?? [];
        var after = entry.Entity.AssigneeIds;
        return (entry.Entity, [.. after.Except(before)], [.. before.Except(after)]);
    }

    /// <summary>Drops or undoes the rows of a failed save that the assignees no longer call for.</summary>
    private static void Reconcile(DbContext context, List<(WorkItem Item, List<Guid> Added, List<Guid> Removed)> tracked)
    {
        var pending = context.ChangeTracker.Entries<WorkItemAssignment>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified)
            .ToList();
        if (pending.Count == 0)
        {
            return;
        }

        var items = tracked.ToDictionary(c => c.Item.Id);
        foreach (var entry in pending)
        {
            var row = entry.Entity;
            if (!items.TryGetValue(row.WorkItemId, out var change))
            {
                continue;
            }

            if (entry.State == EntityState.Added)
            {
                if (!change.Added.Contains(row.UserId))
                {
                    entry.State = EntityState.Detached;
                }
            }
            else if (!change.Removed.Contains(row.UserId))
            {
                entry.CurrentValues.SetValues(entry.OriginalValues);
                entry.State = EntityState.Unchanged;
            }
        }
    }

    private static async Task CloseAsync(
        DbContext context, List<(WorkItem Item, List<Guid> Added, List<Guid> Removed)> changes, DateTimeOffset now, Guid? by,
        CancellationToken cancellationToken)
    {
        var itemIds = changes.Where(c => c.Removed.Count > 0).Select(c => c.Item.Id).ToList();
        if (itemIds.Count == 0)
        {
            return;
        }

        var open = await context.Set<WorkItemAssignment>()
            .Where(a => itemIds.Contains(a.WorkItemId) && a.UnassignedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var (item, _, removed) in changes)
        {
            foreach (var assignment in open.Where(a => a.WorkItemId == item.Id && removed.Contains(a.UserId)))
            {
                assignment.End(now, by);
            }
        }
    }

    private static async Task OpenAsync(
        DbContext context, List<(WorkItem Item, List<Guid> Added, List<Guid> Removed)> changes, DateTimeOffset now, Guid? by,
        CancellationToken cancellationToken)
    {
        var userIds = changes.SelectMany(c => c.Added).Distinct().ToList();
        if (userIds.Count == 0)
        {
            return;
        }

        var departments = await DepartmentsOfAsync(context, userIds, cancellationToken);

        // The rows still waiting from a failed save (reconciled above) are not added twice.
        var waiting = context.ChangeTracker.Entries<WorkItemAssignment>()
            .Where(e => e.State == EntityState.Added)
            .Select(e => (e.Entity.WorkItemId, e.Entity.UserId))
            .ToHashSet();

        foreach (var (item, added, _) in changes)
        {
            foreach (var userId in added.Where(id => !waiting.Contains((item.Id, id))))
            {
                // An unknown user has no department: the handlers refuse them before this point.
                if (departments.TryGetValue(userId, out var departmentId))
                {
                    context.Set<WorkItemAssignment>().Add(WorkItemAssignment.Start(item.Id, item.ProjectId, userId, departmentId, now, by));
                }
            }
        }
    }

    /// <summary>The current department of each user: the tracked ones as they are about to be saved, the rest in one query.</summary>
    private static async Task<Dictionary<Guid, Guid>> DepartmentsOfAsync(DbContext context, List<Guid> userIds, CancellationToken cancellationToken)
    {
        var found = context.ChangeTracker.Entries<User>()
            .Where(e => userIds.Contains(e.Entity.Id))
            .ToDictionary(e => e.Entity.Id, e => e.Entity.DepartmentId);

        var missing = userIds.Where(id => !found.ContainsKey(id)).ToList();
        if (missing.Count > 0)
        {
            var rows = await context.Set<User>().AsNoTracking()
                .Where(u => missing.Contains(u.Id))
                .Select(u => new { u.Id, u.DepartmentId })
                .ToListAsync(cancellationToken);
            foreach (var row in rows)
            {
                found[row.Id] = row.DepartmentId;
            }
        }

        return found;
    }
}
