using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Organization.DepartmentStructure.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Organization;

namespace Ipm.Application.Features.Organization.DepartmentStructure.Commands.CreateFolder;

internal sealed class CreateFolderCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IDepartmentLocks locks)
    : ICommandHandler<CreateFolderCommand, DepartmentFolderResponse>
{
    // R15: the department row is held shared, so it cannot be deactivated while the folder is written.
    public async ValueTask<Result<DepartmentFolderResponse>> Handle(CreateFolderCommand command, CancellationToken cancellationToken) =>
        await locks.ForMembershipAsync(command.DepartmentId, token => CreateAsync(command, token), cancellationToken);

    private async Task<Result<DepartmentFolderResponse>> CreateAsync(CreateFolderCommand command, CancellationToken cancellationToken)
    {
        var writable = await DepartmentFolders.EnsureWritableAsync(db, command.DepartmentId, cancellationToken);
        if (writable.IsFailure)
        {
            return writable.Error; // R4
        }

        var name = DepartmentFolder.ValidateName(command.Name);
        if (name.IsFailure)
        {
            return name.Error; // R1
        }

        var parentDepth = 0;
        if (command.ParentId is { } parentId)
        {
            // Only the department's own folders that are not deleted are in the links: anything else is not a parent (R3).
            var parents = await DepartmentFolders.ParentLinksAsync(db, command.DepartmentId, cancellationToken);
            if (!parents.ContainsKey(parentId))
            {
                return DepartmentFolderErrors.NotFound;
            }

            parentDepth = DepartmentFolders.Depth(parents, parentId);
        }

        var depth = DepartmentFolder.CheckDepth(parentDepth);
        if (depth.IsFailure)
        {
            return depth.Error; // R3
        }

        if (await DepartmentFolders.NameTakenAsync(db, command.DepartmentId, command.ParentId, name.Value, null, cancellationToken))
        {
            return DepartmentFolderErrors.NameTaken; // R2
        }

        var folder = DepartmentFolder.Create(command.DepartmentId, command.ParentId, name.Value);
        db.DepartmentFolders.Add(folder);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return folder.ToResponse();
    }
}
