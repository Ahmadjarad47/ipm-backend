using System.Security.Cryptography;
using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Abstractions.Storage;
using Ipm.Application.Features.Organization.DepartmentStructure.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Organization;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Organization.DepartmentStructure.Commands.UploadFiles;

internal sealed class UploadFilesCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IDepartmentLocks locks,
    IFileStorage storage,
    FileStorageLimits limits,
    IUserContext currentUser,
    IAccessService access,
    ISecurityEventLog securityLog)
    : ICommandHandler<UploadFilesCommand, IReadOnlyList<DepartmentFileResponse>>
{
    /// <summary>A file after its checks: the id it will have (so its object key is known before the row exists) and its hash.</summary>
    private sealed record Prepared(Guid Id, UploadedFileContent Content, string Sha256);

    public async ValueTask<Result<IReadOnlyList<DepartmentFileResponse>>> Handle(UploadFilesCommand command, CancellationToken cancellationToken)
    {
        var departmentId = await DepartmentFolders.DepartmentOfAsync(db, command.FolderId, cancellationToken);
        if (departmentId is null)
        {
            return DepartmentFolderErrors.NotFound;
        }

        var caller = await DepartmentStructureAccess.RequireUploadAsync(db, currentUser, access, securityLog, departmentId.Value, cancellationToken);
        if (caller.IsFailure)
        {
            return caller.Error;
        }

        // R7, R8: every file is checked before anything is stored.
        var prepared = await PrepareAsync(command.Files, cancellationToken);
        if (prepared.IsFailure)
        {
            return prepared.Error;
        }

        // R8: the objects are stored first, then the rows in one transaction; whatever fails after the first object removes them all.
        var stored = new List<string>();
        try
        {
            var result = await locks.ForMembershipAsync( // R15
                departmentId.Value, token => SaveAsync(command.FolderId, departmentId.Value, caller.Value.UserId, prepared.Value, stored, token), cancellationToken);
            if (result.IsFailure)
            {
                await RollBackAsync(stored);
            }

            return result;
        }
        catch
        {
            await RollBackAsync(stored);
            throw;
        }
    }

    private async Task<Result<IReadOnlyList<Prepared>>> PrepareAsync(IReadOnlyList<UploadedFileContent> files, CancellationToken cancellationToken)
    {
        if (files.Count == 0)
        {
            return DepartmentFileErrors.NoFiles;
        }

        if (files.Count > DepartmentFile.MaxFilesPerUpload)
        {
            return DepartmentFileErrors.TooMany;
        }

        var prepared = new List<Prepared>(files.Count);
        foreach (var file in files)
        {
            var name = DepartmentFile.SanitizeFileName(file.FileName);
            if (file.Length <= 0)
            {
                return DepartmentFileErrors.Empty(name);
            }

            if (file.Length > limits.MaxFileBytes)
            {
                return DepartmentFileErrors.TooLarge(name, limits.MaxFileMb);
            }

            await using var content = file.Open();
            var hash = await SHA256.HashDataAsync(content, cancellationToken);
            prepared.Add(new Prepared(Guid.CreateVersion7(), file, Convert.ToHexStringLower(hash)));
        }

        return prepared;
    }

    private async Task<Result<IReadOnlyList<DepartmentFileResponse>>> SaveAsync(
        Guid folderId, Guid departmentId, Guid userId, IReadOnlyList<Prepared> prepared, List<string> stored, CancellationToken cancellationToken)
    {
        var writable = await DepartmentFolders.EnsureWritableAsync(db, departmentId, cancellationToken);
        if (writable.IsFailure)
        {
            return writable.Error; // R4
        }

        if (!await db.DepartmentFolders.AnyAsync(f => f.Id == folderId && f.DeletedAt == null, cancellationToken))
        {
            return DepartmentFolderErrors.NotFound;
        }

        var files = new List<DepartmentFile>(prepared.Count);
        foreach (var item in prepared)
        {
            var file = DepartmentFile.Create(
                item.Id, folderId, departmentId, item.Content.FileName, item.Content.ContentType, item.Content.Length, item.Sha256, userId);

            await using var content = item.Content.Open();
            var put = await storage.PutAsync(file.StorageKey, content, file.ContentType, cancellationToken);
            if (put.IsFailure)
            {
                return DepartmentFileErrors.StorageUnavailable; // the store did not take it: nothing stays
            }

            stored.Add(file.StorageKey);
            files.Add(file);
        }

        db.DepartmentFiles.AddRange(files);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var uploader = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.Name).SingleOrDefaultAsync(cancellationToken);
        return files.Select(f => f.ToResponse(uploader)).ToList();
    }

    /// <summary>Best effort and never cancelled: an object the rows will never point at is only garbage, but the request is over.</summary>
    private async Task RollBackAsync(List<string> stored)
    {
        foreach (var key in stored)
        {
            await storage.DeleteAsync(key, CancellationToken.None);
        }
    }
}
