using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.Watchers.Common;

namespace Ipm.Application.Features.Work.Watchers.Commands.SetWatchers;

/// <summary>Spec 14 R11: replaces the whole list of watchers (tasks.edit).</summary>
public sealed record SetWatchersCommand(Guid WorkItemId, IReadOnlyList<Guid> UserIds) : ICommand<IReadOnlyList<WatcherResponse>>;
