using Ipm.Domain.Projects;

namespace Ipm.Api.Endpoints.Projects.Versions.CreateVersion;

public sealed record CreateVersionRequest(string Name, string? Description, DateOnly? StartDate, DateOnly? DueDate, VersionStatus? Status);
