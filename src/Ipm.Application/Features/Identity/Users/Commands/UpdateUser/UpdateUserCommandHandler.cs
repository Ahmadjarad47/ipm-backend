using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Identity.Users.Common;
using Ipm.Application.Features.Organization.Departments.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Identity.Users.Commands.UpdateUser;

internal sealed class UpdateUserCommandHandler(
    UserManager<User> users, IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IDepartmentLocks locks,
    IAccessService access, TimeProvider time)
    : ICommandHandler<UpdateUserCommand, UserResponse>
{
    // A request that names a department holds it until the save, so it cannot be deactivated while the user moves into it.
    public async ValueTask<Result<UserResponse>> Handle(UpdateUserCommand command, CancellationToken cancellationToken) =>
        command.DepartmentId is { } departmentId
            ? await locks.ForMembershipAsync(departmentId, token => UpdateAsync(command, token), cancellationToken)
            : await UpdateAsync(command, cancellationToken);

    private async Task<Result<UserResponse>> UpdateAsync(UpdateUserCommand command, CancellationToken cancellationToken)
    {
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == command.Id, cancellationToken);
        if (user is null)
        {
            return UserErrors.NotFound;
        }

        if (!user.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        var normalizedEmail = users.NormalizeEmail(command.Email.Trim());
        if (await db.Users.AnyAsync(u => u.Id != user.Id && u.NormalizedEmail == normalizedEmail, cancellationToken))
        {
            return UserErrors.EmailTaken; // R7
        }

        var manager = await UserChecks.EnsureManagerAsync(db, command.ManagerId, user.Id, cancellationToken);
        if (manager.IsFailure)
        {
            return manager.Error; // R14
        }

        if (command.DepartmentId is { } departmentId)
        {
            var moved = await DepartmentTransfers.MoveAsync(db, user, departmentId, currentUser.UserId, time.GetUtcNow(), cancellationToken);
            if (moved.IsFailure)
            {
                return moved.Error; // spec 12 R1, R4
            }
        }

        var departmentBefore = (await db.Users.AsNoTracking().Where(u => u.Id == user.Id).Select(u => u.DepartmentId).SingleAsync(cancellationToken));
        user.UpdateProfile(command.Name, command.Email, normalizedEmail, command.Title, command.ManagerId);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        // Spec 15 R10: the projects linked to the old and the new department follow the move.
        if (user.DepartmentId != departmentBefore)
        {
            await Ipm.Application.Features.Projects.Projects.Common.DepartmentMembers.SyncUserAsync(db, departmentBefore, user.DepartmentId, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await access.InvalidateAsync(user.Id, cancellationToken);
        }

        return user.ToResponse();
    }
}
