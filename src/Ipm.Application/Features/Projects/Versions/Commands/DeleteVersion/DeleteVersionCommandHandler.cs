using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Projects.Versions.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Projects;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Projects.Versions.Commands.DeleteVersion;

internal sealed class DeleteVersionCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : ICommandHandler<DeleteVersionCommand>
{
    public async ValueTask<Result> Handle(DeleteVersionCommand command, CancellationToken cancellationToken)
    {
        var guarded = await VersionGuard.ChangeAsync(db, currentUser, access, securityLog, command.Id, Permissions.VersionsManage, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        var (version, project) = guarded.Value;
        if (!version.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        if (project.IsArchived)
        {
            return ProjectVersionErrors.ProjectArchived;
        }

        var used = await db.WorkItems.CountAsync(i => i.VersionId == version.Id, cancellationToken);
        if (used > 0)
        {
            return ProjectVersionErrors.InUse(used); // R16
        }

        db.ProjectVersions.Remove(version);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
