using Ipm.Domain.Common;

namespace Ipm.Domain.Organization;

/// <summary>
/// A folder in the structure of one department (spec 13): a tree per department, a root has no parent. Names are unique between siblings
/// whatever their letter case (<see cref="NormalizedName"/>, enforced by a partial unique index over the folders not deleted). Folders are
/// only ever soft deleted (R5).
/// </summary>
public sealed class DepartmentFolder : AuditableEntity
{
    public const int NameMaxLength = 120;

    /// <summary>R3: the deepest level of a folder (a root is level 1).</summary>
    public const int MaxDepth = 10;

    private DepartmentFolder() { }

    private DepartmentFolder(Guid id) : base(id) { }

    public Guid DepartmentId { get; private set; }

    public Guid? ParentId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>The name as compared between siblings (<see cref="Normalize"/>).</summary>
    public string NormalizedName { get; private set; } = string.Empty;

    public DateTimeOffset? DeletedAt { get; private set; }

    public Guid? DeletedBy { get; private set; }

    public bool IsDeleted => DeletedAt is not null;

    /// <summary>The folder with a name that already passed <see cref="ValidateName"/>; <paramref name="id"/> is only given by the seed.</summary>
    public static DepartmentFolder Create(Guid departmentId, Guid? parentId, string validName, Guid? id = null)
    {
        var folder = id is { } fixedId ? new DepartmentFolder(fixedId) : new DepartmentFolder();
        folder.DepartmentId = departmentId;
        folder.ParentId = parentId;
        folder.SetName(validName);
        return folder;
    }

    public static string Normalize(string name) => name.Trim().ToLowerInvariant();

    /// <summary>
    /// R1: after trimming, 1 to 120 characters, no <c>/</c> or <c>\</c>, no control characters, and not <c>.</c> or <c>..</c>.
    /// The trimmed name on success.
    /// </summary>
    public static Result<string> ValidateName(string? name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length is 0 or > NameMaxLength
            || trimmed is "." or ".."
            || trimmed.Any(c => c is '/' or '\\' || char.IsControl(c)))
        {
            return DepartmentFolderErrors.InvalidName;
        }

        return trimmed;
    }

    /// <summary>R3: the level a folder gets under a parent at <paramref name="parentDepth"/> (0: a root), refused beyond <see cref="MaxDepth"/>.</summary>
    public static Result CheckDepth(int parentDepth) =>
        parentDepth + 1 > MaxDepth ? DepartmentFolderErrors.TooDeep : Result.Success();

    /// <summary>R6: <paramref name="validName"/> already passed <see cref="ValidateName"/>.</summary>
    public void Rename(string validName) => SetName(validName);

    /// <summary>R5: false when it was already deleted.</summary>
    public bool SoftDelete(DateTimeOffset at, Guid? by)
    {
        if (IsDeleted)
        {
            return false;
        }

        DeletedAt = at;
        DeletedBy = by;
        return true;
    }

    private void SetName(string validName)
    {
        Name = validName.Trim();
        NormalizedName = Normalize(validName);
    }
}
