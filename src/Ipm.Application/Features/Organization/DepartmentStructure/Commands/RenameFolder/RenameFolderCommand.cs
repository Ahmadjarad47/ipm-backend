using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Organization.DepartmentStructure.Common;

namespace Ipm.Application.Features.Organization.DepartmentStructure.Commands.RenameFolder;

public sealed record RenameFolderCommand(Guid FolderId, string Name, uint ExpectedVersion) : ICommand<DepartmentFolderResponse>;
