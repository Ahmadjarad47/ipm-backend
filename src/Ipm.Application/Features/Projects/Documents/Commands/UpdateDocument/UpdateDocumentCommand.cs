using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Projects.Documents.Common;

namespace Ipm.Application.Features.Projects.Documents.Commands.UpdateDocument;

/// <summary>Spec 16 R6 (documents.manage, If-Match).</summary>
public sealed record UpdateDocumentCommand(Guid Id, string Title, Guid? TypeId, string? Body, uint ExpectedVersion) : ICommand<DocumentResponse>;
