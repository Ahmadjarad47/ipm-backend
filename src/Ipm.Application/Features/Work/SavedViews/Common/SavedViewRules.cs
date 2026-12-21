using System.Text.Json;
using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Domain.Identity;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.SavedViews.Common;

/// <summary>Spec 16 R9: who sees, publishes and changes a saved view, and the view as a response.</summary>
internal static class SavedViewRules
{
    /// <summary>Your own views always; public ones for everyone, or for those who see their project.</summary>
    public static bool CanSee(UserAccess caller, SavedView view) =>
        view.OwnerId == caller.UserId || (view.IsPublic && (view.ProjectId is not { } project || caller.Can(Permissions.ProjectsView, project)));

    /// <summary>A public view of a project needs views.publish there; one for everyone needs it system-wide.</summary>
    public static bool CanPublish(UserAccess caller, Guid? projectId) =>
        projectId is { } project ? caller.Can(Permissions.ViewsPublish, project) : caller.Has(Permissions.ViewsPublish);

    /// <summary>The owner, or (for a public view) whoever may publish in its scope.</summary>
    public static bool CanEdit(UserAccess caller, SavedView view) =>
        view.OwnerId == caller.UserId || (view.IsPublic && CanPublish(caller, view.ProjectId));

    public static async Task<List<SavedViewResponse>> ToResponsesAsync(
        IApplicationDbContext db, UserAccess caller, IReadOnlyCollection<SavedView> views, CancellationToken cancellationToken)
    {
        var owners = views.Select(v => v.OwnerId).Distinct().ToList();
        var names = await db.Users.AsNoTracking().Where(u => owners.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name, cancellationToken);
        return [.. views.Select(v => new SavedViewResponse(
            v.Id, v.Name, v.ProjectId, v.IsPublic, v.OwnerId, names.GetValueOrDefault(v.OwnerId, string.Empty), v.OwnerId == caller.UserId,
            CanEdit(caller, v), Parse(v.State), v.Version))];
    }

    private static JsonElement Parse(string state)
    {
        using var document = JsonDocument.Parse(state);
        return document.RootElement.Clone();
    }
}
