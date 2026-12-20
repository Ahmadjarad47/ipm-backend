using Ipm.Domain.Common;

namespace Ipm.Domain.Config;

/// <summary>Spec 15.1: what logged time was spent on (OpenProject's time entry activities). Switched off, never deleted (R5).</summary>
public sealed class TimeActivity : AuditableEntity
{
    public const int NameMaxLength = 60;

    private TimeActivity() { }

    private TimeActivity(Guid id) : base(id) { }

    public string Name { get; private set; } = string.Empty;

    public string NormalizedName { get; private set; } = string.Empty;

    public int SortOrder { get; private set; }

    public bool IsActive { get; private set; } = true;

    public bool IsDefault { get; private set; }

    public static string Normalize(string name) => name.Trim().ToUpperInvariant();

    public static Result<TimeActivity> Create(string name, int sortOrder, bool isActive, bool isDefault, Guid? id = null)
    {
        var activity = id is { } fixedId ? new TimeActivity(fixedId) : new TimeActivity();
        var updated = activity.Update(name, sortOrder, isActive, isDefault);
        return updated.IsFailure ? updated.Error : activity;
    }

    public Result Update(string name, int sortOrder, bool isActive, bool isDefault)
    {
        var trimmed = name.Trim();
        if (trimmed.Length is 0 or > NameMaxLength || sortOrder < 0 || (isDefault && !isActive))
        {
            return TimeErrors.ActivityInvalid;
        }

        Name = trimmed;
        NormalizedName = Normalize(trimmed);
        SortOrder = sortOrder;
        IsActive = isActive;
        IsDefault = isDefault;
        return Result.Success();
    }

    /// <summary>R5: only one default.</summary>
    public void ClearDefault() => IsDefault = false;
}
