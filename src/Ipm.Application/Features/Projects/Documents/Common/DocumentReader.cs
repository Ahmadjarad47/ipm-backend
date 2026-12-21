using Ipm.Application.Abstractions.Data;
using Ipm.Domain.Projects;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Projects.Documents.Common;

/// <summary>Spec 16.2: documents and their files as responses (deleted ones are left out).</summary>
internal static class DocumentReader
{
    public static async Task<List<DocumentSummaryResponse>> SummariesAsync(IApplicationDbContext db, IQueryable<Document> documents, CancellationToken cancellationToken) =>
        await documents
            .Where(d => d.DeletedAt == null)
            .Select(d => new DocumentSummaryResponse(
                d.Id, d.ProjectId, d.Title, d.TypeId,
                db.DocumentTypes.Where(t => t.Id == d.TypeId).Select(t => t.Name).FirstOrDefault(),
                d.AuthorId,
                db.Users.Where(u => u.Id == d.AuthorId).Select(u => u.Name).FirstOrDefault() ?? string.Empty,
                d.CreatedAt, d.UpdatedAt,
                db.DocumentAttachments.Count(a => a.DocumentId == d.Id && a.DeletedAt == null),
                d.Version))
            .ToListAsync(cancellationToken);

    /// <summary>The files of a document that are not deleted, oldest first. <paramref name="only"/> narrows to some ids (the ones just uploaded).</summary>
    public static async Task<List<DocumentAttachmentResponse>> AttachmentsAsync(
        IApplicationDbContext db, Guid documentId, IReadOnlyCollection<Guid>? only, CancellationToken cancellationToken)
    {
        var rows = db.DocumentAttachments.AsNoTracking().Where(a => a.DocumentId == documentId && a.DeletedAt == null);
        if (only is not null)
        {
            rows = rows.Where(a => only.Contains(a.Id));
        }

        return await rows
            .OrderBy(a => a.CreatedAt).ThenBy(a => a.Id)
            .Select(a => new DocumentAttachmentResponse(
                a.Id, a.FileName, a.ContentType, a.SizeBytes, a.UploadedBy,
                db.Users.Where(u => u.Id == a.UploadedBy).Select(u => u.Name).FirstOrDefault() ?? string.Empty,
                a.CreatedAt))
            .ToListAsync(cancellationToken);
    }

    public static async Task<DocumentResponse> DetailAsync(IApplicationDbContext db, Guid documentId, CancellationToken cancellationToken)
    {
        var summary = (await SummariesAsync(db, db.Documents.AsNoTracking().Where(d => d.Id == documentId), cancellationToken)).Single();
        var body = await db.Documents.AsNoTracking().Where(d => d.Id == documentId).Select(d => d.Body).SingleAsync(cancellationToken);
        var attachments = await AttachmentsAsync(db, documentId, null, cancellationToken);
        return new DocumentResponse(
            summary.Id, summary.ProjectId, summary.Title, summary.TypeId, summary.TypeName, summary.AuthorId, summary.AuthorName, summary.CreatedAt,
            summary.UpdatedAt, summary.AttachmentCount, summary.Version, body, attachments);
    }
}
