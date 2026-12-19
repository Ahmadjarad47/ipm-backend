using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Projects.Projects.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Projects;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Projects.Projects.Commands.ArchiveProject;

internal sealed class ArchiveProjectCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : ICommandHandler<ArchiveProjectCommand, ProjectResponse>
{
    public async ValueTask<Result<ProjectResponse>> Handle(ArchiveProjectCommand command, CancellationToken cancellationToken)
    {
        var guarded = await ProjectGuard.ChangeAsync(db, currentUser, access, securityLog, command.Id, Permissions.ProjectsArchive, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        var project = guarded.Value.Project;
        if (!project.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        // Spec 14 R3: nothing is archived silently; the sub-projects go first.
        var activeChildren = await db.Projects.AsNoTracking()
            .Where(p => p.ParentId == project.Id && !p.IsArchived)
            .OrderBy(p => p.Code)
            .Select(p => p.Code)
            .ToListAsync(cancellationToken);
        if (activeChildren.Count > 0)
        {
            return ProjectErrors.HasActiveChildren(activeChildren);
        }

        project.Archive();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return project.ToResponse();
    }
}
