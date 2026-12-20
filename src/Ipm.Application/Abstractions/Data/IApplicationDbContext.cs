using Ipm.Domain.Activity;
using Ipm.Domain.Approvals;
using Ipm.Domain.Config;
using Ipm.Domain.Git;
using Ipm.Domain.Identity;
using Ipm.Domain.Organization;
using Ipm.Domain.Projects;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Abstractions.Data;

/// <summary>
/// The tables handlers read and write, without knowing PostgreSQL. Each part adds its <c>DbSet</c>s here.
/// Writes are committed with <see cref="IUnitOfWork.SaveChangesAsync"/>.
/// </summary>
public interface IApplicationDbContext
{
    // Part 01: identity.
    DbSet<User> Users { get; }

    DbSet<Role> Roles { get; }

    // Part 02: work item type settings.
    DbSet<WorkItemType> WorkItemTypes { get; }

    DbSet<RelationType> RelationTypes { get; }

    DbSet<SystemSettings> Settings { get; }

    // Part 03: statuses and workflows.
    DbSet<Status> Statuses { get; }

    DbSet<Workflow> Workflows { get; }

    // Part 04: projects.
    DbSet<Project> Projects { get; }

    DbSet<ProjectMember> ProjectMembers { get; }

    DbSet<ProjectStatusChange> ProjectStatusChanges { get; }

    DbSet<ProjectTemplate> ProjectTemplates { get; }

    // Part 05: work items.
    DbSet<WorkItem> WorkItems { get; }

    DbSet<WorkItemStatusChange> WorkItemStatusChanges { get; }

    // Part 05b: relations and comments.
    DbSet<WorkItemRelation> WorkItemRelations { get; }

    DbSet<Comment> Comments { get; }

    // Part 05d: files attached to comments.
    DbSet<CommentAttachment> CommentAttachments { get; }

    // Part 06: approvals.
    DbSet<ApprovalTemplate> ApprovalTemplates { get; }

    DbSet<ApprovalRequest> ApprovalRequests { get; }

    DbSet<Delegation> Delegations { get; }

    // Part 07: Git integration.
    DbSet<GitRepository> GitRepositories { get; }

    DbSet<GitEvent> GitEvents { get; }

    DbSet<WebhookDelivery> WebhookDeliveries { get; }

    DbSet<Notification> Notifications { get; }

    // Part 11: Telegram notifications.
    DbSet<TelegramLink> TelegramLinks { get; }

    DbSet<TelegramMessage> TelegramOutbox { get; }

    // Part 12: departments.
    DbSet<Department> Departments { get; }

    DbSet<DepartmentMembership> DepartmentMemberships { get; }

    // Part 13: the structure (folders and files) of a department.
    DbSet<DepartmentFolder> DepartmentFolders { get; }

    DbSet<DepartmentFile> DepartmentFiles { get; }

    DbSet<WorkItemAssignment> WorkItemAssignments { get; }

    // Part 14: OpenProject parity (phase 1).
    DbSet<ProjectVersion> ProjectVersions { get; }

    DbSet<ProjectField> ProjectFields { get; }

    DbSet<ProjectFieldSection> ProjectFieldSections { get; }

    DbSet<WorkItemAttachment> WorkItemAttachments { get; }

    DbSet<WorkItemWatcher> WorkItemWatchers { get; }

    // Part 15: OpenProject parity (phase 2).
    DbSet<TimeActivity> TimeActivities { get; }

    DbSet<TimeEntry> TimeEntries { get; }

    DbSet<CommentReaction> CommentReactions { get; }

    DbSet<WorkItemHistoryEntry> WorkItemHistory { get; }

    DbSet<ProjectHistoryEntry> ProjectHistory { get; }

    DbSet<ProjectDepartment> ProjectDepartments { get; }

    // Part 16: OpenProject parity (phase 3).
    DbSet<Meeting> Meetings { get; }

    DbSet<MeetingParticipant> MeetingParticipants { get; }

    DbSet<MeetingAgendaItem> MeetingAgendaItems { get; }

    DbSet<DocumentType> DocumentTypes { get; }

    DbSet<Document> Documents { get; }

    DbSet<DocumentAttachment> DocumentAttachments { get; }

    DbSet<SavedView> SavedViews { get; }

    DbSet<ProjectFavorite> ProjectFavorites { get; }
}
