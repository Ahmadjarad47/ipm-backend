namespace Ipm.Api.Endpoints.Config.ProjectFields;

public sealed record ProjectFieldSectionRequest(string Name, int? SortOrder, bool? Active);
