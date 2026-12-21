using Ipm.Domain.Config;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ipm.Infrastructure.Persistence.Configurations.Config;

internal sealed class TimeActivityConfiguration : IEntityTypeConfiguration<TimeActivity>
{
    public void Configure(EntityTypeBuilder<TimeActivity> builder)
    {
        builder.ToTable("time_activities", Schemas.Config, t => t.HasCheckConstraint("ck_time_activities_sort_order", "sort_order >= 0"));
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Name).HasMaxLength(TimeActivity.NameMaxLength);
        builder.Property(a => a.NormalizedName).HasMaxLength(TimeActivity.NameMaxLength);
        builder.HasIndex(a => a.NormalizedName).IsUnique();
        builder.HasIndex(a => a.IsDefault).IsUnique().HasFilter("is_default");
    }
}
