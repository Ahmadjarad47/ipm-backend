namespace Ipm.Application.Features.Projects.Projects.Common;

/// <summary>Spec 14 R2: a sub-project the caller can see.</summary>
public sealed record ProjectChildResponse(Guid Id, string Code, string Name);
