using Ipm.Domain.Identity;
using Ipm.Domain.Work;
using Ipm.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ipm.Infrastructure.Persistence.Configurations.Work;

internal sealed class WorkItemHistoryEntryConfiguration : IEntityTypeConfiguration<WorkItemHistoryEntry>
{
    public void Configure(EntityTypeBuilder<WorkItemHistoryEntry> builder)
    {
        builder.ToTable("work_item_history", Schemas.Work);
        builder.HasKey(h => h.Id);
        builder.Property(h => h.Changes).HasJsonbList();
        builder.Property(h => h.Source).HasMaxLength(16);
        builder.HasIndex(h => new { h.WorkItemId, h.At });
        builder.HasOne<WorkItem>().WithMany().HasForeignKey(h => h.WorkItemId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(h => h.ActorId).OnDelete(DeleteBehavior.Restrict);
    }
}
