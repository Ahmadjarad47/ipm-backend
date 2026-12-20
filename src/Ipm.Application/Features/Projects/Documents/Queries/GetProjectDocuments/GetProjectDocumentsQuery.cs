using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Projects.Documents.Common;

namespace Ipm.Application.Features.Projects.Documents.Queries.GetProjectDocuments;

/// <summary>Spec 16.2: the documents of a project (documents.view), newest first, without the deleted ones.</summary>
public sealed record GetProjectDocumentsQuery(Guid ProjectId) : IQuery<IReadOnlyList<DocumentSummaryResponse>>;
