using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Organization.Departments.Common;

namespace Ipm.Application.Features.Organization.Departments.Commands.ActivateDepartment;

public sealed record ActivateDepartmentCommand(Guid Id, uint ExpectedVersion) : ICommand<DepartmentResponse>;
