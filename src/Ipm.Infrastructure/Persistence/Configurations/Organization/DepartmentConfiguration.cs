using Ipm.Domain.Organization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ipm.Infrastructure.Persistence.Configurations.Organization;

internal sealed class DepartmentConfiguration : IEntityTypeConfiguration<Department>
{
    public void Configure(EntityTypeBuilder<Department> builder)
    {
        // Spec 12 R3: the default department is never deactivated.
        builder.ToTable("departments", Schemas.Organization, t =>
            t.HasCheckConstraint("ck_departments_default_active", "NOT is_default OR is_active"));

        builder.HasKey(d => d.Id);
        builder.Property(d => d.Name).HasMaxLength(Department.NameMaxLength);
        builder.Property(d => d.NormalizedName).HasMaxLength(Department.NameMaxLength);
        builder.Property(d => d.Description).HasMaxLength(Department.DescriptionMaxLength);

        // R2: unique names; and only one default department.
        builder.HasIndex(d => d.NormalizedName).IsUnique();
        builder.HasIndex(d => d.IsDefault).IsUnique().HasFilter("is_default");
    }
}
