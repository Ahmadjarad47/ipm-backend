using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Config.TimeActivities.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Config;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Config.TimeActivities.Commands.CreateTimeActivity;

internal sealed class CreateTimeActivityCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork)
    : ICommandHandler<CreateTimeActivityCommand, TimeActivityResponse>
{
    public async ValueTask<Result<TimeActivityResponse>> Handle(CreateTimeActivityCommand command, CancellationToken cancellationToken)
    {
        var created = TimeActivity.Create(command.Name, command.SortOrder, command.Active, command.IsDefault);
        if (created.IsFailure)
        {
            return created.Error;
        }

        if (await db.TimeActivities.AnyAsync(a => a.NormalizedName == created.Value.NormalizedName, cancellationToken))
        {
            return TimeErrors.ActivityNameTaken; // R5
        }

        if (command.IsDefault)
        {
            foreach (var other in await db.TimeActivities.Where(a => a.IsDefault).ToListAsync(cancellationToken))
            {
                other.ClearDefault(); // R5: one default
            }

            await unitOfWork.SaveChangesAsync(cancellationToken); // the old default is saved first (one default at any time)
        }

        db.TimeActivities.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return TimeActivityResponse.Of(created.Value);
    }
}
