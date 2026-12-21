using Ipm.Domain.Config;
using Ipm.Domain.Identity;
using Ipm.Domain.Projects;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ipm.Infrastructure.Persistence.Configurations.Work;

internal sealed class TimeEntryConfiguration : IEntityTypeConfiguration<TimeEntry>
{
    public void Configure(EntityTypeBuilder<TimeEntry> builder)
    {
        builder.ToTable("time_entries", Schemas.Work, t => t.HasCheckConstraint("ck_time_entries_hours", "hours > 0 AND hours <= 999"));
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Hours).HasPrecision(6, 2);
        builder.Property(e => e.Comment).HasMaxLength(TimeEntry.CommentMaxLength);
        builder.HasIndex(e => e.WorkItemId);
        builder.HasIndex(e => new { e.ProjectId, e.SpentOn });
        builder.HasIndex(e => new { e.UserId, e.SpentOn });
        builder.HasOne<WorkItem>().WithMany().HasForeignKey(e => e.WorkItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Project>().WithMany().HasForeignKey(e => e.ProjectId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<TimeActivity>().WithMany().HasForeignKey(e => e.ActivityId).OnDelete(DeleteBehavior.Restrict);
    }
}
