using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ipm.Domain.Organization;
using Ipm.Infrastructure.Persistence;
using Ipm.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Ipm.IntegrationTests.Identity.IdentityApi;
using static Ipm.IntegrationTests.Organization.DepartmentApi;
using static Ipm.IntegrationTests.Projects.ProjectApi;

namespace Ipm.IntegrationTests.Organization;

/// <summary>Scenario 2 of docs/modules/12-departments.md (R1, R4, R5, R15): users and the departments they belong to.</summary>
[Collection(ApiCollection.Name)]
public sealed class DepartmentTransferTests(ApiFactory factory)
{
    private async Task<T> QueryAsync<T>(Func<ApplicationDbContext, Task<T>> query)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    private static async Task<List<JsonElement>> HistoryAsync(HttpClient client, Guid userId) =>
        [.. (await GetPageAsync(client, $"/api/v1/users/{userId}/department-history")).EnumerateArray()];

    private static Guid DepartmentOf(JsonElement user) => user.GetProperty("departmentId").GetGuid();

    [Fact]
    public async Task R1_a_user_joins_the_given_department_or_the_default_one_and_the_period_is_recorded()
    {
        using var admin = await factory.AdminClientAsync();
        var adminId = await MyIdAsync(admin);
        var (department, name, _) = await CreateDepartmentAsync(admin);

        var (plain, _) = await CreateUserAsync(admin, Unique("plain"));
        var chosen = await NewMemberAsync(admin, department);

        Assert.Equal(Department.DefaultId, DepartmentOf((await GetAsync(admin, $"/api/v1/users/{plain}")).Body));
        Assert.Equal(department, DepartmentOf((await GetAsync(admin, $"/api/v1/users/{chosen}")).Body));
        var first = Assert.Single(await HistoryAsync(admin, plain));
        Assert.Equal(Department.DefaultId, first.GetProperty("departmentId").GetGuid());
        Assert.Equal(Department.DefaultName, first.GetProperty("departmentName").GetString());
        Assert.Equal(adminId, first.GetProperty("changedBy").GetGuid());
        Assert.Equal(JsonValueKind.Null, first.GetProperty("to").ValueKind);
        Assert.Equal(name, Assert.Single(await HistoryAsync(admin, chosen)).GetProperty("departmentName").GetString());

        var username = Unique("ghost");
        var unknown = await PostUserAsync(admin, username, Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal("Department.NotFound", (await ProblemAsync(unknown)).Code);
        Assert.False(await QueryAsync(db => db.Users.AnyAsync(u => u.UserName == username)));

        var moved = await TransferAsync(admin, plain, Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NotFound, moved.StatusCode);
        Assert.Equal("Department.NotFound", (await ProblemAsync(moved)).Code);
    }

    [Fact]
    public async Task R5_a_transfer_closes_the_period_opens_another_is_audited_and_shows_everywhere()
    {
        using var admin = await factory.AdminClientAsync();
        var adminId = await MyIdAsync(admin);
        var (from, _, _) = await CreateDepartmentAsync(admin);
        var (to, toName, _) = await CreateDepartmentAsync(admin);
        var user = await NewMemberAsync(admin, from, "mover");

        var response = await TransferAsync(admin, user, to);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(to, DepartmentOf(await ReadAsync(response)));

        var history = await HistoryAsync(admin, user);
        Assert.Equal(2, history.Count);
        Assert.Equal(to, history[0].GetProperty("departmentId").GetGuid());
        Assert.Equal(toName, history[0].GetProperty("departmentName").GetString());
        Assert.Equal(JsonValueKind.Null, history[0].GetProperty("to").ValueKind);
        Assert.Equal(adminId, history[0].GetProperty("changedBy").GetGuid());
        Assert.Equal(from, history[1].GetProperty("departmentId").GetGuid());
        Assert.Equal(history[0].GetProperty("from").GetDateTimeOffset(), history[1].GetProperty("to").GetDateTimeOffset());

        var audit = await ItemsAsync(admin, $"/api/v1/audit?subjectId={user}&action=user.transferred");
        Assert.Equal("user", Assert.Single(audit).GetProperty("subjectType").GetString());

        // The same department again, or none at all, moves nobody.
        Assert.Equal(HttpStatusCode.OK, (await TransferAsync(admin, user, to)).StatusCode);
        var unchanged = await TransferAsync(admin, user, null);
        Assert.Equal(HttpStatusCode.OK, unchanged.StatusCode);
        Assert.Equal(to, DepartmentOf(await ReadAsync(unchanged)));
        Assert.Equal(2, (await HistoryAsync(admin, user)).Count);

        var listed = Assert.Single(await ItemsAsync(admin, $"/api/v1/users?departmentId={to}"));
        Assert.Equal(user, listed.GetProperty("id").GetGuid());
        Assert.Equal(to, DepartmentOf(listed));
        Assert.Empty(await ItemsAsync(admin, $"/api/v1/users?departmentId={from}"));
        var directory = (await GetPageAsync(admin, "/api/v1/users/directory")).EnumerateArray().Single(u => u.GetProperty("id").GetGuid() == user);
        Assert.Equal(to, DepartmentOf(directory));

        // The members of the old department: nobody now, one former.
        Assert.Empty(await ItemsAsync(admin, $"/api/v1/departments/{from}/members"));
        var former = Assert.Single(await ItemsAsync(admin, $"/api/v1/departments/{from}/members?includeFormer=true"));
        Assert.Equal(user, former.GetProperty("userId").GetGuid());
        Assert.True(former.GetProperty("isActive").GetBoolean());
        Assert.Equal("اختبار", former.GetProperty("title").GetString());
        Assert.NotEqual(JsonValueKind.Null, former.GetProperty("to").ValueKind);
        var current = Assert.Single(await ItemsAsync(admin, $"/api/v1/departments/{to}/members"));
        Assert.Equal(JsonValueKind.Null, current.GetProperty("to").ValueKind);

        // Coming back is a second period; the current one is listed first.
        await MoveToAsync(admin, user, from);
        var periods = await GetPageAsync(admin, $"/api/v1/departments/{from}/members?includeFormer=true&pageSize=1");
        Assert.Equal(2, periods.GetProperty("total").GetInt32());
        Assert.Equal(JsonValueKind.Null, periods.GetProperty("items")[0].GetProperty("to").ValueKind);
    }

    [Fact]
    public async Task R5_a_user_without_an_open_period_can_still_be_moved()
    {
        using var admin = await factory.AdminClientAsync();
        var (department, _, _) = await CreateDepartmentAsync(admin);
        var (user, _) = await CreateUserAsync(admin, Unique("nohist"));
        await QueryAsync(db => db.DepartmentMemberships.Where(m => m.UserId == user).ExecuteDeleteAsync());

        await MoveToAsync(admin, user, department);

        var only = Assert.Single(await HistoryAsync(admin, user));
        Assert.Equal(department, only.GetProperty("departmentId").GetGuid());
        Assert.Equal(JsonValueKind.Null, only.GetProperty("to").ValueKind);
    }

    [Fact]
    public async Task R5_a_stale_transfer_changes_nothing_and_the_history_needs_permissions_assign()
    {
        using var admin = await factory.AdminClientAsync();
        var (department, _, _) = await CreateDepartmentAsync(admin);
        var (user, etag) = await CreateUserAsync(admin, Unique("stale"));
        var (body, _) = await GetAsync(admin, $"/api/v1/users/{user}");
        var changed = await SendAsync(
            admin, HttpMethod.Put, $"/api/v1/users/{user}", new { name = "اسم آخر", email = body.GetProperty("email").GetString() }, etag);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);

        var stale = await SendAsync(admin, HttpMethod.Put, $"/api/v1/users/{user}", ProfileBody(body, department), etag);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Single(await HistoryAsync(admin, user));

        var staff = await UserWithAsync(factory, admin, null);
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(staff.Client, $"/api/v1/users/{user}/department-history"));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(admin, $"/api/v1/users/{Guid.NewGuid()}/department-history"));
    }

    [Fact]
    public async Task R4_a_transfer_waits_for_a_running_deactivation_and_is_then_refused()
    {
        using var admin = await factory.AdminClientAsync();
        var (department, _, _) = await CreateDepartmentAsync(admin);
        var (user, _) = await CreateUserAsync(admin, Unique("waitin"));

        await using var other = new NpgsqlConnection(factory.DatabaseConnectionString);
        await other.OpenAsync();
        await using var deactivation = await other.BeginTransactionAsync();
        await ExecuteAsync(deactivation, "SELECT 1 FROM org.departments WHERE id = @id FOR NO KEY UPDATE", department);
        await ExecuteAsync(deactivation, "UPDATE org.departments SET is_active = false WHERE id = @id", department);

        var transfer = TransferAsync(admin, user, department);
        Assert.NotSame(transfer, await Task.WhenAny(transfer, Task.Delay(TimeSpan.FromSeconds(1.5))));
        await deactivation.CommitAsync();

        var response = await transfer;
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Department.Inactive", (await ProblemAsync(response)).Code);
        Assert.Equal(Department.DefaultId, DepartmentOf((await GetAsync(admin, $"/api/v1/users/{user}")).Body));
    }

    [Fact]
    public async Task R3_a_deactivation_waits_for_a_running_transfer_and_then_counts_the_new_member()
    {
        using var admin = await factory.AdminClientAsync();
        var (department, _, etag) = await CreateDepartmentAsync(admin);
        var (user, _) = await CreateUserAsync(admin, Unique("waitde"));

        await using var other = new NpgsqlConnection(factory.DatabaseConnectionString);
        await other.OpenAsync();
        await using var transfer = await other.BeginTransactionAsync();
        await ExecuteAsync(transfer, "SELECT 1 FROM org.departments WHERE id = @id FOR SHARE", department);
        await using (var move = new NpgsqlCommand("UPDATE identity.users SET department_id = @id WHERE id = @user", other, transfer))
        {
            move.Parameters.AddWithValue("id", department);
            move.Parameters.AddWithValue("user", user);
            await move.ExecuteNonQueryAsync();
        }

        var deactivation = SendAsync(admin, HttpMethod.Post, $"/api/v1/departments/{department}/deactivate", null, etag);
        Assert.NotSame(deactivation, await Task.WhenAny(deactivation, Task.Delay(TimeSpan.FromSeconds(1.5))));
        await transfer.CommitAsync();

        var response = await deactivation;
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Department.HasActiveMembers", (await ProblemAsync(response)).Code);
    }

    [Theory]
    [InlineData("rename")]
    [InlineData("activate")]
    public async Task A_department_change_waits_for_the_row_without_holding_the_audit_lock(string change)
    {
        using var admin = await factory.AdminClientAsync();
        var (department, _, etag) = await CreateDepartmentAsync(admin);

        await using var other = new NpgsqlConnection(factory.DatabaseConnectionString);
        await other.OpenAsync();
        await using var transfer = await other.BeginTransactionAsync();
        await ExecuteAsync(transfer, "SELECT 1 FROM org.departments WHERE id = @id FOR SHARE", department);

        var request = change == "rename"
            ? SendAsync(admin, HttpMethod.Put, $"/api/v1/departments/{department}", new { name = Unique("renamed") }, etag)
            : SendAsync(admin, HttpMethod.Post, $"/api/v1/departments/{department}/activate", null, etag);
        Assert.NotSame(request, await Task.WhenAny(request, Task.Delay(TimeSpan.FromSeconds(1.5))));

        // The audit chain lock is what a transfer takes next: free, so the two cannot deadlock.
        await using (var audit = new NpgsqlCommand("SELECT pg_try_advisory_xact_lock(7770001)", other, transfer))
        {
            Assert.True((bool)(await audit.ExecuteScalarAsync())!);
        }

        await transfer.CommitAsync();
        Assert.Equal(HttpStatusCode.OK, (await request).StatusCode);
    }

    [Theory]
    [InlineData("describe")]
    [InlineData("activate")]
    [InlineData("deactivate")]
    public async Task A_department_change_does_not_wait_for_foreign_key_checks(string change)
    {
        using var admin = await factory.AdminClientAsync();
        var (department, name, etag) = await CreateDepartmentAsync(admin);

        // What the check of a foreign key to the department holds until its transaction ends.
        await using var other = new NpgsqlConnection(factory.DatabaseConnectionString);
        await other.OpenAsync();
        await using var referencing = await other.BeginTransactionAsync();
        await ExecuteAsync(referencing, "SELECT 1 FROM org.departments WHERE id = @id FOR KEY SHARE", department);

        var request = change == "describe"
            ? SendAsync(admin, HttpMethod.Put, $"/api/v1/departments/{department}", new { name, description = "وصف آخر" }, etag)
            : SendAsync(admin, HttpMethod.Post, $"/api/v1/departments/{department}/{change}", null, etag);

        Assert.Same(request, await Task.WhenAny(request, Task.Delay(TimeSpan.FromSeconds(20))));
        Assert.Equal(HttpStatusCode.OK, (await request).StatusCode);
        await referencing.RollbackAsync();
    }

    [Fact]
    public async Task A_save_holding_the_audit_lock_can_still_reference_a_department_being_renamed()
    {
        using var admin = await factory.AdminClientAsync();
        var (department, _, etag) = await CreateDepartmentAsync(admin);

        await using var other = new NpgsqlConnection(factory.DatabaseConnectionString);
        await other.OpenAsync();
        await using var save = await other.BeginTransactionAsync();
        await ExecuteAsync(save, "SELECT pg_advisory_xact_lock(7770001)", department);

        // The rename holds the row and waits for the audit chain.
        var rename = SendAsync(admin, HttpMethod.Put, $"/api/v1/departments/{department}", new { name = Unique("renamed") }, etag);
        Assert.NotSame(rename, await Task.WhenAny(rename, Task.Delay(TimeSpan.FromSeconds(1.5))));

        // Then the save inserts a row that references the department. The timeout is shorter than the deadlock detection, so a blocking lock
        // fails here rather than being resolved by aborting (and retrying) the rename.
        await ExecuteAsync(save, "SET LOCAL lock_timeout = '500ms'", department);
        await ExecuteAsync(save, "SELECT 1 FROM org.departments WHERE id = @id FOR KEY SHARE", department);
        await save.CommitAsync();

        Assert.Equal(HttpStatusCode.OK, (await rename).StatusCode);
    }

    [Fact]
    public async Task R2_a_name_taken_by_a_request_saved_meanwhile_is_still_name_taken()
    {
        using var admin = await factory.AdminClientAsync();
        var name = Unique("Racing");

        await using var other = new NpgsqlConnection(factory.DatabaseConnectionString);
        await other.OpenAsync();
        await using var first = await other.BeginTransactionAsync();
        await using (var insert = new NpgsqlCommand(
                         "INSERT INTO org.departments (id, name, normalized_name, description, is_active, is_default, created_at) " +
                         "VALUES (@id, @name, @normalized, '', true, false, now())", other, first))
        {
            insert.Parameters.AddWithValue("id", Guid.CreateVersion7());
            insert.Parameters.AddWithValue("name", name);
            insert.Parameters.AddWithValue("normalized", Department.Normalize(name));
            await insert.ExecuteNonQueryAsync();
        }

        // The handler cannot see the uncommitted row, so only the unique index refuses the second one.
        var second = admin.PostAsJsonAsync(new Uri("/api/v1/departments", UriKind.Relative), new { name });
        Assert.NotSame(second, await Task.WhenAny(second, Task.Delay(TimeSpan.FromSeconds(1.5))));
        await first.CommitAsync();

        var response = await second;
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Department.NameTaken", (await ProblemAsync(response)).Code);
    }

    [Fact]
    public async Task R3_R4_racing_a_deactivation_with_a_new_member_never_leaves_an_active_user_in_an_inactive_department()
    {
        using var admin = await factory.AdminClientAsync();

        for (var round = 0; round < 4; round++)
        {
            var (department, _, etag) = await CreateDepartmentAsync(admin);
            var (mover, _) = await CreateUserAsync(admin, Unique("race"));
            var sleeper = await NewMemberAsync(admin, department, "sleep");
            var (_, asleep) = await GetAsync(admin, $"/api/v1/users/{sleeper}");
            var slept = await SendAsync(admin, HttpMethod.Post, $"/api/v1/users/{sleeper}/deactivate", null, asleep);
            Assert.Equal(HttpStatusCode.OK, slept.StatusCode);
            var awake = slept.Headers.ETag;

            var deactivation = SendAsync(admin, HttpMethod.Post, $"/api/v1/departments/{department}/deactivate", null, etag);
            var transfer = TransferAsync(admin, mover, department);
            var creation = PostUserAsync(admin, Unique("born"), department);
            var activation = SendAsync(admin, HttpMethod.Post, $"/api/v1/users/{sleeper}/activate", null, awake);
            var responses = await Task.WhenAll(deactivation, transfer, creation, activation);

            Assert.All(responses, r => Assert.Contains(r.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Created, HttpStatusCode.Conflict }));
            var (isActive, members) = await QueryAsync(async db => (
                await db.Departments.Where(d => d.Id == department).Select(d => d.IsActive).SingleAsync(),
                await db.Users.CountAsync(u => u.DepartmentId == department && u.IsActive)));
            Assert.True(isActive || members == 0, $"round {round}: an inactive department holds {members} active users");
            Assert.Equal(!isActive, responses[0].StatusCode == HttpStatusCode.OK);
        }
    }

    private static async Task ExecuteAsync(NpgsqlTransaction transaction, string sql, Guid id)
    {
        await using var command = new NpgsqlCommand(sql, transaction.Connection, transaction);
        command.Parameters.AddWithValue("id", id);
        await command.ExecuteNonQueryAsync();
    }
}
