namespace Ipm.Application.Features.Config.ProjectFields.Common;

/// <summary>Spec 14.2: one heading of the project fields. <see cref="Version"/> is sent as the ETag.</summary>
public sealed record ProjectFieldSectionResponse(Guid Id, string Name, int SortOrder, bool Active, uint Version);
