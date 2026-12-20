namespace Ipm.Api.Endpoints.Config.DocumentTypes;

public sealed record DocumentTypeRequest(string Name, int? SortOrder, bool? Active, bool? IsDefault);
