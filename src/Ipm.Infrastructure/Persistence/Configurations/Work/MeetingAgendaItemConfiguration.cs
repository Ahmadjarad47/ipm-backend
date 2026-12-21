using Ipm.Domain.Identity;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ipm.Infrastructure.Persistence.Configurations.Work;

internal sealed class MeetingAgendaItemConfiguration : IEntityTypeConfiguration<MeetingAgendaItem>
{
    public void Configure(EntityTypeBuilder<MeetingAgendaItem> builder)
    {
        builder.ToTable("meeting_agenda_items", Schemas.Work, t =>
        {
            t.HasCheckConstraint("ck_meeting_agenda_items_duration", $"duration_minutes IS NULL OR duration_minutes BETWEEN 1 AND {Meeting.MaxDurationMinutes}");
            t.HasCheckConstraint("ck_meeting_agenda_items_subject", "char_length(title) > 0 OR work_item_id IS NOT NULL"); // R4
            t.HasCheckConstraint("ck_meeting_agenda_items_notes", $"char_length(notes) <= {MeetingAgendaItem.TextMaxLength}");
            t.HasCheckConstraint("ck_meeting_agenda_items_outcome", $"char_length(outcome) <= {MeetingAgendaItem.TextMaxLength}");
        });

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Title).HasMaxLength(MeetingAgendaItem.TitleMaxLength);
        builder.HasIndex(a => new { a.MeetingId, a.Position });
        builder.HasIndex(a => a.WorkItemId);
        builder.HasOne<WorkItem>().WithMany().HasForeignKey(a => a.WorkItemId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<User>().WithMany().HasForeignKey(a => a.PresenterId).OnDelete(DeleteBehavior.SetNull);
    }
}
