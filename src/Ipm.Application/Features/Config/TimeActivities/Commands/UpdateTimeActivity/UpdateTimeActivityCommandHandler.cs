using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Config.TimeActivities.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Config;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Config.TimeActivities.Commands.UpdateTimeActivity;

internal sealed class UpdateTimeActivityCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateTimeActivityCommand, TimeActivityResponse>
{
    public async ValueTask<Result<TimeActivityResponse>> Handle(UpdateTimeActivityCommand command, CancellationToken cancellationToken)
    {
        var activity = await db.TimeActivities.SingleOrDefaultAsync(a => a.Id == command.Id, cancellationToken);
        if (activity is null)
        {
            return TimeErrors.ActivityNotFound;
        }

        if (!activity.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        var check = TimeActivity.Create(command.Name, command.SortOrder, command.Active, command.IsDefault); // R5, before anything is saved
        if (check.IsFailure)
        {
            return check.Error;
        }

        var normalized = TimeActivity.Normalize(command.Name);
        if (await db.TimeActivities.AnyAsync(a => a.Id != activity.Id && a.NormalizedName == normalized, cancellationToken))
        {
            return TimeErrors.ActivityNameTaken; // R5
        }

        if (command.IsDefault)
        {
            foreach (var other in await db.TimeActivities.Where(a => a.IsDefault && a.Id != activity.Id).ToListAsync(cancellationToken))
            {
                other.ClearDefault(); // R5: one default
            }

            await unitOfWork.SaveChangesAsync(cancellationToken); // the old default is saved first (one default at any time)
        }

        var updated = activity.Update(command.Name, command.SortOrder, command.Active, command.IsDefault);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return TimeActivityResponse.Of(activity);
    }
}
