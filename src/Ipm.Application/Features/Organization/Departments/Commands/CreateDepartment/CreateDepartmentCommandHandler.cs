using Ipm.Application.Abstractions.Data;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Organization.Departments.Common;
using Ipm.Domain.Common;
using Ipm.Domain.Organization;

namespace Ipm.Application.Features.Organization.Departments.Commands.CreateDepartment;

internal sealed class CreateDepartmentCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork)
    : ICommandHandler<CreateDepartmentCommand, DepartmentResponse>
{
    public async ValueTask<Result<DepartmentResponse>> Handle(CreateDepartmentCommand command, CancellationToken cancellationToken)
    {
        if (await DepartmentRules.NameTakenAsync(db, command.Name, null, cancellationToken))
        {
            return DepartmentErrors.NameTaken; // R2
        }

        var department = Department.Create(command.Name, command.Description);
        db.Departments.Add(department);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return department.ToResponse(activeMemberCount: 0);
    }
}
