namespace Ipm.Api.Endpoints.Projects.Projects.CreateProject;

public sealed record CreateProjectRequest(
    string Code,
    string Name,
    string? Description,
    Guid OwnerId,
    DateOnly StartDate,
    DateOnly EndDate,
    Guid? TemplateId,
    Guid? ParentId = null,
    IReadOnlyDictionary<string, System.Text.Json.JsonElement>? Fields = null);
