using Ipm.Infrastructure.Persistence;
using Ipm.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Ipm.IntegrationTests.Organization;

/// <summary>
/// Spec 13 §3, §6: the <c>DepartmentStructure</c> migration on a database that already has the built-in roles: pmo and staff receive
/// <c>structure.upload</c> once (unless it is denied), the tables are created, and the way down leaves the previous schema even after roles
/// received the new keys.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class DepartmentStructureMigrationTests(ApiFactory factory)
{
    private const string Previous = "20261130084219_Departments";

    private const string Roles = """
        INSERT INTO identity.roles (id, key, name, description, scope, is_built_in, permissions, denied, created_at)
        VALUES
            ('01970000-0000-7000-8000-000000000002', 'pmo', 'pmo', '', 'system', TRUE, '{projects.create,dashboard.view}', '{}', now()),
            ('01970000-0000-7000-8000-000000000003', 'staff', 'staff', '', 'system', TRUE, '{dashboard.view}', '{}', now()),
            ('0b000000-0000-0000-0000-000000000001', 'custom_one', 'one', '', 'system', FALSE, '{tasks.view}', '{}', now()),
            ('0b000000-0000-0000-0000-000000000002', 'custom_two', 'two', '', 'system', FALSE, '{tasks.view}', '{tasks.edit}', now());
        """;

    [Fact]
    public async Task Up_grants_upload_to_pmo_and_staff_once_and_Down_removes_the_tables_and_the_keys()
    {
        var database = $"ipm_structure_{Guid.NewGuid():N}";
        await ExecuteAsync(factory.DatabaseConnectionString, $"CREATE DATABASE {database}");
        var connection = new NpgsqlConnectionStringBuilder(factory.DatabaseConnectionString) { Database = database }.ConnectionString;
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(connection, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", "public"))
            .UseSnakeCaseNamingConvention()
            .Options;
        await using var db = new ApplicationDbContext(options);
        var migrator = db.GetService<IMigrator>();

        await migrator.MigrateAsync(Previous);
        await ExecuteAsync(connection, Roles);
        await migrator.MigrateAsync();

        async Task<string> RolesAsync() => await ScalarAsync<string>(
            connection,
            "SELECT string_agg(key || '=' || array_to_string(permissions, ',') || '|' || array_to_string(denied, ','), ';' ORDER BY key) FROM identity.roles");

        Assert.Equal(
            "custom_one=tasks.view|;custom_two=tasks.view|tasks.edit;pmo=projects.create,dashboard.view,structure.upload|;staff=dashboard.view,structure.upload|",
            await RolesAsync());
        Assert.Equal(2, await ScalarAsync<long>(connection, "SELECT count(*) FROM information_schema.tables WHERE table_schema = 'org' AND table_name IN ('department_folders', 'department_files')"));

        // R2: the unique index counts the roots (NULLS NOT DISTINCT) and only the folders that are not deleted.
        await ExecuteAsync(connection, """
            INSERT INTO org.department_folders (id, department_id, parent_id, name, normalized_name, created_at)
            VALUES ('0a000000-0000-0000-0000-000000000001', '01970000-0000-7000-8020-000000000001', NULL, 'Root', 'root', now());
            """);
        var duplicate = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(connection, """
            INSERT INTO org.department_folders (id, department_id, parent_id, name, normalized_name, created_at)
            VALUES ('0a000000-0000-0000-0000-000000000002', '01970000-0000-7000-8020-000000000001', NULL, 'ROOT', 'root', now());
            """));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, duplicate.SqlState);
        Assert.Equal("ix_department_folders_sibling_name", duplicate.ConstraintName);
        await ExecuteAsync(connection, "UPDATE org.department_folders SET deleted_at = now() WHERE normalized_name = 'root'");
        await ExecuteAsync(connection, """
            INSERT INTO org.department_folders (id, department_id, parent_id, name, normalized_name, created_at)
            VALUES ('0a000000-0000-0000-0000-000000000002', '01970000-0000-7000-8020-000000000001', NULL, 'ROOT', 'root', now());
            """);

        // A role holds the new keys by the time of a rollback (system_admin receives them at startup).
        await ExecuteAsync(connection, "UPDATE identity.roles SET permissions = permissions || '{structure.manage}'::text[] WHERE key = 'custom_one'");
        await ExecuteAsync(connection, "DELETE FROM org.department_folders");

        await migrator.MigrateAsync(Previous);

        Assert.Equal(0, await ScalarAsync<long>(connection, "SELECT count(*) FROM information_schema.tables WHERE table_name IN ('department_folders', 'department_files')"));
        Assert.Equal(
            "custom_one=tasks.view|;custom_two=tasks.view|tasks.edit;pmo=projects.create,dashboard.view|;staff=dashboard.view|",
            await RolesAsync());
        var refused = await Assert.ThrowsAsync<PostgresException>(
            () => ExecuteAsync(connection, "UPDATE identity.roles SET permissions = permissions || '{structure.upload}'::text[]"));
        Assert.Equal(PostgresErrorCodes.CheckViolation, refused.SqlState);

        // And up again: the grant is made again on the roles that lack it.
        await migrator.MigrateAsync();
        Assert.Contains("staff=dashboard.view,structure.upload|", await RolesAsync(), StringComparison.Ordinal);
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
