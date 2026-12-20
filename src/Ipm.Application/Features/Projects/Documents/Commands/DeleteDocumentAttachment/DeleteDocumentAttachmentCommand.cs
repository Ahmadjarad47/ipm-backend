using Ipm.Application.Abstractions.Messaging;

namespace Ipm.Application.Features.Projects.Documents.Commands.DeleteDocumentAttachment;

/// <summary>Spec 16 R7: hides a file of a document (soft delete, documents.manage).</summary>
public sealed record DeleteDocumentAttachmentCommand(Guid DocumentId, Guid Id) : ICommand;
