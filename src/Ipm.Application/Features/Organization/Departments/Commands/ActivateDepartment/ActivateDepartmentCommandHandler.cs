using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Organization.Departments.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Organization;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Organization.Departments.Commands.ActivateDepartment;

internal sealed class ActivateDepartmentCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IDepartmentLocks locks)
    : ICommandHandler<ActivateDepartmentCommand, DepartmentResponse>
{
    public async ValueTask<Result<DepartmentResponse>> Handle(ActivateDepartmentCommand command, CancellationToken cancellationToken) =>
        await locks.ForChangeAsync(command.Id, token => ActivateAsync(command, token), cancellationToken);

    private async Task<Result<DepartmentResponse>> ActivateAsync(ActivateDepartmentCommand command, CancellationToken cancellationToken)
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

        department.Activate();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return department.ToResponse(await DepartmentRules.ActiveMemberCountAsync(db, department.Id, cancellationToken));
    }
}
