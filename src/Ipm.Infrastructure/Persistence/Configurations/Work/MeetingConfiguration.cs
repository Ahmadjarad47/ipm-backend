using Ipm.Domain.Identity;
using Ipm.Domain.Projects;
using Ipm.Domain.Work;
using Ipm.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ipm.Infrastructure.Persistence.Configurations.Work;

internal sealed class MeetingConfiguration : IEntityTypeConfiguration<Meeting>
{
    public void Configure(EntityTypeBuilder<Meeting> builder)
    {
        var states = string.Join(", ", KebabCaseEnumConverter<MeetingState>.AllTexts.Select(s => $"'{s}'"));
        builder.ToTable("meetings", Schemas.Work, t =>
        {
            t.HasCheckConstraint("ck_meetings_duration", $"duration_minutes BETWEEN 1 AND {Meeting.MaxDurationMinutes}");
            t.HasCheckConstraint("ck_meetings_state", $"state IN ({states})");
        });

        builder.HasKey(m => m.Id);
        builder.Ignore(m => m.IsClosed);
        builder.Property(m => m.Title).HasMaxLength(Meeting.TitleMaxLength);
        builder.Property(m => m.Location).HasMaxLength(Meeting.LocationMaxLength);
        builder.Property(m => m.State).HasConversion<KebabCaseEnumConverter<MeetingState>>().HasMaxLength(16);
        builder.Property(m => m.WatcherIds).HasDefaultValueSql("'{}'::uuid[]");
        builder.HasIndex(m => new { m.ProjectId, m.StartsAt });

        builder.HasOne<Project>().WithMany().HasForeignKey(m => m.ProjectId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(m => m.AuthorId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(m => m.Participants).WithOne().HasForeignKey(p => p.MeetingId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(m => m.Participants).HasField("_participants").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(m => m.Agenda).WithOne().HasForeignKey(a => a.MeetingId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(m => m.Agenda).HasField("_agenda").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
