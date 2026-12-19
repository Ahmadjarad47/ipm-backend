using Ipm.Domain.Projects;

namespace Ipm.Api.Endpoints.Projects.Versions.UpdateVersion;

public sealed record UpdateVersionRequest(string Name, string? Description, DateOnly? StartDate, DateOnly? DueDate, VersionStatus? Status);
