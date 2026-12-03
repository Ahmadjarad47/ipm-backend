using FluentValidation;
using Ipm.Domain.Work;

namespace Ipm.Application.Features.Work.MyTasks.Queries.GetMyTasks;

internal sealed class GetMyTasksQueryValidator : AbstractValidator<GetMyTasksQuery>
{
    public GetMyTasksQueryValidator()
    {
        RuleFor(q => q.State)
            .Must(s => string.Equals(s, GetMyTasksQueryHandler.OpenState, StringComparison.OrdinalIgnoreCase)
                || string.Equals(s, GetMyTasksQueryHandler.DoneState, StringComparison.OrdinalIgnoreCase))
            .WithMessage("الحالة: open أو done.");

        RuleForEach(q => q.Priorities)
            .Must(p => Enum.TryParse<Priority>(p, ignoreCase: true, out _))
            .WithMessage("الأولوية: low أو medium أو high أو critical.");
    }
}
