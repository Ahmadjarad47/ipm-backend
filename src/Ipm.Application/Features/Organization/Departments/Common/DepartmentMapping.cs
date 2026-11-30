using Ipm.Domain.Organization;

namespace Ipm.Application.Features.Organization.Departments.Common;

internal static class DepartmentMapping
{
    public static DepartmentResponse ToResponse(this Department department, int activeMemberCount) => new(
        department.Id,
        department.Name,
        department.Description,
        department.IsActive,
        department.IsDefault,
        activeMemberCount,
        department.Version,
        department.CreatedAt,
        department.UpdatedAt);
}
