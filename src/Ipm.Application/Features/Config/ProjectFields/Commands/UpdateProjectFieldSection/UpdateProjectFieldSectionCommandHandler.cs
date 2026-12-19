using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Config.ProjectFields.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Config;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Config.ProjectFields.Commands.UpdateProjectFieldSection;

internal sealed class UpdateProjectFieldSectionCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateProjectFieldSectionCommand, ProjectFieldSectionResponse>
{
    public async ValueTask<Result<ProjectFieldSectionResponse>> Handle(UpdateProjectFieldSectionCommand command, CancellationToken cancellationToken)
    {
        var section = await db.ProjectFieldSections.SingleOrDefaultAsync(s => s.Id == command.Id, cancellationToken);
        if (section is null)
        {
            return ProjectFieldErrors.SectionNotFound;
        }

        if (!section.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        var normalized = ProjectFieldSection.Normalize(command.Name);
        if (await db.ProjectFieldSections.AnyAsync(s => s.Id != section.Id && s.NormalizedName == normalized, cancellationToken))
        {
            return ProjectFieldErrors.SectionNameTaken;
        }

        var updated = section.Update(command.Name, command.SortOrder, command.Active);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return section.ToResponse();
    }
}
