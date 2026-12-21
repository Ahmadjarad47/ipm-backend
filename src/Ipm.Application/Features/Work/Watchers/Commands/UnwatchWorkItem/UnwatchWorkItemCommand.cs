using Ipm.Application.Abstractions.Messaging;

namespace Ipm.Application.Features.Work.Watchers.Commands.UnwatchWorkItem;

/// <summary>Spec 14 R11: the caller stops following the item. Not following is a success.</summary>
public sealed record UnwatchWorkItemCommand(Guid WorkItemId) : ICommand;
