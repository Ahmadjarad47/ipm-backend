using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Config.ProjectFields.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Config;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Config.ProjectFields.Commands.CreateProjectField;

internal sealed class CreateProjectFieldCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork)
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

        db.ProjectFields.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.ToResponse();
    }
}
