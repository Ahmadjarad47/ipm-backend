using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.WorkItems.Common;

namespace Ipm.Application.Features.Work.WorkItems.Commands.SetWorkItemPlanning;

/// <summary>
/// Spec 14 R10, R13, R14, R17: replaces the accountable, the version, the hours and the progress. A separate endpoint from <c>PUT /work-items/{id}</c>
/// so the clients that send the whole item without these values never clear them by accident.
/// </summary>
public sealed record SetWorkItemPlanningCommand(Guid Id, WorkItemPlanning Planning, uint ExpectedVersion) : ICommand<WorkItemResponse>;
