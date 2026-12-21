using Ipm.Domain.Common;

namespace Ipm.Domain.Work;

/// <summary>Spec 15.3: one person's emoji on a comment. A row of its own, so reacting never changes the comment's ETag.</summary>
public sealed class CommentReaction : Entity
{
    /// <summary>R8: the same set as OpenProject.</summary>
    public static readonly IReadOnlyList<string> Allowed = ["thumbs_up", "thumbs_down", "heart", "laugh", "hooray", "confused", "rocket", "eyes"];

    private CommentReaction() { }

    private CommentReaction(Guid id) : base(id) { }

    public Guid CommentId { get; private set; }

    public Guid UserId { get; private set; }

    public string Emoji { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public static bool IsAllowed(string emoji) => Allowed.Contains(emoji);

    public static CommentReaction Create(Guid commentId, Guid userId, string emoji, DateTimeOffset at, Guid? id = null) =>
        new(id ?? Guid.CreateVersion7()) { CommentId = commentId, UserId = userId, Emoji = emoji, CreatedAt = at };
}
