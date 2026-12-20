using Ipm.Application.Abstractions.Authentication;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Config.ProjectFields.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Config;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Config.ProjectFields.Commands.UpdateProjectField;

internal sealed class UpdateProjectFieldCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IUserContext currentUser, IAccessService access)
    : ICommandHandler<UpdateProjectFieldCommand, ProjectFieldResponse>
{
    public async ValueTask<Result<ProjectFieldResponse>> Handle(UpdateProjectFieldCommand command, CancellationToken cancellationToken)
    {
        var field = await db.ProjectFields.SingleOrDefaultAsync(f => f.Id == command.Id, cancellationToken);
        if (field is null)
        {
            return ProjectFieldErrors.NotFound;
        }

        if (!field.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        var unchanged = field.EnsureKeyAndTypeUnchanged(command.Key, command.Type); // R5
        if (unchanged.IsFailure)
        {
            return unchanged.Error;
        }

        if (command.SectionId is { } sectionId && !await db.ProjectFieldSections.AnyAsync(s => s.Id == sectionId, cancellationToken))
        {
            return ProjectFieldErrors.SectionNotFound;
        }

        // R5: an option a project uses cannot be removed (rename its label, or switch the field off).
        if (field.Type == FieldType.Select)
        {
            var kept = (command.Options ?? []).Select(o => o.Value.Trim()).ToHashSet(StringComparer.Ordinal);
            var removed = field.Options.Select(o => o.Value).Where(v => !kept.Contains(v)).ToList();
            if (removed.Count > 0)
            {
                var values = await db.Projects.AsNoTracking().Select(p => p.Fields).ToListAsync(cancellationToken);
                var used = values
                    .Where(v => v.ContainsKey(field.Key))
                    .SelectMany(v => ProjectFieldValues.Strings(v[field.Key]))
                    .Where(removed.Contains)
                    .Distinct()
                    .ToList();
                if (used.Count > 0)
                {
                    return ProjectFieldErrors.OptionInUse(used);
                }
            }
        }

        // Spec 16 R11: only a new role is checked against the caller (keeping the one already set needs nothing more).
        var previousRole = field.GrantsRoleId;
        var grants = field.SetGrantsRole(command.GrantsRoleId);
        if (grants.IsFailure)
        {
            return grants.Error;
        }

        if (command.GrantsRoleId != null && command.GrantsRoleId != previousRole)
        {
            var role = await ProjectFieldRoleCheck.EnsureAsync(db, currentUser, access, command.GrantsRoleId, cancellationToken);
            if (role.IsFailure)
            {
                return role.Error;
            }
        }

        var updated = field.Update(
            command.Label, command.Multiple, command.Required, command.SectionId, command.SortOrder, command.Options, command.Hint,
            command.Min, command.Max, command.Active);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return field.ToResponse();
    }
}
