using Ipm.Domain.Identity;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ipm.Infrastructure.Persistence.Configurations.Work;

internal sealed class WorkItemWatcherConfiguration : IEntityTypeConfiguration<WorkItemWatcher>
{
    public void Configure(EntityTypeBuilder<WorkItemWatcher> builder)
    {
        builder.ToTable("work_item_watchers", Schemas.Work);
        builder.HasKey(w => w.Id);
        builder.HasIndex(w => new { w.WorkItemId, w.UserId }).IsUnique();
        builder.HasIndex(w => w.UserId);
        builder.HasOne<WorkItem>().WithMany().HasForeignKey(w => w.WorkItemId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(w => w.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
