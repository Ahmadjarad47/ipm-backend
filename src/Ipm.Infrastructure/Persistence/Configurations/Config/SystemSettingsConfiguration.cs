using Ipm.Domain.Config;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ipm.Infrastructure.Persistence.Configurations.Config;

internal sealed class SystemSettingsConfiguration : IEntityTypeConfiguration<SystemSettings>
{
    public void Configure(EntityTypeBuilder<SystemSettings> builder)
    {
        builder.ToTable("system_settings", Schemas.Config, t => t.HasCheckConstraint(
            "ck_system_settings_working_days", "cardinality(working_days) >= 1 AND working_days <@ ARRAY[1, 2, 3, 4, 5, 6, 7]")); // spec 16 R13
        builder.HasKey(s => s.Id);
        builder.Property(s => s.TimeZone).HasMaxLength(64);
        builder.Property(s => s.ProgressMode).HasConversion<Converters.KebabCaseEnumConverter<ProgressMode>>().HasMaxLength(16);
        builder.Property(s => s.WorkingDays).HasDefaultValueSql("'{1,2,3,4,7}'::integer[]");
    }
}
