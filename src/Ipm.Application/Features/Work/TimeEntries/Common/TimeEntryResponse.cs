namespace Ipm.Application.Features.Work.TimeEntries.Common;

/// <summary>Spec 15.1: one time entry. <see cref="Version"/> is the ETag.</summary>
public sealed record TimeEntryResponse(
    Guid Id, Guid WorkItemId, Guid ProjectId, Guid UserId, string UserName, DateOnly SpentOn, decimal Hours, Guid? ActivityId, string? ActivityName,
    string Comment, Guid LoggedBy, DateTimeOffset CreatedAt, uint Version);
