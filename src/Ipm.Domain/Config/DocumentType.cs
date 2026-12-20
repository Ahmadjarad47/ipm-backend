using Ipm.Domain.Common;

namespace Ipm.Domain.Config;

/// <summary>Spec 16.2: the kind of a project document (OpenProject's document categories). Switched off, never deleted (R8).</summary>
public sealed class DocumentType : AuditableEntity
{
    public const int NameMaxLength = 60;

    private DocumentType() { }

    private DocumentType(Guid id) : base(id) { }

    public string Name { get; private set; } = string.Empty;

    public string NormalizedName { get; private set; } = string.Empty;

    public int SortOrder { get; private set; }

    public bool IsActive { get; private set; } = true;

    public bool IsDefault { get; private set; }

    public static string Normalize(string name) => name.Trim().ToUpperInvariant();

    public static Result<DocumentType> Create(string name, int sortOrder, bool isActive, bool isDefault, Guid? id = null)
    {
        var type = id is { } fixedId ? new DocumentType(fixedId) : new DocumentType();
        var updated = type.Update(name, sortOrder, isActive, isDefault);
        return updated.IsFailure ? updated.Error : type;
    }

    /// <summary>R8.</summary>
    public Result Update(string name, int sortOrder, bool isActive, bool isDefault)
    {
        var trimmed = name.Trim();
        if (trimmed.Length is 0 or > NameMaxLength || sortOrder < 0)
        {
            return DocumentTypeErrors.Invalid;
        }

        if (isDefault && !isActive)
        {
            return DocumentTypeErrors.DefaultInactive;
        }

        Name = trimmed;
        NormalizedName = Normalize(trimmed);
        SortOrder = sortOrder;
        IsActive = isActive;
        IsDefault = isDefault;
        return Result.Success();
    }

    /// <summary>R8: only one default.</summary>
    public void ClearDefault() => IsDefault = false;
}
