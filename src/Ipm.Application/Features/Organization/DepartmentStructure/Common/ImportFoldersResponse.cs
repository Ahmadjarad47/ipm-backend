namespace Ipm.Application.Features.Organization.DepartmentStructure.Common;

/// <summary>R12: folders the import added, and folders of the zip that were already there.</summary>
public sealed record ImportFoldersResponse(int Created, int Existing);
