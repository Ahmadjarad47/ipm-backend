using Ipm.Domain.Activity.Events;
using Ipm.Domain.Config;
using Ipm.Domain.Projects;
using Ipm.Domain.Work;

namespace Ipm.Domain.UnitTests.Parity;

/// <summary>The domain rules of docs/modules/16-openproject-parity-3.md (R1, R2, R4–R6, R8, R9, R11–R13).</summary>
public sealed class OpenProjectParity3Tests
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);

    private static Meeting NewMeeting() => Meeting.Create(Guid.NewGuid(), "اجتماع", "قاعة", Noon, 60, Guid.NewGuid()).Value;

    [Fact]
    public void R1_meeting_title_and_duration()
    {
        Assert.Equal("Meeting.Invalid", Meeting.Create(Guid.NewGuid(), "  ", null, Noon, 60, Guid.NewGuid()).Error.Code);
        Assert.Equal("Meeting.Invalid", Meeting.Create(Guid.NewGuid(), new string('x', 201), null, Noon, 60, Guid.NewGuid()).Error.Code);
        Assert.True(Meeting.Create(Guid.NewGuid(), "اجتماع", null, Noon, 0, Guid.NewGuid()).IsFailure);
        Assert.True(Meeting.Create(Guid.NewGuid(), "اجتماع", null, Noon, 1441, Guid.NewGuid()).IsFailure);

        var meeting = Meeting.Create(Guid.NewGuid(), "  مراجعة  ", null, Noon, 1440, Guid.NewGuid()).Value;
        Assert.Equal("مراجعة", meeting.Title);
        Assert.Equal(string.Empty, meeting.Location);
        Assert.Equal(MeetingState.Open, meeting.State);
    }

    [Fact]
    public void R2_participants_are_unique_and_only_the_newly_invited_are_told()
    {
        var meeting = NewMeeting();
        var (a, b) = (Guid.NewGuid(), Guid.NewGuid());
        Assert.Equal("Meeting.ParticipantsInvalid", meeting.SetParticipants([new ParticipantSpec(a, true), new ParticipantSpec(a, false)]).Error.Code);

        Assert.True(meeting.SetParticipants([new ParticipantSpec(a, true)]).IsSuccess);
        Assert.Equal([a], meeting.DomainEvents.OfType<MeetingInvited>().Single().Invited);
        meeting.ClearDomainEvents();

        var revision = meeting.Revision;
        Assert.True(meeting.SetParticipants([new ParticipantSpec(a, true, true), new ParticipantSpec(b, true)]).IsSuccess);
        Assert.Equal([b], meeting.DomainEvents.OfType<MeetingInvited>().Single().Invited);
        Assert.True(meeting.Revision > revision);
        Assert.True(meeting.Participants.Single(p => p.UserId == a).Attended);
    }

    [Fact]
    public void R4_agenda_items_need_a_title_or_a_work_item_and_the_order_is_the_full_list()
    {
        var meeting = NewMeeting();
        Assert.Equal("Meeting.AgendaInvalid", meeting.AddAgendaItem(new AgendaItemSpec(" ", null, null, null, null, false)).Error.Code);
        Assert.Equal("Meeting.Invalid", meeting.AddAgendaItem(new AgendaItemSpec("بند", null, 0, null, null, false)).Error.Code);

        var first = meeting.AddAgendaItem(new AgendaItemSpec("أول", null, 10, null, null, false)).Value;
        var second = meeting.AddAgendaItem(new AgendaItemSpec(null, null, null, null, Guid.NewGuid(), false)).Value;
        Assert.Equal([1, 2], meeting.Agenda.Select(i => i.Position));

        Assert.Equal("Meeting.AgendaInvalid", meeting.ReorderAgenda([second.Id]).Error.Code);
        Assert.Equal("Meeting.AgendaInvalid", meeting.ReorderAgenda([second.Id, second.Id]).Error.Code);
        Assert.True(meeting.ReorderAgenda([second.Id, first.Id]).IsSuccess);
        Assert.Equal(1, second.Position);

        Assert.True(meeting.RemoveAgendaItem(second.Id).IsSuccess);
        Assert.Equal(1, first.Position);
    }

    [Fact]
    public void R5_a_closed_meeting_only_takes_outcomes_and_attendance()
    {
        var meeting = NewMeeting();
        var user = Guid.NewGuid();
        meeting.SetParticipants([new ParticipantSpec(user, true)]);
        var item = meeting.AddAgendaItem(new AgendaItemSpec("بند", "ملاحظة", null, null, null, false)).Value;
        meeting.Close();

        Assert.Equal("Meeting.Closed", meeting.Update("جديد", null, Noon, 30).Error.Code);
        Assert.Equal("Meeting.Closed", meeting.AddAgendaItem(new AgendaItemSpec("آخر", null, null, null, null, false)).Error.Code);
        Assert.Equal("Meeting.Closed", meeting.UpdateAgendaItem(item.Id, new AgendaItemSpec("تغيير", "ملاحظة", null, null, null, false, "نتيجة")).Error.Code);
        Assert.Equal("Meeting.Closed", meeting.SetParticipants([new ParticipantSpec(user, false)]).Error.Code);
        Assert.Equal("Meeting.Closed", meeting.ReorderAgenda([item.Id]).Error.Code);

        Assert.True(meeting.UpdateAgendaItem(item.Id, new AgendaItemSpec("بند", "ملاحظة", null, null, null, false, " قررنا ")).IsSuccess);
        Assert.Equal("قررنا", item.Outcome);
        Assert.True(meeting.SetParticipants([new ParticipantSpec(user, true, true)]).IsSuccess);

        meeting.Reopen();
        Assert.True(meeting.Update("جديد", null, Noon, 30).IsSuccess);
    }

    [Fact]
    public void R6_document_title_text_and_soft_delete()
    {
        Assert.Equal("Document.Invalid", Document.Create(Guid.NewGuid(), null, " ", null, Guid.NewGuid()).Error.Code);
        Assert.True(Document.Create(Guid.NewGuid(), null, "مستند", new string('x', 50001), Guid.NewGuid()).IsFailure);

        var document = Document.Create(Guid.NewGuid(), null, "  مواصفات  ", null, Guid.NewGuid()).Value;
        Assert.Equal("مواصفات", document.Title);
        var by = Guid.NewGuid();
        document.Delete(by, Noon);
        document.Delete(Guid.NewGuid(), Noon.AddDays(1));
        Assert.True(document.IsDeleted);
        Assert.Equal(by, document.DeletedBy);
        Assert.StartsWith("documents/2026/12/", DocumentAttachment.StorageKeyFor(Guid.NewGuid(), Noon), StringComparison.Ordinal);
    }

    [Fact]
    public void R8_a_default_document_type_must_be_active()
    {
        Assert.Equal("DocumentType.DefaultInactive", DocumentType.Create("Note", 1, false, true).Error.Code);
        Assert.Equal("DocumentType.Invalid", DocumentType.Create(" ", 1, true, false).Error.Code);
        var type = DocumentType.Create(" Report ", 5, true, true).Value;
        Assert.Equal("REPORT", type.NormalizedName);
        type.ClearDefault();
        Assert.False(type.IsDefault);
    }

    [Fact]
    public void R9_a_view_has_a_name_and_at_most_16_kb_of_state()
    {
        Assert.Equal("SavedView.Invalid", SavedView.Create(Guid.NewGuid(), null, " ", false, "{}").Error.Code);
        Assert.Equal("SavedView.Invalid", SavedView.Create(Guid.NewGuid(), null, "عرض", false, $"\"{new string('x', 16 * 1024)}\"").Error.Code);
        var view = SavedView.Create(Guid.NewGuid(), null, " مفتوحة ", true, "{\"status\":\"open\"}").Value;
        Assert.Equal("مفتوحة", view.Name);
        Assert.True(view.IsPublic);
    }

    [Fact]
    public void R11_only_a_user_field_gives_a_role()
    {
        var text = ProjectField.Create("sponsor_note", "ملاحظة", FieldType.Text, false, false, null, 0, null, null, null, null, true).Value;
        var error = text.SetGrantsRole(Guid.NewGuid()).Error;
        Assert.Equal("ProjectField.Invalid", error.Code);
        Assert.Equal(Common.ErrorType.Failure, error.Type);

        var user = ProjectField.Create("sponsor", "الراعي", FieldType.User, false, false, null, 0, null, null, null, null, true).Value;
        var role = Guid.NewGuid();
        Assert.True(user.SetGrantsRole(role).IsSuccess);
        Assert.Equal(role, user.GrantsRoleId);
    }

    [Fact]
    public void R12_making_someone_accountable_raises_an_event_once()
    {
        var item = WorkItem.Create(Guid.NewGuid(), "ERP", 1, Guid.NewGuid(), Guid.NewGuid(), "عمل", "", Priority.Medium, null, null, null, [], null).Value;
        var person = Guid.NewGuid();
        Assert.True(item.SetPlanning(person, null, null, null, null).IsSuccess);
        Assert.Equal(person, item.DomainEvents.OfType<WorkItemAccountableChanged>().Single().AccountableId);

        item.ClearDomainEvents();
        Assert.True(item.SetPlanning(person, null, 5, null, null).IsSuccess);
        Assert.Empty(item.DomainEvents.OfType<WorkItemAccountableChanged>());
    }

    [Fact]
    public void R13_working_days_are_counted_both_ends_included()
    {
        Assert.False(WorkCalendar.IsValid([]));
        Assert.False(WorkCalendar.IsValid([1, 1]));
        Assert.False(WorkCalendar.IsValid([0, 8]));
        Assert.True(WorkCalendar.IsValid([1, 2, 3, 4, 7]));

        var sunday = new DateOnly(2026, 12, 20);
        Assert.Equal(DayOfWeek.Sunday, sunday.DayOfWeek);
        Assert.Equal(5, WorkCalendar.Count(sunday, sunday.AddDays(4), WorkCalendar.DefaultDays)); // Sunday to Thursday
        Assert.Equal(5, WorkCalendar.Count(sunday, sunday.AddDays(6), WorkCalendar.DefaultDays)); // the weekend adds nothing
        Assert.Equal(15, WorkCalendar.Count(sunday, sunday.AddDays(20), WorkCalendar.DefaultDays));
        Assert.Equal(0, WorkCalendar.Count(sunday.AddDays(5), sunday.AddDays(6), WorkCalendar.DefaultDays));
        Assert.Null(WorkCalendar.Count(null, sunday, WorkCalendar.DefaultDays));
        Assert.Null(WorkCalendar.Count(sunday, sunday.AddDays(-1), WorkCalendar.DefaultDays));
        Assert.Equal(1, WorkCalendar.Count(sunday, sunday.AddDays(6), [7]));
    }
}
