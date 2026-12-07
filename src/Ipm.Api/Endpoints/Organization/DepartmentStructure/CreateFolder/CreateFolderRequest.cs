namespace Ipm.Api.Endpoints.Organization.DepartmentStructure.CreateFolder;

public sealed record CreateFolderRequest(Guid? ParentId, string? Name);
