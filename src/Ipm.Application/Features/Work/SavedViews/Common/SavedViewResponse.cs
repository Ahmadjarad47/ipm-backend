using System.Text.Json;

namespace Ipm.Application.Features.Work.SavedViews.Common;

/// <summary>Spec 16.3: one saved view. <see cref="State"/> is the JSON the front end saved; <see cref="Version"/> is the ETag.</summary>
public sealed record SavedViewResponse(
    Guid Id, string Name, Guid? ProjectId, bool IsPublic, Guid OwnerId, string OwnerName, bool IsMine, bool CanEdit, JsonElement State, uint Version);
