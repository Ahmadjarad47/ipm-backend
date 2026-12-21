using Ipm.Domain.Projects;
using Ipm.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ipm.Infrastructure.Persistence.Configurations.Projects;

internal sealed class ProjectVersionConfiguration : IEntityTypeConfiguration<ProjectVersion>
{
    public void Configure(EntityTypeBuilder<ProjectVersion> builder)
    {
        var statuses = string.Join(", ", KebabCaseEnumConverter<VersionStatus>.AllTexts.Select(s => $"'{s}'"));
        builder.ToTable("versions", Schemas.Projects, t =>
        {
            t.HasCheckConstraint("ck_versions_status", $"status IN ({statuses})");
            t.HasCheckConstraint("ck_versions_dates", "start_date IS NULL OR due_date IS NULL OR due_date >= start_date");
            t.HasCheckConstraint("ck_versions_name", "char_length(name) BETWEEN 1 AND 60");
        });

        builder.HasKey(v => v.Id);
        builder.Property(v => v.Name).HasMaxLength(ProjectVersion.NameMaxLength);
        builder.Property(v => v.NormalizedName).HasMaxLength(ProjectVersion.NameMaxLength);
        builder.Property(v => v.Description).HasMaxLength(ProjectVersion.DescriptionMaxLength);
        builder.Property(v => v.Status).HasConversion<KebabCaseEnumConverter<VersionStatus>>().HasMaxLength(16);

        // R16: the name is unique inside its project whatever the case.
        builder.HasIndex(v => new { v.ProjectId, v.NormalizedName }).IsUnique();
        builder.HasOne<Project>().WithMany().HasForeignKey(v => v.ProjectId).OnDelete(DeleteBehavior.Restrict);
    }
}
