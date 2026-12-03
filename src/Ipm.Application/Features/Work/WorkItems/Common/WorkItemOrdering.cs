using System.Linq.Expressions;
using Ipm.Domain.Work;

namespace Ipm.Application.Features.Work.WorkItems.Common;

/// <summary>Orderings of work items shared by the lists.</summary>
internal static class WorkItemOrdering
{
    /// <summary>Critical 3, high 2, medium 1, low 0: the priority enum is stored as text, so the order is spelled out.</summary>
    public static readonly Expression<Func<WorkItem, int>> PriorityRank = i =>
        i.Priority == Priority.Critical ? 3 : i.Priority == Priority.High ? 2 : i.Priority == Priority.Medium ? 1 : 0;
}
