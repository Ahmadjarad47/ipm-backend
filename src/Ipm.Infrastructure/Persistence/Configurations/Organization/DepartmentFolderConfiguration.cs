using Ipm.Domain.Organization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ipm.Infrastructure.Persistence.Configurations.Organization;

internal sealed class DepartmentFolderConfiguration : IEntityTypeConfiguration<DepartmentFolder>
{
    /// <summary>Named so the API can tell a race for a sibling name (R2) from other duplicates.</summary>
    public const string SiblingNameIndex = "ix_department_folders_sibling_name";

    public void Configure(EntityTypeBuilder<DepartmentFolder> builder)
    {
        builder.ToTable("department_folders", Schemas.Organization);
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Name).HasMaxLength(DepartmentFolder.NameMaxLength);
        builder.Property(f => f.NormalizedName).HasMaxLength(DepartmentFolder.NameMaxLength);

        // R2: unique between siblings, the roots too (NULLS NOT DISTINCT), among the folders not deleted.
        builder.HasIndex(f => new { f.DepartmentId, f.ParentId, f.NormalizedName })
            .HasDatabaseName(SiblingNameIndex)
            .IsUnique()
            .AreNullsDistinct(false)
            .HasFilter("deleted_at IS NULL");
        builder.HasIndex(f => f.DepartmentId);
        builder.HasIndex(f => f.ParentId);

        builder.HasOne<Department>().WithMany().HasForeignKey(f => f.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DepartmentFolder>().WithMany().HasForeignKey(f => f.ParentId).OnDelete(DeleteBehavior.Restrict);
    }
}
