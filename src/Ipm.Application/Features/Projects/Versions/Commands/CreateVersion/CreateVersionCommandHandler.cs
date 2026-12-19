using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Projects.Projects.Common;
using Ipm.Application.Features.Projects.Versions.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Projects;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Projects.Versions.Commands.CreateVersion;

internal sealed class CreateVersionCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : ICommandHandler<CreateVersionCommand, VersionResponse>
{
    public async ValueTask<Result<VersionResponse>> Handle(CreateVersionCommand command, CancellationToken cancellationToken)
    {
        var guarded = await ProjectGuard.ReadWithAsync(db, currentUser, access, securityLog, command.ProjectId, Permissions.VersionsManage, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        if (guarded.Value.Project.IsArchived)
        {
            return ProjectVersionErrors.ProjectArchived; // R16
        }

        var created = ProjectVersion.Create(
            command.ProjectId, command.Name, command.Description ?? string.Empty, command.StartDate, command.DueDate, command.Status ?? VersionStatus.Open);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var normalized = created.Value.NormalizedName;
        if (await db.ProjectVersions.AnyAsync(v => v.ProjectId == command.ProjectId && v.NormalizedName == normalized, cancellationToken))
        {
            return ProjectVersionErrors.NameTaken; // R16
        }

        db.ProjectVersions.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.ToResponse(new Dictionary<Guid, (int, int)>());
    }
}
