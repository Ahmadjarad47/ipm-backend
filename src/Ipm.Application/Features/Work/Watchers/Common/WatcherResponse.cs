namespace Ipm.Application.Features.Work.Watchers.Common;

/// <summary>Spec 14.6: someone who follows a work item, and since when.</summary>
public sealed record WatcherResponse(Guid UserId, string Name, DateTimeOffset Since);
