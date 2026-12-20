using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Config.DocumentTypes.Common;

namespace Ipm.Application.Features.Config.DocumentTypes.Commands.UpdateDocumentType;

public sealed record UpdateDocumentTypeCommand(Guid Id, string Name, int SortOrder, bool Active, bool IsDefault, uint ExpectedVersion) : ICommand<DocumentTypeResponse>;
