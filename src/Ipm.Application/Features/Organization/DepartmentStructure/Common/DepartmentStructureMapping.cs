using Ipm.Domain.Organization;

namespace Ipm.Application.Features.Organization.DepartmentStructure.Common;

internal static class DepartmentStructureMapping
{
    public static DepartmentFolderResponse ToResponse(this DepartmentFolder folder) =>
        new(folder.Id, folder.DepartmentId, folder.ParentId, folder.Name, folder.Version, folder.CreatedAt, folder.UpdatedAt);

    public static DepartmentFileResponse ToResponse(this DepartmentFile file, string? uploadedByName) =>
        new(file.Id, file.FolderId, file.FileName, file.SizeBytes, file.ContentType, file.UploadedBy, uploadedByName, file.CreatedAt);
}
