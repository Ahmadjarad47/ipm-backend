using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Organization.Departments.Common;
using Ipm.Application.Features.Organization.DepartmentStructure.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Organization;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Organization.DepartmentStructure.Queries.GetFolderFiles;

internal sealed class GetFolderFilesQueryHandler(IApplicationDbContext db, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : IQueryHandler<GetFolderFilesQuery, IReadOnlyList<DepartmentFileResponse>>
{
    public async ValueTask<Result<IReadOnlyList<DepartmentFileResponse>>> Handle(GetFolderFilesQuery query, CancellationToken cancellationToken)
    {
        var departmentId = await DepartmentFolders.DepartmentOfAsync(db, query.FolderId, cancellationToken);
        if (departmentId is null)
        {
            return DepartmentFolderErrors.NotFound;
        }

        var caller = await DepartmentAccess.RequireViewAsync(db, currentUser, access, securityLog, departmentId.Value, cancellationToken);
        if (caller.IsFailure)
        {
            return caller.Error;
        }

        var rows = await (
                from f in db.DepartmentFiles.AsNoTracking()
                where f.FolderId == query.FolderId && f.DeletedAt == null
                join u in db.Users on f.UploadedBy equals u.Id into uploaders
                from u in uploaders.DefaultIfEmpty()
                orderby f.CreatedAt descending, f.Id descending
                select new { File = f, UploaderName = u == null ? null : u.Name })
            .ToListAsync(cancellationToken);

        IReadOnlyList<DepartmentFileResponse> items = [.. rows.Select(r => r.File.ToResponse(r.UploaderName))];
        return Result.Success(items);
    }
}
