using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Organization.Departments.Common;

namespace Ipm.Application.Features.Organization.Departments.Commands.UpdateDepartment;

public sealed record UpdateDepartmentCommand(Guid Id, string Name, string Description, uint ExpectedVersion) : ICommand<DepartmentResponse>;
