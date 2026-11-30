using Ipm.Domain.Identity;
using Ipm.Domain.Organization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ipm.Infrastructure.Persistence.Configurations.Organization;

internal sealed class DepartmentMembershipConfiguration : IEntityTypeConfiguration<DepartmentMembership>
{
    public void Configure(EntityTypeBuilder<DepartmentMembership> builder)
    {
        builder.ToTable("department_memberships", Schemas.Organization);
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();

        // One open period per user; the history of a user and the members of a department.
        builder.HasIndex(m => m.UserId, "OpenByUser").IsUnique().HasFilter("to_at IS NULL")
            .HasDatabaseName("ix_department_memberships_user_id_open");
        builder.HasIndex(m => new { m.UserId, m.FromAt });
        builder.HasIndex(m => new { m.DepartmentId, m.ToAt });

        builder.HasOne<User>().WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Department>().WithMany().HasForeignKey(m => m.DepartmentId).OnDelete(DeleteBehavior.Restrict);
    }
}
