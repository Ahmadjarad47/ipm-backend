using System.Text.Json;

namespace Ipm.Api.Endpoints.Work.SavedViews;

/// <summary>Spec 16 R9: the body of create and update. <c>state</c> is any JSON up to 16 KB (the front end decides what is in it).</summary>
public sealed record SavedViewRequest(string Name, Guid? ProjectId, bool? IsPublic, JsonElement State);
