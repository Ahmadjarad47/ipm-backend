namespace Ipm.Application.Features.Organization.DepartmentStructure.Common;

/// <summary>R13: one folder of the flat list the front end builds the tree from. <see cref="FileCount"/> counts its own files only.</summary>
public sealed record DepartmentFolderListItem(Guid Id, Guid? ParentId, string Name, int FileCount, uint Version);
