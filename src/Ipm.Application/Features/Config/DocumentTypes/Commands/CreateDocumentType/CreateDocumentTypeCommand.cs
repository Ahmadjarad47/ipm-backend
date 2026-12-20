using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Config.DocumentTypes.Common;

namespace Ipm.Application.Features.Config.DocumentTypes.Commands.CreateDocumentType;

public sealed record CreateDocumentTypeCommand(string Name, int SortOrder, bool Active, bool IsDefault) : ICommand<DocumentTypeResponse>;
