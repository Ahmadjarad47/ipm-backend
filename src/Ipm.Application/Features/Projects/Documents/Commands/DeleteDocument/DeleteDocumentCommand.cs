using Ipm.Application.Abstractions.Messaging;

namespace Ipm.Application.Features.Projects.Documents.Commands.DeleteDocument;

/// <summary>Spec 16 R6: a soft delete (documents.manage, If-Match); the document and its files stay in the database and the store.</summary>
public sealed record DeleteDocumentCommand(Guid Id, uint ExpectedVersion) : ICommand;
