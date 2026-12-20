using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Projects.Documents.Common;

namespace Ipm.Application.Features.Projects.Documents.Commands.CreateDocument;

/// <summary>Spec 16 R6: a new document in a project (documents.manage). No type takes the default one.</summary>
public sealed record CreateDocumentCommand(Guid ProjectId, string Title, Guid? TypeId, string? Body) : ICommand<DocumentResponse>;
