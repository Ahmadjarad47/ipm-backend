using Ipm.Application.Abstractions.Data;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.WorkItemAttachments.Common;

internal static class WorkItemAttachmentList
{
    /// <summary>The files of an item that are not deleted, oldest first. <paramref name="only"/> narrows to some ids (the ones just uploaded).</summary>
    public static async Task<IReadOnlyList<WorkItemAttachmentResponse>> LoadAsync(
        IApplicationDbContext db, Guid workItemId, IReadOnlyCollection<Guid>? only, CancellationToken cancellationToken)
    {
        var rows = db.WorkItemAttachments.AsNoTracking().Where(a => a.WorkItemId == workItemId && a.DeletedAt == null);
        if (only is not null)
        {
            rows = rows.Where(a => only.Contains(a.Id));
        }

        return await rows
            .OrderBy(a => a.CreatedAt).ThenBy(a => a.Id)
            .Select(a => new WorkItemAttachmentResponse(
                a.Id, a.FileName, a.ContentType, a.SizeBytes, a.Description, a.UploadedBy,
                db.Users.Where(u => u.Id == a.UploadedBy).Select(u => u.Name).FirstOrDefault() ?? string.Empty,
                a.CreatedAt))
            .ToListAsync(cancellationToken);
    }
}
