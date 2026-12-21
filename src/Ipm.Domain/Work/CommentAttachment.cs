using Ipm.Domain.Common;
using Ipm.Domain.Config;

namespace Ipm.Domain.Work;

/// <summary>
/// A file attached to a comment while it is written (spec 05d). The bytes live in the file store under <see cref="StorageKey"/>; this row keeps only
/// what is needed to list and serve them. Never edited, and never removed: deleting the comment hides its files (R11).
/// </summary>
public sealed class CommentAttachment : AuditableEntity, IAuditSubject
{
    Guid? IAuditSubject.AuditProjectId => ProjectId;

    string? IAuditSubject.AuditLabel => FileName;

    public const int MaxPerComment = 5;

    public const int FileNameMaxLength = 255;

    /// <summary>The type of a file whose extension is not known, and what everything but a picture or a pdf is served as (R9).</summary>
    public const string OctetStream = "application/octet-stream";

    private static readonly Dictionary<string, string> ContentTypes = new(StringComparer.Ordinal)
    {
        ["png"] = "image/png",
        ["jpg"] = "image/jpeg",
        ["jpeg"] = "image/jpeg",
        ["gif"] = "image/gif",
        ["pdf"] = "application/pdf",
        ["txt"] = "text/plain",
        ["csv"] = "text/csv",
        ["docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        ["xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        ["pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
        ["zip"] = "application/zip",
        ["mp4"] = "video/mp4",
        ["webm"] = "video/webm",
        ["doc"] = "application/msword",
        ["xls"] = "application/vnd.ms-excel",
        ["ppt"] = "application/vnd.ms-powerpoint",
        ["rar"] = "application/vnd.rar",
        ["7z"] = "application/x-7z-compressed",
    };

    /// <summary>R9: the only types that may open in the browser. Never svg.</summary>
    private static readonly string[] InlineTypes = ["image/png", "image/jpeg", "image/gif"];

    private CommentAttachment() { }

    private CommentAttachment(Guid id) : base(id) { }

    public Guid CommentId { get; private set; }

    /// <summary>The project of the comment's subject, for the permission checks.</summary>
    public Guid ProjectId { get; private set; }

    /// <summary>The place in the comment, from 0, so the files come back in the order they were sent.</summary>
    public int Position { get; private set; }

    public string FileName { get; private set; } = string.Empty;

    public string ContentType { get; private set; } = string.Empty;

    public long SizeBytes { get; private set; }

    /// <summary>Lower case hex.</summary>
    public string Sha256 { get; private set; } = string.Empty;

    public string StorageKey { get; private set; } = string.Empty;

    public Guid UploadedBy { get; private set; }

    /// <summary>The checks of R3 to R6 were made by the handler. <paramref name="id"/> comes first because the storage key is made from it.</summary>
    public static CommentAttachment Create(
        Guid id, Guid commentId, Guid projectId, int position, string fileName, long sizeBytes, string sha256, string storageKey, Guid uploadedBy) =>
        new(id)
        {
            CommentId = commentId,
            ProjectId = projectId,
            Position = position,
            FileName = fileName,
            ContentType = ContentTypeOf(ExtensionOf(fileName)),
            SizeBytes = sizeBytes,
            Sha256 = sha256,
            StorageKey = storageKey,
            UploadedBy = uploadedBy,
        };

    /// <summary>The storage key <c>comments/yyyy/MM/&lt;id&gt;</c>, without the file name or its extension (spec 05d §2).</summary>
    public static string StorageKeyFor(Guid id, DateTimeOffset at) => $"comments/{at.UtcDateTime.ToString("yyyy'/'MM", System.Globalization.CultureInfo.InvariantCulture)}/{id}";

    /// <summary>R6: the path and the control characters are removed and the name is cut to 255. An empty name becomes <c>file</c> plus the extension.</summary>
    public static string SanitizeFileName(string? name)
    {
        var text = new string([.. (name ?? string.Empty).Where(c => !char.IsControl(c))]);
        var slash = text.LastIndexOfAny(['/', '\\']);
        text = (slash >= 0 ? text[(slash + 1)..] : text).Trim();
        if (text.Length == 0 || text.All(c => c == '.'))
        {
            return "file";
        }

        if (text[0] == '.' && text.IndexOf('.', 1) < 0)
        {
            text = "file" + text; // ".txt"
        }

        if (text.Length > FileNameMaxLength)
        {
            var extension = ExtensionOf(text);
            text = extension.Length is > 0 and < 20
                ? text[..(FileNameMaxLength - extension.Length - 1)] + "." + extension
                : text[..FileNameMaxLength];
        }

        return text;
    }

    /// <summary>The lower case extension without the dot, or empty.</summary>
    public static string ExtensionOf(string fileName)
    {
        var dot = fileName.LastIndexOf('.');
        return dot < 0 || dot == fileName.Length - 1 ? string.Empty : fileName[(dot + 1)..].ToLowerInvariant();
    }

    /// <summary>R5: the extension is among the allowed ones, and is not one of the always forbidden executable types.</summary>
    public static bool IsAllowed(string extension, IEnumerable<string> allowed) =>
        extension.Length > 0 && !SettingsValues.BlockedExtensions.Contains(extension) && allowed.Contains(extension, StringComparer.OrdinalIgnoreCase);

    /// <summary>The type of a known extension; the client's header is never used for what is served back.</summary>
    public static string ContentTypeOf(string extension) => ContentTypes.GetValueOrDefault(extension, OctetStream);

    /// <summary>R9: what the file is served as. A picture (png, jpeg, gif) and a pdf keep their type; everything else is a plain download.</summary>
    public string ServedContentType => IsInlineImage || ContentType == "application/pdf" ? ContentType : OctetStream;

    /// <summary>R9: <c>?inline=true</c> shows it in the page only for these pictures.</summary>
    public bool IsInlineImage => InlineTypes.Contains(ContentType);
}
