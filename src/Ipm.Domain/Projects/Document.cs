using Ipm.Domain.Common;

namespace Ipm.Domain.Projects;

/// <summary>
/// Spec 16.2: a document of a project (OpenProject's documents): a title, a type and a text, with files of its own. Deleting is soft (R6):
/// the row and its files stay, hidden from the list.
/// </summary>
public sealed class Document : AuditableEntity, IAuditSubject
{
    Guid? IAuditSubject.AuditProjectId => ProjectId;

    string? IAuditSubject.AuditLabel => Title;

    public const int TitleMaxLength = 200;
    public const int BodyMaxLength = 50000;

    private Document() { }

    private Document(Guid id) : base(id) { }

    public Guid ProjectId { get; private set; }

    /// <summary>R6: the type (an active one when chosen; the default one when none was).</summary>
    public Guid? TypeId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Body { get; private set; } = string.Empty;

    public Guid AuthorId { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public Guid? DeletedBy { get; private set; }

    public bool IsDeleted => DeletedAt is not null;

    /// <summary>R6. The type was checked by the handler. <paramref name="id"/> is only given by the seed and the import.</summary>
    public static Result<Document> Create(Guid projectId, Guid? typeId, string title, string? body, Guid authorId, Guid? id = null)
    {
        var document = id is { } fixedId ? new Document(fixedId) : new Document();
        document.ProjectId = projectId;
        document.AuthorId = authorId;
        var updated = document.Update(typeId, title, body);
        return updated.IsFailure ? updated.Error : document;
    }

    /// <summary>R6: the title is required up to 200 characters, the text up to 50000.</summary>
    public Result Update(Guid? typeId, string title, string? body)
    {
        var trimmed = (title ?? string.Empty).Trim();
        var text = (body ?? string.Empty).Trim();
        if (trimmed.Length is 0 or > TitleMaxLength || text.Length > BodyMaxLength)
        {
            return DocumentErrors.Invalid;
        }

        TypeId = typeId;
        Title = trimmed;
        Body = text;
        return Result.Success();
    }

    /// <summary>R6: a soft delete; deleting twice keeps the first time.</summary>
    public void Delete(Guid by, DateTimeOffset at)
    {
        if (DeletedAt is null)
        {
            DeletedAt = at;
            DeletedBy = by;
        }
    }
}
