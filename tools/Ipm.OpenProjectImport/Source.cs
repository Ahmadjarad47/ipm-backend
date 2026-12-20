using Npgsql;

namespace Ipm.OpenProjectImport;

internal sealed record OpUser(long Id, string Type, string Login, string First, string Last, string? Mail, bool Admin, int Status, DateTimeOffset CreatedAt, string? PasswordHash);

internal sealed record OpProject(
    long Id, long? ParentId, string Identifier, string Name, string Description, bool Active, int? StatusCode, string StatusExplanation,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

internal sealed record OpCustomField(long Id, string Type, string Name, string Format, bool Multi, bool Required, long? SectionId, int Position);

internal sealed record OpOption(long Id, long FieldId, string Value, int Position);

internal sealed record OpSection(long Id, string Name, int Position);

internal sealed record OpCustomValue(string CustomizedType, long CustomizedId, long FieldId, string Value);

internal sealed record OpRole(long Id, string Name, string Type, int Builtin, IReadOnlySet<string> Permissions);

internal sealed record OpMember(long Id, long? ProjectId, long UserId, IReadOnlyList<long> RoleIds, DateTimeOffset CreatedAt);

internal sealed record OpType(long Id, string Name, int Position, bool IsMilestone, string? Color);

internal sealed record OpStatus(long Id, string Name, int Position, bool IsClosed, bool IsDefault, int? DoneRatio, string? Color);

internal sealed record OpWorkflow(long TypeId, long OldStatusId, long NewStatusId);

internal sealed record OpVersion(
    long Id, long ProjectId, string Name, string Description, DateOnly? StartDate, DateOnly? DueDate, string Status, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

internal sealed record OpWorkPackage(
    long Id, long ProjectId, long TypeId, string Subject, string Description, long StatusId, long PriorityId, long? AssignedTo, long? Responsible,
    long AuthorId, long? VersionId, long? ParentId, DateOnly? StartDate, DateOnly? DueDate, double? EstimatedHours, double? RemainingHours, int? DoneRatio,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

internal sealed record OpJournal(long Id, long WorkPackageId, int Version, long UserId, DateTimeOffset CreatedAt, string Notes, long StatusId, long? AssignedTo);

internal sealed record OpAttachment(
    long Id, string ContainerType, long? ContainerId, string FileName, string DiskFile, string ContentType, long Size, long AuthorId,
    DateTimeOffset CreatedAt, string Description);

internal sealed record OpRelation(long Id, long FromId, long ToId, string Type, string Description);

/// <summary>Everything the import reads from OpenProject, loaded once (the data is small). Read only: nothing is ever written there.</summary>
internal sealed class Source
{
    public List<OpUser> Users { get; } = [];
    public Dictionary<long, string> Groups { get; } = [];
    public List<(long GroupId, long UserId)> GroupUsers { get; } = [];
    public List<OpProject> Projects { get; } = [];
    public List<OpCustomField> CustomFields { get; } = [];
    public List<OpOption> Options { get; } = [];
    public List<OpSection> Sections { get; } = [];
    public List<OpCustomValue> CustomValues { get; } = [];
    public List<OpRole> Roles { get; } = [];
    public List<OpMember> Members { get; } = [];
    public List<OpType> Types { get; } = [];
    public List<OpStatus> Statuses { get; } = [];
    public Dictionary<long, string> Priorities { get; } = [];
    public List<OpWorkflow> Workflows { get; } = [];
    public List<(long ProjectId, long TypeId)> ProjectTypes { get; } = [];
    public List<OpVersion> Versions { get; } = [];
    public List<OpWorkPackage> WorkPackages { get; } = [];
    public List<OpJournal> Journals { get; } = [];
    public List<OpAttachment> Attachments { get; } = [];
    public List<(long WorkPackageId, long UserId)> Watchers { get; } = [];
    public List<OpRelation> Relations { get; } = [];

    public static async Task<Source> LoadAsync(string connectionString, CancellationToken ct)
    {
        var s = new Source();
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(ct);
        await using (var tx = await db.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct))
        {
            await ReadAsync(db, """
                select u.id, u.type, coalesce(u.login,''), coalesce(u.firstname,''), coalesce(u.lastname,''), u.mail, u.admin, u.status, u.created_at,
                       (select p.hashed_password from user_passwords p where p.user_id = u.id order by p.created_at desc, p.id desc limit 1)
                from users u where u.type in ('User','DeletedUser') order by u.id
                """, r => s.Users.Add(new OpUser(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), Str(r, 5), r.GetBoolean(6),
                    r.GetInt32(7), At(r, 8), Str(r, 9))), ct);
            await ReadAsync(db, "select id, coalesce(lastname,'') from users where type = 'Group' order by id",
                r => s.Groups[r.GetInt64(0)] = r.GetString(1).Trim(), ct);
            await ReadAsync(db, "select group_id, user_id from group_users order by group_id, user_id",
                r => s.GroupUsers.Add((r.GetInt64(0), r.GetInt64(1))), ct);
            await ReadAsync(db, """
                select id, parent_id, identifier, name, coalesce(description,''), active, status_code, coalesce(status_explanation,''), created_at, updated_at
                from projects order by lft, id
                """, r => s.Projects.Add(new OpProject(r.GetInt64(0), Long(r, 1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetBoolean(5),
                    r.IsDBNull(6) ? null : r.GetInt32(6), r.GetString(7), At(r, 8), At(r, 9))), ct);
            await ReadAsync(db, """
                select id, type, name, field_format, coalesce(multi_value,false), coalesce(is_required,false), custom_field_section_id, coalesce(position, 0)
                from custom_fields order by id
                """, r => s.CustomFields.Add(new OpCustomField(r.GetInt64(0), r.GetString(1), r.GetString(2).Trim(), r.GetString(3), r.GetBoolean(4), r.GetBoolean(5),
                    Long(r, 6), r.GetInt32(7))), ct);
            await ReadAsync(db, "select id, custom_field_id, value, coalesce(position,0) from custom_options order by custom_field_id, position, id",
                r => s.Options.Add(new OpOption(r.GetInt64(0), r.GetInt64(1), r.GetString(2), r.GetInt32(3))), ct);
            await ReadAsync(db, "select id, coalesce(name,''), coalesce(position,0) from custom_field_sections where type = 'ProjectCustomFieldSection' order by position, id",
                r => s.Sections.Add(new OpSection(r.GetInt64(0), r.GetString(1).Trim(), r.GetInt32(2))), ct);
            await ReadAsync(db, "select customized_type, customized_id, custom_field_id, coalesce(value,'') from custom_values where coalesce(value,'') <> '' order by id",
                r => s.CustomValues.Add(new OpCustomValue(r.GetString(0), r.GetInt64(1), r.GetInt64(2), r.GetString(3))), ct);
            await ReadAsync(db, """
                select r.id, r.name, r.type, coalesce(r.builtin,0), coalesce(array_agg(rp.permission) filter (where rp.permission is not null), '{}')
                from roles r left join role_permissions rp on rp.role_id = r.id group by r.id order by r.id
                """, r => s.Roles.Add(new OpRole(r.GetInt64(0), r.GetString(1).Trim(), r.GetString(2), r.GetInt32(3), r.GetFieldValue<string[]>(4).ToHashSet())), ct);
            await ReadAsync(db, """
                select m.id, m.project_id, m.user_id, array_agg(distinct mr.role_id), m.created_at
                from members m join users u on u.id = m.user_id and u.type = 'User' join member_roles mr on mr.member_id = m.id
                where coalesce(m.entity_type,'') = '' or m.entity_type = 'Project'
                group by m.id order by m.id
                """, r => s.Members.Add(new OpMember(r.GetInt64(0), Long(r, 1), r.GetInt64(2), r.GetFieldValue<long[]>(3), At(r, 4))), ct);
            await ReadAsync(db, "select t.id, t.name, t.position, t.is_milestone, c.hexcode from types t left join colors c on c.id = t.color_id order by t.position, t.id",
                r => s.Types.Add(new OpType(r.GetInt64(0), r.GetString(1).Trim(), r.GetInt32(2), r.GetBoolean(3), Str(r, 4))), ct);
            await ReadAsync(db, """
                select s.id, s.name, s.position, s.is_closed, s.is_default, s.default_done_ratio, c.hexcode
                from statuses s left join colors c on c.id = s.color_id order by s.position, s.id
                """, r => s.Statuses.Add(new OpStatus(r.GetInt64(0), r.GetString(1).Trim(), r.GetInt32(2), r.GetBoolean(3), r.GetBoolean(4),
                    r.IsDBNull(5) ? null : r.GetInt32(5), Str(r, 6))), ct);
            await ReadAsync(db, "select id, name from enumerations where type = 'IssuePriority' order by position",
                r => s.Priorities[r.GetInt64(0)] = r.GetString(1).Trim(), ct);
            await ReadAsync(db, "select distinct type_id, old_status_id, new_status_id from workflows where old_status_id <> new_status_id order by 1, 2, 3",
                r => s.Workflows.Add(new OpWorkflow(r.GetInt64(0), r.GetInt64(1), r.GetInt64(2))), ct);
            await ReadAsync(db, "select project_id, type_id from projects_types order by 1, 2",
                r => s.ProjectTypes.Add((r.GetInt64(0), r.GetInt64(1))), ct);
            await ReadAsync(db, """
                select id, project_id, name, coalesce(description,''), start_date, effective_date, coalesce(status,'open'), created_at, updated_at
                from versions order by id
                """, r => s.Versions.Add(new OpVersion(r.GetInt64(0), r.GetInt64(1), r.GetString(2), r.GetString(3), Date(r, 4), Date(r, 5), r.GetString(6),
                    At(r, 7), At(r, 8))), ct);
            await ReadAsync(db, """
                select id, project_id, type_id, subject, coalesce(description,''), status_id, priority_id, assigned_to_id, responsible_id, author_id,
                       version_id, parent_id, start_date, due_date, estimated_hours, remaining_hours, done_ratio, created_at, updated_at
                from work_packages order by id
                """, r => s.WorkPackages.Add(new OpWorkPackage(r.GetInt64(0), r.GetInt64(1), r.GetInt64(2), r.GetString(3), r.GetString(4), r.GetInt64(5),
                    r.GetInt64(6), Long(r, 7), Long(r, 8), r.GetInt64(9), Long(r, 10), Long(r, 11), Date(r, 12), Date(r, 13),
                    r.IsDBNull(14) ? null : r.GetDouble(14), r.IsDBNull(15) ? null : r.GetDouble(15), r.IsDBNull(16) ? null : r.GetInt32(16), At(r, 17), At(r, 18))), ct);
            await ReadAsync(db, """
                select j.id, j.journable_id, j.version, j.user_id, j.created_at, coalesce(j.notes,''), d.status_id, d.assigned_to_id
                from journals j join work_package_journals d on d.id = j.data_id
                where j.journable_type = 'WorkPackage' and j.data_type = 'Journal::WorkPackageJournal'
                order by j.journable_id, j.version
                """, r => s.Journals.Add(new OpJournal(r.GetInt64(0), r.GetInt64(1), r.GetInt32(2), r.GetInt64(3), At(r, 4), r.GetString(5), r.GetInt64(6), Long(r, 7))), ct);
            await ReadAsync(db, """
                select id, container_type, container_id, coalesce(filename,''), coalesce(file,''), coalesce(content_type,''), filesize, author_id, created_at,
                       coalesce(description,'')
                from attachments order by id
                """, r => s.Attachments.Add(new OpAttachment(r.GetInt64(0), r.GetString(1), Long(r, 2), r.GetString(3), r.GetString(4), r.GetString(5),
                    r.GetInt64(6), r.GetInt64(7), At(r, 8), r.GetString(9))), ct);
            await ReadAsync(db, "select watchable_id, user_id from watchers where watchable_type = 'WorkPackage' order by id",
                r => s.Watchers.Add((r.GetInt64(0), r.GetInt64(1))), ct);
            await ReadAsync(db, "select id, from_id, to_id, relation_type, coalesce(description,'') from relations order by id",
                r => s.Relations.Add(new OpRelation(r.GetInt64(0), r.GetInt64(1), r.GetInt64(2), r.GetString(3), r.GetString(4).Trim())), ct);
            await tx.CommitAsync(ct);
        }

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

    private static string? Str(NpgsqlDataReader r, int i) => r.IsDBNull(i) ? null : r.GetString(i);

    private static long? Long(NpgsqlDataReader r, int i) => r.IsDBNull(i) ? null : r.GetInt64(i);

    private static DateOnly? Date(NpgsqlDataReader r, int i) => r.IsDBNull(i) ? null : DateOnly.FromDateTime(r.GetDateTime(i));

    private static DateTimeOffset At(NpgsqlDataReader r, int i) => new(DateTime.SpecifyKind(r.GetDateTime(i), DateTimeKind.Utc));
}
