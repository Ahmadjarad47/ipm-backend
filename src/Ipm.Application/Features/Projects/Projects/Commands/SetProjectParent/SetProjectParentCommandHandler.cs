using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Projects.Projects.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;
using Ipm.Domain.Projects;

namespace Ipm.Application.Features.Projects.Projects.Commands.SetProjectParent;

internal sealed class SetProjectParentCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : ICommandHandler<SetProjectParentCommand, ProjectResponse>
{
    public async ValueTask<Result<ProjectResponse>> Handle(SetProjectParentCommand command, CancellationToken cancellationToken)
    {
        var guarded = await ProjectGuard.ChangeAsync(db, currentUser, access, securityLog, command.Id, Permissions.ProjectsEdit, cancellationToken);
        if (guarded.IsFailure)
        {
            return guarded.Error;
        }

        var (project, caller) = (guarded.Value.Project, guarded.Value.Caller);
        if (!project.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        var editable = project.EnsureEditable(); // part 04 R6
        if (editable.IsFailure)
        {
            return editable.Error;
        }

        if (command.ParentId is { } parentId && parentId != project.ParentId)
        {
            var parent = await ProjectHierarchy.EnsureParentAsync(db, caller, project.Id, parentId, cancellationToken); // R1
            if (parent.IsFailure)
            {
                return parent.Error;
            }
        }

        var set = project.SetParent(command.ParentId);
        if (set.IsFailure)
        {
            return set.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        var hierarchy = await ProjectHierarchy.LoadAsync(db, caller, [project], cancellationToken);
        return project.ToResponse().With(hierarchy);
    }
}
