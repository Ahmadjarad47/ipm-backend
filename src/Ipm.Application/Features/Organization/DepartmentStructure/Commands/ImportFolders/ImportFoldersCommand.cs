using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Organization.DepartmentStructure.Common;

namespace Ipm.Application.Features.Organization.DepartmentStructure.Commands.ImportFolders;

/// <summary>R12: the zip as its length and a way to read it (it is read from the start each time, the handler never keeps it).</summary>
public sealed record ImportFoldersCommand(Guid DepartmentId, Guid? ParentId, long Length, Func<Stream> Open) : ICommand<ImportFoldersResponse>;
