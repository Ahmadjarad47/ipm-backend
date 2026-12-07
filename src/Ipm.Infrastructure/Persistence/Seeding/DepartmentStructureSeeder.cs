using Ipm.Domain.Organization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ipm.Infrastructure.Persistence.Seeding;

/// <summary>
/// Spec 13 §6. Always: nothing (there are no folders by default). Development only (<c>Seed:Demo</c>): the "Project Template" tree on the demo
/// information technology department, without files. Fixed ids keep it idempotent; a folder an administrator already deleted is not brought back.
/// </summary>
public static class DepartmentStructureSeeder
{
    /// <summary>The tree as (number, parent number or 0, name); the number is the last part of the folder id (<c>...-8021-0000000000NN</c>).</summary>
    private static readonly (int Number, int Parent, string Name)[] Template =
    [
        (1, 0, "Project Template"),
        (2, 1, "Circuit Design"),
        (3, 2, "Connection Board"),
        (4, 2, "Main Board"),
        (5, 1, "Fabrication Requirments"),
        (6, 1, "Firmware"),
        (7, 6, "BootSector FW"),
        (8, 7, "Build"),
        (9, 7, "Source Code"),
        (10, 6, "Main FW"),
        (11, 10, "Build"),
        (12, 10, "Source Code"),
        (13, 6, "Testing FW"),
        (14, 13, "Build"),
        (15, 13, "Source Code"),
        (16, 1, "Manuals"),
        (17, 1, "Memory Structure"),
        (18, 1, "Refrences"),
        (19, 1, "Release Documentation"),
        (20, 1, "Software Utility"),
    ];

    public static Guid FolderId(int number) => new($"01970000-0000-7000-8021-{number:D12}");

    public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration, CancellationToken cancellationToken = default)
    {
        if (!configuration.GetValue<bool>("Seed:Demo"))
        {
            return;
        }

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var departmentId = IdentitySeeder.DepartmentIds.InformationTechnology;
        if (!await db.Departments.AnyAsync(d => d.Id == departmentId, cancellationToken))
        {
            return;
        }

        // An administrator who already built a structure of their own here keeps it: the demo tree is only for a department without one.
        var existing = await db.DepartmentFolders.Where(f => f.DepartmentId == departmentId).Select(f => f.Id).ToListAsync(cancellationToken);
        var template = Template.Select(t => FolderId(t.Number)).ToList();
        if (existing.Exists(id => !template.Contains(id)))
        {
            return;
        }

        var missing = Template
            .Where(t => !existing.Contains(FolderId(t.Number)))
            .Select(t => DepartmentFolder.Create(departmentId, t.Parent == 0 ? null : FolderId(t.Parent), t.Name, FolderId(t.Number)))
            .ToList();
        if (missing.Count == 0)
        {
            return;
        }

        db.DepartmentFolders.AddRange(missing);
        await db.SaveChangesAsync(cancellationToken);
    }
}
