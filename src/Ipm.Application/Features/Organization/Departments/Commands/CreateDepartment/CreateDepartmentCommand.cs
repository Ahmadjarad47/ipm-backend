using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Organization.Departments.Common;

namespace Ipm.Application.Features.Organization.Departments.Commands.CreateDepartment;

public sealed record CreateDepartmentCommand(string Name, string Description) : ICommand<DepartmentResponse>;
