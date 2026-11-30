namespace Ipm.Domain.Organization;

/// <summary>
/// One period a user belonged to a department (spec 12). History: a period is opened once and closed once, never rewritten, so it is not an
/// <c>Entity</c>. The user's open period (no <see cref="ToAt"/>) matches the user's current department.
/// </summary>
public sealed class DepartmentMembership
{
    private DepartmentMembership() { }

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid UserId { get; private init; }

    public Guid DepartmentId { get; private init; }

    public DateTimeOffset FromAt { get; private init; }

    public DateTimeOffset? ToAt { get; private set; }

    /// <summary>Who opened the period; null for the seed and the migration.</summary>
    public Guid? ChangedBy { get; private init; }

    public static DepartmentMembership Start(Guid userId, Guid departmentId, DateTimeOffset at, Guid? by) =>
        new() { UserId = userId, DepartmentId = departmentId, FromAt = at, ChangedBy = by };

    /// <summary>Closes the period; a closed one stays as it is.</summary>
    public void End(DateTimeOffset at) => ToAt ??= at;
}
