using Ipm.Domain.Common;

namespace Ipm.Domain.Work;

/// <summary>
/// Spec 14.4: a file attached to a work item itself (the «المرفقات» tab). The bytes live in the file store under <see cref="StorageKey"/>,
/// next to the comment files of part 05d and with the same name, type and extension rules. Deleting is soft (R9): the row and the stored
/// file stay, hidden from the list and the download.
/// </summary>
public sealed class WorkItemAttachment : AuditableEntity, IAuditSubject
{
    Guid? IAuditSubject.AuditProjectId => ProjectId;

    Guid? IAuditSubject.AuditWorkItemId => WorkItemId;

    string? IAuditSubject.AuditLabel => FileName;

    public const int MaxPerRequest = 10;
    public const int DescriptionMaxLength = 500;

    /// <summary>R8: videos the browser can play from the API (with byte ranges).</summary>
    private static readonly string[] VideoTypes = ["video/mp4", "video/webm"];

    private WorkItemAttachment() { }

    private WorkItemAttachment(Guid id) : base(id) { }

    public Guid WorkItemId { get; private set; }

    /// <summary>The project of the item, for the permission checks.</summary>
    public Guid ProjectId { get; private set; }

    public string FileName { get; private set; } = string.Empty;

    public string ContentType { get; private set; } = string.Empty;

    public long SizeBytes { get; private set; }

    /// <summary>Lower case hex.</summary>
    public string Sha256 { get; private set; } = string.Empty;

    public string StorageKey { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    public Guid UploadedBy { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public Guid? DeletedBy { get; private set; }

    public bool IsDeleted => DeletedAt is not null;

    /// <summary>The checks of R7 were made by the handler. <paramref name="id"/> comes first because the storage key is made from it.</summary>
    public static WorkItemAttachment Create(
        Guid id, Guid workItemId, Guid projectId, string fileName, long sizeBytes, string sha256, string storageKey, string? description, Guid uploadedBy,
        string? contentType = null) =>
        new(id)
        {
            WorkItemId = workItemId,
            ProjectId = projectId,
            FileName = fileName,
            ContentType = contentType ?? CommentAttachment.ContentTypeOf(CommentAttachment.ExtensionOf(fileName)),
            SizeBytes = sizeBytes,
            Sha256 = sha256,
            StorageKey = storageKey,
            Description = Clip(description),
            UploadedBy = uploadedBy,
        };

    /// <summary>The storage key <c>work-items/yyyy/MM/&lt;id&gt;</c>, without the file name or its extension (spec 14 §2).</summary>
    public static string StorageKeyFor(Guid id, DateTimeOffset at) =>
        $"work-items/{at.UtcDateTime.ToString("yyyy'/'MM", System.Globalization.CultureInfo.InvariantCulture)}/{id}";

    /// <summary>R9.</summary>
    public void Delete(Guid by, DateTimeOffset at)
    {
        if (DeletedAt is null)
        {
            DeletedAt = at;
            DeletedBy = by;
        }
    }

    /// <summary>R8: a picture, a pdf or a playable video keeps its type; everything else is a plain download.</summary>
    public string ServedContentType => IsInlineImage || IsVideo || ContentType == "application/pdf" ? ContentType : CommentAttachment.OctetStream;

    /// <summary>R8: <c>?inline=true</c> shows it in the page only for png, jpeg and gif (never svg).</summary>
    public bool IsInlineImage => ContentType is "image/png" or "image/jpeg" or "image/gif";

    /// <summary>R8: served with its type and byte ranges so the page can play it.</summary>
    public bool IsVideo => VideoTypes.Contains(ContentType);

    private static string Clip(string? text)
    {
        var trimmed = (text ?? string.Empty).Trim();
        return trimmed.Length > DescriptionMaxLength ? trimmed[..DescriptionMaxLength] : trimmed;
    }
}
