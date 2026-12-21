using Ipm.Domain.Config;
using Ipm.Domain.Projects;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ipm.Infrastructure.Persistence.Seeding;

/// <summary>
/// Spec 16 §6. Always: the six document types of OpenProject (Note is the default) when there are none yet (the migration does the same for
/// existing databases; this covers databases made without migrations). Development only (<c>Seed:Demo</c>): one meeting with an agenda and
/// one document on the project of the first demo comment. Idempotent.
/// </summary>
public static class ParitySeeder
{
    private static readonly Guid CommentId = new("01970000-0000-7000-8011-000000000001");
    private static readonly Guid MeetingId = new("01970000-0000-7000-8016-000000000001");
    private static readonly Guid DocumentId = new("01970000-0000-7000-8016-000000000002");

    private static readonly string[] DocumentTypes = ["Note", "Idea", "Proposal", "Specification", "Report", "Documentation"];

    public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        if (!await db.DocumentTypes.AnyAsync(cancellationToken))
        {
            db.DocumentTypes.AddRange(DocumentTypes.Select((name, i) => DocumentType.Create(name, i + 1, isActive: true, isDefault: i == 0).Value));
            await db.SaveChangesAsync(cancellationToken);
        }

        if (configuration.GetValue<bool>("Seed:Demo"))
        {
            await SeedDemoAsync(db, cancellationToken);
        }
    }

    private static async Task SeedDemoAsync(ApplicationDbContext db, CancellationToken cancellationToken)
    {
        if (await db.Meetings.AnyAsync(m => m.Id == MeetingId, cancellationToken))
        {
            return;
        }

        var itemId = await db.Comments.AsNoTracking().Where(c => c.Id == CommentId && c.SubjectType == CommentSubjectType.WorkItem)
            .Select(c => (Guid?)c.SubjectId).SingleOrDefaultAsync(cancellationToken);
        var item = itemId is null ? null : await db.WorkItems.AsNoTracking().SingleOrDefaultAsync(i => i.Id == itemId, cancellationToken);
        if (item is null)
        {
            return;
        }

        var project = await db.Projects.AsNoTracking().Include(p => p.Members).SingleAsync(p => p.Id == item.ProjectId, cancellationToken);
        var startsAt = new DateTimeOffset(DateTime.UtcNow.Date.AddDays(2).AddHours(7), TimeSpan.Zero); // 10:00 in Riyadh
        var meeting = Meeting.Create(project.Id, "اجتماع متابعة أسبوعي", "قاعة الاجتماعات 2", startsAt, 60, project.OwnerId, MeetingId).Value;
        meeting.SetParticipants([.. project.Members.Take(4).Select(m => new ParticipantSpec(m.UserId, Invited: true))]);
        meeting.AddAgendaItem(new AgendaItemSpec("مراجعة التقدّم", "ما أُنجز هذا الأسبوع وما تأخّر.", 20, project.OwnerId, item.Id, InBacklog: false));
        meeting.AddAgendaItem(new AgendaItemSpec("المخاطر والقرارات", null, 15, null, null, InBacklog: false));
        db.Meetings.Add(meeting);

        if (!await db.Documents.AnyAsync(d => d.Id == DocumentId, cancellationToken))
        {
            var type = await db.DocumentTypes.AsNoTracking().Where(t => t.IsDefault).Select(t => (Guid?)t.Id).FirstOrDefaultAsync(cancellationToken);
            db.Documents.Add(Document.Create(
                project.Id, type, "محضر الانطلاق", "أهداف المشروع، والفريق، وخطة الأسابيع الأولى (بيانات التطوير).", project.OwnerId, DocumentId).Value);
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
