using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Identity.Common;
using Ipm.Application.Features.Identity.Users.Common;
using Ipm.Application.Features.Organization.Departments.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Organization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Identity.Users.Commands.CreateUser;

internal sealed class CreateUserCommandHandler(
    UserManager<User> users, IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access,
    IDepartmentLocks locks, TimeProvider time)
    : ICommandHandler<CreateUserCommand, UserResponse>
{
    public async ValueTask<Result<UserResponse>> Handle(CreateUserCommand command, CancellationToken cancellationToken)
    {
        var caller = await AccessChecks.CallerAsync(currentUser, access, cancellationToken);
        if (caller.IsFailure)
        {
            return caller.Error;
        }

        var username = command.Username.Trim().ToLowerInvariant();
        var normalizedUsername = users.NormalizeName(username);
        if (await db.Users.AnyAsync(u => u.NormalizedUserName == normalizedUsername, cancellationToken))
        {
            return UserErrors.UsernameTaken; // R7
        }

        var normalizedEmail = users.NormalizeEmail(command.Email.Trim());
        if (await db.Users.AnyAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken))
        {
            return UserErrors.EmailTaken; // R7
        }

        var assignable = await UserChecks.EnsureAssignableAsync(db, caller.Value, command.SystemRoleIds, cancellationToken);
        if (assignable.IsFailure)
        {
            return assignable.Error; // R12, R19
        }

        var manager = await UserChecks.EnsureManagerAsync(db, command.ManagerId, userId: null, cancellationToken);
        if (manager.IsFailure)
        {
            return manager.Error; // R14
        }

        var departmentId = command.DepartmentId ?? Department.DefaultId; // spec 12 R1
        return await locks.ForMembershipAsync<UserResponse>(
            departmentId,
            async token =>
            {
                var user = User.Create(
                    username, normalizedUsername, command.Name, command.Email, normalizedEmail, command.Title, command.ManagerId,
                    command.SystemRoleIds, departmentId);
                var password = await Passwords.SetAsync(users, user, command.Password);
                if (password.IsFailure)
                {
                    return password.Error; // R5
                }

                var joined = await DepartmentTransfers.StartAsync(db, user, currentUser.UserId, time.GetUtcNow(), token);
                if (joined.IsFailure)
                {
                    return joined.Error; // spec 12 R1, R4
                }

                user.PasswordSetByAdministrator(); // R6
                db.Users.Add(user);
                await unitOfWork.SaveChangesAsync(token);

                // Spec 15 R10: a new employee of a department linked to projects becomes a member of them.
                await Ipm.Application.Features.Projects.Projects.Common.DepartmentMembers.SyncUserAsync(db, null, user.DepartmentId, token);
                await unitOfWork.SaveChangesAsync(token);
                await access.InvalidateAsync(user.Id, token);
                return user.ToResponse();
            },
            cancellationToken);
    }
}
