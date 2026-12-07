using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Organization.DepartmentStructure.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Organization;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Organization.DepartmentStructure.Commands.RenameFolder;

internal sealed class RenameFolderCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IDepartmentLocks locks)
    : ICommandHandler<RenameFolderCommand, DepartmentFolderResponse>
{
    public async ValueTask<Result<DepartmentFolderResponse>> Handle(RenameFolderCommand command, CancellationToken cancellationToken)
    {
        var departmentId = await DepartmentFolders.DepartmentOfAsync(db, command.FolderId, cancellationToken);
        if (departmentId is null)
        {
            return DepartmentFolderErrors.NotFound;
        }

        return await locks.ForMembershipAsync(departmentId.Value, token => RenameAsync(command, departmentId.Value, token), cancellationToken); // R15
    }

    private async Task<Result<DepartmentFolderResponse>> RenameAsync(RenameFolderCommand command, Guid departmentId, CancellationToken cancellationToken)
    {
        var writable = await DepartmentFolders.EnsureWritableAsync(db, departmentId, cancellationToken);
        if (writable.IsFailure)
        {
            return writable.Error; // R4
        }

        var folder = await db.DepartmentFolders.SingleOrDefaultAsync(f => f.Id == command.FolderId && f.DeletedAt == null, cancellationToken);
        if (folder is null)
        {
            return DepartmentFolderErrors.NotFound;
        }

        if (!folder.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        var name = DepartmentFolder.ValidateName(command.Name);
        if (name.IsFailure)
        {
            return name.Error; // R1
        }

        if (await DepartmentFolders.NameTakenAsync(db, departmentId, folder.ParentId, name.Value, folder.Id, cancellationToken))
        {
            return DepartmentFolderErrors.NameTaken; // R2
        }

        folder.Rename(name.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return folder.ToResponse();
    }
}
