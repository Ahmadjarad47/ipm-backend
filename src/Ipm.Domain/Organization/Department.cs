using Ipm.Domain.Common;

namespace Ipm.Domain.Organization;

/// <summary>
/// A department of the organisation (spec 12). Every user belongs to exactly one. Names are unique whatever their case
/// (<see cref="NormalizedName"/>). Departments are never deleted, only deactivated, and the default one never is (R3).
/// </summary>
public sealed class Department : AuditableEntity
{
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 500;
    public const string DefaultName = "الإدارة العامة";

    /// <summary>The department every installation has: users without another one belong to it.</summary>
    public static readonly Guid DefaultId = new("01970000-0000-7000-8020-000000000001");

    private Department() { }

    private Department(Guid id) : base(id) { }

    public string Name { get; private set; } = string.Empty;

    /// <summary>The name as compared for uniqueness (<see cref="Normalize"/>).</summary>
    public string NormalizedName { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    public bool IsActive { get; private set; } = true;

    public bool IsDefault { get; private set; }

    /// <summary><paramref name="id"/> and <paramref name="isDefault"/> are only given by the seed, to keep it idempotent.</summary>
    public static Department Create(string name, string? description, Guid? id = null, bool isDefault = false)
    {
        var department = id is { } fixedId ? new Department(fixedId) : new Department();
        department.IsDefault = isDefault;
        department.Update(name, description);
        return department;
    }

    public static string Normalize(string name) => name.Trim().ToUpperInvariant();

    public void Update(string name, string? description)
    {
        Name = name.Trim();
        NormalizedName = Normalize(name);
        Description = description?.Trim() ?? string.Empty;
    }

    /// <summary>R3: never the default one, and not while active users belong to it (the handler counts them).</summary>
    public Result Deactivate(int activeMembers)
    {
        if (IsDefault)
        {
            return DepartmentErrors.DefaultCannotBeDeactivated;
        }

        if (activeMembers > 0)
        {
            return DepartmentErrors.HasActiveMembers(activeMembers);
        }

        IsActive = false;
        return Result.Success();
    }

    public void Activate() => IsActive = true;
}
