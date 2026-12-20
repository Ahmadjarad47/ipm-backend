using Ipm.Application.Abstractions.Data;
using Ipm.Domain.Activity;
using Ipm.Domain.Approvals;
using Ipm.Domain.Common;
using Ipm.Domain.Config;
using Ipm.Domain.Git;
using Ipm.Domain.Identity;
using Ipm.Domain.Organization;
using Ipm.Domain.Projects;
using Ipm.Domain.Work;
using Ipm.Infrastructure.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Infrastructure.Persistence;

/// <summary>
/// The single EF Core context over PostgreSQL. It is also the ASP.NET Core Identity user store
/// (<see cref="User"/> is the user; we do not use Identity roles, our <see cref="Role"/> carries permissions).
/// Each business module maps its tables in its own schema through IEntityTypeConfiguration classes.
/// </summary>
public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityUserContext<User, Guid>(options), IUnitOfWork, IApplicationDbContext
{
    public DbSet<Role> Roles => Set<Role>();

    public DbSet<WorkItemType> WorkItemTypes => Set<WorkItemType>();

    public DbSet<RelationType> RelationTypes => Set<RelationType>();

    public DbSet<SystemSettings> Settings => Set<SystemSettings>();

    public DbSet<Status> Statuses => Set<Status>();

    public DbSet<Workflow> Workflows => Set<Workflow>();

    public DbSet<Project> Projects => Set<Project>();

    public DbSet<ProjectMember> ProjectMembers => Set<ProjectMember>();

    public DbSet<ProjectStatusChange> ProjectStatusChanges => Set<ProjectStatusChange>();

    public DbSet<ProjectTemplate> ProjectTemplates => Set<ProjectTemplate>();

    public DbSet<WorkItem> WorkItems => Set<WorkItem>();

    public DbSet<WorkItemStatusChange> WorkItemStatusChanges => Set<WorkItemStatusChange>();

    public DbSet<WorkItemRelation> WorkItemRelations => Set<WorkItemRelation>();

    public DbSet<Comment> Comments => Set<Comment>();

    public DbSet<CommentAttachment> CommentAttachments => Set<CommentAttachment>();

    public DbSet<ApprovalTemplate> ApprovalTemplates => Set<ApprovalTemplate>();

    public DbSet<ApprovalRequest> ApprovalRequests => Set<ApprovalRequest>();

    public DbSet<Delegation> Delegations => Set<Delegation>();

    public DbSet<GitRepository> GitRepositories => Set<GitRepository>();

    public DbSet<GitEvent> GitEvents => Set<GitEvent>();

    public DbSet<WebhookDelivery> WebhookDeliveries => Set<WebhookDelivery>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<TelegramLink> TelegramLinks => Set<TelegramLink>();

    public DbSet<TelegramMessage> TelegramOutbox => Set<TelegramMessage>();

    public DbSet<Department> Departments => Set<Department>();

    public DbSet<DepartmentMembership> DepartmentMemberships => Set<DepartmentMembership>();

    public DbSet<DepartmentFolder> DepartmentFolders => Set<DepartmentFolder>();

    public DbSet<DepartmentFile> DepartmentFiles => Set<DepartmentFile>();

    public DbSet<WorkItemAssignment> WorkItemAssignments => Set<WorkItemAssignment>();

    public DbSet<ProjectVersion> ProjectVersions => Set<ProjectVersion>();

    public DbSet<ProjectField> ProjectFields => Set<ProjectField>();

    public DbSet<ProjectFieldSection> ProjectFieldSections => Set<ProjectFieldSection>();

    public DbSet<WorkItemAttachment> WorkItemAttachments => Set<WorkItemAttachment>();

    public DbSet<WorkItemWatcher> WorkItemWatchers => Set<WorkItemWatcher>();

    public DbSet<TimeActivity> TimeActivities => Set<TimeActivity>();

    public DbSet<TimeEntry> TimeEntries => Set<TimeEntry>();

    public DbSet<CommentReaction> CommentReactions => Set<CommentReaction>();

    public DbSet<WorkItemHistoryEntry> WorkItemHistory => Set<WorkItemHistoryEntry>();

    public DbSet<ProjectHistoryEntry> ProjectHistory => Set<ProjectHistoryEntry>();

    public DbSet<ProjectDepartment> ProjectDepartments => Set<ProjectDepartment>();

    public DbSet<Meeting> Meetings => Set<Meeting>();

    public DbSet<MeetingParticipant> MeetingParticipants => Set<MeetingParticipant>();

    public DbSet<MeetingAgendaItem> MeetingAgendaItems => Set<MeetingAgendaItem>();

    public DbSet<DocumentType> DocumentTypes => Set<DocumentType>();

    public DbSet<Document> Documents => Set<Document>();

    public DbSet<DocumentAttachment> DocumentAttachments => Set<DocumentAttachment>();

    public DbSet<SavedView> SavedViews => Set<SavedView>();

    public DbSet<ProjectFavorite> ProjectFavorites => Set<ProjectFavorite>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<SecurityEvent> SecurityEvents => Set<SecurityEvent>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Identity's own mapping first, then ours (which renames its tables into the identity schema).
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AssemblyReference).Assembly);
        MapIdentityTables(builder);
        ApplyEntityConventions(builder);
    }

    private static void MapIdentityTables(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<IdentityUserClaim<Guid>>().ToTable("user_claims", Schemas.Identity);
        modelBuilder.Entity<IdentityUserLogin<Guid>>().ToTable("user_logins", Schemas.Identity);
        modelBuilder.Entity<IdentityUserToken<Guid>>().ToTable("user_tokens", Schemas.Identity);
    }

    /// <summary>
    /// Rules every <see cref="Entity"/> gets without repeating them in each configuration:
    /// <c>Version</c> is PostgreSQL xmin (optimistic concurrency), domain events are not columns.
    /// </summary>
    private static void ApplyEntityConventions(ModelBuilder modelBuilder)
    {
        var roots = modelBuilder.Model.GetEntityTypes()
            .Where(t => t.BaseType is null && !t.IsOwned() && t.ClrType.IsAssignableTo(typeof(Entity)))
            .Select(t => t.ClrType)
            .ToList();

        foreach (var type in roots)
        {
            var entity = modelBuilder.Entity(type);

            // Ids are UUIDv7 made by the domain, never by the database. Without this, EF treats a new child
            // added to a loaded collection as an existing row and issues an UPDATE.
            entity.Property(nameof(Entity.Id)).ValueGeneratedNever();
            entity.Ignore(nameof(Entity.DomainEvents));
            entity.Property(nameof(Entity.Version)).IsRowVersion();
        }
    }
}
