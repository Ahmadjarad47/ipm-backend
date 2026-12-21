using Ipm.Application.Abstractions.Data;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Work.Comments.Common;

/// <summary>Spec 15.3: the reactions of a page of comments, grouped per emoji in the order of <see cref="CommentReaction.Allowed"/>.</summary>
internal static class CommentReactions
{
    public static async Task<ILookup<Guid, ReactionSummary>> OfCommentsAsync(
        IApplicationDbContext db, IReadOnlyCollection<Guid> commentIds, Guid? me, CancellationToken cancellationToken)
    {
        var rows = await db.CommentReactions.AsNoTracking()
            .Where(r => commentIds.Contains(r.CommentId))
            .OrderBy(r => r.CreatedAt)
            .Select(r => new { r.CommentId, r.Emoji, r.UserId })
            .ToListAsync(cancellationToken);
        return rows
            .GroupBy(r => (r.CommentId, r.Emoji))
            .OrderBy(g => CommentReaction.Allowed.ToList().IndexOf(g.Key.Emoji))
            .Select(g => (g.Key.CommentId, Summary: new ReactionSummary(g.Key.Emoji, g.Count(), [.. g.Select(r => r.UserId)], me is { } id && g.Any(r => r.UserId == id))))
            .ToLookup(x => x.CommentId, x => x.Summary);
    }
}
