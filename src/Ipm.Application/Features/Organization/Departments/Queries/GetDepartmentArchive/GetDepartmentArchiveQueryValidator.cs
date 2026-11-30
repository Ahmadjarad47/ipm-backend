using FluentValidation;
using Ipm.Application.Features.Organization.Departments.Common;

namespace Ipm.Application.Features.Organization.Departments.Queries.GetDepartmentArchive;

internal sealed class GetDepartmentArchiveQueryValidator : AbstractValidator<GetDepartmentArchiveQuery>
{
    public static readonly string[] Sorts = ["createdAt", "ref", "title", "dueDate", "completedAt", "status"];

    public GetDepartmentArchiveQueryValidator()
    {
        this.WorkFilter(q => q.Filter);
        RuleFor(q => q.Sort)
            .Must(s => string.IsNullOrWhiteSpace(s) || Sorts.Contains(s, StringComparer.OrdinalIgnoreCase))
            .WithMessage("الترتيب: createdAt أو ref أو title أو dueDate أو completedAt أو status.");
    }
}
