using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Features.Projects.Projects.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Config;
using Ipm.Domain.Projects;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Projects.Documents.Common;

/// <summary>R6, R7: a document (not deleted) of a project the caller sees, after checking the permission there; and the type choice.</summary>
internal static class DocumentGuard
{
    public static async Task<Result<(Document Document, GuardedProject Guarded)>> LoadAsync(
        IApplicationDbContext db, IUserContext user, IAccessService access, ISecurityEventLog securityLog, Guid id, string permission, bool track,
        CancellationToken cancellationToken)
    {
        var documents = track ? db.Documents.AsQueryable() : db.Documents.AsNoTracking();
        var document = await documents.SingleOrDefaultAsync(d => d.Id == id, cancellationToken);
        if (document is null || document.IsDeleted)
        {
            return DocumentErrors.NotFound;
        }

        var guarded = await ProjectGuard.ReadWithAsync(db, user, access, securityLog, document.ProjectId, permission, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error == ProjectErrors.NotFound ? DocumentErrors.NotFound : guarded.Error;
        }

        return (document, guarded.Value);
    }

    /// <summary>R6: an active type, or (none chosen) the default one. The current type of a document may stay even when switched off.</summary>
    public static async Task<Result<Guid?>> ChooseTypeAsync(IApplicationDbContext db, Guid? typeId, Guid? current, CancellationToken cancellationToken)
    {
        if (typeId is not { } id)
        {
            return await db.DocumentTypes.AsNoTracking().Where(t => t.IsDefault && t.IsActive).Select(t => (Guid?)t.Id).FirstOrDefaultAsync(cancellationToken);
        }

        if (id == current)
        {
            return id;
        }

        return await db.DocumentTypes.AsNoTracking().AnyAsync(t => t.Id == id && t.IsActive, cancellationToken)
            ? id
            : Result.Failure<Guid?>(DocumentErrors.TypeInvalid);
    }
}
