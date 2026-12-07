using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Organization.DepartmentStructure.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Organization;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Organization.DepartmentStructure.Commands.DeleteFile;

internal sealed class DeleteFileCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IDepartmentLocks locks, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog, TimeProvider time)
    : ICommandHandler<DeleteFileCommand>
{
    public async ValueTask<Result> Handle(DeleteFileCommand command, CancellationToken cancellationToken)
    {
        var file = await db.DepartmentFiles.AsNoTracking().SingleOrDefaultAsync(f => f.Id == command.FileId && f.DeletedAt == null, cancellationToken);
        if (file is null)
        {
            return DepartmentFileErrors.NotFound;
        }

        var allowed = await DepartmentStructureAccess.RequireDeleteAsync(db, currentUser, access, securityLog, file, cancellationToken);
        if (allowed.IsFailure)
        {
            return allowed.Error; // R11
        }

        var result = await locks.ForMembershipAsync(file.DepartmentId, token => DeleteAsync(command.FileId, file.DepartmentId, token), cancellationToken); // R15
        return result.IsFailure ? result.Error : Result.Success();
    }

    // R11: a soft delete; the object stays in the store.
    private async Task<Result<bool>> DeleteAsync(Guid fileId, Guid departmentId, CancellationToken cancellationToken)
    {
        var writable = await DepartmentFolders.EnsureWritableAsync(db, departmentId, cancellationToken);
        if (writable.IsFailure)
        {
            return writable.Error; // R4
        }

        var file = await db.DepartmentFiles.SingleOrDefaultAsync(f => f.Id == fileId && f.DeletedAt == null, cancellationToken);
        if (file is null)
        {
            return DepartmentFileErrors.NotFound;
        }

        file.SoftDelete(time.GetUtcNow(), currentUser.UserId);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}
