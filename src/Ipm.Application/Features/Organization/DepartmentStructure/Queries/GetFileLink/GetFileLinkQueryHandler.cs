using Ipm.Application.Abstractions.Auditing;
using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Abstractions.Storage;
using Ipm.Application.Features.Organization.Departments.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Files;
using Ipm.Domain.Organization;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Organization.DepartmentStructure.Queries.GetFileLink;

internal sealed class GetFileLinkQueryHandler(
    IApplicationDbContext db, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog, IFileStorage storage, IAuditFeed audit)
    : IQueryHandler<GetFileLinkQuery, DownloadLink>
{
    /// <summary>R10: the link lives five minutes.</summary>
    private static readonly TimeSpan LinkLifetime = TimeSpan.FromMinutes(5);

    public async ValueTask<Result<DownloadLink>> Handle(GetFileLinkQuery query, CancellationToken cancellationToken)
    {
        var file = await db.DepartmentFiles.AsNoTracking().SingleOrDefaultAsync(f => f.Id == query.FileId && f.DeletedAt == null, cancellationToken);
        if (file is null)
        {
            return DepartmentFileErrors.NotFound;
        }

        var caller = await DepartmentAccess.RequireViewAsync(db, currentUser, access, securityLog, file.DepartmentId, cancellationToken);
        if (caller.IsFailure)
        {
            return caller.Error;
        }

        var link = await storage.CreateDownloadLinkAsync(file.StorageKey, file.FileName, LinkLifetime, cancellationToken);
        if (link.IsFailure)
        {
            // The row exists, so a missing object is the store's doing and is told like the store being down.
            return link.Error == FileErrors.NotFound ? DepartmentFileErrors.NotFound : DepartmentFileErrors.StorageUnavailable;
        }

        // R10, R14: every link handed out is an event of the audit log.
        await audit.RecordFileDownloadAsync(caller.Value.UserId, file.Id, file.DepartmentId, file.FileName, cancellationToken);
        return link.Value;
    }
}
