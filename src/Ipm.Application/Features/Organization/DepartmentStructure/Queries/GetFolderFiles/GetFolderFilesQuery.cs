using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Organization.DepartmentStructure.Common;

namespace Ipm.Application.Features.Organization.DepartmentStructure.Queries.GetFolderFiles;

/// <summary>The files directly in a folder, newest first.</summary>
public sealed record GetFolderFilesQuery(Guid FolderId) : IQuery<IReadOnlyList<DepartmentFileResponse>>;
