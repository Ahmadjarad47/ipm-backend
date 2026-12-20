using System.Text.Json;
using Npgsql;

namespace Ipm.OpenProjectImport;

internal sealed record OpMeeting(
    long Id, long ProjectId, long AuthorId, string Title, string Location, DateTimeOffset StartsAt, double DurationHours, int State,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

internal sealed record OpParticipant(long MeetingId, long UserId, bool Invited, bool? Attended);

internal sealed record OpAgendaItem(
    long Id, long MeetingId, string Title, string Notes, int? DurationMinutes, long? PresenterId, long? WorkPackageId, int Position, bool InBacklog);

internal sealed record OpDocument(long Id, long ProjectId, string Title, string Description, string? TypeName, long? AuthorId, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

internal sealed record OpNotification(
    long Id, long RecipientId, long? ActorId, int Reason, bool Read, long WorkPackageId, string Notes, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

internal sealed record OpSavedQuery(long Id, string Name, long? ProjectId, long UserId, bool Public, string Filters, string Sort, DateTimeOffset CreatedAt);

internal sealed record OpDeletion(string ItemType, long ItemId, long? UserId, DateTimeOffset At, JsonElement Object);

/// <summary>What phase 3 of the import reads (spec 16). Read only.</summary>
internal sealed class Source3
{
    public List<(long ProjectId, long TypeId)> ProjectTypes { get; } = [];
    public List<OpMeeting> Meetings { get; } = [];
    public List<OpParticipant> Participants { get; } = [];
    public List<OpAgendaItem> Agenda { get; } = [];
    public List<(long MeetingId, long UserId)> MeetingWatchers { get; } = [];
    public List<(string Name, int Position, bool IsDefault)> DocumentTypes { get; } = [];
    public List<OpDocument> Documents { get; } = [];
    public List<(long UserId, long ProjectId, DateTimeOffset At)> Favorites { get; } = [];
    public List<(long FieldId, long RoleId)> FieldRoles { get; } = [];
    public List<OpNotification> Notifications { get; } = [];
    public List<OpSavedQuery> Queries { get; } = [];
    public List<OpDeletion> Deletions { get; } = [];

    public static async Task<Source3> LoadAsync(string connectionString, CancellationToken ct)
    {
        var s = new Source3();
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(ct);
        await using var tx = await db.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);

        // OpenProject 17 keeps the enabled types of a project in project_types; projects_types is an older table phase 1 read by mistake.
        await ReadAsync(db, "select project_id, type_id from project_types order by 1, 2", r => s.ProjectTypes.Add((r.GetInt64(0), r.GetInt64(1))), ct);
        await ReadAsync(db, """
            select id, project_id, author_id, title, coalesce(location, ''), start_time, coalesce(duration, 1), state, created_at, updated_at
            from meetings where coalesce(template, false) = false order by id
            """, r => s.Meetings.Add(new OpMeeting(r.GetInt64(0), r.GetInt64(1), r.GetInt64(2), r.GetString(3), r.GetString(4), At(r, 5), r.GetDouble(6),
                r.GetInt32(7), At(r, 8), At(r, 9))), ct);
        await ReadAsync(db, "select meeting_id, user_id, coalesce(invited, false), attended from meeting_participants order by 1, 2",
            r => s.Participants.Add(new OpParticipant(r.GetInt64(0), r.GetInt64(1), r.GetBoolean(2), r.IsDBNull(3) ? null : r.GetBoolean(3))), ct);
        await ReadAsync(db, """
            select a.id, a.meeting_id, coalesce(a.title, ''), coalesce(a.notes, ''), a.duration_in_minutes, a.presenter_id, a.work_package_id,
                   coalesce(a.position, 0), coalesce(s.backlog, false)
            from meeting_agenda_items a left join meeting_sections s on s.id = a.meeting_section_id order by a.meeting_id, a.position, a.id
            """, r => s.Agenda.Add(new OpAgendaItem(r.GetInt64(0), r.GetInt64(1), r.GetString(2), r.GetString(3), r.IsDBNull(4) ? null : r.GetInt32(4),
                Long(r, 5), Long(r, 6), r.GetInt32(7), r.GetBoolean(8))), ct);
        await ReadAsync(db, "select watchable_id, user_id from watchers where watchable_type = 'Meeting' order by 1, 2",
            r => s.MeetingWatchers.Add((r.GetInt64(0), r.GetInt64(1))), ct);
        await ReadAsync(db, "select name, position, is_default from document_types order by position",
            r => s.DocumentTypes.Add((r.GetString(0).Trim(), r.GetInt32(1), r.GetBoolean(2))), ct);
        await ReadAsync(db, """
            select d.id, d.project_id, d.title, coalesce(d.description, ''), t.name,
                   (select j.user_id from journals j where j.journable_type = 'Document' and j.journable_id = d.id order by j.version limit 1),
                   d.created_at, d.updated_at
            from documents d left join document_types t on t.id = d.type_id order by d.id
            """, r => s.Documents.Add(new OpDocument(r.GetInt64(0), r.GetInt64(1), r.GetString(2), r.GetString(3), r.IsDBNull(4) ? null : r.GetString(4).Trim(),
                Long(r, 5), At(r, 6), At(r, 7))), ct);
        await ReadAsync(db, "select user_id, favorited_id, created_at from favorites where favorited_type = 'Project' order by 1, 2",
            r => s.Favorites.Add((r.GetInt64(0), r.GetInt64(1), At(r, 2))), ct);
        await ReadAsync(db, "select custom_field_id, role_id from custom_fields_roles order by 1",
            r => s.FieldRoles.Add((r.GetInt64(0), r.GetInt64(1))), ct);
        await ReadAsync(db, """
            select n.id, n.recipient_id, n.actor_id, n.reason, coalesce(n.read_ian, false), n.resource_id, coalesce(j.notes, ''), n.created_at, n.updated_at
            from notifications n left join journals j on j.id = n.journal_id where n.resource_type = 'WorkPackage' order by n.id
            """, r => s.Notifications.Add(new OpNotification(r.GetInt64(0), r.GetInt64(1), Long(r, 2), r.GetInt32(3), r.GetBoolean(4), r.GetInt64(5),
                r.GetString(6), At(r, 7), At(r, 8))), ct);

        // The queries a user saved by name have a view; the other 63 are OpenProject's own scratch queries.
        await ReadAsync(db, """
            select q.id, q.name, q.project_id, q.user_id, q.public, coalesce(q.filters, ''), coalesce(q.sort_criteria, ''), q.created_at
            from queries q join views v on v.query_id = q.id order by q.id
            """, r => s.Queries.Add(new OpSavedQuery(r.GetInt64(0), r.GetString(1), Long(r, 2), r.GetInt64(3), r.GetBoolean(4), r.GetString(5), r.GetString(6),
                At(r, 7))), ct);
        await ReadAsync(db, """
            select item_type, item_id, nullif(whodunnit, '')::bigint, created_at, object::text
            from paper_trail_audits where event = 'destroy' and item_type in ('WorkPackage', 'Project') order by id
            """, r => s.Deletions.Add(new OpDeletion(r.GetString(0), r.GetInt64(1), Long(r, 2), At(r, 3),
                JsonDocument.Parse(r.IsDBNull(4) ? "{}" : r.GetString(4)).RootElement.Clone())), ct);
        await tx.CommitAsync(ct);
        return s;
    }

    private static async Task ReadAsync(NpgsqlConnection db, string sql, Action<NpgsqlDataReader> row, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand(sql, db);
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            row(reader);
        }
    }

    private static long? Long(NpgsqlDataReader r, int i) => r.IsDBNull(i) ? null : r.GetInt64(i);

    private static DateTimeOffset At(NpgsqlDataReader r, int i) => new(DateTime.SpecifyKind(r.GetDateTime(i), DateTimeKind.Utc));
}
