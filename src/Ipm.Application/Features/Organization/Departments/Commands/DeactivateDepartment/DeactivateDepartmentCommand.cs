using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Organization.Departments.Common;

namespace Ipm.Application.Features.Organization.Departments.Commands.DeactivateDepartment;

public sealed record DeactivateDepartmentCommand(Guid Id, uint ExpectedVersion) : ICommand<DepartmentResponse>;
