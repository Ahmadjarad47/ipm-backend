using Ipm.Domain.Common;

namespace Ipm.Domain.Config;

/// <summary>Spec 14.2: a heading that groups project fields on the project page («معلومات المشروع», «متابعة المشروع»…).</summary>
public sealed class ProjectFieldSection : AuditableEntity
{
    public const int NameMaxLength = 100;

    private ProjectFieldSection() { }

    private ProjectFieldSection(Guid id) : base(id) { }

    public string Name { get; private set; } = string.Empty;

    public string NormalizedName { get; private set; } = string.Empty;

    public int SortOrder { get; private set; }

    public bool IsActive { get; private set; } = true;

    public static string Normalize(string name) => name.Trim().ToUpperInvariant();

    public static Result<ProjectFieldSection> Create(string name, int sortOrder, bool isActive, Guid? id = null)
    {
        var section = id is { } fixedId ? new ProjectFieldSection(fixedId) : new ProjectFieldSection();
        var updated = section.Update(name, sortOrder, isActive);
        return updated.IsFailure ? updated.Error : section;
    }

    public Result Update(string name, int sortOrder, bool isActive)
    {
        var trimmed = name.Trim();
        if (trimmed.Length is 0 or > NameMaxLength || sortOrder < 0)
        {
            return ProjectFieldErrors.SectionInvalid;
        }

        Name = trimmed;
        NormalizedName = Normalize(trimmed);
        SortOrder = sortOrder;
        IsActive = isActive;
        return Result.Success();
    }
}
