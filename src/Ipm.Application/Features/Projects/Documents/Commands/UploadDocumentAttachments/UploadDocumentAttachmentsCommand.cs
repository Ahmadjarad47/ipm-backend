using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Projects.Documents.Common;
using Ipm.Application.Features.Work.Comments.Common;

namespace Ipm.Application.Features.Projects.Documents.Commands.UploadDocumentAttachments;

/// <summary>Spec 16 R7: 1 to 10 files on a document (documents.manage), all or nothing, with the size and type limits of the settings.</summary>
public sealed record UploadDocumentAttachmentsCommand(Guid DocumentId, IReadOnlyList<FileUpload> Files) : ICommand<IReadOnlyList<DocumentAttachmentResponse>>;
