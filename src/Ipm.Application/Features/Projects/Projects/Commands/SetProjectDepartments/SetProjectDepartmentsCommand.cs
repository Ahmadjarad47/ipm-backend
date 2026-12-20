using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Projects.Projects.Common;

namespace Ipm.Application.Features.Projects.Projects.Commands.SetProjectDepartments;

/// <summary>Spec 15 R9: replaces the departments that are members of the project (the full list).</summary>
public sealed record SetProjectDepartmentsCommand(Guid Id, IReadOnlyList<ProjectDepartmentResponse> Departments, uint ExpectedVersion) : ICommand<ProjectResponse>;
