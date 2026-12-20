using Ipm.Application.Common.Pagination;

namespace Ipm.Application.Abstractions.Auditing;

/// <summary>Spec 08: reads the audit log (and the security events) as readable events, checks its chain, and lists it for export.</summary>
public interface IAuditFeed
{
    Task<PagedList<AuditEventResponse>> SearchAsync(AuditFilter filter, AuditVisibility visibility, PageRequest page, CancellationToken cancellationToken);

    Task<int> CountAsync(AuditFilter filter, AuditVisibility visibility, CancellationToken cancellationToken);

    /// <summary>Every matching event, newest first, read in chunks (for the export).</summary>
    IAsyncEnumerable<AuditEventResponse> StreamAsync(AuditFilter filter, AuditVisibility visibility, CancellationToken cancellationToken);

    Task<AuditVerification> VerifyAsync(CancellationToken cancellationToken);

    /// <summary>R8: the export itself is an event of the log (who, the filters, how many).</summary>
    Task RecordExportAsync(Guid? userId, string filters, int count, CancellationToken cancellationToken);

    /// <summary>Spec 13 R10: a link to a department file was handed out (a read, so no row changed): who, which file, which department.</summary>
    Task RecordFileDownloadAsync(Guid? userId, Guid fileId, Guid departmentId, string fileName, CancellationToken cancellationToken);

    /// <summary>Spec 05d R10: a download of a comment attachment is an event of the log (who, the project, the comment, the file). The work item is the comment's, when it is on one.</summary>
    Task RecordCommentAttachmentDownloadAsync(
        Guid? userId, Guid projectId, Guid? workItemId, Guid commentId, Guid attachmentId, string fileName, CancellationToken cancellationToken);

    /// <summary>Spec 14 R8: a download of a work item attachment is an event of the log.</summary>
    Task RecordWorkItemAttachmentDownloadAsync(Guid? userId, Guid projectId, Guid workItemId, Guid attachmentId, string fileName, CancellationToken cancellationToken);

    /// <summary>Spec 16 R7: a download of a document file is an event of the log, like a work item file.</summary>
    Task RecordDocumentAttachmentDownloadAsync(Guid? userId, Guid projectId, Guid documentId, Guid attachmentId, string fileName, CancellationToken cancellationToken);
}
