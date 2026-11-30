using FluentValidation;
using Ipm.Application.Abstractions.Data;
using Ipm.Domain.Organization;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Organization.Departments.Common;

/// <summary>The field rules shared by the create and update validators, and the checks that need the database.</summary>
internal static class DepartmentRules
{
    public static IRuleBuilderOptions<T, string> DepartmentName<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MaximumLength(Department.NameMaxLength);

    public static IRuleBuilderOptions<T, string> DepartmentDescription<T>(this IRuleBuilder<T, string> rule) =>
        rule.MaximumLength(Department.DescriptionMaxLength);

    /// <summary>R2: unique regardless of letter case. <paramref name="exceptId"/> is the department being renamed.</summary>
    public static Task<bool> NameTakenAsync(IApplicationDbContext db, string name, Guid? exceptId, CancellationToken cancellationToken)
    {
        var normalized = Department.Normalize(name);
        return db.Departments.AnyAsync(d => d.NormalizedName == normalized && d.Id != exceptId, cancellationToken);
    }

    public static Task<int> ActiveMemberCountAsync(IApplicationDbContext db, Guid departmentId, CancellationToken cancellationToken) =>
        db.Users.CountAsync(u => u.DepartmentId == departmentId && u.IsActive, cancellationToken);
}
