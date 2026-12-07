using Ipm.Application.Abstractions.Data;
using Ipm.Domain.Common;
using Ipm.Domain.Organization;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Organization.DepartmentStructure.Common;

/// <summary>What the structure commands share: the department must exist and be active (R4), and the folder tree as parent links.</summary>
internal static class DepartmentFolders
{
    private const int MaxWalk = DepartmentFolder.MaxDepth * 20;

    /// <summary>R4: the department exists (404) and is active (409), for work that changes its structure.</summary>
    public static async Task<Result> EnsureWritableAsync(IApplicationDbContext db, Guid departmentId, CancellationToken cancellationToken)
    {
        var active = await db.Departments.AsNoTracking().Where(d => d.Id == departmentId).Select(d => (bool?)d.IsActive).SingleOrDefaultAsync(cancellationToken);
        return active switch
        {
            null => DepartmentErrors.NotFound,
            false => DepartmentErrors.Inactive,
            _ => Result.Success(),
        };
    }

    /// <summary>Every folder of the department that is not deleted, as its parent link (id to parent id).</summary>
    public static async Task<Dictionary<Guid, Guid?>> ParentLinksAsync(IApplicationDbContext db, Guid departmentId, CancellationToken cancellationToken) =>
        await db.DepartmentFolders.AsNoTracking()
            .Where(f => f.DepartmentId == departmentId && f.DeletedAt == null)
            .Select(f => new { f.Id, f.ParentId })
            .ToDictionaryAsync(f => f.Id, f => f.ParentId, cancellationToken);

    /// <summary>R3: the level of a folder (a root is 1), walking up the links.</summary>
    public static int Depth(IReadOnlyDictionary<Guid, Guid?> parents, Guid folderId)
    {
        var depth = 0;
        Guid? current = folderId;
        while (current is { } id && depth < MaxWalk)
        {
            depth++;
            current = parents.TryGetValue(id, out var parent) ? parent : null;
        }

        return depth;
    }

    /// <summary>R5: the folder and everything under it.</summary>
    public static List<Guid> Subtree(IReadOnlyDictionary<Guid, Guid?> parents, Guid folderId)
    {
        var children = parents.Where(p => p.Value is not null).ToLookup(p => p.Value!.Value, p => p.Key);
        var result = new List<Guid> { folderId };
        for (var i = 0; i < result.Count; i++)
        {
            result.AddRange(children[result[i]]);
        }

        return result;
    }

    /// <summary>R2: another folder of the same parent already has the name (compared normalized).</summary>
    public static Task<bool> NameTakenAsync(
        IApplicationDbContext db, Guid departmentId, Guid? parentId, string validName, Guid? exceptId, CancellationToken cancellationToken)
    {
        var normalized = DepartmentFolder.Normalize(validName);
        return db.DepartmentFolders.AnyAsync(
            f => f.DepartmentId == departmentId && f.ParentId == parentId && f.NormalizedName == normalized && f.DeletedAt == null && f.Id != exceptId,
            cancellationToken);
    }

    /// <summary>The department of a folder that exists and is not deleted.</summary>
    public static Task<Guid?> DepartmentOfAsync(IApplicationDbContext db, Guid folderId, CancellationToken cancellationToken) =>
        db.DepartmentFolders.AsNoTracking().Where(f => f.Id == folderId && f.DeletedAt == null)
            .Select(f => (Guid?)f.DepartmentId).SingleOrDefaultAsync(cancellationToken);
}
