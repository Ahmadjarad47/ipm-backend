using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Organization.DepartmentStructure.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Organization;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Organization.DepartmentStructure.Commands.ImportFolders;

internal sealed class ImportFoldersCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IDepartmentLocks locks)
    : ICommandHandler<ImportFoldersCommand, ImportFoldersResponse>
{
    public async ValueTask<Result<ImportFoldersResponse>> Handle(ImportFoldersCommand command, CancellationToken cancellationToken)
    {
        if (command.Length <= 0)
        {
            return DepartmentFolderErrors.ImportInvalid("الملف فارغ");
        }

        if (command.Length > ZipFolderReader.MaxZipBytes)
        {
            return DepartmentFolderErrors.ImportInvalid($"حجم الملف أكبر من {ZipFolderReader.MaxZipBytes / (1024 * 1024)} ميغابايت");
        }

        // Everything is read and checked before the first write, so a bad name rejects the whole import.
        Result<IReadOnlyList<string[]>> paths;
        await using (var zip = command.Open())
        {
            paths = ZipFolderReader.Read(zip);
        }

        if (paths.IsFailure)
        {
            return paths.Error;
        }

        return await locks.ForMembershipAsync(command.DepartmentId, token => ImportAsync(command, paths.Value, token), cancellationToken); // R15
    }

    private async Task<Result<ImportFoldersResponse>> ImportAsync(ImportFoldersCommand command, IReadOnlyList<string[]> paths, CancellationToken cancellationToken)
    {
        var writable = await DepartmentFolders.EnsureWritableAsync(db, command.DepartmentId, cancellationToken);
        if (writable.IsFailure)
        {
            return writable.Error; // R4
        }

        var parents = await DepartmentFolders.ParentLinksAsync(db, command.DepartmentId, cancellationToken);
        var baseDepth = 0;
        if (command.ParentId is { } parentId)
        {
            if (!parents.ContainsKey(parentId))
            {
                return DepartmentFolderErrors.NotFound; // R3
            }

            baseDepth = DepartmentFolders.Depth(parents, parentId);
        }

        // R3: the deepest path of the zip must still fit under the target folder.
        var deepest = paths.Count == 0 ? 0 : paths.Max(p => p.Length);
        var fits = DepartmentFolder.CheckDepth(baseDepth + deepest - 1);
        if (paths.Count > 0 && fits.IsFailure)
        {
            return fits.Error;
        }

        // The folders that are already there, by parent and normalized name: a folder of the zip that is among them is merged (R12).
        var existing = await db.DepartmentFolders.AsNoTracking()
            .Where(f => f.DepartmentId == command.DepartmentId && f.DeletedAt == null)
            .Select(f => new { f.Id, f.ParentId, f.NormalizedName })
            .ToListAsync(cancellationToken);
        var siblings = existing.ToDictionary(f => (f.ParentId, f.NormalizedName), f => f.Id);

        var idByPath = new Dictionary<string, Guid>(StringComparer.Ordinal);
        var created = 0;
        var merged = 0;
        foreach (var path in paths)
        {
            var parent = path.Length == 1 ? command.ParentId : idByPath[PathKey(path[..^1])];
            var normalized = DepartmentFolder.Normalize(path[^1]);
            if (siblings.TryGetValue((parent, normalized), out var found))
            {
                idByPath[PathKey(path)] = found;
                merged++;
                continue;
            }

            var folder = DepartmentFolder.Create(command.DepartmentId, parent, path[^1]);
            db.DepartmentFolders.Add(folder);
            siblings[(parent, normalized)] = folder.Id;
            idByPath[PathKey(path)] = folder.Id;
            created++;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new ImportFoldersResponse(created, merged);
    }

    private static string PathKey(string[] path) => string.Join('/', path.Select(DepartmentFolder.Normalize));
}
