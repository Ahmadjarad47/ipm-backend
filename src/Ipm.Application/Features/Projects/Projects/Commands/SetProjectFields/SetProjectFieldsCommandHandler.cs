using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Approvals.Approvals.Common;
using Ipm.Application.Features.Projects.Projects.Common;
using Ipm.Domain.Approvals;
using Ipm.Domain.Common;
using Ipm.Domain.Identity;

namespace Ipm.Application.Features.Projects.Projects.Commands.SetProjectFields;

internal sealed class SetProjectFieldsCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access, ISecurityEventLog securityLog)
    : ICommandHandler<SetProjectFieldsCommand, ProjectResponse>
{
    public async ValueTask<Result<ProjectResponse>> Handle(SetProjectFieldsCommand command, CancellationToken cancellationToken)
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

        var fields = await ProjectFieldChecks.EnsureAsync(db, command.Fields, project.Fields, cancellationToken); // R4
        project.SetFields(fields);

        // Spec 16 R11: the people chosen in a field that gives a role join the project with it.
        var granted = await ProjectFieldRoles.ApplyAsync(db, project, fields, caller.EffectiveIn(project.Id), cancellationToken);
        if (granted.IsFailure)
        {
            return granted.Error;
        }

        if (granted.Value.Count > 0)
        {
            await ApprovalSupersession.SupersedeAsync(db, ApprovalSubjectType.Project, project.Id, ["members"], cancellationToken); // R11 of part 06
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        foreach (var userId in granted.Value)
        {
            await access.InvalidateAsync(userId, cancellationToken); // their permissions in this project changed
        }

        return project.ToResponse();
    }
}
