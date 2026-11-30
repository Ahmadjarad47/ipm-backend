using Ipm.Domain.Organization;
using Ipm.Infrastructure.Persistence;
using Ipm.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Ipm.IntegrationTests.Organization;

/// <summary>
/// Spec 12 §6: the <c>Departments</c> migration on a database that already has users, work items, status history and roles: what it backfills
/// on the way up, and that the way down leaves the previous schema even after roles received the new permissions.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class DepartmentsMigrationTests(ApiFactory factory)
{
    private const string Previous = "20261125073942_TelegramNotifications";

    private const string Data = """
        INSERT INTO identity.users (id, name, title, is_active, role_ids, must_change_password, created_at, user_name, normalized_user_name,
            email_confirmed, lockout_enabled, access_failed_count)
        VALUES
            ('0a000000-0000-0000-0000-000000000001', 'a', '', TRUE, '{}', FALSE, '2026-01-01 08:00+00', 'user.one', 'USER.ONE', FALSE, TRUE, 0),
            ('0a000000-0000-0000-0000-000000000002', 'b', '', TRUE, '{}', FALSE, '2026-01-02 08:00+00', 'user.two', 'USER.TWO', FALSE, TRUE, 0),
            ('0a000000-0000-0000-0000-000000000003', 'c', '', FALSE, '{}', FALSE, '2026-01-03 08:00+00', 'user.three', 'USER.THREE', FALSE, TRUE, 0);

        INSERT INTO identity.roles (id, key, name, description, scope, is_built_in, permissions, denied, created_at)
        VALUES ('0b000000-0000-0000-0000-000000000001', 'custom_old', 'old', '', 'system', FALSE, '{tasks.view,tasks.edit}', '{files.delete}', now());

        INSERT INTO config.statuses (id, key, name, description, color, category, scope, sort_order, is_active, created_at)
        VALUES
            ('0c000000-0000-0000-0000-000000000001', 'waiting', 'w', '', '#112233', 'not-started', 'work-item', 1, TRUE, now()),
            ('0c000000-0000-0000-0000-000000000002', 'working', 'p', '', '#112233', 'active', 'work-item', 2, TRUE, now()),
            ('0c000000-0000-0000-0000-000000000003', 'finished', 'd', '', '#112233', 'done', 'work-item', 3, TRUE, now()),
            ('0c000000-0000-0000-0000-000000000004', 'running', 'r', '', '#112233', 'active', 'project', 4, TRUE, now());

        INSERT INTO config.work_item_types (id, key, name, description, color, icon, sort_order, is_active, fields, allowed_child_type_ids, created_at)
        VALUES ('0d000000-0000-0000-0000-000000000001', 'task', 't', '', '#112233', 'task', 1, TRUE, '[]', '{}', now());

        INSERT INTO projects.projects (id, code, name, description, owner_id, status_id, start_date, end_date, is_archived, allowed_type_ids,
            default_type_id, workflow_overrides, members_revision, created_at)
        VALUES ('0e000000-0000-0000-0000-000000000001', 'OLD', 'p', '', '0a000000-0000-0000-0000-000000000001',
            '0c000000-0000-0000-0000-000000000004', '2026-01-01', '2026-12-31', FALSE, '{0d000000-0000-0000-0000-000000000001}',
            '0d000000-0000-0000-0000-000000000001', '{}', 0, now());

        INSERT INTO work.work_items (id, project_id, number, ref, type_id, title, description, status_id, priority, assignee_ids, fields,
            is_archived, created_at, updated_at)
        SELECT ('0f000000-0000-0000-0000-00000000000' || v.n)::uuid, '0e000000-0000-0000-0000-000000000001', v.n, 'OLD-' || v.n,
            '0d000000-0000-0000-0000-000000000001', 't', '', ('0c000000-0000-0000-0000-00000000000' || v.status)::uuid, 'low',
            v.assignees::uuid[], '{}', v.archived, v.created::timestamptz, v.updated::timestamptz
        FROM (VALUES
            -- 1: two assignees, reopened (once done, now not).
            (1, 2, '{0a000000-0000-0000-0000-000000000001,0a000000-0000-0000-0000-000000000002}', FALSE, '2026-02-01 08:00+00', '2026-02-09 08:00+00'),
            -- 2: the same assignee twice.
            (2, 1, '{0a000000-0000-0000-0000-000000000002,0a000000-0000-0000-0000-000000000002}', FALSE, '2026-02-02 08:00+00', NULL),
            -- 3: nobody.
            (3, 1, '{}', FALSE, '2026-02-03 08:00+00', NULL),
            -- 4: done, with a history.
            (4, 3, '{}', FALSE, '2026-02-04 08:00+00', '2026-03-20 08:00+00'),
            -- 5: done, no history, updated.
            (5, 3, '{}', FALSE, '2026-02-05 08:00+00', '2026-03-05 08:00+00'),
            -- 6: done, no history, never updated, archived, an inactive assignee.
            (6, 3, '{0a000000-0000-0000-0000-000000000003}', TRUE, '2026-02-06 08:00+00', NULL)
        ) AS v(n, status, assignees, archived, created, updated);

        INSERT INTO work.work_item_status_changes (id, work_item_id, from_status_id, to_status_id, actor_id, at, approval_overridden)
        SELECT gen_random_uuid(), ('0f000000-0000-0000-0000-00000000000' || v.item)::uuid, ('0c000000-0000-0000-0000-00000000000' || v.source)::uuid,
            ('0c000000-0000-0000-0000-00000000000' || v.target)::uuid, '0a000000-0000-0000-0000-000000000001', v.at::timestamptz, FALSE
        FROM (VALUES
            (1, 2, 3, '2026-02-07 08:00+00'),
            (1, 3, 2, '2026-02-08 08:00+00'),
            (4, 2, 3, '2026-03-01 08:00+00'),
            (4, 3, 2, '2026-03-02 08:00+00'),
            (4, 2, 3, '2026-03-03 08:00+00'),
            -- A later move into another status does not count.
            (4, 1, 2, '2026-03-04 08:00+00')
        ) AS v(item, source, target, at);
        """;

    [Fact]
    public async Task Up_backfills_the_existing_rows_and_Down_removes_everything_even_after_roles_got_the_new_keys()
    {
        var database = $"ipm_departments_{Guid.NewGuid():N}";
        await ExecuteAsync(factory.DatabaseConnectionString, $"CREATE DATABASE {database}");
        var connection = new NpgsqlConnectionStringBuilder(factory.DatabaseConnectionString) { Database = database }.ConnectionString;
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(connection, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", "public"))
            .UseSnakeCaseNamingConvention()
            .Options;
        await using var db = new ApplicationDbContext(options);
        var migrator = db.GetService<IMigrator>();

        await migrator.MigrateAsync(Previous);
        await ExecuteAsync(connection, Data);
        await migrator.MigrateAsync();

        async Task IsAsync(long expected, string query) => Assert.Equal(expected, await ScalarAsync<long>(connection, query));

        await IsAsync(1, "SELECT count(*) FROM org.departments");
        await IsAsync(1, $"""
            SELECT count(*) FROM org.departments WHERE id = '{Department.DefaultId}' AND is_default AND is_active
                AND name = '{Department.DefaultName}' AND normalized_name = '{Department.Normalize(Department.DefaultName)}'
            """);
        await IsAsync(3, $"SELECT count(*) FROM identity.users WHERE department_id = '{Department.DefaultId}'");
        await IsAsync(1, """
            SELECT count(*) FROM information_schema.columns
            WHERE table_schema = 'identity' AND table_name = 'users' AND column_name = 'department_id' AND column_default IS NULL AND is_nullable = 'NO'
            """);

        await IsAsync(3, "SELECT count(*) FROM org.department_memberships");
        await IsAsync(3, """
            SELECT count(*) FROM org.department_memberships m
            JOIN identity.users u ON u.id = m.user_id AND u.department_id = m.department_id AND u.created_at = m.from_at
            WHERE m.to_at IS NULL AND m.changed_by IS NULL
            """);

        // Items 1 (two), 2 (once, although listed twice) and 6 (one).
        Assert.Equal(
            "1:1,1:2,2:2,6:3",
            await ScalarAsync<string>(connection, """
                SELECT string_agg(i.number || ':' || right(a.user_id::text, 1), ',' ORDER BY i.number, a.user_id)
                FROM work.work_item_assignments a JOIN work.work_items i ON i.id = a.work_item_id
                """));
        await IsAsync(4, $"""
            SELECT count(*) FROM work.work_item_assignments a
            JOIN work.work_items i ON i.id = a.work_item_id AND i.project_id = a.project_id AND i.created_at = a.assigned_at AND i.created_at = a.created_at
            WHERE a.department_id = '{Department.DefaultId}' AND a.unassigned_at IS NULL AND a.assigned_by IS NULL
            """);

        Assert.Equal(
            "1:-,2:-,3:-,4:2026-03-03,5:2026-03-05,6:2026-02-06",
            await ScalarAsync<string>(connection, """
                SELECT string_agg(number || ':' || coalesce(to_char(completed_at AT TIME ZONE 'UTC', 'YYYY-MM-DD'), '-'), ',' ORDER BY number)
                FROM work.work_items
                """));
        await IsAsync(0, "SELECT count(*) FROM public.audit_log");

        // A role holds the new keys by the time of a rollback (system_admin receives them at startup).
        await ExecuteAsync(connection, """
            UPDATE identity.roles SET permissions = permissions || '{departments.view,departments.view_all,departments.manage}'::text[],
                denied = denied || '{departments.tasks.view}'::text[]
            """);

        await migrator.MigrateAsync(Previous);

        await IsAsync(0, "SELECT count(*) FROM pg_namespace WHERE nspname = 'org'");
        await IsAsync(0, """
            SELECT count(*) FROM information_schema.columns
            WHERE column_name IN ('department_id', 'completed_at') OR table_name = 'work_item_assignments'
            """);
        Assert.Equal(
            "tasks.view,tasks.edit|files.delete",
            await ScalarAsync<string>(connection, "SELECT array_to_string(permissions, ',') || '|' || array_to_string(denied, ',') FROM identity.roles"));
        var refused = await Assert.ThrowsAsync<PostgresException>(
            () => ExecuteAsync(connection, "UPDATE identity.roles SET permissions = permissions || '{departments.view}'::text[]"));
        Assert.Equal(PostgresErrorCodes.CheckViolation, refused.SqlState);
        await IsAsync(6, "SELECT count(*) FROM work.work_items");

        await migrator.MigrateAsync();
        await IsAsync(4, "SELECT count(*) FROM work.work_item_assignments");
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<T> ScalarAsync<T>(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return (T)(await command.ExecuteScalarAsync())!;
    }
}
