using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Organization.DepartmentStructure.Common;

namespace Ipm.Application.Features.Organization.DepartmentStructure.Commands.UploadFiles;

public sealed record UploadFilesCommand(Guid FolderId, IReadOnlyList<UploadedFileContent> Files) : ICommand<IReadOnlyList<DepartmentFileResponse>>;
