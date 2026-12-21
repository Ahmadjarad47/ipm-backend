using Npgsql;

namespace Ipm.OpenProjectImport;

internal sealed record OpTimeEntry(
    long Id, long ProjectId, long? WorkPackageId, long UserId, long LoggedBy, double Hours, string Comment, long? ActivityId, DateOnly SpentOn,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

internal sealed record OpReaction(long Id, long UserId, string Type, long TargetId, string Reaction, DateTimeOffset CreatedAt);

internal sealed record OpWorkflowRule(long TypeId, long OldStatusId, long NewStatusId, long RoleId, bool Author, bool Assignee);

internal sealed record OpMemberRole(long ProjectId, long UserId, string UserType, long RoleId, bool Inherited);

internal sealed record OpWpSnapshot(
    long JournalId, long WorkPackageId, int Version, long UserId, DateTimeOffset At, string Subject, string Description, long TypeId, long StatusId,
    long PriorityId, long? AssignedTo, long? Responsible, long? VersionId, DateOnly? StartDate, DateOnly? DueDate, double? EstimatedHours,
    double? RemainingHours, int? DoneRatio, long? ParentId, long ProjectId);

internal sealed record OpProjectSnapshot(
    long JournalId, long ProjectId, int Version, long UserId, DateTimeOffset At, string Name, string Description, bool Public, long? ParentId,
    string Identifier, bool Active, int? StatusCode, string StatusExplanation);

/// <summary>What phase 2 of the import reads besides <see cref="Source"/> (spec 15). Read only.</summary>
internal sealed class Source2
{
    public Dictionary<long, string> Activities { get; } = [];
    public List<OpTimeEntry> TimeEntries { get; } = [];
    public List<OpReaction> Reactions { get; } = [];
    public List<OpWorkflowRule> WorkflowRules { get; } = [];
    public List<OpMemberRole> MemberRoles { get; } = [];
    public List<OpWpSnapshot> WorkPackageVersions { get; } = [];
    public List<OpProjectSnapshot> ProjectVersions { get; } = [];
    public List<(long JournalId, long FieldId, string Value)> CustomValues { get; } = [];
    public List<(long JournalId, long AttachmentId, string FileName)> Files { get; } = [];

    public static async Task<Source2> LoadAsync(string connectionString, CancellationToken ct)
    {
        var s = new Source2();
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(ct);
        await using var tx = await db.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
        await ReadAsync(db, "select id, name from enumerations where type = 'TimeEntryActivity' order by position", r => s.Activities[r.GetInt64(0)] = r.GetString(1).Trim(), ct);
        await ReadAsync(db, """
            select id, project_id, coalesce(work_package_id, case when entity_type = 'WorkPackage' then entity_id end), user_id, logged_by_id,
                   coalesce(hours, 0), coalesce(comments, ''), activity_id, spent_on, created_at, updated_at
            from time_entries order by id
            """, r => s.TimeEntries.Add(new OpTimeEntry(r.GetInt64(0), r.GetInt64(1), r.IsDBNull(2) ? null : r.GetInt64(2), r.GetInt64(3), r.GetInt64(4),
                r.GetDouble(5), r.GetString(6), r.IsDBNull(7) ? null : r.GetInt64(7), DateOnly.FromDateTime(r.GetDateTime(8)), At(r, 9), At(r, 10))), ct);
        await ReadAsync(db, "select id, user_id, reactable_type, reactable_id, reaction, created_at from emoji_reactions order by id",
            r => s.Reactions.Add(new OpReaction(r.GetInt64(0), r.GetInt64(1), r.GetString(2), r.GetInt64(3), r.GetString(4), At(r, 5))), ct);
        await ReadAsync(db, """
            select type_id, old_status_id, new_status_id, role_id, coalesce(author, false), coalesce(assignee, false)
            from workflows where old_status_id <> new_status_id order by 1, 2, 3, 4
            """, r => s.WorkflowRules.Add(new OpWorkflowRule(r.GetInt64(0), r.GetInt64(1), r.GetInt64(2), r.GetInt64(3), r.GetBoolean(4), r.GetBoolean(5))), ct);
        await ReadAsync(db, """
            select m.project_id, m.user_id, u.type, mr.role_id, mr.inherited_from is not null
            from members m join users u on u.id = m.user_id join member_roles mr on mr.member_id = m.id
            where m.project_id is not null and (coalesce(m.entity_type, '') = '' or m.entity_type = 'Project')
            order by m.project_id, m.user_id
            """, r => s.MemberRoles.Add(new OpMemberRole(r.GetInt64(0), r.GetInt64(1), r.GetString(2), r.GetInt64(3), r.GetBoolean(4))), ct);
        await ReadAsync(db, """
            select j.id, j.journable_id, j.version, j.user_id, j.created_at, d.subject, coalesce(d.description, ''), d.type_id, d.status_id, d.priority_id,
                   d.assigned_to_id, d.responsible_id, d.version_id, d.start_date, d.due_date, d.estimated_hours, d.remaining_hours, d.done_ratio,
                   d.parent_id, d.project_id
            from journals j join work_package_journals d on d.id = j.data_id
            where j.journable_type = 'WorkPackage' and j.data_type = 'Journal::WorkPackageJournal'
            order by j.journable_id, j.version
            """, r => s.WorkPackageVersions.Add(new OpWpSnapshot(r.GetInt64(0), r.GetInt64(1), r.GetInt32(2), r.GetInt64(3), At(r, 4), r.GetString(5),
                r.GetString(6), r.GetInt64(7), r.GetInt64(8), r.GetInt64(9), Long(r, 10), Long(r, 11), Long(r, 12), Date(r, 13), Date(r, 14),
                r.IsDBNull(15) ? null : r.GetDouble(15), r.IsDBNull(16) ? null : r.GetDouble(16), r.IsDBNull(17) ? null : r.GetInt32(17), Long(r, 18),
                r.GetInt64(19))), ct);
        await ReadAsync(db, """
            select j.id, j.journable_id, j.version, j.user_id, j.created_at, d.name, coalesce(d.description, ''), d.public, d.parent_id, d.identifier,
                   d.active, d.status_code, coalesce(d.status_explanation, '')
            from journals j join project_journals d on d.id = j.data_id
            where j.journable_type = 'Project' and j.data_type = 'Journal::ProjectJournal'
            order by j.journable_id, j.version
            """, r => s.ProjectVersions.Add(new OpProjectSnapshot(r.GetInt64(0), r.GetInt64(1), r.GetInt32(2), r.GetInt64(3), At(r, 4), r.GetString(5),
                r.GetString(6), r.GetBoolean(7), Long(r, 8), r.GetString(9), r.GetBoolean(10), r.IsDBNull(11) ? null : r.GetInt32(11), r.GetString(12))), ct);
        await ReadAsync(db, "select journal_id, custom_field_id, coalesce(value, '') from customizable_journals order by journal_id, custom_field_id, id",
            r => s.CustomValues.Add((r.GetInt64(0), r.GetInt64(1), r.GetString(2))), ct);
        await ReadAsync(db, "select journal_id, attachment_id, filename from attachable_journals order by journal_id, attachment_id",
            r => s.Files.Add((r.GetInt64(0), r.GetInt64(1), r.GetString(2))), ct);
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

    private static DateOnly? Date(NpgsqlDataReader r, int i) => r.IsDBNull(i) ? null : DateOnly.FromDateTime(r.GetDateTime(i));

    private static DateTimeOffset At(NpgsqlDataReader r, int i) => new(DateTime.SpecifyKind(r.GetDateTime(i), DateTimeKind.Utc));
}
