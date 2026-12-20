namespace Ipm.Api.Endpoints.Work.TimeEntries;

public sealed record TimeEntryRequest(DateOnly SpentOn, decimal Hours, Guid? ActivityId, string? Comment, Guid? UserId);
