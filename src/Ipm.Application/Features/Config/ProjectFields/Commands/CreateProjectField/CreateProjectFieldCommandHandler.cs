using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Config.ProjectFields.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Config;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Config.ProjectFields.Commands.CreateProjectField;

internal sealed class CreateProjectFieldCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access)
    : ICommandHandler<CreateProjectFieldCommand, ProjectFieldResponse>
{
    public async ValueTask<Result<ProjectFieldResponse>> Handle(CreateProjectFieldCommand command, CancellationToken cancellationToken)
    {
        if (command.SectionId is { } sectionId && !await db.ProjectFieldSections.AnyAsync(s => s.Id == sectionId, cancellationToken))
        {
            return ProjectFieldErrors.SectionNotFound;
        }

        var created = ProjectField.Create(
            command.Key, command.Label, command.Type, command.Multiple, command.Required, command.SectionId, command.SortOrder,
            command.Options, command.Hint, command.Min, command.Max, command.Active);
        if (created.IsFailure)
        {
            return created.Error;
        }

        if (await db.ProjectFields.AnyAsync(f => f.Key == created.Value.Key, cancellationToken))
        {
            return ProjectFieldErrors.KeyTaken; // R5
        }

        // Spec 16 R11: a user field may give a project role to whoever is chosen in it.
        var grants = created.Value.SetGrantsRole(command.GrantsRoleId);
        if (grants.IsFailure)
        {
            return grants.Error;
        }

        var role = await ProjectFieldRoleCheck.EnsureAsync(db, currentUser, access, command.GrantsRoleId, cancellationToken);
        if (role.IsFailure)
        {
            return role.Error;
        }

        db.ProjectFields.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.ToResponse();
    }
}
