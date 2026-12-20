using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Config.DocumentTypes.Common;

namespace Ipm.Application.Features.Config.DocumentTypes.Queries.GetDocumentTypes;

public sealed record GetDocumentTypesQuery : IQuery<IReadOnlyList<DocumentTypeResponse>>;
