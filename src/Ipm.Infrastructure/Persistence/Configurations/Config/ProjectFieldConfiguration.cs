using Ipm.Domain.Config;
using Ipm.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ipm.Infrastructure.Persistence.Configurations.Config;

internal sealed class ProjectFieldConfiguration : IEntityTypeConfiguration<ProjectField>
{
    public void Configure(EntityTypeBuilder<ProjectField> builder)
    {
        var types = string.Join(", ", KebabCaseEnumConverter<FieldType>.AllTexts.Select(t => $"'{t}'"));
        builder.ToTable("project_fields", Schemas.Config, t =>
        {
            t.HasCheckConstraint("ck_project_fields_key", "key ~ '^[a-z][a-z0-9_]{1,30}$'");
            t.HasCheckConstraint("ck_project_fields_type", $"type IN ({types})");
            t.HasCheckConstraint("ck_project_fields_multiple", "NOT is_multiple OR type IN ('select', 'user')");
            t.HasCheckConstraint("ck_project_fields_sort_order", "sort_order >= 0");
            t.HasCheckConstraint("ck_project_fields_grants_role", "grants_role_id IS NULL OR type = 'user'"); // spec 16 R11
        });

        builder.HasKey(f => f.Id);
        builder.Property(f => f.Key).HasMaxLength(ProjectField.KeyMaxLength);
        builder.Property(f => f.Label).HasMaxLength(ProjectField.LabelMaxLength);
        builder.Property(f => f.Type).HasConversion<KebabCaseEnumConverter<FieldType>>().HasMaxLength(16);
        builder.Property(f => f.Hint).HasMaxLength(ProjectField.HintMaxLength);
        builder.Property(f => f.Options).HasJsonbList();
        builder.HasIndex(f => f.Key).IsUnique();
        builder.HasOne<ProjectFieldSection>().WithMany().HasForeignKey(f => f.SectionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Ipm.Domain.Identity.Role>().WithMany().HasForeignKey(f => f.GrantsRoleId).OnDelete(DeleteBehavior.Restrict);
    }
}
