using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Organization.DepartmentStructure.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Organization;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Organization.DepartmentStructure.Commands.DeleteFolder;

internal sealed class DeleteFolderCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IDepartmentLocks locks, IUserContext currentUser, TimeProvider time)
    : ICommandHandler<DeleteFolderCommand, DeleteFolderResponse>
{
    public async ValueTask<Result<DeleteFolderResponse>> Handle(DeleteFolderCommand command, CancellationToken cancellationToken)
    {
        var departmentId = await DepartmentFolders.DepartmentOfAsync(db, command.FolderId, cancellationToken);
        if (departmentId is null)
        {
            return DepartmentFolderErrors.NotFound;
        }

        return await locks.ForMembershipAsync(departmentId.Value, token => DeleteAsync(command, departmentId.Value, token), cancellationToken); // R15
    }

    // R5: the folder and all under it go in this one transaction. The objects stay in the store.
    private async Task<Result<DeleteFolderResponse>> DeleteAsync(DeleteFolderCommand command, Guid departmentId, CancellationToken cancellationToken)
    {
        var writable = await DepartmentFolders.EnsureWritableAsync(db, departmentId, cancellationToken);
        if (writable.IsFailure)
        {
            return writable.Error; // R4
        }

        var root = await db.DepartmentFolders.SingleOrDefaultAsync(f => f.Id == command.FolderId && f.DeletedAt == null, cancellationToken);
        if (root is null)
        {
            return DepartmentFolderErrors.NotFound;
        }

        if (!root.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        var parents = await DepartmentFolders.ParentLinksAsync(db, departmentId, cancellationToken);
        var ids = DepartmentFolders.Subtree(parents, root.Id);
        var folders = await db.DepartmentFolders.Where(f => ids.Contains(f.Id) && f.DeletedAt == null).ToListAsync(cancellationToken);
        var files = await db.DepartmentFiles
            .Where(f => f.DepartmentId == departmentId && ids.Contains(f.FolderId) && f.DeletedAt == null)
            .ToListAsync(cancellationToken);

        var now = time.GetUtcNow();
        foreach (var folder in folders)
        {
            folder.SoftDelete(now, currentUser.UserId);
        }

        foreach (var file in files)
        {
            file.SoftDelete(now, currentUser.UserId);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new DeleteFolderResponse(folders.Count, files.Count);
    }
}
