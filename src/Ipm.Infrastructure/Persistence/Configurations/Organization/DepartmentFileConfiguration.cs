using Ipm.Domain.Organization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ipm.Infrastructure.Persistence.Configurations.Organization;

internal sealed class DepartmentFileConfiguration : IEntityTypeConfiguration<DepartmentFile>
{
    public void Configure(EntityTypeBuilder<DepartmentFile> builder)
    {
        builder.ToTable("department_files", Schemas.Organization, t =>
            t.HasCheckConstraint("ck_department_files_size_positive", "size_bytes > 0"));
        builder.HasKey(f => f.Id);
        builder.Property(f => f.FileName).HasMaxLength(DepartmentFile.FileNameMaxLength);
        builder.Property(f => f.ContentType).HasMaxLength(DepartmentFile.ContentTypeMaxLength);
        builder.Property(f => f.Sha256).HasMaxLength(64);
        builder.Property(f => f.StorageKey).HasMaxLength(200);

        builder.HasIndex(f => f.StorageKey).IsUnique();
        builder.HasIndex(f => f.FolderId).HasFilter("deleted_at IS NULL");
        builder.HasIndex(f => f.DepartmentId);

        builder.HasOne<DepartmentFolder>().WithMany().HasForeignKey(f => f.FolderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Department>().WithMany().HasForeignKey(f => f.DepartmentId).OnDelete(DeleteBehavior.Restrict);
    }
}
