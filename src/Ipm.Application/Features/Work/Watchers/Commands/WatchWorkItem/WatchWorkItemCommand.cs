using Ipm.Application.Abstractions.Messaging;

namespace Ipm.Application.Features.Work.Watchers.Commands.WatchWorkItem;

/// <summary>Spec 14 R11: the caller follows the item. Following twice is a success.</summary>
public sealed record WatchWorkItemCommand(Guid WorkItemId) : ICommand;
