using Ipm.Application.Abstractions.Data;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.Comments.Common;

internal static class CommentAttachmentMapping
{
    public static CommentAttachmentResponse ToResponse(this CommentAttachment attachment) =>
        new(attachment.Id, attachment.FileName, attachment.ContentType, attachment.SizeBytes);

    /// <summary>R8: the files of all the given comments in one query, in the order they were sent. Deleted comments are left out by the callers (R11).</summary>
    public static async Task<ILookup<Guid, CommentAttachment>> OfCommentsAsync(IApplicationDbContext db, IReadOnlyCollection<Guid> commentIds, CancellationToken cancellationToken)
    {
        if (commentIds.Count == 0)
        {
            return Enumerable.Empty<CommentAttachment>().ToLookup(a => a.CommentId);
        }

        var files = await db.CommentAttachments.AsNoTracking()
            .Where(a => commentIds.Contains(a.CommentId))
            .OrderBy(a => a.Position)
            .ToListAsync(cancellationToken);
        return files.ToLookup(a => a.CommentId);
    }
}
