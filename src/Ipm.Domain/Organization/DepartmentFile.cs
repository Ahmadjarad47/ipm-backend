using Ipm.Domain.Common;

namespace Ipm.Domain.Organization;

/// <summary>
/// A file in a folder of a department (spec 13). Its bytes live in the object store under <see cref="StorageKey"/>, which holds neither the
/// name nor the extension; <see cref="FileName"/> is only for display. A row is never edited, only soft deleted (the object stays).
/// </summary>
public sealed class DepartmentFile : AuditableEntity
{
    public const int FileNameMaxLength = 255;
    public const int ContentTypeMaxLength = 150;

    /// <summary>R7: most files in one upload.</summary>
    public const int MaxFilesPerUpload = 10;

    public const string FallbackName = "file";
    public const string FallbackContentType = "application/octet-stream";

    private DepartmentFile() { }

    private DepartmentFile(Guid id) : base(id) { }

    public Guid FolderId { get; private set; }

    /// <summary>Copied from the folder, for permissions and indexing.</summary>
    public Guid DepartmentId { get; private set; }

    public string FileName { get; private set; } = string.Empty;

    public string ContentType { get; private set; } = string.Empty;

    public long SizeBytes { get; private set; }

    /// <summary>Lower case hex of the SHA-256 of the content.</summary>
    public string Sha256 { get; private set; } = string.Empty;

    public string StorageKey { get; private set; } = string.Empty;

    public Guid UploadedBy { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public Guid? DeletedBy { get; private set; }

    public bool IsDeleted => DeletedAt is not null;

    /// <summary>The id is chosen by the caller first, because the object is stored under it before the row is saved (R8).</summary>
    public static DepartmentFile Create(
        Guid id, Guid folderId, Guid departmentId, string fileName, string? contentType, long sizeBytes, string sha256, Guid uploadedBy) =>
        new(id)
        {
            FolderId = folderId,
            DepartmentId = departmentId,
            FileName = SanitizeFileName(fileName),
            ContentType = SanitizeContentType(contentType),
            SizeBytes = sizeBytes,
            Sha256 = sha256,
            StorageKey = StorageKeyFor(departmentId, id),
            UploadedBy = uploadedBy,
        };

    /// <summary>R7: the object key, without the original name or extension.</summary>
    public static string StorageKeyFor(Guid departmentId, Guid fileId) => $"departments/{departmentId}/{fileId}";

    /// <summary>R9: no path (everything before the last <c>/</c> or <c>\</c>), no control characters, at most 255 characters; empty becomes <c>file</c>.</summary>
    public static string SanitizeFileName(string? name)
    {
        var raw = name ?? string.Empty;
        var last = raw.LastIndexOfAny(['/', '\\']);
        var leaf = last >= 0 ? raw[(last + 1)..] : raw;
        var clean = new string([.. leaf.Where(c => !char.IsControl(c))]).Trim();
        if (clean.Length > FileNameMaxLength)
        {
            clean = clean[..FileNameMaxLength];
        }

        return clean.Length == 0 || clean is "." or ".." ? FallbackName : clean;
    }

    private static string SanitizeContentType(string? contentType)
    {
        var clean = new string([.. (contentType ?? string.Empty).Where(c => !char.IsControl(c))]).Trim();
        if (clean.Length == 0)
        {
            return FallbackContentType;
        }

        return clean.Length > ContentTypeMaxLength ? clean[..ContentTypeMaxLength] : clean;
    }

    /// <summary>R5, R11: false when it was already deleted.</summary>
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
}
