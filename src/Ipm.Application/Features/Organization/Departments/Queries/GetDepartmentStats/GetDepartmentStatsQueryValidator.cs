using FluentValidation;
using Ipm.Application.Features.Organization.Departments.Common;

namespace Ipm.Application.Features.Organization.Departments.Queries.GetDepartmentStats;

internal sealed class GetDepartmentStatsQueryValidator : AbstractValidator<GetDepartmentStatsQuery>
{
    public GetDepartmentStatsQueryValidator() => this.WorkFilter(q => q.Filter);
}
