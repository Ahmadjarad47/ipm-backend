using Ipm.Domain.Identity;
using Ipm.Domain.Organization;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ipm.Infrastructure.Persistence.Configurations.Work;

internal sealed class WorkItemAssignmentConfiguration : IEntityTypeConfiguration<WorkItemAssignment>
{
    public void Configure(EntityTypeBuilder<WorkItemAssignment> builder)
    {
        builder.ToTable("work_item_assignments", Schemas.Work);
        builder.HasKey(a => a.Id);

        // Spec 12 R6: one open row per item and user.
        builder.HasIndex(a => new { a.WorkItemId, a.UserId }).IsUnique().HasFilter("unassigned_at IS NULL")
            .HasDatabaseName("ix_work_item_assignments_work_item_id_user_id_open");
        builder.HasIndex(a => new { a.WorkItemId, a.AssignedAt });

        // R8 (the department archive: every row) and R9 (its dashboard: the open ones).
        // Two indexes on the same columns, so each one needs its own name in the model.
        builder.HasIndex(a => new { a.DepartmentId, a.WorkItemId }, "ByDepartment")
            .HasDatabaseName("ix_work_item_assignments_department_id_work_item_id");
        builder.HasIndex(a => new { a.DepartmentId, a.WorkItemId }, "OpenByDepartment").HasFilter("unassigned_at IS NULL")
            .HasDatabaseName("ix_work_item_assignments_department_id_work_item_id_open");
        builder.HasIndex(a => a.UserId);

        builder.HasOne<WorkItem>().WithMany().HasForeignKey(a => a.WorkItemId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Department>().WithMany().HasForeignKey(a => a.DepartmentId).OnDelete(DeleteBehavior.Restrict);
    }
}
