using Ipm.Application.Abstractions.Messaging;

namespace Ipm.Application.Features.Organization.DepartmentStructure.Commands.DeleteFile;

public sealed record DeleteFileCommand(Guid FileId) : ICommand;
