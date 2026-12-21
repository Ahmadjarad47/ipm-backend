using Ipm.Application.Features.Projects.Projects.Common;

namespace Ipm.Api.Endpoints.Projects.Projects.SetProjectDepartments;

public sealed record SetProjectDepartmentsRequest(IReadOnlyList<ProjectDepartmentResponse>? Departments);
