using Ipm.Domain.Identity;
using Ipm.Domain.Projects;
using Ipm.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ipm.Infrastructure.Persistence.Configurations.Projects;

internal sealed class ProjectHistoryEntryConfiguration : IEntityTypeConfiguration<ProjectHistoryEntry>
{
    public void Configure(EntityTypeBuilder<ProjectHistoryEntry> builder)
    {
        builder.ToTable("project_history", Schemas.Projects);
        builder.HasKey(h => h.Id);
        builder.Property(h => h.Changes).HasJsonbList();
        builder.Property(h => h.Source).HasMaxLength(16);
        builder.HasIndex(h => new { h.ProjectId, h.At });
        builder.HasOne<Project>().WithMany().HasForeignKey(h => h.ProjectId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(h => h.ActorId).OnDelete(DeleteBehavior.Restrict);
    }
}
