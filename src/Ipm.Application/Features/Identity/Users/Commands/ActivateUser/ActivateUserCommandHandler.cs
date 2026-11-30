using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Identity.Common;
using Ipm.Application.Features.Identity.Users.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Organization;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Identity.Users.Commands.ActivateUser;

internal sealed class ActivateUserCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, IDepartmentLocks locks)
    : ICommandHandler<ActivateUserCommand, UserResponse>
{
    public async ValueTask<Result<UserResponse>> Handle(ActivateUserCommand command, CancellationToken cancellationToken)
    {
        var caller = await AccessChecks.CallerAsync(currentUser, access, cancellationToken);
        if (caller.IsFailure)
        {
            return caller.Error;
        }

        var departmentId = await db.Users.Where(u => u.Id == command.Id).Select(u => (Guid?)u.DepartmentId).SingleOrDefaultAsync(cancellationToken);
        if (departmentId is not { } held)
        {
            return UserErrors.NotFound;
        }

        // Spec 12 R3, R4: the department is held until the save, so it cannot be deactivated while the user becomes active in it.
        var activated = await locks.ForMembershipAsync(held, token => ActivateAsync(command, held, caller.Value, token), cancellationToken);
        if (activated.IsSuccess)
        {
            await access.InvalidateAsync(command.Id, cancellationToken);
        }

        return activated;
    }

    private async Task<Result<UserResponse>> ActivateAsync(
        ActivateUserCommand command, Guid departmentId, UserAccess caller, CancellationToken cancellationToken)
    {
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == command.Id, cancellationToken);
        if (user is null)
        {
            return UserErrors.NotFound;
        }

        // A transfer since the department was read changed the version too: the one held would be the wrong one.
        if (!user.HasVersion(command.ExpectedVersion) || user.DepartmentId != departmentId)
        {
            return Error.StaleVersion;
        }

        var outranks = await AccessChecks.EnsureOutranksAsync(caller, user.Id, access, cancellationToken);
        if (outranks.IsFailure)
        {
            return outranks.Error; // R11
        }

        if (!user.IsActive && !await db.Departments.AnyAsync(d => d.Id == departmentId && d.IsActive, cancellationToken))
        {
            return DepartmentErrors.Inactive; // spec 12 R4: transfer them first
        }

        user.Activate();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return user.ToResponse();
    }
}
