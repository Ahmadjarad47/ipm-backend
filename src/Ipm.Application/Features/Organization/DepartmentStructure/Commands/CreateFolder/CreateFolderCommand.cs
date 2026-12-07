using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Organization.DepartmentStructure.Common;

namespace Ipm.Application.Features.Organization.DepartmentStructure.Commands.CreateFolder;

public sealed record CreateFolderCommand(Guid DepartmentId, Guid? ParentId, string Name) : ICommand<DepartmentFolderResponse>;
