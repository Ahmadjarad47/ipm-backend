using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Organization.Departments.Common;
using Ipm.Application.Features.Organization.DepartmentStructure.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Organization;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Organization.DepartmentStructure.Queries.GetFolders;

internal sealed class GetFoldersQueryHandler(IApplicationDbContext db, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : IQueryHandler<GetFoldersQuery, IReadOnlyList<DepartmentFolderListItem>>
{
    public async ValueTask<Result<IReadOnlyList<DepartmentFolderListItem>>> Handle(GetFoldersQuery query, CancellationToken cancellationToken)
    {
        var caller = await DepartmentAccess.RequireViewAsync(db, currentUser, access, securityLog, query.DepartmentId, cancellationToken);
        if (caller.IsFailure)
        {
            return caller.Error; // R13
        }

        if (!await db.Departments.AnyAsync(d => d.Id == query.DepartmentId, cancellationToken))
        {
            return DepartmentErrors.NotFound;
        }

        var counts = await db.DepartmentFiles.AsNoTracking()
            .Where(f => f.DepartmentId == query.DepartmentId && f.DeletedAt == null)
            .GroupBy(f => f.FolderId)
            .Select(g => new { FolderId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.FolderId, g => g.Count, cancellationToken);

        var folders = await db.DepartmentFolders.AsNoTracking()
            .Where(f => f.DepartmentId == query.DepartmentId && f.DeletedAt == null)
            .OrderBy(f => f.Name).ThenBy(f => f.Id)
            .Select(f => new { f.Id, f.ParentId, f.Name, f.Version })
            .ToListAsync(cancellationToken);

        IReadOnlyList<DepartmentFolderListItem> items =
            [.. folders.Select(f => new DepartmentFolderListItem(f.Id, f.ParentId, f.Name, counts.GetValueOrDefault(f.Id), f.Version))];
        return Result.Success(items);
    }
}
