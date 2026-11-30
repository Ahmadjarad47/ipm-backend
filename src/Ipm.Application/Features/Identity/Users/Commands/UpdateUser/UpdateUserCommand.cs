using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Identity.Users.Common;

namespace Ipm.Application.Features.Identity.Users.Commands.UpdateUser;

/// <summary>
/// Profile and department only: roles have their own command (they carry the privilege rules). A <paramref name="DepartmentId"/> other than
/// the current one is a transfer (spec 12 R5); null leaves the department as it is.
/// </summary>
public sealed record UpdateUserCommand(
    Guid Id,
    string Name,
    string Email,
    string Title,
    Guid? ManagerId,
    uint ExpectedVersion,
    Guid? DepartmentId = null) : ICommand<UserResponse>;
