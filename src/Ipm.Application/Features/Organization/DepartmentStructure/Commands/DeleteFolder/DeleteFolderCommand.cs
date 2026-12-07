using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Organization.DepartmentStructure.Common;

namespace Ipm.Application.Features.Organization.DepartmentStructure.Commands.DeleteFolder;

public sealed record DeleteFolderCommand(Guid FolderId, uint ExpectedVersion) : ICommand<DeleteFolderResponse>;
