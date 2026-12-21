namespace Ipm.Application.Features.Work.Comments.Common;

/// <summary>Spec 15.3: one emoji on a comment, how many, who, and whether the caller is among them.</summary>
public sealed record ReactionSummary(string Emoji, int Count, IReadOnlyList<Guid> UserIds, bool Mine);
