namespace Ipm.Application.Features.Config.ProjectFields.Common;

/// <summary>Spec 14.2: everything a project form needs, in display order.</summary>
public sealed record ProjectFieldsResponse(IReadOnlyList<ProjectFieldSectionResponse> Sections, IReadOnlyList<ProjectFieldResponse> Fields);
