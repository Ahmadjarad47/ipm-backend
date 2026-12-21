using Ipm.Domain.Config;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ipm.Infrastructure.Persistence.Configurations.Config;

internal sealed class ProjectFieldSectionConfiguration : IEntityTypeConfiguration<ProjectFieldSection>
{
    public void Configure(EntityTypeBuilder<ProjectFieldSection> builder)
    {
        builder.ToTable("project_field_sections", Schemas.Config, t => t.HasCheckConstraint("ck_project_field_sections_sort_order", "sort_order >= 0"));
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Name).HasMaxLength(ProjectFieldSection.NameMaxLength);
        builder.Property(s => s.NormalizedName).HasMaxLength(ProjectFieldSection.NameMaxLength);
        builder.HasIndex(s => s.NormalizedName).IsUnique();
    }
}
