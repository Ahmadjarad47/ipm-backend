using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Config.ProjectFields.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Config;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Config.ProjectFields.Commands.CreateProjectFieldSection;

internal sealed class CreateProjectFieldSectionCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork)
    : ICommandHandler<CreateProjectFieldSectionCommand, ProjectFieldSectionResponse>
{
    public async ValueTask<Result<ProjectFieldSectionResponse>> Handle(CreateProjectFieldSectionCommand command, CancellationToken cancellationToken)
    {
        var created = ProjectFieldSection.Create(command.Name, command.SortOrder, command.Active);
        if (created.IsFailure)
        {
            return created.Error;
        }

        if (await db.ProjectFieldSections.AnyAsync(s => s.NormalizedName == created.Value.NormalizedName, cancellationToken))
        {
            return ProjectFieldErrors.SectionNameTaken;
        }

        db.ProjectFieldSections.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.ToResponse();
    }
}
