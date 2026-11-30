using Ipm.Application.Abstractions.Messaging;

namespace Ipm.Application.Features.Work.WorkItems.Queries.GetWorkItemAssignments;

/// <summary>Every period someone was assigned to a work item the caller can see (spec 12 R6), newest first.</summary>
public sealed record GetWorkItemAssignmentsQuery(Guid Id) : IQuery<IReadOnlyList<WorkItemAssignmentResponse>>;
