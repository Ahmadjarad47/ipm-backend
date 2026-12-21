using System.Text;
using Ipm.Domain.Common;

namespace Ipm.Domain.Work;

/// <summary>
/// Spec 16.3: a saved view of the work lists, kept on the server. Private to its owner, or public: for the members of one project, or (with no
/// project) for everyone. <see cref="State"/> is JSON the front end defines (filters, columns, sort); the server only keeps it (R9).
/// </summary>
public sealed class SavedView : AuditableEntity, IAuditSubject
{
    Guid? IAuditSubject.AuditProjectId => ProjectId;

    string? IAuditSubject.AuditLabel => Name;

    public const int NameMaxLength = 120;
    public const int StateMaxBytes = 16 * 1024;

    private SavedView() { }

    private SavedView(Guid id) : base(id) { }

    public Guid OwnerId { get; private set; }

    public Guid? ProjectId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public bool IsPublic { get; private set; }

    /// <summary>The raw JSON text of the view.</summary>
    public string State { get; private set; } = "{}";

    /// <summary>R9. The project and the right to publish were checked by the handler.</summary>
    public static Result<SavedView> Create(Guid ownerId, Guid? projectId, string name, bool isPublic, string state, Guid? id = null)
    {
        var view = id is { } fixedId ? new SavedView(fixedId) : new SavedView();
        view.OwnerId = ownerId;
        var updated = view.Update(projectId, name, isPublic, state);
        return updated.IsFailure ? updated.Error : view;
    }

    /// <summary>R9: the name is required up to 120 characters, the JSON up to 16 KB.</summary>
    public Result Update(Guid? projectId, string name, bool isPublic, string state)
    {
        var trimmed = (name ?? string.Empty).Trim();
        if (trimmed.Length is 0 or > NameMaxLength)
        {
            return SavedViewErrors.Invalid($"اسم العرض مطلوب حتى {NameMaxLength} حرف.");
        }

        if (string.IsNullOrWhiteSpace(state) || Encoding.UTF8.GetByteCount(state) > StateMaxBytes)
        {
            return SavedViewErrors.Invalid("حالة العرض (state) مطلوبة ولا تزيد على 16 ك.ب.");
        }

        ProjectId = projectId;
        Name = trimmed;
        IsPublic = isPublic;
        State = state;
        return Result.Success();
    }
}
