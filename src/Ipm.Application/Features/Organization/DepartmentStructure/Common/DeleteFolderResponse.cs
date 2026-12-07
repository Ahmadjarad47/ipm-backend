namespace Ipm.Application.Features.Organization.DepartmentStructure.Common;

/// <summary>R5: how many folders (the folder itself included) and files a deletion removed.</summary>
public sealed record DeleteFolderResponse(int Folders, int Files);
