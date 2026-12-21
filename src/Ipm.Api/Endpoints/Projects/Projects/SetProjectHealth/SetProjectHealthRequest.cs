using Ipm.Domain.Projects;

namespace Ipm.Api.Endpoints.Projects.Projects.SetProjectHealth;

public sealed record SetProjectHealthRequest(ProjectHealth? Health, string? Note);
