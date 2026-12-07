using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Organization.DepartmentStructure.Common;

namespace Ipm.Application.Features.Organization.DepartmentStructure.Queries.GetFolders;

/// <summary>R13: every folder of the department that is not deleted, flat, by name.</summary>
public sealed record GetFoldersQuery(Guid DepartmentId) : IQuery<IReadOnlyList<DepartmentFolderListItem>>;
