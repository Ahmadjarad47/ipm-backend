namespace Ipm.Api.Endpoints.Config.TimeActivities;

public sealed record TimeActivityRequest(string Name, int? SortOrder, bool? Active, bool? IsDefault);
