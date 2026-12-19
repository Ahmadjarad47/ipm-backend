using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Projects.Versions.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Projects;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Projects.Versions.Commands.UpdateVersion;

internal sealed class UpdateVersionCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : ICommandHandler<UpdateVersionCommand, VersionResponse>
{
    public async ValueTask<Result<VersionResponse>> Handle(UpdateVersionCommand command, CancellationToken cancellationToken)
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
            return ProjectVersionErrors.ProjectArchived; // R16
        }

        var normalized = ProjectVersion.Normalize(command.Name);
        if (await db.ProjectVersions.AnyAsync(v => v.ProjectId == version.ProjectId && v.Id != version.Id && v.NormalizedName == normalized, cancellationToken))
        {
            return ProjectVersionErrors.NameTaken; // R16
        }

        var updated = version.Update(command.Name, command.Description ?? string.Empty, command.StartDate, command.DueDate, command.Status ?? version.Status);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        var progress = await VersionProgress.LoadAsync(db, [version.Id], cancellationToken);
        return version.ToResponse(progress);
    }
}
