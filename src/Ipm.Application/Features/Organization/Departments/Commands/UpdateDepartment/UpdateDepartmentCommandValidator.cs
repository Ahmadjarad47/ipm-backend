using FluentValidation;
using Ipm.Application.Features.Organization.Departments.Common;

namespace Ipm.Application.Features.Organization.Departments.Commands.UpdateDepartment;

internal sealed class UpdateDepartmentCommandValidator : AbstractValidator<UpdateDepartmentCommand>
{
    public UpdateDepartmentCommandValidator()
    {
        RuleFor(c => c.Name).DepartmentName();
        RuleFor(c => c.Description).DepartmentDescription();
    }
}
