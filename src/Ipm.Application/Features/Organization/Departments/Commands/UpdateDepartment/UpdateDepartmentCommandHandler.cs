using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Organization.Departments.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Organization;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Organization.Departments.Commands.UpdateDepartment;

internal sealed class UpdateDepartmentCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IDepartmentLocks locks)
    : ICommandHandler<UpdateDepartmentCommand, DepartmentResponse>
{
    public async ValueTask<Result<DepartmentResponse>> Handle(UpdateDepartmentCommand command, CancellationToken cancellationToken) =>
        await locks.ForChangeAsync(command.Id, token => UpdateAsync(command, token), cancellationToken);

    private async Task<Result<DepartmentResponse>> UpdateAsync(UpdateDepartmentCommand command, CancellationToken cancellationToken)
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

        if (await DepartmentRules.NameTakenAsync(db, command.Name, department.Id, cancellationToken))
        {
            return DepartmentErrors.NameTaken; // R2
        }

        department.Update(command.Name, command.Description);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return department.ToResponse(await DepartmentRules.ActiveMemberCountAsync(db, department.Id, cancellationToken));
    }
}
