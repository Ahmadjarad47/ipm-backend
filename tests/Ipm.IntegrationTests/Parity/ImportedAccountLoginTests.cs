using System.Net;
using Ipm.Infrastructure.Persistence;
using Ipm.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Ipm.IntegrationTests.Identity.IdentityApi;

namespace Ipm.IntegrationTests.Parity;

/// <summary>
/// Spec 14 (import from OpenProject): an imported account keeps its OpenProject (bcrypt) password and its old login name with spaces still
/// works; the first sign-in replaces the bcrypt hash with the Identity format.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class ImportedAccountLoginTests(ApiFactory factory)
{
    private const string OpenProjectPassword = "OldOpenProject#2026";

    [Fact]
    public async Task An_imported_bcrypt_password_signs_in_once_and_is_upgraded_and_a_wrong_one_fails()
    {
        using var admin = await factory.AdminClientAsync();
        var username = $"abo.{Guid.NewGuid():N}"[..20];
        var (id, _) = await CreateUserAsync(admin, username);

        var bcrypt = BCrypt.Net.BCrypt.HashPassword(OpenProjectPassword, workFactor: 4);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE identity.users SET password_hash = {bcrypt}, must_change_password = false WHERE id = {id}");
        }

        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(client, username, "wrong-password-1")).StatusCode);

        // The old OpenProject name had a space where the IPM name has a dot.
        var spaced = username.Replace('.', ' ').ToUpperInvariant();
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(client, spaced, OpenProjectPassword)).StatusCode);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var stored = await db.Users.AsNoTracking().Where(u => u.Id == id).Select(u => u.PasswordHash).SingleAsync();
            Assert.False(stored!.StartsWith("$2", StringComparison.Ordinal)); // upgraded to the Identity format
        }

        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(client, username, OpenProjectPassword)).StatusCode);
    }
}
