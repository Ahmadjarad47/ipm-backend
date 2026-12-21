using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Projects.Documents.Common;

namespace Ipm.Application.Features.Projects.Documents.Queries.GetDocumentById;

public sealed record GetDocumentByIdQuery(Guid Id) : IQuery<DocumentResponse>;
