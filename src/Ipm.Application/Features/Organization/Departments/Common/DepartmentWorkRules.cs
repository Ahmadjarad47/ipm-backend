using FluentValidation;

namespace Ipm.Application.Features.Organization.Departments.Common;

/// <summary>The rules of <see cref="DepartmentWorkFilter"/> shared by the archive and dashboard validators, named as the query parameters.</summary>
internal static class DepartmentWorkRules
{
    public static void WorkFilter<T>(this AbstractValidator<T> validator, Func<T, DepartmentWorkFilter> filter)
    {
        validator.RuleFor(q => filter(q).StatusCategory)
            .Must(s => StatusCategories.Parse(s) is not null)
            .OverridePropertyName("statusCategory")
            .WithMessage($"فئة الحالة: {StatusCategories.Allowed}.");
        validator.RuleFor(q => filter(q).To)
            .Must((q, to) => filter(q).From is not { } from || to is not { } end || end >= from)
            .OverridePropertyName("to")
            .WithMessage("تاريخ النهاية قبل البداية.");
    }
}
