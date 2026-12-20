using System.Globalization;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Events;
using Ipm.Application.Common;
using Ipm.Application.Features.Activity.Notifications.Common;
using Ipm.Domain.Activity;
using Ipm.Domain.Activity.Events;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ipm.Application.Features.Activity.Notifications.Handlers;

/// <summary>
/// Spec 08 R10 and R11: turns the domain events of the earlier parts into notifications. Each event is handled in a scope of its own (the
/// request context is already finished saving), and a failure here never reaches the request that raised the event (the dispatcher logs it).
/// </summary>
internal sealed class ActivityNotificationHandler(IServiceScopeFactory scopes) :
    IDomainEventHandler<WorkItemAssigneesChanged>,
    IDomainEventHandler<WorkItemStatusChanged>,
    IDomainEventHandler<CommentAdded>,
    IDomainEventHandler<ProjectMembersChanged>,
    IDomainEventHandler<ProjectStatusChanged>,
    IDomainEventHandler<CommentMentioned>,
    IDomainEventHandler<ApprovalStageOpened>,
    IDomainEventHandler<ApprovalDecided>,
    IDomainEventHandler<ApprovalSuperseded>,
    IDomainEventHandler<ApprovalReminded>,
    IDomainEventHandler<DelegationCreated>,
    IDomainEventHandler<PullRequestMerged>,
    IDomainEventHandler<WorkItemAccountableChanged>,
    IDomainEventHandler<MeetingInvited>
{
    private static string ItemLink(Guid id) => $"/work-items/{id}";

    private static string ProjectLink(Guid id) => $"/projects/{id}";

    private static string ApprovalLink(Guid id) => $"/approvals/{id}";

    public Task Handle(WorkItemAssigneesChanged e, CancellationToken ct) => RunAsync(async (db, emit) =>
    {
        var body = $"{e.Ref} {e.Title}";
        await emit.EmitAsync(NotificationKinds.WorkItemAssigned, e.Added, "تم تكليفك بعمل", body, ItemLink(e.WorkItemId), e.ProjectId, "work-item", e.WorkItemId, ct);
        await emit.EmitAsync(NotificationKinds.WorkItemUnassigned, e.Removed, "أُزيل تكليفك من عمل", body, ItemLink(e.WorkItemId), e.ProjectId, "work-item", e.WorkItemId, ct);
    }, ct);

    public Task Handle(WorkItemStatusChanged e, CancellationToken ct) => RunAsync(async (db, emit) =>
    {
        var people = await db.WorkItems.AsNoTracking().Where(i => i.Id == e.WorkItemId).Select(i => new { i.AssigneeIds, i.AccountableId }).SingleOrDefaultAsync(ct);
        var watchers = await WatchersAsync(db, e.WorkItemId, e.ProjectId, ct); // spec 14 R12, once each with the assignees
        var accountable = people?.AccountableId is { } a ? new[] { a } : []; // spec 16 R12, like an assignee
        var names = await StatusNamesAsync(db, e.FromStatusId, e.ToStatusId, ct);
        await emit.EmitAsync(
            NotificationKinds.WorkItemStatusChanged, (people?.AssigneeIds ?? []).Union(watchers).Union(accountable), "تغيّرت حالة عمل",
            $"{e.Ref}: {names[e.FromStatusId]} ← {names[e.ToStatusId]}",
            ItemLink(e.WorkItemId), e.ProjectId, "work-item", e.WorkItemId, ct);
    }, ct);

    /// <summary>Spec 14 R12: a new comment on a work item reaches its watchers, except the author and those it mentions (they get a mention).</summary>
    public Task Handle(CommentAdded e, CancellationToken ct) => RunAsync(async (db, emit) =>
    {
        if (e.SubjectType != CommentSubjectType.WorkItem)
        {
            return;
        }

        var item = await db.WorkItems.AsNoTracking().Where(i => i.Id == e.SubjectId).Select(i => new { i.ProjectId, i.Ref, i.AccountableId }).SingleOrDefaultAsync(ct);
        if (item is null)
        {
            return;
        }

        var watchers = await WatchersAsync(db, e.SubjectId, item.ProjectId, ct);
        var people = item.AccountableId is { } accountable ? watchers.Union([accountable]) : watchers; // spec 16 R12: the accountable once, with the watchers
        await emit.EmitAsync(
            NotificationKinds.WorkItemCommented, people.Where(w => w != e.AuthorId && !e.Mentioned.Contains(w)), "تعليق جديد على عمل تتابعه",
            $"{item.Ref}: {e.Preview}", ItemLink(e.SubjectId), item.ProjectId, "work-item", e.SubjectId, ct);
    }, ct);

    public Task Handle(ProjectMembersChanged e, CancellationToken ct) => RunAsync(async (db, emit) =>
    {
        await emit.EmitAsync(NotificationKinds.ProjectMemberAdded, e.Added, "أُضفت إلى مشروع", e.Name, ProjectLink(e.ProjectId), e.ProjectId, "project", e.ProjectId, ct);
        await emit.EmitAsync(NotificationKinds.ProjectMemberRemoved, e.Removed, "أُزيلت من مشروع", e.Name, "/projects", null, "project", e.ProjectId, ct);
    }, ct);

    public Task Handle(ProjectStatusChanged e, CancellationToken ct) => RunAsync(async (db, emit) =>
    {
        var members = await db.ProjectMembers.AsNoTracking().Where(m => m.ProjectId == e.ProjectId).Select(m => m.UserId).ToListAsync(ct);
        var names = await StatusNamesAsync(db, e.FromStatusId, e.ToStatusId, ct);
        await emit.EmitAsync(
            NotificationKinds.ProjectStatusChanged, members, "تغيّرت حالة مشروع", $"{e.Name}: {names[e.FromStatusId]} ← {names[e.ToStatusId]}",
            ProjectLink(e.ProjectId), e.ProjectId, "project", e.ProjectId, ct);
    }, ct);

    public Task Handle(CommentMentioned e, CancellationToken ct) => RunAsync(async (db, emit) =>
    {
        var onItem = e.SubjectType == CommentSubjectType.WorkItem;
        var projectId = onItem
            ? await db.WorkItems.AsNoTracking().Where(i => i.Id == e.SubjectId).Select(i => (Guid?)i.ProjectId).SingleOrDefaultAsync(ct)
            : e.SubjectId;
        if (projectId is null)
        {
            return;
        }

        await emit.EmitAsync(
            NotificationKinds.CommentMentioned, e.Mentioned, "تمت الإشارة إليك في تعليق", e.Preview, onItem ? ItemLink(e.SubjectId) : ProjectLink(e.SubjectId),
            projectId, onItem ? "work-item" : "project", e.SubjectId, ct);
    }, ct);

    public Task Handle(ApprovalStageOpened e, CancellationToken ct) => RunAsync(async (db, emit) =>
    {
        var request = await db.ApprovalRequests.AsNoTracking().SingleOrDefaultAsync(r => r.Id == e.RequestId, ct);
        if (request is null || request.CurrentStage == 0)
        {
            return;
        }

        var direct = request.DirectApproversOf(request.CurrentStage);
        var today = emit.Today;
        var delegates = await db.Delegations.AsNoTracking()
            .Where(d => d.IsActive && d.FromDate <= today && today <= d.ToDate && direct.Contains(d.FromUserId))
            .Select(d => d.ToUserId).ToListAsync(ct);
        await emit.EmitAsync(
            NotificationKinds.ApprovalRequested, direct.Concat(delegates).Where(u => u != request.RequesterId), "أُسند إليك طلب موافقة", request.Title,
            ApprovalLink(request.Id), request.ProjectId, "approval", request.Id, ct);
    }, ct);

    public Task Handle(ApprovalDecided e, CancellationToken ct) => RunAsync(async (db, emit) =>
    {
        var request = await db.ApprovalRequests.AsNoTracking().SingleOrDefaultAsync(r => r.Id == e.RequestId, ct);
        if (request is null)
        {
            return;
        }

        var label = e.Decision switch { "Approve" => "موافقة", "Reject" => "رفض", _ => "إرجاع" };
        await emit.EmitAsync(
            NotificationKinds.ApprovalDecided, [request.RequesterId], $"قرار على طلبك: {label}", request.Title, ApprovalLink(request.Id), request.ProjectId, "approval", request.Id, ct);
    }, ct);

    public Task Handle(ApprovalSuperseded e, CancellationToken ct) => RunAsync(async (db, emit) =>
    {
        var request = await db.ApprovalRequests.AsNoTracking().SingleOrDefaultAsync(r => r.Id == e.RequestId, ct);
        if (request is null)
        {
            return;
        }

        await emit.EmitAsync(
            NotificationKinds.ApprovalSuperseded, [request.RequesterId], "أُبطل طلب موافقة", $"{request.Title} — تغيّر حقل محمي، يلزم إعادة التقديم.",
            ApprovalLink(request.Id), request.ProjectId, "approval", request.Id, ct);
    }, ct);

    public Task Handle(ApprovalReminded e, CancellationToken ct) => RunAsync(async (db, emit) =>
    {
        var request = await db.ApprovalRequests.AsNoTracking().SingleOrDefaultAsync(r => r.Id == e.RequestId, ct);
        if (request is null || request.CurrentStage == 0)
        {
            return;
        }

        var direct = request.DirectApproversOf(request.CurrentStage);
        var today = emit.Today;
        var delegates = await db.Delegations.AsNoTracking()
            .Where(d => d.IsActive && d.FromDate <= today && today <= d.ToDate && direct.Contains(d.FromUserId))
            .Select(d => d.ToUserId).ToListAsync(ct);
        await emit.EmitAsync(
            NotificationKinds.ApprovalReminded, direct.Concat(delegates), "تذكير بطلب موافقة بانتظارك", request.Title, ApprovalLink(request.Id), request.ProjectId, "approval", request.Id, ct);
    }, ct);

    public Task Handle(DelegationCreated e, CancellationToken ct) => RunAsync(async (db, emit) =>
    {
        var from = await db.Users.AsNoTracking().Where(u => u.Id == e.FromUserId).Select(u => u.Name).SingleOrDefaultAsync(ct) ?? string.Empty;
        var body = string.Create(CultureInfo.InvariantCulture, $"{from}: {e.From:yyyy-MM-dd} ← {e.To:yyyy-MM-dd}");
        await emit.EmitAsync(
            NotificationKinds.ApprovalDelegated, [e.ToUserId], "فُوّضت إليك صلاحية الموافقة", body, "/approvals", null, "delegation", e.DelegationId, ct);
    }, ct);

    public Task Handle(PullRequestMerged e, CancellationToken ct) => RunAsync(async (db, emit) =>
    {
        var items = await db.WorkItems.AsNoTracking().Where(i => i.ProjectId == e.ProjectId && e.Refs.Contains(i.Ref)).Select(i => new { i.Id, i.Ref, i.AssigneeIds }).ToListAsync(ct);
        foreach (var item in items)
        {
            await emit.EmitAsync(
                NotificationKinds.GitPrMerged, item.AssigneeIds, "دُمج Pull Request مرتبط", $"{item.Ref}: {e.Title}", ItemLink(item.Id), e.ProjectId, "work-item", item.Id, ct);
        }
    }, ct);

    /// <summary>Spec 16 R12: the new accountable of a work item is told (not when they made themselves accountable).</summary>
    public Task Handle(WorkItemAccountableChanged e, CancellationToken ct) => RunAsync(async (db, emit) =>
        await emit.EmitAsync(
            NotificationKinds.WorkItemAccountable, [e.AccountableId], "أصبحت مسؤولاً عن عمل", $"{e.Ref} {e.Title}", ItemLink(e.WorkItemId), e.ProjectId,
            "work-item", e.WorkItemId, ct), ct);

    /// <summary>Spec 16 R2: everyone newly invited to a meeting is told.</summary>
    public Task Handle(MeetingInvited e, CancellationToken ct) => RunAsync(async (db, emit) =>
    {
        var body = string.Create(CultureInfo.InvariantCulture, $"{e.Title} — {RiyadhClock.LocalTime(e.StartsAt):yyyy-MM-dd HH:mm}");
        await emit.EmitAsync(NotificationKinds.MeetingInvited, e.Invited, "دُعيت إلى اجتماع", body, $"/meetings/{e.MeetingId}", e.ProjectId, "meeting", e.MeetingId, ct);
    }, ct);

    /// <summary>Spec 14 R11: watchers who are still members of the project and active.</summary>
    private static async Task<List<Guid>> WatchersAsync(IApplicationDbContext db, Guid workItemId, Guid projectId, CancellationToken ct) =>
        await db.WorkItemWatchers.AsNoTracking()
            .Where(w => w.WorkItemId == workItemId)
            .Where(w => db.ProjectMembers.Any(m => m.ProjectId == projectId && m.UserId == w.UserId))
            .Where(w => db.Users.Any(u => u.Id == w.UserId && u.IsActive))
            .Select(w => w.UserId)
            .ToListAsync(ct);

    private static async Task<Dictionary<Guid, string>> StatusNamesAsync(IApplicationDbContext db, Guid from, Guid to, CancellationToken ct)
    {
        var names = await db.Statuses.AsNoTracking().Where(s => s.Id == from || s.Id == to).ToDictionaryAsync(s => s.Id, s => s.Name, ct);
        names.TryAdd(from, string.Empty);
        names.TryAdd(to, string.Empty);
        return names;
    }

    private async Task RunAsync(Func<IApplicationDbContext, NotificationEmitter, Task> body, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var emitter = scope.ServiceProvider.GetRequiredService<NotificationEmitter>();
        if (!emitter.InRequest)
        {
            return;
        }

        await body(scope.ServiceProvider.GetRequiredService<IApplicationDbContext>(), emitter);
        await emitter.SaveAsync(cancellationToken);
    }
}
