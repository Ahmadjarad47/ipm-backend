using Ipm.Domain.Common;
using Ipm.Domain.Work;

namespace Ipm.Domain.Projects;

/// <summary>
/// Spec 16 R7: a file of a project document, with the same name, type, size and storage rules as the files of a work item (spec 14 R7–R9).
/// The bytes live in the file store under <see cref="StorageKey"/>. Deleting is soft: the row and the stored file stay, hidden.
/// </summary>
public sealed class DocumentAttachment : AuditableEntity, IAuditSubject
{
    Guid? IAuditSubject.AuditProjectId => ProjectId;

    string? IAuditSubject.AuditLabel => FileName;

    private DocumentAttachment() { }

    private DocumentAttachment(Guid id) : base(id) { }

    public Guid DocumentId { get; private set; }

    /// <summary>The project of the document, for the permission checks.</summary>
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
    public static DocumentAttachment Create(
        Guid id, Guid documentId, Guid projectId, string fileName, long sizeBytes, string sha256, string storageKey, Guid uploadedBy, string? contentType = null) =>
        new(id)
        {
            DocumentId = documentId,
            ProjectId = projectId,
            FileName = fileName,
            ContentType = contentType ?? CommentAttachment.ContentTypeOf(CommentAttachment.ExtensionOf(fileName)),
            SizeBytes = sizeBytes,
            Sha256 = sha256,
            StorageKey = storageKey,
            UploadedBy = uploadedBy,
        };

    /// <summary>The storage key <c>documents/yyyy/MM/&lt;id&gt;</c>, without the file name or its extension.</summary>
    public static string StorageKeyFor(Guid id, DateTimeOffset at) =>
        $"documents/{at.UtcDateTime.ToString("yyyy'/'MM", System.Globalization.CultureInfo.InvariantCulture)}/{id}";

    /// <summary>R7.</summary>
    public void Delete(Guid by, DateTimeOffset at)
    {
        if (DeletedAt is null)
        {
            DeletedAt = at;
            DeletedBy = by;
        }
    }

    /// <summary>Like spec 14 R8: a picture, a pdf or a playable video keeps its type; everything else is a plain download.</summary>
    public string ServedContentType => IsInlineImage || IsVideo || ContentType == "application/pdf" ? ContentType : CommentAttachment.OctetStream;

    /// <summary><c>?inline=true</c> shows it in the page only for png, jpeg and gif (never svg).</summary>
    public bool IsInlineImage => ContentType is "image/png" or "image/jpeg" or "image/gif";

    public bool IsVideo => ContentType is "video/mp4" or "video/webm";
}
