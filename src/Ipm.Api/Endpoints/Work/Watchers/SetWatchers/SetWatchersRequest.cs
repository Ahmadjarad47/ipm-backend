namespace Ipm.Api.Endpoints.Work.Watchers.SetWatchers;

public sealed record SetWatchersRequest(IReadOnlyList<Guid>? UserIds);
