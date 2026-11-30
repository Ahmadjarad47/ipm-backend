using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Organization.Departments.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Organization;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Organization.Departments.Commands.DeactivateDepartment;

internal sealed class DeactivateDepartmentCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IDepartmentLocks locks)
    : ICommandHandler<DeactivateDepartmentCommand, DepartmentResponse>
{
    // Under the lock the member count is still true at the save: nobody can join or be activated meanwhile.
    public async ValueTask<Result<DepartmentResponse>> Handle(DeactivateDepartmentCommand command, CancellationToken cancellationToken) =>
        await locks.ForChangeAsync(command.Id, token => DeactivateAsync(command, token), cancellationToken);

    private async Task<Result<DepartmentResponse>> DeactivateAsync(DeactivateDepartmentCommand command, CancellationToken cancellationToken)
    {
        var department = await db.Departments.SingleOrDefaultAsync(d => d.Id == command.Id, cancellationToken);
        if (department is null)
        {
            return DepartmentErrors.NotFound;
        }

        if (!department.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        var members = await DepartmentRules.ActiveMemberCountAsync(db, department.Id, cancellationToken);
        var deactivated = department.Deactivate(members);
        if (deactivated.IsFailure)
        {
            return deactivated.Error; // R3
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return department.ToResponse(members);
    }
}
